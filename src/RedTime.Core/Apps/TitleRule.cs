using System.Text;
using System.Text.RegularExpressions;

namespace RedTime.Core.Apps;

/// <summary>Écrit une règle de titre à partir d'un exemple où l'utilisateur a montré le nom du jeu.</summary>
public static partial class TitleRule
{
    // Du plus sûr au moins sûr : un nom de jeu contient souvent « : », parfois « - », jamais « | ».
    private static readonly string[][] s_separatorGroups =
        [[" | ", "| "], [" - ", " – ", " — ", " · "], [" : ", ": "]];

    private static readonly string[] s_separators = [.. s_separatorGroups.SelectMany(g => g)];

    private static readonly string[] s_technicalWords =
        ["vulkan", "opengl", "direct3d", "nvidia", "amd", "intel", "fps", "jit", "clang"];

    /// <summary>
    /// Garde la place du jeu dans le titre, et remplace ce qui contient un chiffre (version, images par
    /// seconde, identifiant) par « n'importe quoi de semblable ».
    /// </summary>
    /// <returns><c>null</c> si la règle ne retrouverait pas le nom choisi.</returns>
    public static string? Build(string title, int start, int length)
    {
        while (length > 0 && char.IsWhiteSpace(title[start]))
        {
            start++;
            length--;
        }

        while (length > 0 && char.IsWhiteSpace(title[start + length - 1]))
        {
            length--;
        }

        if (length == 0)
        {
            return null;
        }

        var before = title[..start];
        var after = title[(start + length)..];
        var usesBars = title.Contains('|', StringComparison.Ordinal);
        var pattern = new StringBuilder("^");

        if (s_separators.FirstOrDefault(s => before.EndsWith(s, StringComparison.Ordinal)) is { } left)
        {
            var fields = before.Split(left).Length - 1;
            pattern.Append(left.Contains('|', StringComparison.Ordinal) ? @"(?:[^|]*\| ?)" : $"(?:.*?{Regex.Escape(left)})");
            pattern.Append('{').Append(fields).Append('}');
        }
        else
        {
            pattern.Append(Generalize(before));
        }

        pattern.Append("(?<").Append(TitleParser.GameGroup).Append('>').Append(usesBars ? "[^|]+?" : ".+?").Append(')');

        var next = s_separators
            .Select(s => (Text: s, Index: after.IndexOf(s, StringComparison.Ordinal)))
            .Where(s => s.Index >= 0)
            .OrderBy(s => s.Index)
            .FirstOrDefault();
        if (next.Text is null)
        {
            pattern.Append(Generalize(after)).Append('$');
        }
        else
        {
            pattern.Append(Generalize(after[..next.Index])).Append(Regex.Escape(next.Text));
        }

        var result = pattern.ToString();
        var expected = AppName.Clean(title.Substring(start, length));
        var probe = new TrackedApp(0, AppKind.Emulator, "\0", AppStatus.Tracked, null);
        return new TitleParser(probe, [result]).FindGame(title) == expected ? result : null;
    }

    /// <summary>Morceau du titre qui ressemble le plus à un nom de jeu, pour le proposer d'avance.</summary>
    public static (int Start, int Length) Guess(string title, string exeName)
    {
        var emulator = Path.GetFileNameWithoutExtension(exeName);
        var separators = s_separatorGroups.FirstOrDefault(g => g.Any(s => title.Contains(s, StringComparison.Ordinal))) ?? [];
        var best = (Start: 0, Length: 0);
        var start = 0;
        while (start < title.Length)
        {
            var end = title.Length;
            var next = title.Length;
            foreach (var separator in separators)
            {
                var index = title.IndexOf(separator, start, StringComparison.Ordinal);
                if (index >= 0 && index < end)
                {
                    end = index;
                    next = index + separator.Length;
                }
            }

            var piece = title[start..end];
            var name = TrailingDetails().Replace(piece, string.Empty);
            if (name.Length > best.Length
                && name.Any(char.IsLetter)
                && !name.StartsWith(emulator, StringComparison.OrdinalIgnoreCase)
                && !s_technicalWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                best = (start, name.Length);
            }

            start = next;
        }

        return best;
    }

    private static string Generalize(string text) =>
        WordWithDigit().Replace(Regex.Escape(text), @"[\w.]+");

    [GeneratedRegex(@"(?:\w|\\\.)*\d(?:\w|\\\.)*")]
    private static partial Regex WordWithDigit();

    // Une version a un « v » ou un point : le chiffre de « Jeu 2 » fait partie du nom.
    [GeneratedRegex(@"(?:\s+(?:v\d[\w.]*|\d+\.\d[\w.]*|\([^)]*\)|\[[^\]]*\]))+$")]
    private static partial Regex TrailingDetails();
}
