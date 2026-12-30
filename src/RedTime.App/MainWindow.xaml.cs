using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using RedTime.App.Controls;
using RedTime.App.Pages;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Page = RedTime.App.Pages.Page;

namespace RedTime.App;

public partial class MainWindow : Window, INavigator
{
    private readonly AppServices _services;
    private readonly Action _reopen;

    // Fiches ouvertes par-dessus la page du menu, la dernière étant à l'écran.
    private readonly Stack<Page> _details = [];

    // La souris a servi plus récemment que les flèches ou Tab.
    private bool _isPointing;
    private Point _pointer;

    /// <param name="reopen">Remplace cette fenêtre par une neuve, dans la langue choisie.</param>
    public MainWindow(AppServices services, Action reopen)
    {
        _services = services;
        _reopen = reopen;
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
            new YearPage(services),
            new IgnoredPage(services),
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

            // La pause a pu être changée depuis le menu de l'icône.
            ShowAgentState();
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
    /// <param name="appId">App qui est en fait un émulateur, ou <c>null</c> pour n'importe quelle fenêtre.</param>
    public void AddEmulator(long? appId, string name)
    {
        if (new EmulatorWindow(_services.Apps, appId, name) { Owner = this }.ShowDialog() == true)
        {
            _services.NotifyConfigChanged();
        }
    }

    public void Ignore(long appId) => _services.Corrections.Ignore(appId);

    public void OpenApp(long appId) => Open(new AppPage(_services, appId));

    public void OpenGroup(long groupId) => Open(new GroupPage(_services, groupId));

    public void GoBack()
    {
        if (_details.TryPop(out var left))
        {
            left.Pause();
            ShowCurrent(PageMove.Back);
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

    protected override async void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        await _services.Updates.CheckOnOpenAsync();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // Un jeu ou une autre fenêtre est devant : rien ne bouge plus ici.
        Motion.IsWatched = false;
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        Motion.IsWatched = true;

        RefreshPages();

        // Vérifié seulement quand l'utilisateur regarde la fenêtre, donc sans minuterie.
        ShowAgentState();
    }

    private bool ShowAgentState()
    {
        var running = InstanceSignal.IsRunning(InstanceRole.Agent, _services.Folder.InstanceId);
        var paused = running && _services.Settings.IsPaused();
        AgentDot.Fill = (Brush)FindResource(paused ? "RedMark" : running ? "Green" : "TextSoft");
        Motion.SetBreathes(AgentDot, running && !paused);
        AgentState.Text = paused ? Strings.AgentPaused : running ? Strings.AgentRunning : Strings.AgentStopped;
        PauseChoice.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        PauseChoice.Content = paused ? Strings.PauseEnd : Strings.PauseStart;
        PauseChoice.Tag = paused ? Strings.PauseEndText : Strings.PauseStartText;
        AutomationProperties.SetHelpText(PauseChoice, (string)PauseChoice.Tag);
        return paused;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_details.Count > 0 && (e.Key == Key.BrowserBack || (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)))
        {
            GoBack();
            e.Handled = true;
        }

        if (e.Key is Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right)
        {
            _isPointing = false;
        }

        if (e.Key == Key.Enter && LeaveTextBox())
        {
            e.Handled = true;
        }

        // K et L sans autre touche, et jamais pendant qu'on écrit ou qu'un menu est ouvert.
        if (e.Key is Key.K or Key.L && Keyboard.Modifiers == ModifierKeys.None && !PowerMenu.IsOpen
            && Keyboard.FocusedElement is not (TextBoxBase or ComboBoxItem or ComboBox { IsDropDownOpen: true }))
        {
            e.Handled = true;

            // Une touche tenue enfoncée ne doit pas vider toute la liste.
            if (!e.IsRepeat)
            {
                Choose(keep: e.Key == Key.K);
            }
        }
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);

        // WPF annonce aussi un mouvement quand la page change sous une souris immobile.
        var at = e.GetPosition(this);
        _isPointing |= at != _pointer;
        _pointer = at;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);

        // Un clic à côté, sur rien d'utile, sort de la case où on écrivait.
        LeaveTextBox();
        if (e.ChangedButton == MouseButton.XButton1)
        {
            GoBack();
        }
    }

    /// <summary>Après une recherche ou un nouveau nom, K et L doivent agir sur les apps au lieu d'écrire.</summary>
    private static bool LeaveTextBox() =>
        Keyboard.FocusedElement is TextBox box && box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));

    /// <summary>Compte ou ignore l'app sous la souris, sinon celle choisie au clavier, sinon celle de la page.</summary>
    private void Choose(bool keep)
    {
        var item = (_isPointing ? AppAt(Mouse.DirectlyOver) : null) ?? AppAt(Keyboard.FocusedElement);
        if (item is { } appId)
        {
            if (keep)
            {
                _services.Corrections.Keep(appId);
            }
            else
            {
                Ignore(appId);
            }
        }
        else if (!(keep ? Current.Keep() : Current.Ignore()))
        {
            _services.Corrections.Tell(Strings.KeysNoApp);
        }
    }

    private static long? AppAt(object? element)
    {
        for (var at = element as DependencyObject; at is not null;
            at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
        {
            if (at is FrameworkElement { DataContext: IAppItem { AppId: { } id } })
            {
                return id;
            }
        }

        return null;
    }

    private void Open(Page page)
    {
        Current.Pause();
        _details.Push(page);
        ShowCurrent(PageMove.Deeper);
    }

    private void ShowCurrent(PageMove move = PageMove.Up)
    {
        var page = Current;
        page.Refresh();

        // La fiche d'une app disparue est déjà revenue en arrière.
        if (page == Current)
        {
            Stage.Show(
                () =>
                {
                    Host.Content = page.View;
                    BackButton.Visibility = _details.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                },
                move);
        }
    }

    private void RefreshPages()
    {
        _services.Icons.Refresh();
        Current.Refresh();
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

    private void OnPower(object sender, RoutedEventArgs e)
    {
        ShowAgentState();
        PowerMenu.IsOpen = true;
    }

    private void OnPause(object sender, RoutedEventArgs e)
    {
        _services.Settings.SetPaused(!_services.Settings.IsPaused());
        _services.NotifyConfigChanged();
        PowerMenu.IsOpen = false;
        PowerButton.Focus();
        _services.Corrections.Tell(ShowAgentState() ? Strings.PausedMessage : Strings.ResumedMessage);
    }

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
