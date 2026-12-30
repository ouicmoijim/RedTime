namespace RedTime.Core.Apps;

/// <summary>Ce que RedTime sait déjà des programmes courants.</summary>
public static class Presets
{
    private static readonly Dictionary<string, (AppTopic Topic, AppDefinition App)> s_programs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (AppTopic Topic, AppDefinition App)> s_packages = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> s_patterns = [];

    // RedTime elle-même, et ce qui s'affiche par-dessus une autre app ou à sa place.
    private static readonly HashSet<string> s_neverTracked = new(StringComparer.OrdinalIgnoreCase)
    {
        "RedTime.exe",
        "RedTime.UI.exe",
        "GameOverlayUI.exe",
        "GameOverlayUI64.exe",
        "EOSOverlayRenderer-Win64-Shipping.exe",
        "EOSOverlayRenderer-Win32-Shipping.exe",
        "NVIDIA Overlay.exe",
        "NVIDIA Share.exe",
        "GameBar.exe",
        "Widgets.exe",
        "WidgetBoard.exe",
        "msedgewebview2.exe",
        "Update.exe",
    };

    // Installateurs, et programmes livrés avec un jeu pour le surveiller.
    private static readonly string[] s_toolWords =
        ["setup", "install", "unins0", "updater", "redist", "crash", "anticheat", "battleye", "beservice"];


    // Programmes livrés dans le dossier d'un jeu, mais qui ne sont pas le jeu.
    private static readonly string[] s_helperWords = ["launcher", "helper"];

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
        @"\Games\Heroic\",
    ];

    // Dans ces mêmes dossiers, ce qui appartient à la boutique.
    private static readonly HashSet<string> s_storeTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "Launcher", "Epic Online Services", "DirectXRedist", "Riot Client", "Social Club", "GameSave", "Prefixes",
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

    public static bool IsNeverTracked(string exeName) =>
        s_neverTracked.Contains(exeName) || ContainsAny(exeName, s_toolWords) || (IsForLinux(exeName) && LinuxApps.IsPartOfDesktop(exeName));

    /// <summary>Sous Linux : ce que Steam ouvre pour préparer un jeu, avant le jeu lui-même.</summary>
    public static bool IsLaunchHelper(string exeName) => LinuxApps.IsLaunchHelper(exeName);

    public static bool IsPartOfWindows(string? path) => path?.Contains(@":\Windows\", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Ce programme tourne souvent sans que l'utilisateur l'ait ouvert : l'Explorateur porte tout le bureau,
    /// et des tâches cachées passent par l'invite de commandes. Seules ses fenêtres disent qu'il est ouvert.
    /// </summary>
    public static bool NeedsWindow(ProcessDetails process) =>
        IsPartOfWindows(process.Path) || Lookup(process) is { NeedsWindow: true };

    public static bool IsGenericName(string exeName) =>
        IsForLinux(exeName) ? LinuxApps.IsGenericName(exeName) : s_genericNames.Contains(Path.GetFileNameWithoutExtension(exeName));

    /// <summary>
    /// Vrai sous Linux, où les noms de <see cref="LinuxApps"/> servent aussi. Les tests le changent pour essayer Linux
    /// depuis Windows.
    /// </summary>
    internal static bool KnowsLinux { get; set; } = OperatingSystem.IsLinux();

    /// <summary>
    /// Python, Java ou Electron, sans rien qui dise quelle app il fait tourner. Son chemin est le même pour toutes.
    /// </summary>
    public static bool IsAnonymous(ProcessDetails process) =>
        process.PackageFamilyName is null && IsForLinux(process.ExeName) && LinuxApps.IsInterpreter(process.ExeName);

    // Un jeu Windows ouvert par Wine garde son extension : les noms de Windows s'appliquent.
    private static bool IsForLinux(string exeName) => KnowsLinux && !exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    /// <returns>L'app connue, avec son nom dans la langue de l'utilisateur.</returns>
    public static AppDefinition? Find(ProcessDetails process)
    {
        var app = Lookup(process);
        return app?.EnglishName is { } english ? app with { Name = Language.Pick(app.Name, english) } : app;
    }

    private static AppDefinition? Lookup(ProcessDetails process) =>
        (process.PackageFamilyName is { } package && s_packages.TryGetValue(package, out var known))
        || s_programs.TryGetValue(PatternOf(process.ExeName) ?? process.ExeName, out known)
            ? known.App
            : IsForLinux(process.ExeName) ? LinuxApps.Find(process)?.App : null;

    /// <summary>
    /// « gimp-3.exe » donne « gimp*.exe » : l'app garde ainsi la même fiche d'une version à l'autre.
    /// </summary>
    public static string? PatternOf(string exeName) =>
        MatchOne(s_patterns, exeName) ?? (IsForLinux(exeName) ? MatchOne(LinuxApps.Patterns, exeName) : null);

    private static string? MatchOne(IReadOnlyList<string> patterns, string exeName)
    {
        foreach (var pattern in patterns)
        {
            var star = pattern.IndexOf('*', StringComparison.Ordinal);

            // Une version ne commence pas par une lettre : « vegas200 », mais pas « vegasInfinite ».
            if (exeName.Length >= pattern.Length - 1
                && exeName.AsSpan().StartsWith(pattern.AsSpan(0, star), StringComparison.OrdinalIgnoreCase)
                && exeName.AsSpan().EndsWith(pattern.AsSpan(star + 1), StringComparison.OrdinalIgnoreCase)
                && (exeName.Length == star || !char.IsLetter(exeName[star]) || !char.IsLetter(pattern[star - 1])))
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
        if (known.App is null && matcher.Type != MatcherType.Path && IsForLinux(matcher.Value))
        {
            known = LinuxApps.Find(new ProcessDetails(matcher.Value, null, matcher.Value)) ?? default;
        }

        return known.App is null ? null : known.Topic;
    }

    /// <summary>Nom d'un jeu installé par une autre boutique que Steam.</summary>
    public static string? GameName(ProcessDetails process)
    {
        if (KnownApps.Games.TryGetValue(process.ExeName, out var name))
        {
            return name;
        }

        if (process.Path is not { } path || IsNeverTracked(process.ExeName) || ContainsAny(process.ExeName, s_helperWords))
        {
            return null;
        }

        if (process.ExeName.StartsWith("java", StringComparison.OrdinalIgnoreCase))
        {
            // Sous Linux, c'est la fenêtre qui le dit : Java est partagé par tout l'ordinateur.
            return ContainsAny(path, s_minecraftFolders) || process.PackageFamilyName?.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase) == true
                ? "Minecraft"
                : null;
        }

        // Un jeu Windows ouvert par Wine peut avoir un chemin Linux.
        path = path.Replace('/', '\\');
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
