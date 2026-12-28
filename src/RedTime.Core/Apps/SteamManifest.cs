using System.Globalization;
using System.Text;

namespace RedTime.Core.Apps;

/// <summary>Contenu utile d'un fichier <c>appmanifest_*.acf</c>.</summary>
public sealed record SteamManifest(int AppId, string Name, string InstallDir)
{
    /// <summary>Lit le format texte de Valve : des chaînes entre guillemets et des blocs entre accolades.</summary>
    /// <returns><c>null</c> si le fichier est incomplet, par exemple pendant une installation.</returns>
    public static SteamManifest? Parse(string text)
    {
        string? id = null, name = null, installDir = null, key = null;
        var depth = 0;

        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '{':
                    depth++;
                    key = null;
                    break;
                case '}':
                    depth--;
                    key = null;
                    break;
                case '"':
                    var value = ReadString(text, ref i);
                    if (depth != 1)
                    {
                        break;
                    }

                    if (key is null)
                    {
                        key = value;
                        break;
                    }

                    switch (key.ToLowerInvariant())
                    {
                        case "appid":
                            id = value;
                            break;
                        case "name":
                            name = value;
                            break;
                        case "installdir":
                            installDir = value;
                            break;
                    }

                    key = null;
                    break;
            }
        }

        return int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var appId)
            && !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(installDir)
            ? new SteamManifest(appId, name, installDir)
            : null;
    }

    // i pointe sur le guillemet ouvrant, puis sur le fermant au retour.
    private static string ReadString(string text, ref int i)
    {
        var result = new StringBuilder();
        for (i++; i < text.Length && text[i] != '"'; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i++;
            }

            result.Append(text[i]);
        }

        return result.ToString();
    }
}
