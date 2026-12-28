using System.Text.RegularExpressions;

namespace RedTime.Core.Apps;

/// <summary>Ce qu'un émulateur montre. <paramref name="Game"/> vaut <c>null</c> à son menu.</summary>
public readonly record struct EmulatorContent(string? Game);

/// <summary>Trouve le nom du jeu dans les titres des fenêtres d'un émulateur.</summary>
public sealed class TitleParser
{
    public const string GameGroup = "game";

    // « Jeux\Mon jeu\emu\Ryujinx.exe » : le dossier utile est plus haut.
    private static readonly HashSet<string> s_genericFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "app", "bin", "emu", "emulator", "emulateur", "portable", "publish", "release", "win64", "x64",
    };

    // « NonBacktracking » rendrait ce délai inutile, mais prend plusieurs Mo.
    private static readonly TimeSpan s_timeout = TimeSpan.FromMilliseconds(50);

    private readonly TrackedApp _emulator;
    private readonly List<Regex?> _rules = [];

    public TitleParser(TrackedApp emulator, IEnumerable<string> patterns)
    {
        _emulator = emulator;
        foreach (var pattern in patterns)
        {
            if (Compile(pattern) is { } rule)
            {
                _rules.Add(rule);
            }
        }
    }

    /// <param name="titles">Titres des fenêtres visibles, de la plus proche à la plus éloignée.</param>
    /// <returns><c>null</c> si l'émulateur n'a pas de fenêtre : rien à en conclure.</returns>
    public EmulatorContent? Read(IReadOnlyList<string> titles, string? exePath)
    {
        if (titles.Count == 0)
        {
            return null;
        }

        foreach (var title in titles)
        {
            if (FindGame(title) is { } game)
            {
                return new EmulatorContent(game);
            }
        }

        return new EmulatorContent(_emulator.UsesFolderName ? FolderName(exePath) : null);
    }

    public string? FindGame(string title)
    {
        for (var i = 0; i < _rules.Count; i++)
        {
            if (TryMatch(i, title) is { Success: true } match)
            {
                var name = AppName.Clean(match.Groups[GameGroup].Value);

                // Au menu, certains émulateurs affichent leur propre nom à la place de celui du jeu.
                if (name.Length > 0 && !name.StartsWith(_emulator.Name, StringComparison.OrdinalIgnoreCase))
                {
                    return name;
                }
            }
        }

        return null;
    }

    private Match? TryMatch(int index, string title)
    {
        try
        {
            return _rules[index]?.Match(title);
        }
        catch (RegexMatchTimeoutException)
        {
            // Une règle peut venir de l'utilisateur : trop lente, elle ne sert plus et ne bloque pas l'agent.
            _rules[index] = null;
            return null;
        }
    }

    /// <returns><c>null</c> si la règle est inutilisable.</returns>
    private static Regex? Compile(string pattern)
    {
        try
        {
            var rule = new Regex(pattern, RegexOptions.CultureInvariant, s_timeout);
            return rule.GroupNumberFromName(GameGroup) >= 0 ? rule : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private string? FolderName(string? exePath)
    {
        for (var folder = Path.GetDirectoryName(exePath); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            var name = AppName.Clean(Path.GetFileName(folder));
            if (name.Length > 0
                && !s_genericFolders.Contains(name)
                && !name.StartsWith(_emulator.Name, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        return null;
    }
}
