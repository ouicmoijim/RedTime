namespace RedTime.Core.Apps;

/// <summary>Trouve à quelle app appartient un processus.</summary>
public sealed class AppResolver(IAppCatalog catalog, ISteamLibrary steam)
{
    /// <returns><c>null</c> si l'app est inconnue ou ignorée. Une app à classer est déjà suivie.</returns>
    public TrackedApp? Resolve(ProcessDetails process)
    {
        if (IsWindowsHost(process.Path))
        {
            process = process with { PackageFamilyName = null };
        }

        return Identify(process) is { Status: not AppStatus.Ignored } app ? app : null;
    }

    /// <summary>L'utilisateur se sert d'une app inconnue : l'ajouter à celles qu'il devra classer.</summary>
    /// <param name="description">Nom lisible, tel qu'écrit dans le programme.</param>
    /// <returns><c>null</c> s'il ne faut pas la proposer.</returns>
    public TrackedApp? Propose(ProcessDetails process, string? description)
    {
        if (process.Path?.Contains(@":\Windows\", StringComparison.OrdinalIgnoreCase) == true
            || Presets.IsNeverProposed(process.ExeName)
            || Identify(process) is not null
            || (process.Path is { } path && steam.FindByExecutable(path) is { } game && Presets.IsIgnoredOnSteam(game.AppId)))
        {
            return null;
        }

        // Un navigateur ou une messagerie : le nom est connu, le choix de les compter revient à l'utilisateur.
        if (Presets.Find(process) is { } preset)
        {
            return catalog.Add(preset);
        }

        var name = AppName.Clean(description ?? string.Empty);
        return catalog.Add(new AppDefinition(
            AppKind.Software,
            name.Length > 0 ? name : Path.GetFileNameWithoutExtension(process.ExeName),
            null,
            [MatcherFor(process)])
        {
            Status = AppStatus.Pending,
        });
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
        Presets.Find(process) is { Status: AppStatus.Tracked } preset && preset.Kind == kind ? catalog.Add(preset) : null;

    private TrackedApp? FindSteam(ProcessDetails process)
    {
        if (process.Path is null
            || steam.FindByExecutable(process.Path) is not { } game
            || Presets.IsIgnoredOnSteam(game.AppId))
        {
            return null;
        }

        return catalog.FindSteam(game.AppId)
            ?? catalog.Add(new AppDefinition(Presets.SteamKind(game.AppId, process), AppName.Clean(game.Name), game.AppId, []));
    }
}
