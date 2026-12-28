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

/// <summary>Laquelle des deux mesures compte pour une app. Les deux sont toujours enregistrées.</summary>
public enum CountingMode
{
    Open,
    Active,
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
public sealed record TrackedApp(long Id, AppKind Kind, string Name, AppStatus Status, int? SteamAppId)
{
    /// <summary>Choix fait pour cette app, ou <c>null</c> pour suivre le réglage général.</summary>
    public CountingMode? Counting { get; init; }

    /// <summary>Émulateur : le dossier donne le nom du jeu quand le titre ne dit rien.</summary>
    public bool UsesFolderName { get; init; }
}

/// <summary>Une app à ajouter.</summary>
public sealed record AppDefinition(AppKind Kind, string Name, int? SteamAppId, IReadOnlyList<AppMatcher> Matchers)
{
    public AppStatus Status { get; init; } = AppStatus.Tracked;

    /// <summary>Émulateur : expressions avec un groupe <c>game</c>, de la plus à la moins prioritaire.</summary>
    public IReadOnlyList<string> TitlePatterns { get; init; } = [];
}

/// <summary>Ce qu'on sait d'un processus sans droits particuliers. Un jeu protégé ne donne que son nom.</summary>
public sealed record ProcessDetails(string ExeName, string? Path, string? PackageFamilyName);

public interface IAppCatalog
{
    TrackedApp? Find(MatcherType type, string value);

    TrackedApp? FindSteam(int steamAppId);

    TrackedApp Add(AppDefinition definition);

    /// <summary>Jeu vu dans un émulateur, ajouté au besoin. Son nom est déjà nettoyé.</summary>
    TrackedApp FindOrAddGame(string name);

    IReadOnlyList<string> TitlePatterns(long emulatorId);

    /// <summary>Retient où est le programme d'une app, pour que la fenêtre trouve son icône.</summary>
    void NotePath(long appId, string path);
}

public sealed record SteamGame(int AppId, string Name);

public interface ISteamLibrary
{
    /// <returns><c>null</c> si l'exécutable n'appartient pas à un jeu Steam.</returns>
    SteamGame? FindByExecutable(string path);
}
