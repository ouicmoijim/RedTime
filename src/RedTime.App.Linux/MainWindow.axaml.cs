using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RedTime.App.Controls;
using RedTime.App.Dialogs;
using RedTime.App.Pages;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Page = RedTime.App.Pages.Page;

namespace RedTime.App;

public partial class MainWindow : Window, INavigator
{
    private const string GnomeExtension = "redtime@ouicmoijim.github.io";

    private readonly AppServices _services;
    private readonly Action _reopen;

    // Fiches ouvertes par-dessus la page du menu, la dernière étant à l'écran.
    private readonly Stack<Page> _details = [];

    // La souris a servi plus récemment que les flèches ou Tab.
    private bool _isPointing;
    private Point _pointer;
    private bool _isClosed;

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
        Message.DataContext = services.Corrections;
        AddHandler(KeyDownEvent, OnAnyKey, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointer, RoutingStrategies.Tunnel);
        Nav.AddHandler(PointerReleasedEvent, OnNavigateAgain, RoutingStrategies.Tunnel);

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

    private Page Current => _details.TryPeek(out var detail) ? detail : (Page)Nav.SelectedItem!;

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

    public void OnLanguageChanged()
    {
        _services.Settings.ApplyLanguage();
        Shell.Later(_reopen);
    }

    /// <summary>Prend la place d'une autre fenêtre, sur la même page.</summary>
    public void TakeOver(MainWindow old)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Position, Width, Height, WindowState) = (old.Position, old.ClientSize.Width, old.ClientSize.Height, old.WindowState);
        Nav.SelectedIndex = old.Nav.SelectedIndex;
    }

    public void AddEmulator(long? appId, string name) => ConfirmDialog.Tell(Strings.EmulatorAdd, Strings.EmulatorNotYet);

    public void Ignore(long appId) => _services.Corrections.Ignore(appId);

    public void OpenApp(long appId) => Open(new AppPage(_services, appId));

    public void OpenGroup(long groupId) => Open(new GroupPage(_services, groupId));

    public void GoBack()
    {
        if (_details.TryPop(out var left))
        {
            left.Pause();
            ShowCurrent(isBack: true);
        }
    }

    /// <summary>Ouvre une page du menu.</summary>
    internal void OpenPage(int index) => Nav.SelectedIndex = index;

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _isClosed = true;
        Current.Pause();
        _services.Changed -= RefreshPages;
        _services.Period.Changed -= RefreshPages;
        _services.Icons.Loaded -= RefreshPages;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_services is null || _isClosed)
        {
            return;
        }

        if (change.Property == WindowStateProperty)
        {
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
        else if (change.Property == IsActiveProperty)
        {
            // Un jeu ou une autre fenêtre est devant : rien ne bouge plus ici.
            Motion.IsWatched = IsActive;
            if (IsActive)
            {
                RefreshPages();

                // Vérifié seulement quand l'utilisateur regarde la fenêtre, donc sans minuterie.
                ShowAgentState();
            }
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        ShowAgentState();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        // Un clic à côté, sur rien d'utile, sort de la case où on écrivait.
        LeaveTextBox();
        if (e.GetCurrentPoint(this).Properties.IsXButton1Pressed)
        {
            GoBack();
        }
    }

    private bool ShowAgentState()
    {
        var running = InstanceSignal.IsRunning(InstanceRole.Agent, _services.Folder.InstanceId);
        var paused = running && _services.Settings.IsPaused();
        AgentDot.Fill = Look.Brush(paused ? "RedMark" : running ? "Green" : "TextSoft");
        Motion.SetBreathes(AgentDot, running && !paused);
        AgentState.Text = paused ? Strings.AgentPaused : running ? Strings.AgentRunning : Strings.AgentStopped;
        PauseChoice.IsVisible = running;
        PauseChoice.Content = paused ? Strings.PauseEnd : Strings.PauseStart;
        PauseChoice.Tag = paused ? Strings.PauseEndText : Strings.PauseStartText;
        AutomationProperties.SetHelpText(PauseChoice, (string)PauseChoice.Tag);

        var feed = running ? _services.Settings.GetWindowFeedState() : WindowFeedState.Ready;
        Feed.IsVisible = feed != WindowFeedState.Ready;
        FeedAction.IsVisible = feed == WindowFeedState.NeedsExtension;
        FeedText.Text = feed == WindowFeedState.NeedsExtension ? Strings.FeedNeedsExtension : Strings.FeedUnsupported;
        return paused;
    }

    private void OnAnyKey(object? sender, KeyEventArgs e)
    {
        if (_details.Count > 0 && (e.Key == Key.BrowserBack || e is { Key: Key.Left, KeyModifiers: KeyModifiers.Alt }))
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

        if (e.Key is Key.Enter or Key.Space && _details.Count > 0 && Nav.IsKeyboardFocusWithin)
        {
            CloseDetails();
            ShowCurrent();
            e.Handled = true;
        }

        // K et L sans autre touche, et jamais pendant qu'on écrit ou qu'un menu est ouvert.
        if (e is { Key: Key.K or Key.L, KeyModifiers: KeyModifiers.None } && !PowerMenu.IsOpen
            && FocusManager?.GetFocusedElement() is not (TextBox or ComboBoxItem or ComboBox { IsDropDownOpen: true }))
        {
            e.Handled = true;
            Choose(keep: e.Key == Key.K);
        }
    }

    private void OnPointer(object? sender, PointerEventArgs e)
    {
        var at = e.GetPosition(this);
        _isPointing |= at != _pointer;
        _pointer = at;
    }

    /// <summary>Après une recherche ou un nouveau nom, K et L doivent agir sur les apps au lieu d'écrire.</summary>
    private bool LeaveTextBox() => FocusManager?.GetFocusedElement() is TextBox && Nav.ContainerFromIndex(Nav.SelectedIndex)?.Focus() == true;

    /// <summary>Compte ou ignore l'app sous la souris, sinon celle choisie au clavier, sinon celle de la page.</summary>
    private void Choose(bool keep)
    {
        var item = (_isPointing ? AppAt(this.InputHitTest(_pointer)) : null) ?? AppAt(FocusManager?.GetFocusedElement());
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
        for (var at = element as StyledElement; at is not null; at = at.Parent)
        {
            if (at.DataContext is IAppItem { AppId: { } id })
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
        ShowCurrent();
    }

    private void ShowCurrent(bool isBack = false)
    {
        var page = Current;
        page.Refresh();

        // La fiche d'une app disparue est déjà revenue en arrière.
        if (page == Current && Host.Content != page.View)
        {
            Host.PageTransition = Motion.PageChange;
            Host.IsTransitionReversed = isBack;
            Motion.Arrival = Motion.IsOn ? Motion.Sweep : TimeSpan.Zero;
            Host.Content = page.View;
        }

        BackButton.IsVisible = _details.Count > 0;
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

    private void OnNavigate(object? sender, SelectionChangedEventArgs e)
    {
        foreach (Page left in e.RemovedItems)
        {
            left.Pause();
        }

        CloseDetails();
        ShowCurrent();
    }

    // La page du menu est déjà choisie, mais une fiche est ouverte par-dessus.
    private void OnNavigateAgain(object? sender, PointerReleasedEventArgs e)
    {
        if (_details.Count > 0)
        {
            CloseDetails();
            ShowCurrent();
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e) => GoBack();

    private void OnUndo(object? sender, RoutedEventArgs e) => _services.Corrections.Undo();

    private void OnDismiss(object? sender, RoutedEventArgs e) => _services.Corrections.Dismiss();

    private void OnFeedAction(object? sender, RoutedEventArgs e)
    {
        var isOn = false;
        try
        {
            using var command = Process.Start(new ProcessStartInfo("gnome-extensions", ["enable", GnomeExtension]) { UseShellExecute = false });
            isOn = command is not null && command.WaitForExit(TimeSpan.FromSeconds(5)) && command.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            // Commande absente : l'utilisateur passera par l'app « Extensions ».
        }

        _services.Corrections.Tell(isOn ? Strings.FeedTurnedOn : Strings.FeedNotTurnedOn);
    }

    private void OnPower(object? sender, RoutedEventArgs e)
    {
        ShowAgentState();
        PowerMenu.IsOpen = true;
    }

    private void OnPause(object? sender, RoutedEventArgs e)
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

    private void OnPowerMenuKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            PowerMenu.IsOpen = false;
            PowerButton.Focus();
        }
    }

    private void OnBackground(object? sender, RoutedEventArgs e)
    {
        Program.EnsureAgent(_services.Folder);
        Close();
    }

    private void OnPowerOff(object? sender, RoutedEventArgs e)
    {
        // L'agent enregistre les sessions, puis ferme aussi cette fenêtre.
        InstanceSignal.Send(InstanceRole.Agent, _services.Folder.InstanceId, InstanceCommand.Quit);
        Close();
    }
}
