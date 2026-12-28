using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using RedTime.App.Pages;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Page = RedTime.App.Pages.Page;

namespace RedTime.App;

public partial class MainWindow : Window
{
    private readonly DataFolder _folder;
    private readonly AppEditor _editor;
    private readonly HomeViewModel _home;
    private readonly InboxViewModel _inbox;
    private readonly SettingsViewModel _settings;

    public MainWindow(DataFolder folder, SqliteConnection connection)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
        var settings = new SettingsStore(connection);
        _folder = folder;
        _editor = new AppEditor(connection);
        _home = new HomeViewModel(new SessionReader(connection), settings);
        _inbox = new InboxViewModel(_editor, OnConfigChanged);
        _settings = new SettingsViewModel(_editor, settings, folder.Path, version, OnConfigChanged);
        InitializeComponent();

        Nav.ItemsSource = new Page[]
        {
            new HomePage(_home),
            new UpcomingPage(Strings.NavLibrary, "\uE8F1", Strings.LibraryTitle, Strings.LibraryText),
            new UpcomingPage(Strings.NavJournal, "\uE787", Strings.JournalTitle, Strings.JournalText),
            new InboxPage(_inbox),
            new SettingsPage(_settings),
        };
        Nav.SelectedIndex = 0;
    }

    /// <summary>Ramène la fenêtre devant, même si elle est réduite.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    /// <summary>L'agent vient d'enregistrer un changement.</summary>
    public void OnDataChanged()
    {
        // Une fenêtre réduite se mettra à jour quand on la rouvrira.
        if (WindowState != WindowState.Minimized)
        {
            RefreshPages();
        }
    }

    /// <summary>Ouvre l'assistant.</summary>
    /// <param name="appId">App à classer comme émulateur, ou <c>null</c> pour n'importe quelle fenêtre.</param>
    public void AddEmulator(long? appId, string name)
    {
        if (new EmulatorWindow(_editor, appId, name) { Owner = this }.ShowDialog() == true)
        {
            OnConfigChanged();
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        _home.IsVisible = WindowState != WindowState.Minimized;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBar.Paint(new WindowInteropHelper(this).Handle);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);

        RefreshPages();

        // Vérifié seulement quand l'utilisateur regarde la fenêtre, donc sans minuterie.
        var running = InstanceSignal.IsRunning(InstanceRole.Agent, _folder.InstanceId);
        AgentDot.Fill = (Brush)FindResource(running ? "Green" : "TextSoft");
        AgentState.Text = running ? Strings.AgentRunning : Strings.AgentStopped;
    }

    private void RefreshPages()
    {
        _home.Refresh();
        _inbox.Refresh();
        _settings.Refresh();
    }

    /// <summary>L'utilisateur a changé un réglage ou classé une app. L'agent relit la base.</summary>
    private void OnConfigChanged()
    {
        InstanceSignal.Send(InstanceRole.Agent, _folder.InstanceId, InstanceCommand.ConfigChanged);
        _home.ReloadRules();
        RefreshPages();
    }

    private void OnPower(object sender, RoutedEventArgs e) => PowerMenu.IsOpen = true;

    private void OnPowerMenuOpened(object? sender, EventArgs e)
    {
        // Cliquer de nouveau sur le bouton ferme le menu, au lieu de le fermer puis de le rouvrir.
        PowerButton.IsHitTestVisible = false;
        BackgroundChoice.Focus();
    }

    private void OnPowerMenuClosed(object? sender, EventArgs e) => PowerButton.IsHitTestVisible = true;

    private void OnPowerMenuKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            PowerMenu.IsOpen = false;
            PowerButton.Focus();
        }
    }

    private void OnBackground(object sender, RoutedEventArgs e)
    {
        Program.EnsureAgent(_folder);
        Close();
    }

    private void OnPowerOff(object sender, RoutedEventArgs e)
    {
        // L'agent enregistre les sessions, puis ferme aussi cette fenêtre.
        InstanceSignal.Send(InstanceRole.Agent, _folder.InstanceId, InstanceCommand.Quit);
        Close();
    }
}
