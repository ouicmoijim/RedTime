using Microsoft.Win32;

namespace RedTime.Platform;

/// <summary>
/// Démarrage avec Windows, sans fenêtre ou avec elle. Une simple valeur dans le registre de l'utilisateur : ni
/// service, ni droits administrateur. Windows la montre dans Paramètres, Applications, Démarrage.
/// </summary>
/// <param name="executablePath">Chemin complet de RedTime.exe.</param>
public sealed class StartupEntry(string executablePath, string root = @"Software\Microsoft\Windows\CurrentVersion")
{
    private const string ValueName = "RedTime";

    private readonly string _run = $@"{root}\Run";

    // Windows y note les programmes désactivés par l'utilisateur dans ses propres réglages.
    private readonly string _approved = $@"{root}\Explorer\StartupApproved\Run";

    // Lancé sans argument, RedTime ouvre sa fenêtre : c'est la commande enregistrée qui retient le choix.
    private string WithWindow => $"\"{executablePath}\"";

    private string InBackground => $"{WithWindow} {Core.LaunchOptions.BackgroundFlag}";

    /// <summary>Faux aussi pour une entrée qui vise une autre copie de RedTime, ou que Windows bloque.</summary>
    public bool IsEnabled
    {
        get
        {
            using var approved = Registry.CurrentUser.OpenSubKey(_approved);
            var isBlocked = approved?.GetValue(ValueName) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
            return !isBlocked && (Runs(InBackground) || Runs(WithWindow));
        }
    }

    /// <summary>Démarre en montrant la fenêtre, et non seulement en arrière-plan.</summary>
    public bool OpensWindow => IsEnabled && Runs(WithWindow);

    /// <summary>Retire l'entrée à la désinstallation, sauf si elle lance une autre copie de RedTime.</summary>
    public void Forget()
    {
        if (Runs(InBackground) || Runs(WithWindow))
        {
            using var run = Registry.CurrentUser.OpenSubKey(_run, writable: true);
            run?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    public void Set(bool enabled, bool opensWindow = false)
    {
        using var run = Registry.CurrentUser.CreateSubKey(_run);
        if (!enabled)
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        run.SetValue(ValueName, opensWindow ? WithWindow : InBackground);
        using var approved = Registry.CurrentUser.OpenSubKey(_approved, writable: true);
        approved?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private bool Runs(string command)
    {
        using var run = Registry.CurrentUser.OpenSubKey(_run);
        return string.Equals(run?.GetValue(ValueName) as string, command, StringComparison.OrdinalIgnoreCase);
    }
}
