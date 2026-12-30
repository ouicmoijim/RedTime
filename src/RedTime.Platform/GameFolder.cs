namespace RedTime.Platform;

/// <summary>Devine si un programme inconnu est un jeu, d'après les fichiers posés à côté de lui.</summary>
public static class GameFolder
{
    // Moteurs de jeu et boutiques : des fichiers qu'un logiciel n'a presque jamais.
    private static readonly string[] s_signs =
    [
        "UnityPlayer.dll", "steam_api64.dll", "steam_api.dll", "steam_appid.txt", "data.win", "EOSSDK-Win64-Shipping.dll",
        "Galaxy64.dll", "GameAssembly.dll", "xinput1_3.dll", "xinput1_4.dll",
        "UnityPlayer.so", "GameAssembly.so", "libsteam_api.so",
    ];

    /// <summary>Une supposition : l'utilisateur peut changer le type de l'app dans sa fiche.</summary>
    public static bool LooksLikeGame(string exePath)
    {
        // Noms que les moteurs Unreal, puis Unity sous Linux, donnent à tous leurs jeux.
        if (exePath.EndsWith("-Shipping.exe", StringComparison.OrdinalIgnoreCase)
            || exePath.EndsWith("-Linux-Shipping", StringComparison.OrdinalIgnoreCase)
            || exePath.EndsWith(".x86_64", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Path.GetDirectoryName(exePath) is { Length: > 0 } folder
            && (Array.Exists(s_signs, name => File.Exists(Path.Combine(folder, name)))
                || File.Exists(Path.ChangeExtension(exePath, ".pck")));
    }
}
