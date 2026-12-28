using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace RedTime.Platform.Observation;

public sealed record OpenWindow(uint ProcessId, string Title);

/// <summary>
/// Titres des fenêtres visibles. Un titre peut contenir un nom de document : l'agent ne lit que ceux
/// des émulateurs, et rien n'est jamais enregistré à part le nom du jeu.
/// </summary>
public static unsafe class OpenWindows
{
    [ThreadStatic]
    private static Search? s_search;

    public static IReadOnlyList<string> TitlesOf(uint processId) =>
        Find(processId).ConvertAll(w => w.Title);

    /// <summary>Toutes les fenêtres, pour que l'utilisateur montre celle de son émulateur.</summary>
    public static IReadOnlyList<OpenWindow> All() => Find(null);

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
        uint owner;
        _ = PInvoke.GetWindowThreadProcessId(window, &owner);
        if ((search.ProcessId is { } wanted && wanted != owner) || !PInvoke.IsWindowVisible(window))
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
            search.Found.Add(new OpenWindow(owner, new string(buffer[..length])));
        }

        return true;
    }

    private sealed record Search(uint? ProcessId, List<OpenWindow> Found);
}
