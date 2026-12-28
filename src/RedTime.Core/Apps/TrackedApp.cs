namespace RedTime.Core.Apps;

public enum AppKind
{
    Game,
    Software,
    Emulator,
}

public enum AppStatus
{
    Tracked,
    Pending,
    Ignored,
}

/// <summary>Ce qui permet de reconnaître une app à partir d'un processus.</summary>
public enum MatcherType
{
    Package,
    Path,
    Exe,
}

public sealed record AppMatcher(MatcherType Type, string Value);

/// <summary>Une app connue de RedTime, telle qu'enregistrée dans la base.</summary>
public sealed record TrackedApp(long Id, AppKind Kind, string Name, AppStatus Status, int? SteamAppId);

/// <summary>Une app à ajouter.</summary>
public sealed record AppDefinition(AppKind Kind, string Name, int? SteamAppId, IReadOnlyList<AppMatcher> Matchers);

/// <summary>Ce qu'on sait d'un processus sans droits particuliers. Un jeu protégé ne donne que son nom.</summary>
public sealed record ProcessDetails(string ExeName, string? Path, string? PackageFamilyName);

public interface IAppCatalog
{
    TrackedApp? Find(MatcherType type, string value);

    TrackedApp? FindSteam(int steamAppId);

    TrackedApp Add(AppDefinition definition);
}

public sealed record SteamGame(int AppId, string Name);

public interface ISteamLibrary
{
    /// <returns><c>null</c> si l'exécutable n'appartient pas à un jeu Steam.</returns>
    SteamGame? FindByExecutable(string path);
}
