using System.Windows;
using System.Windows.Controls;
using RedTime.App.Pages;
using RedTime.Core.Statistics;
using RedTime.Platform.Steam;
using RedTime.Platform.Storage;

namespace RedTime.App.Dialogs;

/// <summary>Un titre Steam que l'utilisateur peut importer.</summary>
public sealed class SteamRow(SteamImportLine line, Action changed) : ObservableModel
{
    // Déjà du temps à la main, ou app retirée exprès : à l'utilisateur de décider.
    private bool _isChosen = !line.HasManual && !line.IsRemoved && !line.IsUpToDate;

    public SteamImportLine Line => line;

    public string Name => line.Name;

    public string Time => DurationText.Compact(line.Steam);

    public string Details =>
        line.IsUpToDate ? Strings.SteamUpToDate
        : line.IsRemoved ? Strings.SteamRemoved
        : line.HasManual ? Strings.SteamHasManual
        : line.Tracked > TimeSpan.Zero ? Format.Text(Strings.SteamTracked, DurationText.Compact(line.Tracked), DurationText.Compact(line.ToAdd))
        : string.Empty;

    public string Spoken => $"{Name}, {Time}. {Details}";

    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            _isChosen = value;
            NotifyAll();
            changed();
        }
    }
}

/// <summary>Heures trouvées dans Steam. Rien n'est importé sans être coché.</summary>
public partial class SteamDialog : DialogWindow
{
    private readonly AppServices _services;
    private SteamData? _steam;
    private List<SteamRow> _rows = [];
    private bool _isChangingAll;

    private SteamDialog(AppServices services)
    {
        _services = services;
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        Accounts.Visibility = Found.Visibility = Visibility.Collapsed;
        Loaded += (_, _) => Dispatcher.BeginInvoke(FindAccounts);
    }

    /// <returns>Les lignes cochées, ou <c>null</c> si l'utilisateur a annulé.</returns>
    public static IReadOnlyList<SteamImportLine>? Ask(AppServices services)
    {
        var dialog = new SteamDialog(services);
        return dialog.ShowDialog() == true ? [.. dialog._rows.Where(r => r.IsChosen).Select(r => r.Line)] : null;
    }

    private void FindAccounts()
    {
        _steam = SteamData.Locate();
        var accounts = _steam?.Accounts() ?? [];
        if (accounts.Count == 0)
        {
            Status.Text = Strings.SteamNotFound;
            return;
        }

        Accounts.ItemsSource = accounts;
        Accounts.Visibility = accounts.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Accounts.SelectedIndex = 0;
    }

    private async void OnAccount(object sender, SelectionChangedEventArgs e)
    {
        if (Accounts.SelectedItem is not SteamAccount account)
        {
            return;
        }

        Status.Text = Strings.SteamReading;
        Status.Visibility = Visibility.Visible;
        var titles = await Task.Run(() => _steam!.Playtimes(account));
        if (Accounts.SelectedItem as SteamAccount != account)
        {
            return;
        }

        _rows = [.. _services.Steam.Plan(titles).Select(l => new SteamRow(l, Count))];
        List.ItemsSource = _rows;
        Found.Visibility = _rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Status.Visibility = _rows.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        Status.Text = _rows.Count > 0 ? string.Empty : Strings.SteamNoTime;
        Count();
    }

    private void Count()
    {
        if (_isChangingAll)
        {
            return;
        }

        var chosen = _rows.FindAll(r => r.IsChosen);
        All.IsChecked = chosen.Count == _rows.Count;
        Ok.IsEnabled = chosen.Count > 0;
        Ok.Content = chosen.Count switch
        {
            0 => Strings.SteamImport,
            1 => Strings.SteamImportOne,
            _ => Format.Text(Strings.SteamImportMany, chosen.Count),
        };
    }

    private void OnAll(object sender, RoutedEventArgs e)
    {
        _isChangingAll = true;
        _rows.ForEach(r => r.IsChosen = All.IsChecked == true);
        _isChangingAll = false;
        Count();
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
