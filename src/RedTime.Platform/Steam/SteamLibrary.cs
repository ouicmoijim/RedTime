using RedTime.Core.Apps;

namespace RedTime.Platform.Steam;

/// <summary>
/// Reconnaît un jeu Steam à son emplacement. Lit seulement les manifestes de la bibliothèque où se
/// trouve l'exécutable, et seulement quand un programme de ce dossier démarre.
/// </summary>
public sealed class SteamLibrary : ISteamLibrary
{
    private const string Marker = @"\steamapps\common\";

    public SteamGame? FindByExecutable(string path)
    {
        var marker = path.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
        if (marker < 0)
        {
            return null;
        }

        var relative = path.AsSpan(marker + Marker.Length);
        var end = relative.IndexOf('\\');
        if (end <= 0)
        {
            return null;
        }

        var installDir = relative[..end];
        var library = path[..(marker + @"\steamapps".Length)];
        foreach (var file in Directory.EnumerateFiles(library, "appmanifest_*.acf"))
        {
            if (Read(file) is { } manifest && installDir.Equals(manifest.InstallDir, StringComparison.OrdinalIgnoreCase))
            {
                return new SteamGame(manifest.AppId, manifest.Name);
            }
        }

        return null;
    }

    private static SteamManifest? Read(string file)
    {
        try
        {
            // Steam peut réécrire le fichier au même moment : ne pas l'en empêcher.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return SteamManifest.Parse(reader.ReadToEnd());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
