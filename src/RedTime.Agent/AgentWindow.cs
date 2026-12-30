using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RedTime.Core.Tracking;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

/// <summary>
/// Fenêtre invisible de l'agent. Elle reçoit les clics sur l'icône, les messages de l'autre programme
/// et ceux de Windows. Entre deux messages, le processus dort.
/// </summary>
internal sealed unsafe class AgentWindow : IDisposable
{
    private const nuint ScanTimer = 1;
    private const nuint RecheckTimer = 2;

    // Une app du Store finit de s'afficher; un titre vient de changer.
    private const uint LoadingDelayMs = 2_000;
    private const uint TitleDelayMs = 300;

    // Tolérance donnée à Windows pour regrouper ce réveil avec d'autres. Avec elle, deux relevés sont
    // séparés d'au plus 11 secondes : TrackerEngine.HeartbeatInterval en dépend.
    private const uint ScanIntervalMs = 10_000;
    private const uint ScanToleranceMs = 1_000;

    // Un seul agent par processus : Windows rappelle une fonction statique.
    private static AgentWindow? s_current;

    private readonly UiProcess _ui;
    private readonly TrackingService _tracking;
    private readonly SettingsStore _settings;
    private readonly ErrorLog _log;
    private readonly uint _taskbarCreated;
    private readonly HWND _handle;
    private readonly TrayIcon _tray;
    private readonly TrayMenu _menu;
    private readonly HWINEVENTHOOK _foregroundHook;
    private readonly Dictionary<uint, HWINEVENTHOOK> _titleHooks = [];
    private long? _recheckDue;

    public AgentWindow(
        string instanceId, UiProcess ui, TrackingService tracking, SettingsStore settings, ErrorLog log)
    {
        _ui = ui;
        _tracking = tracking;
        _settings = settings;
        _log = log;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        s_current = this;

        _handle = Create(InstanceSignal.WindowName(InstanceRole.Agent, instanceId));
        _menu = new TrayMenu(_handle);
        _tray = new TrayIcon(_handle);
        _tray.Add();

        // Windows prévient l'agent, qui n'a donc pas à surveiller. « Hors contexte » : aucun code n'entre
        // dans les autres programmes.
        _foregroundHook = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            HMODULE.Null,
            &OnForegroundChanged,
            0,
            0,
            PInvoke.WINEVENT_OUTOFCONTEXT);
        PInvoke.WTSRegisterSessionNotification(_handle, PInvoke.NOTIFY_FOR_THIS_SESSION);
        PInvoke.SetCoalescableTimer(_handle, ScanTimer, ScanIntervalMs, null, ScanToleranceMs);
    }

    /// <summary>Copie à remettre en place une fois tout fermé, ou <c>null</c> si RedTime s'arrête pour de bon.</summary>
    public string? RestoreFrom { get; private set; }

    public static void RunMessageLoop()
    {
        MSG message;
        while (PInvoke.GetMessage(&message, HWND.Null, 0, 0) > 0)
        {
            PInvoke.DispatchMessage(&message);
        }
    }

    public void Dispose()
    {
        PInvoke.KillTimer(_handle, ScanTimer);
        PInvoke.WTSUnRegisterSessionNotification(_handle);
        PInvoke.UnhookWinEvent(_foregroundHook);
        WatchTitles([]);
        _tray.Dispose();
        _menu.Dispose();
        s_current = null;
        PInvoke.DestroyWindow(_handle);
    }

    private static HWND Create(string name)
    {
        var module = PInvoke.GetModuleHandle((PCWSTR)null);
        fixed (char* className = "RedTime.Agent")
        fixed (char* windowName = name)
        {
            var definition = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WindowProcedure,
                hInstance = module,
                lpszClassName = className,
            };
            PInvoke.RegisterClassEx(&definition);

            // Fenêtre de premier niveau jamais affichée : une fenêtre « message seulement » ne recevrait
            // ni TaskbarCreated ni l'annonce de fermeture de Windows.
            var handle = PInvoke.CreateWindowEx(
                default, className, windowName, default, 0, 0, 0, 0, HWND.Null, HMENU.Null, module, null);
            return handle.IsNull ? throw new Win32Exception() : handle;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WindowProcedure(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (s_current is { } current && current.Handle(message, wParam, lParam) is { } result)
            {
                return result;
            }
        }
        catch (Exception e)
        {
            // Une exception ne doit jamais traverser le code de Windows.
            s_current?._log.Write($"Message {message:x}", e);
        }

        return PInvoke.DefWindowProc(window, message, wParam, lParam);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnForegroundChanged(
        HWINEVENTHOOK hook, uint eventType, HWND window, int objectId, int childId, uint threadId, uint time)
    {
        try
        {
            s_current?.ObserveForeground();
        }
        catch (Exception e)
        {
            s_current?._log.Write("Changement de fenêtre", e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnNameChanged(
        HWINEVENTHOOK hook, uint eventType, HWND window, int objectId, int childId, uint threadId, uint time)
    {
        // Le même événement sert à tous les textes d'une fenêtre : seul son titre nous intéresse.
        if (objectId == (int)OBJECT_IDENTIFIER.OBJID_WINDOW
            && childId == 0
            && PInvoke.GetAncestor(window, GET_ANCESTOR_FLAGS.GA_ROOT) == window)
        {
            s_current?.CheckAgainIn(TitleDelayMs);
        }
    }

    private void ObserveAll()
    {
        _tracking.ObserveAll();
        PrepareNext();
    }

    private void ObserveForeground()
    {
        var isLoading = _tracking.ObserveForeground();
        PrepareNext();
        if (isLoading)
        {
            CheckAgainIn(LoadingDelayMs);
        }
    }

    private void PrepareNext()
    {
        _tray.SetTip(_tracking.IsPaused ? Strings.PausedTip : Strings.AppName);
        WatchTitles(_tracking.Emulators.ToList());
        if (_tracking.SettlesIn is { } delay)
        {
            CheckAgainIn((uint)Math.Max(0, delay.TotalMilliseconds) + 50);
        }
    }

    // Une seule fois. Si une vérification est déjà prévue plus tôt, elle reste : un titre qui change sans
    // arrêt ne peut pas la repousser.
    private void CheckAgainIn(uint delayMs)
    {
        var due = Environment.TickCount64 + delayMs;
        if (_recheckDue is { } planned && planned <= due)
        {
            return;
        }

        _recheckDue = due;
        PInvoke.SetCoalescableTimer(_handle, RecheckTimer, delayMs, null, Math.Min(delayMs / 3, ScanToleranceMs));
    }

    /// <summary>Demande à Windows de signaler les changements de titre de ces processus, et d'aucun autre.</summary>
    private void WatchTitles(List<uint> processIds)
    {
        foreach (var (processId, hook) in _titleHooks)
        {
            if (!processIds.Contains(processId))
            {
                PInvoke.UnhookWinEvent(hook);
                _titleHooks.Remove(processId);
            }
        }

        foreach (var processId in processIds)
        {
            if (!_titleHooks.ContainsKey(processId))
            {
                _titleHooks.Add(processId, PInvoke.SetWinEventHook(
                    PInvoke.EVENT_OBJECT_NAMECHANGE,
                    PInvoke.EVENT_OBJECT_NAMECHANGE,
                    HMODULE.Null,
                    &OnNameChanged,
                    processId,
                    0,
                    PInvoke.WINEVENT_OUTOFCONTEXT));
            }
        }
    }

    /// <returns><c>null</c> pour laisser Windows traiter le message.</returns>
    private LRESULT? Handle(uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_TIMER when wParam.Value == RecheckTimer:
                PInvoke.KillTimer(_handle, RecheckTimer);
                _recheckDue = null;
                ObserveForeground();
                return default(LRESULT);

            case PInvoke.WM_TIMER:
                ObserveAll();
                return default(LRESULT);

            case PInvoke.WM_POWERBROADCAST when wParam.Value == PInvoke.PBT_APMSUSPEND:
                _tracking.SetPaused(PauseReasons.Suspended, true);
                return new LRESULT(1);

            case PInvoke.WM_POWERBROADCAST when wParam.Value == PInvoke.PBT_APMRESUMEAUTOMATIC:
                _tracking.SetPaused(PauseReasons.Suspended, false);
                return new LRESULT(1);

            case PInvoke.WM_WTSSESSION_CHANGE when wParam.Value == PInvoke.WTS_SESSION_LOCK:
                _tracking.SetPaused(PauseReasons.Locked, true);
                return default(LRESULT);

            case PInvoke.WM_WTSSESSION_CHANGE when wParam.Value == PInvoke.WTS_SESSION_UNLOCK:
                _tracking.SetPaused(PauseReasons.Locked, false);
                return default(LRESULT);

            case TrayIcon.CallbackMessage:
                OnTray((uint)lParam.Value & 0xFFFF, wParam);
                return default(LRESULT);

            case PInvoke.WM_MEASUREITEM:
                _menu.Measure((MEASUREITEMSTRUCT*)lParam.Value);
                return new LRESULT(1);

            case PInvoke.WM_DRAWITEM:
                _menu.Draw((DRAWITEMSTRUCT*)lParam.Value);
                return new LRESULT(1);

            case PInvoke.WM_ENDSESSION when wParam.Value != 0:
                // Windows s'éteint et peut tuer le processus dès le retour de cette fonction : enregistrer ici.
                _tracking.Stop();
                _tray.Dispose();
                PInvoke.PostQuitMessage(0);
                return default(LRESULT);
        }

        if (message == _taskbarCreated)
        {
            // L'Explorateur a redémarré : l'ancienne icône a disparu.
            _tray.Add();
            return default(LRESULT);
        }

        if (InstanceSignal.TryParse(message, out var command))
        {
            OnCommand(command);
            return default(LRESULT);
        }

        return null;
    }

    private void OnTray(uint notification, WPARAM position)
    {
        switch (notification)
        {
            case PInvoke.NIN_SELECT or TrayIcon.KeySelect:
                _ui.Show();
                break;

            case PInvoke.WM_CONTEXTMENU:
                var x = (short)(position.Value & 0xFFFF);
                var y = (short)((position.Value >> 16) & 0xFFFF);
                switch (_menu.Show(x, y, _tracking.IsPaused))
                {
                    case TrayCommand.Open:
                        _ui.Show();
                        break;
                    case TrayCommand.Pause:
                        _tracking.TogglePause();
                        PrepareNext();
                        break;
                    case TrayCommand.Quit:
                        PInvoke.PostQuitMessage(0);
                        break;
                }

                break;
        }
    }

    private void OnCommand(InstanceCommand command)
    {
        switch (command)
        {
            case InstanceCommand.Show:
                _ui.Show();
                break;

            case InstanceCommand.UiClosed when _settings.Get(SettingKeys.TrayHintShown) is null:
                // Une seule fois : fermer la fenêtre n'arrête pas RedTime, il faut le dire.
                _tray.Notify(Strings.StillRunningTitle, Strings.StillRunningText);
                _settings.Set(SettingKeys.TrayHintShown, "1");
                break;

            case InstanceCommand.ConfigChanged:
                _tracking.ReloadConfig();
                PrepareNext();
                break;

            case InstanceCommand.Restore when _settings.GetRestoreFrom() is { } name:
                _settings.SetRestoreFrom(null);
                RestoreFrom = name;
                PInvoke.PostQuitMessage(0);
                break;

            case InstanceCommand.Quit:
                PInvoke.PostQuitMessage(0);
                break;
        }
    }
}
