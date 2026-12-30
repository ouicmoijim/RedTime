using System.Windows;
using Microsoft.Win32;

namespace RedTime.App;

/// <summary>Ce que les pages demandent au bureau.</summary>
internal static class Shell
{
    /// <summary>Quelques textes nomment Windows, ou en dépendent.</summary>
    public const bool IsLinux = false;

    /// <summary>Demande où enregistrer un fichier.</summary>
    /// <param name="folder">Dossier proposé, ou <c>null</c>.</param>
    /// <returns><c>null</c> si l'utilisateur change d'avis.</returns>
    public static string? AskSavePath(string name, FileKind[] kinds, string? folder = null)
    {
        var dialog = new SaveFileDialog
        {
            FileName = name,
            Filter = string.Join('|', kinds.Select(k => $"{k.Title} (*.{k.Extension})|*.{k.Extension}")),
            AddExtension = true,
            InitialDirectory = folder,
        };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    /// <summary>Après ce qui est en cours : l'écran a le temps de se mettre à jour.</summary>
    public static void Later(Action action) => Application.Current.Dispatcher.BeginInvoke(action);
}
