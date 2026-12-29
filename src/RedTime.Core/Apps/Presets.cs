namespace RedTime.Core.Apps;

/// <summary>Ce que RedTime sait déjà des programmes courants.</summary>
public static class Presets
{
    private static readonly Dictionary<string, (AppTopic Topic, AppDefinition App)> s_programs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (AppTopic Topic, AppDefinition App)> s_packages = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> s_patterns = [];

    // Jamais proposés dans « À classer » : RedTime elle-même, et les lanceurs, qui ne sont ni des jeux ni
    // des logiciels à mesurer.
    private static readonly HashSet<string> s_neverProposed = new(StringComparer.OrdinalIgnoreCase)
    {
        "RedTime.exe",
        "RedTime.UI.exe",
        "steam.exe",
        "steamwebhelper.exe",
        "GameOverlayUI.exe",
        "EpicGamesLauncher.exe",
        "EpicWebHelper.exe",
        "GalaxyClient.exe",
        "GalaxyClient Helper.exe",
        "EADesktop.exe",
        "upc.exe",
        "UbisoftConnect.exe",
        "Battle.net.exe",
        "Riot Client.exe",
        "RiotClientServices.exe",
        "RiotClientUx.exe",
        "RiotClientUxRender.exe",
        "LeagueClient.exe",
        "LeagueClientUx.exe",
        "LeagueClientUxRender.exe",
        "XboxPcApp.exe",
        "MinecraftLauncher.exe",
        "HYP.exe",
        "itch.exe",
        "Heroic.exe",
        "Playnite.DesktopApp.exe",
        "Playnite.FullscreenApp.exe",
    };

    private static readonly string[] s_installerWords = ["setup", "install", "unins0", "updater", "redist"];

    // Programmes livrés dans le dossier d'un jeu, mais qui ne sont pas le jeu.
    private static readonly string[] s_helperWords = ["crash", "anticheat", "battleye", "beservice", "launcher", "helper"];

    // Dossiers où chaque boutique range ses jeux, un sous-dossier par jeu.
    private static readonly string[] s_storeFolders =
    [
        @"\Epic Games\",
        @"\XboxGames\",
        @"\EA Games\",
        @"\GOG Galaxy\Games\",
        @"\GOG Games\",
        @"\Ubisoft Game Launcher\games\",
        @"\Riot Games\",
        @"\Rockstar Games\",
        @"\Amazon Games\Library\",
        @"\HoYoPlay\games\",
    ];

    // Dans ces mêmes dossiers, ce qui appartient à la boutique.
    private static readonly HashSet<string> s_storeTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "Launcher", "Epic Online Services", "DirectXRedist", "Riot Client", "Social Club", "GameSave",
    };

    // Minecraft Java est lancé par « javaw.exe », rangé dans le dossier de son lanceur.
    private static readonly string[] s_minecraftFolders =
    [
        @"\.minecraft\",
        @"\Microsoft.4297127D64EC6_",
        @"\Minecraft Launcher\runtime\",
        @"\.lunarclient\",
        @"\PrismLauncher\",
        @"\ModrinthApp\",
        @"\curseforge\minecraft\",
        @"\ATLauncher\",
        @"\Badlion Client\",
    ];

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

    static Presets()
    {
        foreach (var known in KnownApps.All)
        {
            foreach (var matcher in known.App.Matchers)
            {
                (matcher.Type == MatcherType.Package ? s_packages : s_programs).Add(matcher.Value, known);
                if (matcher.Value.Contains('*', StringComparison.Ordinal))
                {
                    s_patterns.Add(matcher.Value);
                }
            }
        }
    }

    /// <summary>Apps connues. Elles entrent dans la base la première fois qu'on les voit.</summary>
    public static IEnumerable<AppDefinition> Apps => KnownApps.All.Select(k => k.App);

    public static AppKind SteamKind(int steamAppId, ProcessDetails process) =>
        s_steamSoftware.Contains(steamAppId) || Find(process) is { Kind: AppKind.Software } ? AppKind.Software : AppKind.Game;

    public static bool IsSoftwareOnSteam(int steamAppId) => s_steamSoftware.Contains(steamAppId);

    public static bool IsIgnoredOnSteam(int steamAppId) => s_steamIgnored.Contains(steamAppId);

    public static bool IsNeverProposed(string exeName) =>
        s_neverProposed.Contains(exeName) || ContainsAny(exeName, s_installerWords);

    public static bool IsGenericName(string exeName) => s_genericNames.Contains(Path.GetFileNameWithoutExtension(exeName));

    public static AppDefinition? Find(ProcessDetails process) =>
        (process.PackageFamilyName is { } package && s_packages.TryGetValue(package, out var known))
        || s_programs.TryGetValue(PatternOf(process.ExeName) ?? process.ExeName, out known)
            ? known.App
            : null;

    /// <summary>
    /// « gimp-3.exe » donne « gimp*.exe » : l'app garde ainsi la même fiche d'une version à l'autre.
    /// </summary>
    public static string? PatternOf(string exeName)
    {
        foreach (var pattern in s_patterns)
        {
            var star = pattern.IndexOf('*', StringComparison.Ordinal);

            // Une version ne commence pas par une lettre : « vegas200 », mais pas « vegasInfinite ».
            if (exeName.Length >= pattern.Length - 1
                && exeName.AsSpan().StartsWith(pattern.AsSpan(0, star), StringComparison.OrdinalIgnoreCase)
                && exeName.AsSpan().EndsWith(pattern.AsSpan(star + 1), StringComparison.OrdinalIgnoreCase)
                && (!char.IsLetter(exeName[star]) || !char.IsLetter(pattern[star - 1])))
            {
                return pattern;
            }
        }

        return null;
    }

    /// <summary>Sujet d'une app, d'après ce qui permet de la reconnaître.</summary>
    public static AppTopic? TopicOf(AppMatcher matcher)
    {
        var known = matcher.Type switch
        {
            MatcherType.Package => s_packages.GetValueOrDefault(matcher.Value),
            MatcherType.Exe => s_programs.GetValueOrDefault(PatternOf(matcher.Value) ?? matcher.Value),
            _ => default,
        };
        return known.App is null ? null : known.Topic;
    }

    /// <summary>Nom d'un jeu installé par une autre boutique que Steam.</summary>
    public static string? GameName(ProcessDetails process)
    {
        if (KnownApps.Games.TryGetValue(process.ExeName, out var name))
        {
            return name;
        }

        if (process.Path is not { } path || IsNeverProposed(process.ExeName) || ContainsAny(process.ExeName, s_helperWords))
        {
            return null;
        }

        if (process.ExeName.StartsWith("java", StringComparison.OrdinalIgnoreCase))
        {
            return ContainsAny(path, s_minecraftFolders) ? "Minecraft" : null;
        }

        foreach (var folder in s_storeFolders)
        {
            var start = path.IndexOf(folder, StringComparison.OrdinalIgnoreCase) + folder.Length;
            var end = start < folder.Length ? -1 : path.IndexOf('\\', start);
            if (end > start && AppName.Clean(path[start..end]) is { Length: > 0 } game && !s_storeTools.Contains(game))
            {
                return game;
            }
        }

        return null;
    }

    private static bool ContainsAny(string text, string[] words) =>
        Array.Exists(words, word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
}
