using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RedTime.App.Pages;
using RedTime.Core.Apps;

namespace RedTime.App.Dialogs;

public sealed record PickRow(TrackedApp App, ImageSource? Image)
{
    public string Title => App.Name;

    public bool IsSoftware => App.Kind == AppKind.Software;

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Title;
}

/// <summary>Choix de l'app à fusionner.</summary>
public partial class PickAppDialog : DialogWindow
{
    private readonly List<PickRow> _rows;

    private PickAppDialog(string name, IEnumerable<TrackedApp> apps, AppServices services)
    {
        _rows = [.. apps
            .OrderBy(a => a.Name, StringComparer.Create(Format.Culture, ignoreCase: true))
            .Select(a => new PickRow(a, services.Icons.Get(a.Id)))];
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        Question.Text = Format.Text(Strings.MergePick, name);
        Warning.Text = Format.Text(Strings.MergeWarning, name);
        List.ItemsSource = _rows;
        Loaded += (_, _) => Search.Focus();
    }

    /// <returns><c>null</c> si l'utilisateur a annulé.</returns>
    public static TrackedApp? Ask(string name, IEnumerable<TrackedApp> apps, AppServices services)
    {
        var dialog = new PickAppDialog(name, apps, services);
        return dialog.ShowDialog() == true ? ((PickRow)dialog.List.SelectedItem).App : null;
    }

    private void OnSearch(object sender, TextChangedEventArgs e) =>
        List.ItemsSource = _rows.FindAll(r => LibraryPage.Contains(r.Title, Search.Text.Trim()));

    private void OnSelected(object sender, SelectionChangedEventArgs e) => Ok.IsEnabled = List.SelectedItem is not null;

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
