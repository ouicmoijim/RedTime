namespace RedTime.Core.Apps;

/// <summary>Trouve à quelle app appartient un processus.</summary>
public sealed class AppResolver(IAppCatalog catalog, ISteamLibrary steam)
{
    /// <returns><c>null</c> si l'app est inconnue ou ignorée.</returns>
    public TrackedApp? Resolve(ProcessDetails process)
    {
        if (IsWindowsHost(process.Path))
        {
            process = process with { PackageFamilyName = null };
        }

        return Identify(process) is { Status: not AppStatus.Ignored } app ? app : null;
    }

    /// <summary>Une app inconnue montre une fenêtre : elle compte tout de suite, sans rien demander.</summary>
    /// <param name="description">Nom lisible, tel qu'écrit dans le programme.</param>
    /// <param name="looksLikeGame">Les fichiers posés à côté du programme sont ceux d'un jeu.</param>
    /// <returns><c>null</c> pour une app ignorée, ou un programme qui n'est pas une app.</returns>
    public TrackedApp? Discover(ProcessDetails process, string? description, bool looksLikeGame = false)
    {
        var preset = Presets.Find(process);
        if ((preset is null && Presets.IsPartOfWindows(process.Path))
            || Presets.IsNeverTracked(process.ExeName)
            || Presets.IsAnonymous(process)
            || (FindOnSteam(process) is { } game && Presets.IsIgnoredOnSteam(game.AppId)))
        {
            return null;
        }

        // Sous Linux, la fenêtre peut apprendre de quelle app il s'agit : elle est alors peut-être déjà connue.
        if (Identify(process) is { } known)
        {
            return known.Status == AppStatus.Ignored || IsWindowsHost(process.Path) ? null : known;
        }

        if (preset is not null && FindSibling(preset) is { } sibling)
        {
            return sibling.Status == AppStatus.Ignored ? null : sibling;
        }

        var name = AppName.Clean(description ?? string.Empty);
        return catalog.Add(preset ?? new AppDefinition(
            looksLikeGame ? AppKind.Game : AppKind.Software,
            name.Length > 0 ? name : Path.GetFileNameWithoutExtension(process.ExeName),
            null,
            [MatcherFor(process)]));
    }

    /// <summary>Façon la plus sûre de reconnaître ce programme la prochaine fois.</summary>
    public static AppMatcher MatcherFor(ProcessDetails process) => process switch
    {
        { PackageFamilyName: { } package } => new AppMatcher(MatcherType.Package, package),

        // Un chemin peut contenir un numéro de version : ne s'y fier que si le nom ne suffit pas.
        { Path: { } path } when Presets.IsGenericName(process.ExeName) => new AppMatcher(MatcherType.Path, path),
        _ => new AppMatcher(MatcherType.Exe, process.ExeName),
    };

    // Windows exécute certains de ses programmes (RuntimeBroker, dllhost) sous l'identité d'une app du
    // Store. Ils survivent à l'app, ou tournent sans qu'elle soit ouverte, pour un aperçu de fichier.
    private static bool IsWindowsHost(string? path) =>
        path is not null
        && (path.Contains(@":\Windows\System32\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@":\Windows\SysWOW64\", StringComparison.OrdinalIgnoreCase));

    /// <returns>L'app, même ignorée, ajoutée au besoin si RedTime la connaît d'avance.</returns>
    private TrackedApp? Identify(ProcessDetails process) =>
        FindKnown(process)
        ?? FindPreset(process, AppKind.Emulator)
        ?? FindSteam(process)
        ?? FindPreset(process, AppKind.Software)
        ?? (Presets.GameName(process) is { } game ? catalog.FindOrAddGame(game) : null);

    // Du plus précis au plus vague.
    private TrackedApp? FindKnown(ProcessDetails process) =>
        (process.PackageFamilyName is { } package ? catalog.Find(MatcherType.Package, package) : null)
        ?? (process.Path is { } path ? catalog.Find(MatcherType.Path, path) : null)
        ?? catalog.Find(MatcherType.Exe, process.ExeName)
        ?? (Presets.PatternOf(process.ExeName) is { } pattern ? catalog.Find(MatcherType.Exe, pattern) : null);

    private TrackedApp? FindPreset(ProcessDetails process, AppKind kind) =>
        Presets.Find(process) is { NeedsWindow: false } preset && preset.Kind == kind ? FindSibling(preset) ?? catalog.Add(preset) : null;

    /// <summary>
    /// La même app, déjà connue sous un autre de ses noms : base venue de l'autre système, ou nom ajouté depuis par une
    /// nouvelle version de RedTime.
    /// </summary>
    private TrackedApp? FindSibling(AppDefinition preset)
    {
        foreach (var matcher in preset.Matchers)
        {
            if (catalog.Find(matcher.Type, matcher.Value) is { } app)
            {
                return app;
            }
        }

        return null;
    }

    private TrackedApp? FindSteam(ProcessDetails process)
    {
        if (FindOnSteam(process) is not { } game || Presets.IsIgnoredOnSteam(game.AppId))
        {
            return null;
        }

        return catalog.FindSteam(game.AppId)
            ?? catalog.Add(new AppDefinition(Presets.SteamKind(game.AppId, process), AppName.Clean(game.Name), game.AppId, []));
    }

    private SteamGame? FindOnSteam(ProcessDetails process) =>
        (process.SteamAppId is { } id ? steam.FindById(id) : null)
        ?? (process.Path is { } path ? steam.FindByExecutable(path) : null);
}
