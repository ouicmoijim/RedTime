using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.RemoteDesktop;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace RedTime.Platform.Observation;

/// <summary>Ce que fait l'utilisateur : fenêtre au premier plan, dernière activité, écran verrouillé.</summary>
public static unsafe class UserActivity
{
    private const uint CurrentSession = uint.MaxValue;
    private const int SessionLocked = 0;

    /// <param name="isLoading">Une app du Store s'affiche, et Windows ne dit pas encore laquelle.</param>
    /// <returns>Le processus de la fenêtre au premier plan, ou 0.</returns>
    public static uint GetForegroundProcessId(out bool isLoading)
    {
        isLoading = false;
        var window = PInvoke.GetForegroundWindow();
        if (window.IsNull)
        {
            return 0;
        }

        // Certaines apps du Store sont affichées dans une fenêtre qui appartient à Windows.
        Span<char> name = stackalloc char[64];
        int length;
        fixed (char* text = name)
        {
            length = PInvoke.GetClassName(window, text, name.Length);
        }

        if (name[..length] is "ApplicationFrameWindow")
        {
            fixed (char* child = "Windows.UI.Core.CoreWindow")
            {
                var content = PInvoke.FindWindowEx(window, HWND.Null, child, null);
                isLoading = content.IsNull;
                if (!isLoading)
                {
                    window = content;
                }
            }
        }

        uint processId;
        _ = PInvoke.GetWindowThreadProcessId(window, &processId);
        return processId;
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
