using Microsoft.Win32;

namespace RedTime.Platform;

/// <summary>
/// Démarrage avec Windows, sans fenêtre. Une simple valeur dans le registre de l'utilisateur : ni service, ni
/// droits administrateur. Windows la montre dans Paramètres, Applications, Démarrage.
/// </summary>
/// <param name="executablePath">Chemin complet de RedTime.exe.</param>
public sealed class StartupEntry(string executablePath, string root = @"Software\Microsoft\Windows\CurrentVersion")
{
    private const string ValueName = "RedTime";

    private readonly string _run = $@"{root}\Run";

    // Windows y note les programmes désactivés par l'utilisateur dans ses propres réglages.
    private readonly string _approved = $@"{root}\Explorer\StartupApproved\Run";

    private string Command => $"\"{executablePath}\" {Core.LaunchOptions.BackgroundFlag}";

    /// <summary>Faux aussi pour une entrée qui vise une autre copie de RedTime, ou que Windows bloque.</summary>
    public bool IsEnabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(_run);
            using var approved = Registry.CurrentUser.OpenSubKey(_approved);
            var isBlocked = approved?.GetValue(ValueName) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
            return !isBlocked && string.Equals(run?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Retire l'entrée à la désinstallation, sauf si elle lance une autre copie de RedTime.</summary>
    public void Forget()
    {
        using var run = Registry.CurrentUser.OpenSubKey(_run, writable: true);
        if (string.Equals(run?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase))
        {
            run!.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    public void Set(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(_run);
        if (!enabled)
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        run.SetValue(ValueName, Command);
        using var approved = Registry.CurrentUser.OpenSubKey(_approved, writable: true);
        approved?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
