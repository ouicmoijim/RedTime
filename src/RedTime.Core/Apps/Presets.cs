namespace RedTime.Core.Apps;

/// <summary>Apps reconnues d'office. Elles entrent dans la base la première fois qu'on les voit.</summary>
public static class Presets
{
    public static IReadOnlyList<AppDefinition> Apps { get; } =
    [
        new(AppKind.Software, "Lightroom Classic", null, [new(MatcherType.Exe, "Lightroom.exe")]),

        // App du Store : son chemin change à chaque mise à jour, pas son nom de paquet.
        new(AppKind.Software, "Affinity", null, [new(MatcherType.Package, "Canva.Affinity_8a0j1tnjnt4a4")]),
    ];

    // Le manifeste local de Steam ne dit pas si une app est un jeu. Ces logiciels courants sont connus.
    private static readonly HashSet<int> s_steamSoftware =
    [
        365670,  // Blender
        404790,  // Godot Engine
        431730,  // Aseprite
        1372280, // Krita
        1905180, // OBS Studio
    ];

    // Composants partagés, ou app qui tourne en permanence derrière le bureau.
    private static readonly HashSet<int> s_steamIgnored =
    [
        228980, // Steamworks Common Redistributables
        431960, // Wallpaper Engine
    ];

    public static AppKind SteamKind(int steamAppId) =>
        s_steamSoftware.Contains(steamAppId) ? AppKind.Software : AppKind.Game;

    public static bool IsIgnoredOnSteam(int steamAppId) => s_steamIgnored.Contains(steamAppId);
}
