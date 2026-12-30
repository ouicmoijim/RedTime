namespace RedTime.Platform.Observation;

/// <summary>
/// Trouve l'image d'un programme, d'après son lanceur et les dossiers d'icônes du bureau. Seuls les fichiers PNG
/// sont rendus. Les dossiers sont parcourus une seule fois, à la première demande.
/// </summary>
/// <param name="entries">Lanceurs installés, ou <c>null</c> pour les lire.</param>
/// <param name="folders">Dossiers de données, du plus important au moins important, ou <c>null</c> pour ceux du bureau.</param>
public sealed class IconFiles(DesktopEntries? entries = null, IReadOnlyList<string>? folders = null)
{
    // Assez grand pour rester net, sans lire des images énormes.
    private static readonly int[] s_sizes = [128, 96, 64, 72, 256, 48, 192, 512, 32];

    private readonly DesktopEntries _entries = entries ?? new DesktopEntries();
    private readonly IReadOnlyList<string> _folders = folders ?? DesktopEntries.DataFolders();

    /// <param name="program">Chemin du programme.</param>
    /// <param name="package">Identifiant Flatpak ou Snap, ou <c>null</c>. Une app Flatpak ne se retrouve que par lui.</param>
    /// <returns>Un fichier PNG, ou <c>null</c>.</returns>
    public string? Find(string program, string? package = null) =>
        _entries.Find(package, Path.GetFileName(program))?.Icon is { } icon ? FindNamed(icon) : null;

    /// <param name="icon">Nom d'icône, ou chemin complet, comme dans un lanceur.</param>
    public string? FindNamed(string icon)
    {
        if (Path.IsPathRooted(icon))
        {
            return icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && File.Exists(icon) ? icon : null;
        }

        // Le nom vient d'un fichier écrit par n'importe qui : il ne doit pas sortir de ces dossiers.
        var name = Path.GetFileName(icon);
        name = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? name : name + ".png";
        return _folders
            .SelectMany(f => s_sizes.Select(s => Path.Combine(f, "icons", "hicolor", $"{s}x{s}", "apps", name)).Append(Path.Combine(f, "pixmaps", name)))
            .FirstOrDefault(File.Exists);
    }
}
