using RedTime.Agent.Windows;
using RedTime.Core.Tracking;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;
using Tmds.DBus.Protocol;

namespace RedTime.Agent;

/// <summary>
/// Reçoit ce qu'annoncent le bureau, le système et l'autre programme, et le transmet au suivi. Tout ce qui touche au
/// suivi passe par <see cref="AgentLoop"/>.
/// </summary>
internal sealed class Agent : IDisposable
{
    // Deux relevés sont séparés d'au plus 11 secondes : TrackerEngine.HeartbeatInterval en dépend.
    private static readonly TimeSpan s_scanInterval = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan s_loadingDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_titleDelay = TimeSpan.FromMilliseconds(300);

    // Un programme se termine un peu après sa dernière fenêtre.
    private static readonly TimeSpan s_closingDelay = TimeSpan.FromMilliseconds(1500);

    private static readonly TimeSpan s_firstRetry = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_lastRetry = TimeSpan.FromMinutes(5);

    private readonly DataFolder _folder;
    private readonly UiProcess _ui;
    private readonly LinuxDesktop _desktop;
    private readonly TrackingService _tracking;
    private readonly SettingsStore _settings;
    private readonly ErrorLog _log;
    private readonly AgentLoop _loop;
    private readonly AgentLoop.Timer _scan;
    private readonly AgentLoop.Timer _recheck;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Task> _listeners = [];
    private readonly DesktopEnvironment _environment = DesktopEnvironment.Detect(Environment.GetEnvironmentVariable);
    private readonly HashSet<uint> _knownEmulators = [];
    private DBusConnection? _session;
    private DBusConnection? _system;
    private Tray? _tray;
    private IWindowFeed? _feed;
    private bool _asksInhibition = true;

    public Agent(DataFolder folder, UiProcess ui, LinuxDesktop desktop, TrackingService tracking, SettingsStore settings, AgentLoop loop, ErrorLog log)
    {
        _folder = folder;
        _ui = ui;
        _desktop = desktop;
        _tracking = tracking;
        _settings = settings;
        _loop = loop;
        _log = log;
        _scan = loop.CreateTimer(ObserveAll);
        _recheck = loop.CreateTimer(ObserveForeground);

        desktop.Windows.Activated += ObserveForeground;
        desktop.Windows.Changed += () => _recheck.StartIn(s_closingDelay);
        desktop.Windows.TitleChanged += () => _recheck.StartIn(s_titleDelay);
        _scan.StartIn(s_scanInterval);
    }

    /// <summary>Copie à remettre en place une fois tout fermé, ou <c>null</c> si RedTime s'arrête pour de bon.</summary>
    public string? RestoreFrom { get; private set; }

    /// <summary>Se branche au bureau et au système, sans attendre leur réponse.</summary>
    public void Connect()
    {
        SetFeedState(_environment.Kind switch
        {
            DesktopKind.Unknown => WindowFeedState.Unsupported,
            DesktopKind.Gnome => WindowFeedState.NeedsExtension,
            _ => WindowFeedState.Ready,
        });

        var sink = new WindowSink(_loop, _desktop.Windows, IsEmulator);
        _feed = _environment switch
        {
            { Kind: DesktopKind.Hyprland, Address: { } address } => new HyprlandFeed(address, sink),
            { Kind: DesktopKind.Sway, Address: { } address } => new SwayFeed(address, sink),
            { Kind: DesktopKind.Niri, Address: { } address } => new NiriFeed(address, sink),
            _ => null,
        };
        if (_feed is { } feed)
        {
            Keep("Fenêtres", feed.ListenAsync);
        }

        Keep("Session", stop => ListenToSessionAsync(sink, stop));
        Keep("Système", ListenToSystemAsync);
        if (_environment.Kind != DesktopKind.Gnome && DesktopEnvironment.WaylandSocket(Environment.GetEnvironmentVariable) is { } wayland)
        {
            Keep("Inactivité", async stop =>
            {
                var idle = new WaylandIdle(wayland, () => _loop.Post(_desktop.Idle.OnIdle), () => _loop.Post(_desktop.Idle.OnInput));
                if (!await idle.ListenAsync(IdleState.Delay, stop).ConfigureAwait(false))
                {
                    // Ce bureau ne le dira jamais : les logiciels comptent alors sans pause.
                    await Task.Delay(Timeout.Infinite, stop).ConfigureAwait(false);
                }
            });
        }
    }

    public void OnCommand(InstanceCommand command)
    {
        switch (command)
        {
            case InstanceCommand.Show:
                _ui.Show();
                break;

            case InstanceCommand.UiClosed when _settings.Get(SettingKeys.TrayHintShown) is null && _session is { } bus:
                // Une seule fois : fermer la fenêtre n'arrête pas RedTime, il faut le dire.
                var text = _tray?.IsShown == true ? Strings.StillRunningText : Strings.StillRunningWithoutIcon;
                Forget(Notifications.ShowAsync(bus, Strings.StillRunningTitle, text));
                _settings.Set(SettingKeys.TrayHintShown, "1");
                break;

            case InstanceCommand.ConfigChanged:
                _tracking.ReloadConfig();
                PrepareNext();
                break;

            case InstanceCommand.Restore when _settings.GetRestoreFrom() is { } name:
                _settings.SetRestoreFrom(null);
                RestoreFrom = name;
                _loop.Quit();
                break;

            case InstanceCommand.Quit:
                _loop.Quit();
                break;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();

        // Laisse à KWin le temps de retirer le script. Un bureau qui s'éteint ne répondra pas.
        Task.WaitAll([.. _listeners], TimeSpan.FromSeconds(1));
        _session?.Dispose();
        _system?.Dispose();
        _stop.Dispose();
    }

    private void ObserveAll()
    {
        _scan.StartIn(s_scanInterval);
        _tracking.ObserveAll();
        PrepareNext();
        if (_desktop.Idle.IsIdle)
        {
            AskInhibition();
        }
        else
        {
            _desktop.IsWatching = false;
        }
    }

    private void ObserveForeground()
    {
        var isLoading = _tracking.ObserveForeground();
        PrepareNext();
        if (isLoading)
        {
            _recheck.StartIn(s_loadingDelay);
        }
    }

    private void PrepareNext()
    {
        _tray?.SetPaused(_tracking.IsPaused);
        if (_tracking.SettlesIn is { } delay)
        {
            _recheck.StartIn(delay + TimeSpan.FromMilliseconds(50));
        }

        // Un émulateur reconnu après coup : sa fenêtre avait été annoncée sans son titre.
        var isNew = false;
        foreach (var id in _tracking.Emulators)
        {
            isNew |= _knownEmulators.Add(id);
        }

        _knownEmulators.IntersectWith(_tracking.Emulators);
        if (isNew && _desktop.Windows.All.Any(w => _desktop.Windows.TitleOf(w) is null && IsWatched(w)))
        {
            _feed?.AskAgain();
        }
    }

    /// <summary>Le bureau vient d'annoncer cette fenêtre : son programme est peut-être nouveau.</summary>
    private bool IsEmulator(DesktopWindow window)
    {
        var id = _desktop.ProcessOf(window);
        if (id != 0 && !_tracking.Knows(id))
        {
            _tracking.ObserveAll();
        }

        if (!IsWatched(window))
        {
            return false;
        }

        _knownEmulators.Add(_desktop.ProcessOf(window));
        return true;
    }

    private bool IsWatched(DesktopWindow window) => _desktop.ProcessOf(window) is not 0 and var id && _tracking.Emulators.Contains(id);

    private async Task ListenToSessionAsync(WindowSink sink, CancellationToken stop)
    {
        using var bus = new DBusConnection(DBusAddress.Session ?? throw new IOException("Aucune connexion D-Bus dans cette session."));
        await bus.ConnectAsync().ConfigureAwait(false);
        var tray = new Tray(bus, command => _loop.Post(() => OnTray(command)));
        _loop.Post(() => (_session, _tray) = (bus, tray));

        List<Task> tasks = [tray.ShowAsync(stop)];
        if (_environment.Kind is DesktopKind.Plasma or DesktopKind.Gnome)
        {
            bus.AddMethodHandler(new WindowsObject(sink, () => _loop.Post(() => SetFeedState(WindowFeedState.Ready))));
            IWindowFeed feed = _environment.Kind == DesktopKind.Plasma
                ? new KWinFeed(bus, sink, RuntimeFolder.Path, _folder.InstanceId)
                : new GnomeFeed(bus, sink);
            _loop.Post(() => _feed = feed);
            tasks.Add(feed.ListenAsync(stop));
        }

        if (_environment.Kind == DesktopKind.Gnome)
        {
            var idle = new MutterIdle(bus, () => _loop.Post(_desktop.Idle.OnIdle), () => _loop.Post(_desktop.Idle.OnInput));
            tasks.Add(idle.ListenAsync(IdleState.Delay, stop));
        }

        try
        {
            // La perte de la connexion arrête tout; l'échec d'une partie est noté sans gêner les autres.
            var lost = bus.DisconnectedAsync();
            while (tasks.Count > 0)
            {
                var ended = await Task.WhenAny([lost, .. tasks]).ConfigureAwait(false);
                if (ended == lost)
                {
                    throw new IOException("Connexion D-Bus perdue.", await lost.ConfigureAwait(false));
                }

                tasks.Remove(ended);
                if (ended.Exception is { } failure)
                {
                    _log.Write("Bureau", failure.GetBaseException());
                }
            }

            stop.ThrowIfCancellationRequested();
            await Task.WhenAny(lost, Task.Delay(Timeout.Infinite, stop)).ConfigureAwait(false);
        }
        finally
        {
            _loop.Post(() => (_session, _tray) = (null, null));
        }
    }

    private async Task ListenToSystemAsync(CancellationToken stop)
    {
        using var bus = new DBusConnection(DBusAddress.System ?? throw new IOException("Aucune connexion D-Bus au système."));
        await bus.ConnectAsync().ConfigureAwait(false);
        _system = bus;
        var state = new SystemState(
            bus,
            suspended => _loop.Post(() => _tracking.SetPaused(PauseReasons.Suspended, suspended)),
            locked => _loop.Post(() => SetLocked(locked)));
        await state.ListenAsync(stop).ConfigureAwait(false);
    }

    private void SetLocked(bool locked)
    {
        if (_desktop.IsLocked != locked)
        {
            _desktop.IsLocked = locked;
            _tracking.SetPaused(PauseReasons.Locked, locked);
        }
    }

    // Seulement quand personne ne touche au clavier : le reste du temps, la réponse ne changerait rien.
    private void AskInhibition()
    {
        if (_session is not { } bus || !_asksInhibition || _environment.Kind is not (DesktopKind.Plasma or DesktopKind.Gnome))
        {
            return;
        }

        Forget(AskAsync());

        async Task AskAsync()
        {
            try
            {
                var isActive = await DisplayInhibition.IsActiveAsync(bus, _environment.Kind == DesktopKind.Gnome).ConfigureAwait(false);
                _loop.Post(() => _desktop.IsWatching = isActive && _desktop.Idle.IsIdle);
            }
            catch (DBusErrorReplyException)
            {
                // Ce service manque sur cet ordinateur : ne plus le demander.
                _asksInhibition = false;
            }
        }
    }

    private void OnTray(TrayCommand command)
    {
        switch (command)
        {
            case TrayCommand.Open:
                _ui.Show();
                break;
            case TrayCommand.Pause:
                _tracking.TogglePause();
                PrepareNext();
                break;
            case TrayCommand.Quit:
                _loop.Quit();
                break;
        }
    }

    /// <summary>La fenêtre s'en sert pour expliquer ce qu'il reste à faire.</summary>
    private void SetFeedState(WindowFeedState state)
    {
        if (_settings.GetWindowFeedState() != state)
        {
            _settings.SetWindowFeedState(state);
            InstanceSignal.Send(InstanceRole.Ui, _folder.InstanceId, InstanceCommand.DataChanged);
        }
    }

    /// <summary>Relance une écoute interrompue, de moins en moins souvent si elle échoue toujours.</summary>
    private void Keep(string name, Func<CancellationToken, Task> listen)
    {
        _listeners.Add(Task.Run(RunAsync));

        async Task RunAsync()
        {
            var delay = s_firstRetry;
            string? lastError = null;
            while (!_stop.IsCancellationRequested)
            {
                var started = Environment.TickCount64;
                try
                {
                    await listen(_stop.Token).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    if (_stop.IsCancellationRequested)
                    {
                        return;
                    }

                    // Une seule entrée au journal par panne.
                    if (e.Message != lastError)
                    {
                        _log.Write(name, e);
                        lastError = e.Message;
                    }
                }

                var lasted = TimeSpan.FromMilliseconds(Environment.TickCount64 - started);
                delay = lasted > s_lastRetry ? s_firstRetry : delay;
                await Task.Delay(delay, _stop.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                delay = delay * 2 < s_lastRetry ? delay * 2 : s_lastRetry;
            }
        }
    }

    private void Forget(Task task) => _ = task.ContinueWith(
        t => _log.Write("Bureau", t.Exception!.GetBaseException()),
        CancellationToken.None,
        TaskContinuationOptions.OnlyOnFaulted,
        TaskScheduler.Default);
}
