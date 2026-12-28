using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using RedTime.App.Pages;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Page = RedTime.App.Pages.Page;

namespace RedTime.App;

public partial class MainWindow : Window, INavigator
{
    private readonly AppServices _services;
    private readonly Action _reopen;
    private readonly InboxPage _inbox;

    // Fiches ouvertes par-dessus la page du menu, la dernière étant à l'écran.
    private readonly Stack<Page> _details = [];

    /// <param name="reopen">Remplace cette fenêtre par une neuve, dans la langue choisie.</param>
    public MainWindow(AppServices services, Action reopen)
    {
        _services = services;
        _reopen = reopen;
        _inbox = new InboxPage(services);
        InitializeComponent();
        services.Navigator = this;
        services.Changed += RefreshPages;
        services.Period.Changed += RefreshPages;
        services.Icons.Loaded += RefreshPages;
        Corrections.DataContext = services.Corrections;

        Nav.ItemsSource = new Page[]
        {
            new HomePage(services),
            new LibraryPage(services),
            new GroupsPage(services),
            new JournalPage(services),
            _inbox,
            new SettingsPage(services),
        };
        Nav.SelectedIndex = 0;
    }

    private Page Current => _details.TryPeek(out var detail) ? detail : (Page)Nav.SelectedItem;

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

    /// <summary>Les textes sont lus à la construction : tout l'écran est refait.</summary>
    public void OnLanguageChanged()
    {
        _services.Settings.ApplyLanguage();
        Dispatcher.BeginInvoke(_reopen);
    }

    /// <summary>Prend la place d'une autre fenêtre, sur la même page.</summary>
    public void TakeOver(MainWindow old)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        var place = old.RestoreBounds;
        (Left, Top, Width, Height) = (place.Left, place.Top, place.Width, place.Height);
        WindowState = old.WindowState;
        Nav.SelectedIndex = old.Nav.SelectedIndex;
    }

    /// <summary>Ouvre l'assistant.</summary>
    /// <param name="appId">App à classer comme émulateur, ou <c>null</c> pour n'importe quelle fenêtre.</param>
    public void AddEmulator(long? appId, string name)
    {
        if (new EmulatorWindow(_services.Apps, appId, name) { Owner = this }.ShowDialog() == true)
        {
            _services.NotifyConfigChanged();
        }
    }

    public void OpenApp(long appId) => Open(new AppPage(_services, appId));

    public void OpenGroup(long groupId) => Open(new GroupPage(_services, groupId));

    public void GoBack()
    {
        if (_details.TryPop(out var left))
        {
            left.Pause();
            ShowCurrent();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Current.Pause();
        _services.Changed -= RefreshPages;
        _services.Period.Changed -= RefreshPages;
        _services.Icons.Loaded -= RefreshPages;
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
        {
            // Personne ne regarde : le compteur s'arrête.
            Current.Pause();
        }
        else
        {
            RefreshPages();
        }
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
        var running = InstanceSignal.IsRunning(InstanceRole.Agent, _services.Folder.InstanceId);
        AgentDot.Fill = (Brush)FindResource(running ? "Green" : "TextSoft");
        AgentState.Text = running ? Strings.AgentRunning : Strings.AgentStopped;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_details.Count > 0 && (e.Key == Key.BrowserBack || (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)))
        {
            GoBack();
            e.Handled = true;
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.ChangedButton == MouseButton.XButton1)
        {
            GoBack();
        }
    }

    private void Open(Page page)
    {
        Current.Pause();
        _details.Push(page);
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        var page = Current;
        page.Refresh();

        // La fiche d'une app disparue est déjà revenue en arrière.
        if (page == Current)
        {
            Host.Content = page.View;
            BackButton.Visibility = _details.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void RefreshPages()
    {
        _services.Icons.Refresh();
        Current.Refresh();
        if (Current != _inbox)
        {
            // Pour le nombre affiché dans le menu.
            _inbox.Refresh();
        }
    }

    private void CloseDetails()
    {
        while (_details.TryPop(out var page))
        {
            page.Pause();
        }
    }

    private void OnNavigate(object sender, SelectionChangedEventArgs e)
    {
        foreach (Page left in e.RemovedItems)
        {
            left.Pause();
        }

        CloseDetails();
        ShowCurrent();
    }

    // La page du menu est déjà choisie, mais une fiche est ouverte par-dessus.
    private void OnNavigateAgain(object sender, MouseButtonEventArgs e)
    {
        if (_details.Count > 0)
        {
            CloseDetails();
            ShowCurrent();
        }
    }

    private void OnNavKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space && _details.Count > 0)
        {
            CloseDetails();
            ShowCurrent();
            e.Handled = true;
        }
    }

    private void OnBack(object sender, RoutedEventArgs e) => GoBack();

    private void OnUndo(object sender, RoutedEventArgs e) => _services.Corrections.Undo();

    private void OnDismiss(object sender, RoutedEventArgs e) => _services.Corrections.Dismiss();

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
        Program.EnsureAgent(_services.Folder);
        Close();
    }

    private void OnPowerOff(object sender, RoutedEventArgs e)
    {
        // L'agent enregistre les sessions, puis ferme aussi cette fenêtre.
        InstanceSignal.Send(InstanceRole.Agent, _services.Folder.InstanceId, InstanceCommand.Quit);
        Close();
    }
}
