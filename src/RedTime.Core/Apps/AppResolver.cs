namespace RedTime.Core.Apps;

/// <summary>Trouve à quelle app appartient un processus.</summary>
public sealed class AppResolver(IAppCatalog catalog, ISteamLibrary steam)
{
    /// <returns><c>null</c> si le processus ne doit pas être suivi.</returns>
    public TrackedApp? Resolve(ProcessDetails process)
    {
        if (IsWindowsHost(process.Path))
        {
            process = process with { PackageFamilyName = null };
        }

        var app = FindKnown(process) ?? FindPreset(process) ?? FindSteam(process);
        return app is { Status: AppStatus.Tracked } ? app : null;
    }

    // Windows exécute certains de ses programmes (RuntimeBroker, dllhost) sous l'identité d'une app du
    // Store. Ils survivent à l'app, ou tournent sans qu'elle soit ouverte, pour un aperçu de fichier.
    private static bool IsWindowsHost(string? path) =>
        path is not null
        && (path.Contains(@":\Windows\System32\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@":\Windows\SysWOW64\", StringComparison.OrdinalIgnoreCase));

    // Du plus précis au plus vague.
    private TrackedApp? FindKnown(ProcessDetails process) =>
        (process.PackageFamilyName is { } package ? catalog.Find(MatcherType.Package, package) : null)
        ?? (process.Path is { } path ? catalog.Find(MatcherType.Path, path) : null)
        ?? catalog.Find(MatcherType.Exe, process.ExeName);

    private TrackedApp? FindPreset(ProcessDetails process)
    {
        foreach (var preset in Presets.Apps)
        {
            foreach (var matcher in preset.Matchers)
            {
                var actual = matcher.Type switch
                {
                    MatcherType.Package => process.PackageFamilyName,
                    MatcherType.Path => process.Path,
                    _ => process.ExeName,
                };
                if (string.Equals(actual, matcher.Value, StringComparison.OrdinalIgnoreCase))
                {
                    return catalog.Add(preset);
                }
            }
        }

        return null;
    }

    private TrackedApp? FindSteam(ProcessDetails process)
    {
        if (process.Path is null
            || steam.FindByExecutable(process.Path) is not { } game
            || Presets.IsIgnoredOnSteam(game.AppId))
        {
            return null;
        }

        return catalog.FindSteam(game.AppId)
            ?? catalog.Add(new AppDefinition(Presets.SteamKind(game.AppId), AppName.Clean(game.Name), game.AppId, []));
    }
}
