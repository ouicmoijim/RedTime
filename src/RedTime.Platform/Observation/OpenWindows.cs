using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Platform.Observation;

public sealed record OpenWindow(uint ProcessId, string Title);

/// <summary>
/// Titres des fenêtres visibles. Un titre peut contenir un nom de document : l'agent ne lit que ceux
/// des émulateurs, et rien n'est jamais enregistré à part le nom du jeu.
/// </summary>
public static unsafe class OpenWindows
{
    private const string StoreFrame = "ApplicationFrameWindow";
    private const string StoreContent = "Windows.UI.Core.CoreWindow";
    private const string FileFolder = "CabinetWClass";

    // Valeur de DWMWA_CLOAKED : cachée par Windows, donc sur un autre bureau, ou en veille pour une app du Store.
    private const uint CloakedByShell = 2;

    [ThreadStatic]
    private static Search? s_search;

    [ThreadStatic]
    private static HashSet<uint>? s_owners;

    /// <summary>
    /// Fenêtres principales d'un émulateur. Un message ou une boîte de dialogue appartient à une autre
    /// fenêtre : son titre ne doit pas passer pour un nom de jeu.
    /// </summary>
    public static IReadOnlyList<string> TitlesOf(uint processId) =>
        Find(processId).ConvertAll(w => w.Title);

    /// <summary>Toutes les fenêtres, pour que l'utilisateur montre celle de son émulateur.</summary>
    public static IReadOnlyList<OpenWindow> All() => Find(null);

    /// <summary>Ajoute les processus qui ont une fenêtre d'app. Aucun titre n'est lu.</summary>
    internal static void AddOwners(HashSet<uint> processIds)
    {
        s_owners = processIds;
        PInvoke.EnumWindows(&VisitOwner, default);
        s_owners = null;
    }

    /// <param name="isLoading">Une app du Store s'affiche, et Windows ne dit pas encore laquelle.</param>
    /// <returns>Le processus de l'app qui montre cette fenêtre, ou 0 pour le bureau de Windows.</returns>
    internal static uint OwnerOf(HWND window, out bool isLoading)
    {
        isLoading = false;
        Span<char> buffer = stackalloc char[64];
        var name = ClassOf(window, buffer);

        // Certaines apps du Store sont affichées dans une fenêtre qui appartient à Windows.
        if (name is StoreFrame)
        {
            fixed (char* child = StoreContent)
            {
                var content = PInvoke.FindWindowEx(window, HWND.Null, child, null);
                isLoading = content.IsNull;
                if (!isLoading)
                {
                    window = content;
                }
            }
        }

        var owner = ProcessOf(window);

        // Le bureau, la barre des tâches et les menus de Windows appartiennent aussi à l'Explorateur.
        return name is not FileFolder && owner == ProcessOf(PInvoke.GetShellWindow()) ? 0 : owner;
    }

    private static uint ProcessOf(HWND window)
    {
        uint processId = 0;
        _ = PInvoke.GetWindowThreadProcessId(window, &processId);
        return processId;
    }

    private static ReadOnlySpan<char> ClassOf(HWND window, Span<char> buffer)
    {
        fixed (char* text = buffer)
        {
            return buffer[..PInvoke.GetClassName(window, text, buffer.Length)];
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL VisitOwner(HWND window, LPARAM parameter)
    {
        if (IsAppWindow(window) && OwnerOf(window, out var isLoading) is not 0 and var owner && !isLoading)
        {
            s_owners!.Add(owner);
        }

        return true;
    }

    // À peu près la règle de Windows pour sa barre des tâches.
    private static bool IsAppWindow(HWND window)
    {
        if (!PInvoke.IsWindowVisible(window))
        {
            return false;
        }

        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var isHelper = (style & (WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE)) != 0
            || !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull;
        RECT place;
        if ((isHelper && (style & WINDOW_EX_STYLE.WS_EX_APPWINDOW) == 0)
            || !PInvoke.GetWindowRect(window, &place) || place.right <= place.left || place.bottom <= place.top)
        {
            return false;
        }

        Span<char> buffer = stackalloc char[64];
        var name = ClassOf(window, buffer);
        uint cloaked = 0;
        _ = PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint));

        // Seule, la fenêtre intérieure d'une app du Store est celle d'une app en veille, ou un menu de Windows.
        return name is not StoreContent && (cloaked == 0 || (cloaked == CloakedByShell && name is not StoreFrame));
    }

    private static List<OpenWindow> Find(uint? processId)
    {
        var search = new Search(processId, []);
        s_search = search;
        PInvoke.EnumWindows(&Visit, default);
        s_search = null;
        return search.Found;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL Visit(HWND window, LPARAM parameter)
    {
        var search = s_search!;
        uint processId;
        _ = PInvoke.GetWindowThreadProcessId(window, &processId);
        if ((search.ProcessId is { } wanted && (wanted != processId || !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull))
            || !PInvoke.IsWindowVisible(window))
        {
            return true;
        }

        // Entre deux programmes, Windows donne la copie du titre qu'il garde : l'autre n'est pas sollicité.
        Span<char> buffer = stackalloc char[512];
        int length;
        fixed (char* text = buffer)
        {
            length = PInvoke.GetWindowText(window, text, buffer.Length);
        }

        if (length > 0)
        {
            search.Found.Add(new OpenWindow(processId, new string(buffer[..length])));
        }

        return true;
    }

    private sealed record Search(uint? ProcessId, List<OpenWindow> Found);
}
