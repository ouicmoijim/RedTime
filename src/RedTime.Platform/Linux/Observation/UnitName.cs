using System.Globalization;
using System.Text;

namespace RedTime.Platform.Observation;

/// <summary>
/// App à laquelle le bureau rattache un processus. KDE et GNOME rangent chaque app dans une unité systemd dont le nom
/// suit une règle commune : <c>app[-lanceur]-identifiant-numéro.scope</c>, ou <c>…@numéro.service</c>.
/// </summary>
/// <param name="IsSandboxed">Flatpak ou Snap.</param>
internal readonly record struct UnitName(string AppId, bool IsSandboxed)
{
    public static UnitName? Parse(string? cgroup)
    {
        if (cgroup is null)
        {
            return null;
        }

        // Du plus précis au plus général : une app peut avoir ses propres sous-groupes.
        var parts = cgroup.Trim().Split('/');
        for (var i = parts.Length - 1; i > 0; i--)
        {
            if (Read(parts[i]) is { } name)
            {
                return name;
            }
        }

        return null;
    }

    private static UnitName? Read(string unit)
    {
        var name = unit;
        if (name.EndsWith(".scope", StringComparison.Ordinal))
        {
            // Le numéro qui rend le nom unique.
            name = name[..^6];
            name = name.LastIndexOf('-') is > 0 and var dash ? name[..dash] : name;
        }
        else if (name.EndsWith(".service", StringComparison.Ordinal))
        {
            name = name[..^8];
            name = name.IndexOf('@', StringComparison.Ordinal) is > 0 and var at ? name[..at] : name;
        }
        else
        {
            return null;
        }

        // snap.firefox.firefox-<numéro> : le numéro contient lui-même des tirets.
        if (name.StartsWith("snap.", StringComparison.Ordinal))
        {
            return name.Split('.') is [_, var snap, ..] ? new UnitName(snap, true) : null;
        }

        // Un tiret qui fait partie d'un nom est écrit « \x2d » : ceux qui restent séparent les morceaux.
        var pieces = name.Split('-');
        return pieces switch
        {
            ["app", "flatpak", .. { Length: > 0 }] => new UnitName(Unescape(pieces[^1]), true),
            ["app", .. { Length: > 0 }] => new UnitName(Unescape(pieces[^1]), false),

            // Lancée par D-Bus : dbus-:1.2-org.gnome.Nautilus@0.service
            ["dbus", _, var id] => new UnitName(Unescape(id), false),
            _ => null,
        };
    }

    private static string Unescape(string text)
    {
        if (!text.Contains('\\', StringComparison.Ordinal))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 3 < text.Length && text[i + 1] == 'x'
                && byte.TryParse(text.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
            {
                result.Append((char)code);
                i += 3;
            }
            else
            {
                result.Append(text[i]);
            }
        }

        return result.ToString();
    }
}
