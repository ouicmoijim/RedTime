using System.Windows;
using System.Windows.Controls;
using RedTime.App.Pages;
using RedTime.Platform.Storage;

namespace RedTime.App.Dialogs;

/// <summary>Choix d'une copie de la base à remettre en place.</summary>
public partial class RestoreDialog : DialogWindow
{
    private RestoreDialog(IReadOnlyList<Backup> backups)
    {
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        List.ItemsSource = backups.Select(b => new Choice<Backup>(Describe(b), b)).ToList();
        List.Visibility = backups.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = backups.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <returns><c>null</c> si l'utilisateur a annulé.</returns>
    public static Backup? Ask(IReadOnlyList<Backup> backups)
    {
        var dialog = new RestoreDialog(backups);
        return dialog.ShowDialog() == true ? (Backup)dialog.List.SelectedValue : null;
    }

    private static string Describe(Backup backup)
    {
        var when = $"{Format.RelativeDay(Format.DayOf(backup.Date))}, {Format.Time(backup.Date)}";
        return backup.Kind switch
        {
            BackupKind.BeforeUpdate => $"{when} ({Strings.BackupBeforeUpdate})",
            BackupKind.BeforeRestore => $"{when} ({Strings.BackupBeforeRestore})",
            _ => when,
        };
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => Ok.IsEnabled = List.SelectedItem is not null;

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
