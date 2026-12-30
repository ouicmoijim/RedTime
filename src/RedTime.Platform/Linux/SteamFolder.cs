namespace RedTime.Platform.Steam;

/// <summary>Où Steam est installé : par la distribution, en Flatpak ou en Snap.</summary>
internal static class SteamFolder
{
    private static readonly string[] s_places =
    [
        ".local/share/Steam",
        ".steam/steam",
        ".steam/root",
        ".var/app/com.valvesoftware.Steam/.local/share/Steam",
        ".var/app/com.valvesoftware.Steam/data/Steam",
        "snap/steam/common/.local/share/Steam",
    ];

    public static string? Find() => Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <returns>Celui utilisé en dernier, s'il y en a plusieurs.</returns>
    internal static string? Find(string home) => s_places
        .Select(place => Path.Combine(home, place))
        .Where(path => Directory.Exists(Path.Combine(path, "steamapps")))
        .OrderByDescending(path => File.GetLastWriteTimeUtc(Path.Combine(path, "config", "loginusers.vdf")))
        .FirstOrDefault();
}
