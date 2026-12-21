using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.History;

/// <summary>Une mesure enregistrée : date (UTC) et valeur.</summary>
public readonly record struct HistorySample(DateTime Time, float Value);

/// <summary>
/// Tampon circulaire de taille fixe : une fois plein, chaque nouvel élément remplace le plus ancien.
/// La mémoire utilisée ne grossit donc jamais, quelle que soit la durée de fonctionnement.
/// </summary>
public sealed class RingBuffer<T>
{
    private readonly T[] _items;
    private int _start;

    public RingBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _items = new T[capacity];
    }

    public int Capacity => _items.Length;

    public int Count { get; private set; }

    /// <summary>Élément <paramref name="index"/>, du plus ancien (0) au plus récent (Count - 1).</summary>
    public T this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

            // Sans division : une heure de mesures est relue à chaque mise à jour d'une courbe.
            var position = _start + index;
            return _items[position < _items.Length ? position : position - _items.Length];
        }
    }

    public void Add(T item)
    {
        if (Count < _items.Length)
        {
            _items[(_start + Count) % _items.Length] = item;
            Count++;
        }
        else
        {
            _items[_start] = item;
            _start = (_start + 1) % _items.Length;
        }
    }

    public void Clear()
    {
        _start = 0;
        Count = 0;
        Array.Clear(_items);
    }
}

/// <summary>Historique d'un relevé, enregistré par l'application depuis son lancement.</summary>
public sealed class HistorySeries(int capacity)
{
    private readonly RingBuffer<HistorySample> _samples = new(capacity);

    public int Count => _samples.Count;

    public HistorySample this[int index] => _samples[index];

    /// <summary>Date du dernier enregistrement (UTC).</summary>
    public DateTime LastRecorded { get; private set; }

    /// <summary>Date à laquelle un widget a demandé cet historique pour la dernière fois (UTC).</summary>
    public DateTime LastRequested { get; internal set; }

    public void Add(DateTime time, double value)
    {
        // Une valeur non définie n'est pas enregistrée : la courbe montre un trou plutôt qu'une valeur inventée.
        if (!double.IsFinite(value))
        {
            return;
        }

        _samples.Add(new HistorySample(time, (float)value));
        LastRecorded = time;
    }

    /// <summary>Plus petite et plus grande valeur enregistrées depuis <paramref name="from"/>.</summary>
    public (double Minimum, double Maximum)? Range(DateTime from)
    {
        var minimum = double.PositiveInfinity;
        var maximum = double.NegativeInfinity;
        for (var i = Count - 1; i >= 0; i--)
        {
            var sample = _samples[i];
            if (sample.Time < from)
            {
                break;
            }

            minimum = Math.Min(minimum, sample.Value);
            maximum = Math.Max(maximum, sample.Value);
        }

        return double.IsFinite(minimum) ? (minimum, maximum) : null;
    }

    /// <summary>
    /// Ramène l'historique de la période [<paramref name="from"/>, <paramref name="to"/>] à <paramref name="buckets"/>
    /// valeurs régulièrement espacées dans le temps (moyenne de chaque intervalle). Un intervalle sans mesure vaut NaN :
    /// la courbe y est interrompue (application lancée depuis peu, HWiNFO arrêté).
    /// </summary>
    /// <param name="from">Début de la période.</param>
    /// <param name="to">Fin de la période.</param>
    /// <param name="buckets">Nombre d'intervalles.</param>
    /// <param name="keepPeaks">
    /// Garde la mesure la plus éloignée de la moyenne de chaque intervalle, au lieu de la moyenne : un pic d'une seconde
    /// reste visible, même sur une heure.
    /// </param>
    public double[] Resample(DateTime from, DateTime to, int buckets, bool keepPeaks = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(buckets, 1);
        var result = new double[buckets];
        var counts = new int[buckets];
        var span = (to - from).Ticks;
        if (span <= 0)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        // Mesures de la période : de la plus récente (last) à la plus ancienne (first).
        var last = Count - 1;
        while (last >= 0 && _samples[last].Time > to)
        {
            last--;
        }

        var first = last + 1;
        for (var i = last; i >= 0 && _samples[i].Time >= from; i--)
        {
            var bucket = BucketOf(_samples[i].Time);
            result[bucket] += _samples[i].Value;
            counts[bucket]++;
            first = i;
        }

        for (var i = 0; i < buckets; i++)
        {
            result[i] = counts[i] == 0 ? double.NaN : result[i] / counts[i];
        }

        if (!keepPeaks)
        {
            return result;
        }

        var peaks = (double[])result.Clone();
        for (var i = last; i >= first; i--)
        {
            var bucket = BucketOf(_samples[i].Time);
            double value = _samples[i].Value;
            var distance = Math.Abs(value - result[bucket]);
            var best = Math.Abs(peaks[bucket] - result[bucket]);
            if (distance > best || (distance == best && value > peaks[bucket]))
            {
                peaks[bucket] = value;
            }
        }

        return peaks;

        int BucketOf(DateTime time) => (int)Math.Min(buckets - 1, (time - from).Ticks * buckets / span);
    }
}

/// <summary>
/// Historiques des relevés affichés en courbe. HWiNFO ne fournit que la valeur actuelle (et ses minimum, maximum,
/// moyenne) : l'historique est donc construit par l'application, uniquement pour les relevés qu'un widget demande,
/// afin de limiter la mémoire (environ 40 ko par relevé pour une heure à une mesure par seconde).
/// </summary>
public sealed class SensorHistory
{
    /// <summary>Nombre de mesures conservées par relevé : une heure à une mesure par seconde.</summary>
    public const int DefaultCapacity = 3600;

    /// <summary>Durée après laquelle l'historique d'un relevé que plus aucun widget n'affiche est supprimé.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromMinutes(10);

    private readonly Dictionary<ReadingKey, HistorySeries> _series = [];
    private readonly HashSet<ReadingKey> _requested = [];
    private readonly int _capacity;
    private SensorSnapshot? _lastRecorded;

    public SensorHistory(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        _capacity = capacity;
    }

    public int SeriesCount => _series.Count;

    /// <summary>Demande l'enregistrement d'un relevé à partir de la prochaine mesure.</summary>
    public void Request(ReadingKey key) => _requested.Add(key);

    /// <summary>
    /// Enregistre les relevés demandés depuis le dernier appel, puis oublie les demandes : chaque widget les renouvelle
    /// à chaque mise à jour. Un même instantané n'est jamais enregistré deux fois dans un historique (seul un relevé
    /// demandé pour la première fois reçoit alors sa première mesure).
    /// </summary>
    public void Record(SensorSnapshot snapshot, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var repeated = ReferenceEquals(snapshot, _lastRecorded);
        _lastRecorded = snapshot;
        foreach (var key in _requested)
        {
            if (!_series.TryGetValue(key, out var series))
            {
                series = new HistorySeries(_capacity);
                _series[key] = series;
            }
            else if (repeated)
            {
                series.LastRequested = now;
                continue;
            }

            series.LastRequested = now;
            if (snapshot.TryGetReading(key, out var reading))
            {
                series.Add(now, reading.Value);
            }
        }

        _requested.Clear();
        Trim(now);
    }

    public HistorySeries? Get(ReadingKey key) => _series.GetValueOrDefault(key);

    private void Trim(DateTime now)
    {
        List<ReadingKey>? stale = null;
        foreach (var (key, series) in _series)
        {
            if (now - series.LastRequested > Retention)
            {
                (stale ??= []).Add(key);
            }
        }

        stale?.ForEach(key => _series.Remove(key));
    }
}
