using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;
using Windows.Win32.System.RemoteDesktop;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RedTime.Platform.Observation;

/// <summary>Ce que fait l'utilisateur : fenêtre au premier plan, dernière activité, écran verrouillé.</summary>
public static unsafe class UserActivity
{
    private const uint CurrentSession = uint.MaxValue;
    private const int SessionLocked = 0;

    /// <param name="isLoading">Une app du Store s'affiche, et Windows ne dit pas encore laquelle.</param>
    /// <returns>Le processus de la fenêtre au premier plan, ou 0 s'il n'y en a pas ou si c'est le bureau.</returns>
    public static uint GetForegroundProcessId(out bool isLoading)
    {
        isLoading = false;
        var window = PInvoke.GetForegroundWindow();
        return window.IsNull ? 0 : OpenWindows.OwnerOf(window, out isLoading);
    }

    /// <summary>Temps écoulé depuis le dernier geste au clavier ou à la souris. Les manettes ne comptent pas.</summary>
    public static TimeSpan GetIdleTime()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
        if (!PInvoke.GetLastInputInfo(&info))
        {
            return TimeSpan.Zero;
        }

        // Compteur sur 32 bits, qui repart à zéro tous les 49 jours : la soustraction reste juste.
        var elapsed = unchecked((int)((uint)Environment.TickCount - info.dwTime));
        return TimeSpan.FromMilliseconds(Math.Max(0, elapsed));
    }

    /// <summary>
    /// Une app demande à Windows de garder l'écran allumé, comme un lecteur vidéo ou un appel. Windows dit
    /// qu'il y en a une, sans dire laquelle.
    /// </summary>
    public static bool IsDisplayRequired()
    {
        EXECUTION_STATE state;
        var status = PInvoke.CallNtPowerInformation(
            POWER_INFORMATION_LEVEL.SystemExecutionState, null, 0, &state, sizeof(EXECUTION_STATE));
        return status == 0 && state.HasFlag(EXECUTION_STATE.ES_DISPLAY_REQUIRED);
    }

    public static bool IsSessionLocked()
    {
        PWSTR buffer;
        uint size;
        if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, CurrentSession, WTS_INFO_CLASS.WTSSessionInfoEx, &buffer, &size))
        {
            return false;
        }

        try
        {
            var info = (WTSINFOEXW*)buffer.Value;
            return info->Level == 1 && info->Data.WTSInfoExLevel1.SessionFlags == SessionLocked;
        }
        finally
        {
            PInvoke.WTSFreeMemory(buffer.Value);
        }
    }
}
