using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

/// <summary>Icône près de l'horloge.</summary>
internal sealed unsafe class TrayIcon(HWND owner) : IDisposable
{
    /// <summary>Message envoyé à la fenêtre pour chaque action sur l'icône.</summary>
    public const uint CallbackMessage = PInvoke.WM_APP + 100;

    /// <summary>Icône choisie au clavier. Dans shellapi.h : <c>NIN_SELECT | NINF_KEY</c>.</summary>
    public const uint KeySelect = PInvoke.NIN_SELECT | 1;

    // Numéro donné par .NET à l'icône principale d'un programme.
    private const int ApplicationIconId = 32512;

    private HICON _icon;
    private string _tip = Strings.AppName;

    public void Add()
    {
        if (_icon.IsNull)
        {
            HICON icon;
            PInvoke.LoadIconMetric(
                PInvoke.GetModuleHandle((PCWSTR)null), (PCWSTR)(char*)ApplicationIconId, _LI_METRIC.LIM_SMALL, &icon);
            _icon = icon;
        }

        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON
            | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        Copy(_tip, data.szTip.AsSpan());
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, &data);

        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, &data);
    }

    /// <summary>Texte montré quand la souris passe sur l'icône.</summary>
    public void SetTip(string tip)
    {
        if (tip == _tip)
        {
            return;
        }

        _tip = tip;
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP;
        Copy(tip, data.szTip.AsSpan());
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
    }

    public void Notify(string title, string text)
    {
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_INFO;
        data.dwInfoFlags = NOTIFY_ICON_INFOTIP_FLAGS.NIIF_USER | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_NOSOUND;
        Copy(title, data.szInfoTitle.AsSpan());
        Copy(text, data.szInfo.AsSpan());
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
    }

    public void Dispose()
    {
        if (_icon.IsNull)
        {
            return;
        }

        var data = Describe();
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, &data);
        PInvoke.DestroyIcon(_icon);
        _icon = default;
    }

    private NOTIFYICONDATAW Describe() => new()
    {
        cbSize = (uint)sizeof(NOTIFYICONDATAW),
        hWnd = owner,
        uID = 1,
    };

    // Le dernier caractère reste à zéro : Windows attend une chaîne terminée.
    private static void Copy(string text, Span<char> destination) =>
        text.AsSpan(0, Math.Min(text.Length, destination.Length - 1)).CopyTo(destination);
}
