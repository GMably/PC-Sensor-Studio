using System.Globalization;
using System.IO;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Infrastructure;

/// <summary>
/// Journal texte minimal dans <c>%LOCALAPPDATA%\PC Sensor Studio\logs\app.log</c>.
/// Au-delà de 1 Mo, le fichier est renommé en <c>app.old.log</c> (une seule archive conservée).
/// </summary>
public static class AppLog
{
    private const long MaxLength = 1024 * 1024;
    private static readonly Lock Sync = new();

    public static string FilePath { get; } = Path.Combine(AppPaths.LogDirectory, "app.log");

    public static void Info(string message) => Write("INFO ", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERREUR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{(exception is null ? string.Empty : Environment.NewLine + exception)}{Environment.NewLine}");

        lock (Sync)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogDirectory);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > MaxLength)
                {
                    File.Move(FilePath, Path.Combine(AppPaths.LogDirectory, "app.old.log"), overwrite: true);
                }

                File.AppendAllText(FilePath, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Le journal ne doit jamais faire planter l'application.
            }
        }
    }
}
