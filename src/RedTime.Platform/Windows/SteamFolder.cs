using Microsoft.Win32;

namespace RedTime.Platform.Steam;

/// <summary>Où Steam est installé.</summary>
internal static class SteamFolder
{
    public static string? Find()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") is string path && Directory.Exists(path) ? Path.GetFullPath(path) : null;
    }
}
