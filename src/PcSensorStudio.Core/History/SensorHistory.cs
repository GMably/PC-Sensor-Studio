using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.History;

/// <summary>Une mesure enregistrée : date (UTC) et valeur.</summary>
public readonly record struct HistorySample(DateTime Time, float Value);

/// <summary>
/// Point d'une courbe : position dans la période affichée (0 à gauche, 1 à droite ; un peu moins de 0 pour le point
/// qui précède la période) et valeur, NaN pour une interruption.
/// </summary>
public readonly record struct GraphPoint(double X, double Y);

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
    /// <summary>Un pic s'éloigne de la moyenne d'au moins ce nombre de fois l'écart habituel.</summary>
    private const double PeakFactor = 4;

    /// <summary>Un silence plus court (lecture en retard) n'interrompt pas la courbe.</summary>
    private static readonly TimeSpan ShortestInterruption = TimeSpan.FromSeconds(5);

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
    /// Points de la courbe de la période qui se termine à <paramref name="now"/>. Chaque point est placé à son heure
    /// exacte : la courbe avance donc à chaque mesure, même quand un point en résume plusieurs, et se termine toujours
    /// par la dernière mesure.
    /// </summary>
    /// <remarks>
    /// Sur une longue période, un point résume les mesures d'un intervalle : leur moyenne, ou la plus éloignée quand
    /// c'est un vrai pic, nettement au-delà des variations habituelles de la période. Garder toujours la plus éloignée
    /// transformerait une valeur agitée (images par seconde) en dents de scie. Les intervalles commencent toujours aux
    /// mêmes instants : le relief avance sans se déformer.
    /// </remarks>
    /// <param name="now">Fin de la période.</param>
    /// <param name="duration">Durée de la période.</param>
    /// <param name="points">Nombre d'intervalles.</param>
    /// <param name="interval">Temps entre deux mesures.</param>
    /// <param name="ignoreBriefZeros">
    /// Ignore les zéros de quelques secondes : pour les images par seconde, le capteur donne parfois 0 pendant une mesure
    /// alors que le jeu tourne normalement.
    /// </param>
    public GraphPoint[] Trace(DateTime now, TimeSpan duration, int points, TimeSpan interval, bool ignoreBriefZeros = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(points, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        var from = now - duration;
        var step = Math.Max(1, duration.Ticks / points);

        // Pas assez de mesures pour les résumer : un point par mesure.
        var summarizes = step >= 2 * interval.Ticks;

        var last = Count - 1;
        while (last >= 0 && _samples[last].Time > now)
        {
            last--;
        }

        // Un peu avant le début de la période, pour que la courbe commence au bord.
        var earliest = from.Ticks - (2 * step);
        var first = last + 1;
        while (first > 0 && _samples[first - 1].Time.Ticks >= earliest)
        {
            first--;
        }

        var silence = Math.Max(3 * interval.Ticks, ShortestInterruption.Ticks);
        var samples = new List<HistorySample>(last - first + 1);
        for (var i = first; i <= last; i++)
        {
            samples.Add(_samples[i]);
        }

        if (ignoreBriefZeros)
        {
            RemoveBriefZeros(samples, now, silence);
        }

        var groups = new List<(int First, int Last, double Average)>();
        var deviation = 0.0;
        for (var start = 0; start < samples.Count;)
        {
            var end = start;
            double sum = samples[start].Value;
            while (summarizes && end < samples.Count - 1 && samples[end + 1].Time.Ticks / step == samples[start].Time.Ticks / step)
            {
                sum += samples[++end].Value;
            }

            var average = sum / (end - start + 1);
            for (var i = start; i <= end; i++)
            {
                deviation += Math.Abs(samples[i].Value - average);
            }

            groups.Add((start, end, average));
            start = end + 1;
        }

        var peak = PeakFactor * deviation / Math.Max(1, samples.Count);
        var interruption = Math.Max(step, silence);
        var trace = new List<GraphPoint>(groups.Count + 1);
        var previous = DateTime.MinValue;
        foreach (var group in groups)
        {
            var start = samples[group.First].Time;
            if (group.First > 0 && (start - samples[group.First - 1].Time).Ticks > interruption)
            {
                trace.Add(new GraphPoint(Position(start), double.NaN));
            }

            var farthest = group.First;
            long elapsed = 0;
            for (var i = group.First; i <= group.Last; i++)
            {
                elapsed += (samples[i].Time - start).Ticks;
                if (Math.Abs(samples[i].Value - group.Average) > Math.Abs(samples[farthest].Value - group.Average))
                {
                    farthest = i;
                }
            }

            if (Math.Abs(samples[farthest].Value - group.Average) > peak)
            {
                Add(samples[farthest].Time, samples[farthest].Value);
            }
            else
            {
                Add(start.AddTicks(elapsed / (group.Last - group.First + 1)), group.Average);
            }
        }

        if (samples.Count > 0)
        {
            Add(samples[^1].Time, samples[^1].Value);
        }

        return [.. trace];

        double Position(DateTime time) => (double)(time - from).Ticks / duration.Ticks;

        // Toujours vers la droite, même si l'heure de Windows a été reculée.
        void Add(DateTime time, double value)
        {
            if (time > previous)
            {
                trace.Add(new GraphPoint(Position(time), value));
                previous = time;
            }
        }
    }

    /// <summary>
    /// Retire les zéros qui durent moins de <paramref name="silence"/> : ce sont des mesures manquées, pas des valeurs.
    /// Des zéros qui durent (jeu fermé) restent.
    /// </summary>
    private static void RemoveBriefZeros(List<HistorySample> samples, DateTime now, long silence)
    {
        for (var end = samples.Count - 1; end >= 0; end--)
        {
            if (samples[end].Value != 0)
            {
                continue;
            }

            var start = end;
            while (start > 0 && samples[start - 1].Value == 0)
            {
                start--;
            }

            var before = samples[Math.Max(0, start - 1)].Time;
            var after = end + 1 < samples.Count ? samples[end + 1].Time : now;
            if ((after - before).Ticks <= silence)
            {
                samples.RemoveRange(start, end - start + 1);
            }

            end = start;
        }
    }
}

/// <summary>
/// Historiques des relevés affichés en courbe. Un relevé ne contient que la valeur actuelle (et ses minimum, maximum,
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
