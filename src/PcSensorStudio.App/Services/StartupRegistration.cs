using Microsoft.Win32;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>État du lancement au démarrage de Windows.</summary>
public enum StartupState
{
    Disabled,
    Enabled,

    /// <summary>Inscrit, mais désactivé dans « Applications de démarrage » des Paramètres Windows ou le Gestionnaire des tâches.</summary>
    DisabledByWindows,
}

/// <summary>
/// Lancement automatique à l'ouverture de session, en arrière-plan.
/// </summary>
/// <remarks>
/// <para>Utilise la clé « Run » de l'utilisateur courant : aucun droit administrateur n'est nécessaire et
/// l'option apparaît dans « Applications de démarrage » des Paramètres Windows.</para>
/// <para>Windows enregistre à part (clé « StartupApproved ») les applications désactivées par l'utilisateur
/// dans ses paramètres. Cet état est respecté et affiché ; il n'est levé que si l'utilisateur réactive
/// l'option depuis PC Sensor Studio.</para>
/// </remarks>
public sealed class StartupRegistration
{
    /// <summary>Argument passé au lancement automatique : démarrage sans fenêtre.</summary>
    public const string BackgroundArgument = "--background";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private static readonly string ValueName = AppPaths.AppName;

    /// <summary>Chemin du programme dans une commande « "C:\…\PcSensorStudio.exe" --background ».</summary>
    internal static string ProgramOf(string command)
    {
        var text = command.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            return end > 1 ? text[1..end] : string.Empty;
        }

        var space = text.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 ? text[..space] : text;
    }

    private static string Command => $"\"{Environment.ProcessPath}\" {BackgroundArgument}";

    public StartupState State
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey);
                if (run?.GetValue(ValueName) is not string)
                {
                    return StartupState.Disabled;
                }

                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
                // Premier octet pair : autorisé ; impair : désactivé par l'utilisateur dans Windows.
                return approved?.GetValue(ValueName) is byte[] { Length: > 0 } flags && (flags[0] & 1) == 1
                    ? StartupState.DisabledByWindows
                    : StartupState.Enabled;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
            {
                AppLog.Error("Lecture de l'option de démarrage impossible.", ex);
                return StartupState.Disabled;
            }
        }
    }

    /// <summary>Active ou désactive le lancement automatique. Retourne <c>false</c> en cas d'échec (journalisé).</summary>
    public bool SetEnabled(bool enabled)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (enabled)
            {
                run.SetValue(ValueName, Command, RegistryValueKind.String);
            }
            else
            {
                run.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            // Réactivation explicite par l'utilisateur : on lève aussi la désactivation enregistrée par Windows.
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            AppLog.Error("Modification de l'option de démarrage impossible.", ex);
            return false;
        }
    }

    /// <summary>
    /// Si l'option est active mais pointe vers un programme qui n'existe plus (application déplacée ou
    /// désinstallée puis réinstallée ailleurs), la fait pointer vers cette copie. Une autre copie encore présente
    /// (par exemple la version installée, quand une copie de développement est lancée) n'est jamais remplacée.
    /// Ne change jamais l'état choisi par l'utilisateur.
    /// </summary>
    public void RefreshPath()
    {
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (run?.GetValue(ValueName) is string current
                && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase)
                && !System.IO.File.Exists(ProgramOf(current)))
            {
                run.SetValue(ValueName, Command, RegistryValueKind.String);
                AppLog.Info("Chemin du lancement automatique mis à jour.");
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            AppLog.Error("Mise à jour du lancement automatique impossible.", ex);
        }
    }
}
