namespace RedTime.Core.Apps;

/// <summary>Apps reconnues d'office. Elles entrent dans la base la première fois qu'on les voit.</summary>
public static class Presets
{
    public static IReadOnlyList<AppDefinition> Apps { get; } =
    [
        new(AppKind.Software, "Lightroom Classic", null, [new(MatcherType.Exe, "Lightroom.exe")]),

        // App du Store : son chemin change à chaque mise à jour, pas son nom de paquet.
        new(AppKind.Software, "Affinity", null, [new(MatcherType.Package, "Canva.Affinity_8a0j1tnjnt4a4")]),

        // MATLAB.exe porte le calcul et la fenêtre principale. MATLABWindow.exe, fourni avec lui, en affiche d'autres.
        new(AppKind.Software, "MATLAB", null, [new(MatcherType.Exe, "MATLAB.exe"), new(MatcherType.Exe, "MATLABWindow.exe")]),

        // Fritchii | v5.7 | Clang 22.1.8 | Jeu (64-bit) | Nvidia
        new(AppKind.Emulator, "Fritchii", null, [new(MatcherType.Exe, "lichii.exe")]) { TitlePatterns = [YuzuTitle] },

        new(AppKind.Emulator, "yuzu", null, [new(MatcherType.Exe, "yuzu.exe"), new(MatcherType.Exe, "yuzu_ea.exe")])
        {
            TitlePatterns =
            [
                // yuzu 1734 | Jeu (64-bit) | 1.0.0 | NVIDIA
                YuzuTitle,

                // Avant 2023 : yuzu 1230| Jeu | 1.0.0 | HEAD-abcdef
                @"^yuzu [^|]*\| (?<game>[^|]+?) \| [^|]*\| [^|]+$",

                // Early Access avant 2023 : yuzu 1230 | Jeu             .
                @"^yuzu [^|]*\| (?<game>[^|]+?) +\.$",
            ],
        },

        // Ryujinx 1.1.1215 - Jeu v1.0.0 (0100000000010000) (64-bit)
        new(AppKind.Emulator, "Ryujinx", null, [new(MatcherType.Exe, "Ryujinx.exe"), new(MatcherType.Exe, "Ryujinx.Ava.exe")])
        {
            TitlePatterns = [@"^Ryujinx .*?- (?<game>.+?)(?: v[\w.]+)? \([0-9A-Fa-f]{16}\)"],
        },
    ];

    // Ne dépend ni de la version, ni du compilateur, ni de la carte graphique affichés dans le titre.
    private const string YuzuTitle = @"\| (?<game>[^|]+) \((?:32|64)-bit\)(?: \||$)";

    // Jamais proposés dans « À classer » : RedTime elle-même, et Steam, qui n'est ni un jeu ni un logiciel à mesurer.
    private static readonly HashSet<string> s_neverProposed = new(StringComparer.OrdinalIgnoreCase)
    {
        "RedTime.exe",
        "RedTime.UI.exe",
        "steam.exe",
        "steamwebhelper.exe",
        "GameOverlayUI.exe",
    };

    private static readonly string[] s_installerWords = ["setup", "install", "unins0", "updater", "redist"];

    // Noms trop répandus pour désigner une seule app : elle est alors reconnue à son chemin complet.
    private static readonly HashSet<string> s_genericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "app", "application", "bootstrap", "client", "client-win64-shipping", "electron", "game", "java", "javaw",
        "launch", "launcher", "main", "nw", "play", "python", "pythonw", "run", "start",
    };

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

    public static bool IsNeverProposed(string exeName) =>
        s_neverProposed.Contains(exeName)
        || s_installerWords.Any(word => exeName.Contains(word, StringComparison.OrdinalIgnoreCase));

    public static bool IsGenericName(string exeName) => s_genericNames.Contains(Path.GetFileNameWithoutExtension(exeName));
}
