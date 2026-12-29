using System.Globalization;
using Microsoft.Win32;
using RedTime.Core.Apps;

namespace RedTime.Platform.Steam;

/// <summary>Un compte Steam utilisé sur cet ordinateur.</summary>
/// <param name="Id">Nom de son dossier dans <c>userdata</c>.</param>
public sealed record SteamAccount(string Id, string Name)
{
    /// <summary>Lu par les listes et les lecteurs d'écran.</summary>
    public override string ToString() => Name;
}

/// <summary>Temps compté par Steam pour un titre.</summary>
/// <param name="Name"><c>null</c> si Steam ne garde pas son nom sur cet ordinateur.</param>
public sealed record SteamPlaytime(int AppId, string? Name, AppKind Kind, TimeSpan Played);

/// <summary>
/// Lit les temps de jeu que Steam garde sur l'ordinateur. Rien n'est écrit chez Steam, et rien n'est
/// demandé en ligne.
/// </summary>
public sealed class SteamData(string root)
{
    // Un numéro de compte (dossier) et son identifiant public (loginusers.vdf) diffèrent de cette valeur.
    private const long PublicIdOffset = 76561197960265728;

    /// <returns><c>null</c> si Steam n'est pas installé.</returns>
    public static SteamData? Locate()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") is string path && Directory.Exists(path) ? new SteamData(Path.GetFullPath(path)) : null;
    }

    /// <summary>Comptes avec des temps de jeu, le dernier utilisé en premier.</summary>
    public IReadOnlyList<SteamAccount> Accounts()
    {
        var folder = Path.Combine(root, "userdata");
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var users = Parse(Path.Combine(root, "config", "loginusers.vdf"))?.Find("users");
        return
        [
            .. new DirectoryInfo(folder).EnumerateDirectories()
                .Select(d => (d.Name, File: new FileInfo(ConfigOf(d.Name))))
                .Where(a => a.File.Exists && a.Name != "0")
                .OrderByDescending(a => a.File.LastWriteTimeUtc)
                .Select(a => new SteamAccount(a.Name, NameOf(users, a.Name))),
        ];
    }

    /// <summary>Titres joués par ce compte, du plus long au plus court.</summary>
    public IReadOnlyList<SteamPlaytime> Playtimes(SteamAccount account)
    {
        var apps = Parse(ConfigOf(account.Id))?.Find("UserLocalConfigStore", "Software", "Valve", "Steam", "apps");
        if (apps is null)
        {
            return [];
        }

        var titles = Titles();
        var result = new List<SteamPlaytime>();
        foreach (var (key, app) in apps.Children)
        {
            // Steam écrit ces temps en minutes.
            if (Number(key) is { } id && Number(app.Find("Playtime")?.Value) is { } minutes and > 0 && !Presets.IsIgnoredOnSteam(id))
            {
                var title = titles.GetValueOrDefault(id);
                result.Add(new SteamPlaytime(id, title?.Name, KindOf(id, title?.Type), TimeSpan.FromMinutes(minutes)));
            }
        }

        return [.. result.OrderByDescending(t => t.Played)];
    }

    private static AppKind KindOf(int id, string? type) =>
        Presets.IsSoftwareOnSteam(id)
        || string.Equals(type, "Application", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "Tool", StringComparison.OrdinalIgnoreCase)
            ? AppKind.Software
            : AppKind.Game;

    private static int? Number(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string NameOf(ValveNode? users, string accountId) =>
        long.TryParse(accountId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
        && users?.Find((id + PublicIdOffset).ToString(CultureInfo.InvariantCulture), "PersonaName")?.Value is { Length: > 0 } name
            ? name
            : accountId;

    private string ConfigOf(string accountId) => Path.Combine(root, "userdata", accountId, "config", "localconfig.vdf");

    /// <summary>Noms gardés par Steam pour toute la bibliothèque, puis ceux des titres installés.</summary>
    private Dictionary<int, SteamAppInfo> Titles()
    {
        var result = new Dictionary<int, SteamAppInfo>();
        foreach (var file in Files(Path.Combine(root, "appcache", "appinfo"), "appinfo_*.vdf"))
        {
            foreach (var title in SteamAppInfo.Read(ReadBytes(file)))
            {
                result[title.AppId] = title;
            }
        }

        var folders = Parse(Path.Combine(root, "steamapps", "libraryfolders.vdf"))?.Find("libraryfolders")?.Children.Values
            .Select(f => f.Find("path")?.Value)
            .OfType<string>() ?? [];
        foreach (var file in folders.Prepend(root).SelectMany(f => Files(Path.Combine(f, "steamapps"), "appmanifest_*.acf")))
        {
            if (ReadText(file) is { } text && SteamManifest.Parse(text) is { } manifest)
            {
                result.TryAdd(manifest.AppId, new SteamAppInfo(manifest.AppId, manifest.Name, string.Empty));
            }
        }

        return result;
    }

    private static IEnumerable<string> Files(string folder, string pattern) =>
        Directory.Exists(folder) ? Directory.EnumerateFiles(folder, pattern) : [];

    private static ValveNode? Parse(string file) => ReadText(file) is { } text ? ValveNode.Parse(text) : null;

    private static string? ReadText(string file) => ReadBytes(file) is { Length: > 0 } bytes ? System.Text.Encoding.UTF8.GetString(bytes) : null;

    // Steam peut réécrire le fichier au même moment : ne pas l'en empêcher.
    private static byte[] ReadBytes(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[stream.Length];
            return bytes[..stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
