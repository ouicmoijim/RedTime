namespace RedTime.Platform;

/// <summary>
/// Démarrage avec la session, sans fenêtre : un fichier <c>.desktop</c> dans le dossier prévu par tous les bureaux.
/// L'utilisateur le voit aussi dans les réglages de son bureau.
/// </summary>
/// <param name="executablePath">Chemin complet de redtime.</param>
public sealed class StartupEntry(string executablePath, string? root = null)
{
    private const string FileName = "io.github.ouicmoijim.RedTime.desktop";

    private readonly string _path = Path.Combine(root ?? DefaultRoot, FileName);

    private static string DefaultRoot => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } config
            ? config
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart");

    private string Command => $"Exec=\"{executablePath}\" {Core.LaunchOptions.BackgroundFlag}";

    /// <summary>Faux aussi pour une entrée qui vise une autre copie de RedTime, ou que le bureau a désactivée.</summary>
    public bool IsEnabled =>
        Read() is { } lines
        && lines.Contains(Command)
        && !lines.Contains("Hidden=true")
        && !lines.Contains("X-GNOME-Autostart-enabled=false");

    /// <summary>Retire l'entrée à la désinstallation, sauf si elle lance une autre copie de RedTime.</summary>
    public void Forget()
    {
        if (Read()?.Contains(Command) == true)
        {
            File.Delete(_path);
        }
    }

    public void Set(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(_path);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllLines(_path, ["[Desktop Entry]", "Type=Application", "Name=RedTime", Command, "Icon=io.github.ouicmoijim.RedTime", "Terminal=false"]);
    }

    private string[]? Read() => File.Exists(_path) ? File.ReadAllLines(_path) : null;
}
