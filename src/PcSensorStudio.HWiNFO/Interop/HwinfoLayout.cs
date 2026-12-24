namespace PcSensorStudio.HWiNFO.Interop;

/// <summary>
/// Disposition binaire de l'interface « Shared Memory » v2 de HWiNFO.
/// </summary>
/// <remarks>
/// <para>
/// Sources : spécification de HWiNFO (fil « Shared Memory Support » du forum officiel ; les en-têtes officiels
/// ne sont pas publics) et reconstructions publiques de <c>hwisenssm2.h</c>. Les structures sont compactées
/// sur 1 octet (<c>#pragma pack(1)</c>), en little-endian.
/// </para>
/// <para>
/// Cette disposition a été vérifiée le 2026-12-19 sur HWiNFO64 8.60 (interface 2.1) avec les données réelles
/// de la machine de développement : 22 composants de 392 octets, 402 relevés de 460 octets, libellés, unités
/// et valeurs cohérents. Une capture de ces données sert de référence aux tests.
/// </para>
/// <para>
/// Les positions des sections, leur nombre d'éléments et la taille de chaque élément sont lus dans l'en-tête,
/// jamais supposés. Seule la disposition interne d'un élément est fixe ; les champs ajoutés par les révisions
/// récentes (textes UTF-8) ne sont lus que si la taille annoncée de l'élément les contient.
/// </para>
/// </remarks>
internal static class HwinfoLayout
{
    /// <summary>Nom de l'objet de mémoire partagée créé par HWiNFO.</summary>
    public const string MapName = @"Global\HWiNFO_SENS_SM2";

    /// <summary>Mutex que HWiNFO détient pendant qu'il écrit dans la mémoire partagée.</summary>
    public const string MutexName = @"Global\HWiNFO_SM2_MUTEX";

    /// <summary>Signature « HWiS » (lue en little-endian) : la mémoire partagée est active.</summary>
    public const uint ActiveSignature = 0x53695748;

    /// <summary>Longueur des champs texte (noms, libellés).</summary>
    public const int StringLength = 128;

    /// <summary>Longueur des champs d'unité.</summary>
    public const int UnitLength = 16;

    /// <summary>Garde-fou : taille maximale acceptée pour la zone à copier (64 Mo).</summary>
    public const long MaxRegionLength = 64L * 1024 * 1024;

    /// <summary>Garde-fou : nombre maximal d'éléments accepté par section.</summary>
    public const uint MaxElementCount = 100_000;

    /// <summary>En-tête <c>HWiNFO_SENSORS_SHARED_MEM2</c>.</summary>
    public static class Header
    {
        public const int Signature = 0;          // DWORD dwSignature
        public const int Version = 4;            // DWORD dwVersion
        public const int Revision = 8;           // DWORD dwRevision
        public const int PollTime = 12;          // __time64_t poll_time (secondes Unix)
        public const int SensorOffset = 20;      // DWORD dwOffsetOfSensorSection
        public const int SensorSize = 24;        // DWORD dwSizeOfSensorElement
        public const int SensorCount = 28;       // DWORD dwNumSensorElements
        public const int ReadingOffset = 32;     // DWORD dwOffsetOfReadingSection
        public const int ReadingSize = 36;       // DWORD dwSizeOfReadingElement
        public const int ReadingCount = 40;      // DWORD dwNumReadingElements
        public const int PollingPeriod = 44;     // DWORD dwPollingPeriod (révisions récentes)

        /// <summary>Taille minimale de l'en-tête (sans la période de relevé).</summary>
        public const int MinimumLength = 44;

        /// <summary>Taille de l'en-tête qui contient la période de relevé.</summary>
        public const int LengthWithPollingPeriod = 48;
    }

    /// <summary>Composant <c>HWiNFO_SENSORS_SENSOR_ELEMENT</c>.</summary>
    public static class Sensor
    {
        public const int Id = 0;                 // DWORD dwSensorID
        public const int Instance = 4;           // DWORD dwSensorInst
        public const int NameOriginal = 8;       // char szSensorNameOrig[128]
        public const int NameUser = 136;         // char szSensorNameUser[128]
        public const int NameUserUtf8 = 264;     // char utfSensorNameUser[128] (v2)

        public const int MinimumSize = 264;
        public const int SizeWithUtf8Name = 392;
    }

    /// <summary>Relevé <c>HWiNFO_SENSORS_READING_ELEMENT</c>.</summary>
    public static class Reading
    {
        public const int Type = 0;               // SENSOR_READING_TYPE tReading (entier 32 bits)
        public const int SensorIndex = 4;        // DWORD dwSensorIndex
        public const int Id = 8;                 // DWORD dwReadingID
        public const int LabelOriginal = 12;     // char szLabelOrig[128]
        public const int LabelUser = 140;        // char szLabelUser[128]
        public const int Unit = 268;             // char szUnit[16]
        public const int Value = 284;            // double Value
        public const int Minimum = 292;          // double ValueMin
        public const int Maximum = 300;          // double ValueMax
        public const int Average = 308;          // double ValueAvg
        public const int LabelUserUtf8 = 316;    // char utfLabelUser[128] (v2)
        public const int UnitUtf8 = 444;         // char utfUnit[16] (v2)

        public const int MinimumSize = 316;
        public const int SizeWithUtf8Label = 444;
        public const int SizeWithUtf8Unit = 460;
    }

    /// <summary>
    /// Valeurs de l'énumération <c>SENSOR_READING_TYPE</c> de HWiNFO.
    /// </summary>
    public enum ReadingType : uint
    {
        None = 0,
        Temperature = 1,
        Voltage = 2,
        Fan = 3,
        Current = 4,
        Power = 5,
        Clock = 6,
        Usage = 7,
        Other = 8,
    }
}
