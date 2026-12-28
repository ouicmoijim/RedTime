namespace RedTime.Core;

/// <summary>Options de la ligne de commande, communes à l'agent et à la fenêtre.</summary>
/// <param name="DataDir">Dossier de données choisi, ou <c>null</c> pour celui par défaut.</param>
/// <param name="Background">Démarrer sans ouvrir la fenêtre.</param>
public sealed record LaunchOptions(string? DataDir, bool Background)
{
    public const string DataDirFlag = "--data-dir";
    public const string BackgroundFlag = "--background";

    public static LaunchOptions Parse(ReadOnlySpan<string> args)
    {
        string? dataDir = null;
        var background = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case BackgroundFlag:
                    background = true;
                    break;
                case DataDirFlag:
                    if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                    {
                        throw new ArgumentException($"{DataDirFlag} doit être suivi d'un dossier.", nameof(args));
                    }

                    dataDir = args[++i];
                    break;
            }
        }

        return new LaunchOptions(dataDir, background);
    }
}
