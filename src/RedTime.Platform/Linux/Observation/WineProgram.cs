namespace RedTime.Platform.Observation;

/// <summary>
/// Programme Windows ouvert par Wine ou Proton. Pour Linux, tous sont le même programme : seul le début de leur ligne
/// de commande dit lequel, avec un chemin Windows.
/// </summary>
/// <param name="Path">Chemin Linux si le programme est sur un disque de Linux, sinon chemin Windows.</param>
internal readonly record struct WineProgram(string Name, string Path)
{
    private static readonly string[] s_loaders = ["wine", "wine64", "wine-preloader", "wine64-preloader"];

    public static bool IsLoader(string program) => Array.IndexOf(s_loaders, program) >= 0;

    /// <param name="workingFolder">Dossier de travail, pour savoir où Linux range le disque C de Wine.</param>
    /// <returns><c>null</c> pour un rouage de Wine, comme <c>services.exe</c>.</returns>
    public static WineProgram? Parse(string[] commandLine, string? workingFolder)
    {
        // Lancé à la main, « wine jeu.exe » garde son propre nom au début.
        foreach (var argument in commandLine.AsSpan(0, Math.Min(2, commandLine.Length)))
        {
            if (argument.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                var name = argument[(argument.LastIndexOfAny(['\\', '/']) + 1)..];
                return argument.Contains(@":\windows\", StringComparison.OrdinalIgnoreCase) ? null : new WineProgram(name, ToLinux(argument, workingFolder));
            }
        }

        return null;
    }

    private static string ToLinux(string path, string? workingFolder)
    {
        // Wine montre tout le disque de Linux sous la lettre Z.
        if (path.StartsWith(@"Z:\", StringComparison.OrdinalIgnoreCase))
        {
            return path[2..].Replace('\\', '/');
        }

        // Le disque C est un dossier « drive_c ». Un jeu travaille en général dans le sien, donc à l'intérieur.
        const string Drive = "/drive_c/";
        return path.StartsWith(@"C:\", StringComparison.OrdinalIgnoreCase)
            && workingFolder is not null
            && $"{workingFolder}/".IndexOf(Drive, StringComparison.Ordinal) is >= 0 and var at
                ? workingFolder[..at] + Drive + path[3..].Replace('\\', '/')
                : path;
    }
}
