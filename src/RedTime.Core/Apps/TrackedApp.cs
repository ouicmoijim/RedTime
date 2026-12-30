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
    Ignored,
}

/// <summary>Les deux mesures d'une app. Elles sont toujours enregistrées ensemble.</summary>
public enum CountingMode
{
    /// <summary>L'app est ouverte, même derrière une autre.</summary>
    Open,

    /// <summary>L'app est au premier plan. Une seule l'est à la fois : la somme donne le temps d'écran.</summary>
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
    /// <summary>Émulateur : le dossier donne le nom du jeu quand le titre ne dit rien.</summary>
    public bool UsesFolderName { get; init; }
}

/// <summary>Une app à ajouter.</summary>
public sealed record AppDefinition(AppKind Kind, string Name, int? SteamAppId, IReadOnlyList<AppMatcher> Matchers)
{
    /// <summary>
    /// Windows, ou l'app elle-même, la garde ouverte sans rien montrer. Elle n'est « ouverte » que
    /// pendant qu'une de ses fenêtres existe.
    /// </summary>
    public bool NeedsWindow { get; init; }

    /// <summary>Nom à utiliser en anglais, s'il est différent.</summary>
    public string? EnglishName { get; init; }

    /// <summary>Émulateur : expressions avec un groupe <c>game</c>, de la plus à la moins prioritaire.</summary>
    public IReadOnlyList<string> TitlePatterns { get; init; } = [];
}

/// <summary>Ce qu'on sait d'un processus sans droits particuliers. Un jeu protégé ne donne que son nom.</summary>
/// <param name="ExeName">Avec son extension sous Windows, sans extension pour un programme Linux.</param>
/// <param name="PackageFamilyName">
/// Identité donnée par le système : paquet du Store sous Windows; Flatpak, Snap ou app du bureau sous Linux.
/// </param>
public sealed record ProcessDetails(string ExeName, string? Path, string? PackageFamilyName)
{
    /// <summary>Numéro du jeu, quand c'est Steam qui l'a lancé et que le système permet de le savoir.</summary>
    public int? SteamAppId { get; init; }
}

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

    /// <returns><c>null</c> si ce jeu n'est pas installé.</returns>
    SteamGame? FindById(int steamAppId) => null;
}
