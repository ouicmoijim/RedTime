using System.Globalization;

namespace RedTime.Core.Apps;

/// <summary>Contenu utile d'un fichier <c>appmanifest_*.acf</c>.</summary>
public sealed record SteamManifest(int AppId, string Name, string InstallDir)
{
    /// <returns><c>null</c> si le fichier est incomplet, par exemple pendant une installation.</returns>
    public static SteamManifest? Parse(string text)
    {
        var state = ValveNode.Parse(text).Children.Values.FirstOrDefault();
        var (name, installDir) = (state?.Find("name")?.Value, state?.Find("installdir")?.Value);
        return int.TryParse(state?.Find("appid")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var appId)
            && !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(installDir)
            ? new SteamManifest(appId, name, installDir)
            : null;
    }
}
