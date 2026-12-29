using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

internal enum TrayCommand
{
    None = 0,
    Open = 1,
    Quit = 2,
    Pause = 3,
}

/// <summary>
/// Menu de l'icône, dessiné aux couleurs de RedTime. Il n'existe que le temps d'être affiché.
/// </summary>
internal sealed unsafe class TrayMenu : IDisposable
{
    // Mêmes couleurs que Theme/Palette.xaml, au format 0xBBGGRR de Windows.
    private const uint Surface = 0x07070C;
    private const uint Red = 0x161680;
    private const uint Text = 0xEEEEF6;
    private const uint Line = 0x1A1A2B;

    private const int SeparatorId = 100;

    private readonly HWND _owner;
    private readonly HBRUSH _surface = PInvoke.CreateSolidBrush(new COLORREF(Surface));
    private readonly HBRUSH _red = PInvoke.CreateSolidBrush(new COLORREF(Red));
    private readonly HBRUSH _line = PInvoke.CreateSolidBrush(new COLORREF(Line));

    private HFONT _font;
    private uint _dpi = 96;
    private bool _isPaused;

    public TrayMenu(HWND owner) => _owner = owner;

    public TrayCommand Show(int x, int y, bool isPaused)
    {
        _isPaused = isPaused;
        _dpi = PInvoke.GetDpiForWindow(_owner);
        _font = CreateMenuFont(_dpi);
        var menu = PInvoke.CreatePopupMenu();
        try
        {
            Append(menu, (int)TrayCommand.Open);
            Append(menu, (int)TrayCommand.Pause);
            Append(menu, SeparatorId);
            Append(menu, (int)TrayCommand.Quit);
            PInvoke.SetMenuDefaultItem(menu, (uint)TrayCommand.Open, 0);

            var info = new MENUINFO
            {
                cbSize = (uint)sizeof(MENUINFO),
                fMask = MENUINFO_MASK.MIM_BACKGROUND | MENUINFO_MASK.MIM_STYLE,
                dwStyle = MENUINFO_STYLE.MNS_NOCHECK,
                hbrBack = _surface,
            };
            PInvoke.SetMenuInfo(menu, &info);

            // Sans ces deux appels autour du menu, il resterait affiché après un clic ailleurs.
            PInvoke.SetForegroundWindow(_owner);
            var command = PInvoke.TrackPopupMenuEx(
                menu,
                (uint)(TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD | TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON | TRACK_POPUP_MENU_FLAGS.TPM_BOTTOMALIGN),
                x,
                y,
                _owner,
                null);
            PInvoke.PostMessage(_owner, PInvoke.WM_NULL, default, default);
            return (TrayCommand)command.Value;
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
            PInvoke.DeleteObject(_font);
            _font = default;
        }
    }

    public void Measure(MEASUREITEMSTRUCT* item)
    {
        if (item->itemID == SeparatorId)
        {
            item->itemHeight = (uint)Scale(9);
            return;
        }

        var dc = PInvoke.GetDC(_owner);
        var previous = PInvoke.SelectObject(dc, _font);
        var bounds = default(RECT);
        DrawLabel(dc, item->itemID, &bounds, DRAW_TEXT_FORMAT.DT_CALCRECT);
        PInvoke.SelectObject(dc, previous);
        _ = PInvoke.ReleaseDC(_owner, dc);

        item->itemWidth = (uint)(bounds.right - bounds.left + Scale(56));
        item->itemHeight = (uint)Scale(34);
    }

    public void Draw(DRAWITEMSTRUCT* item)
    {
        var bounds = item->rcItem;
        _ = PInvoke.FillRect(item->hDC, &bounds, _surface);

        if (item->itemID == SeparatorId)
        {
            var middle = (bounds.top + bounds.bottom) / 2;
            bounds.top = middle;
            bounds.bottom = middle + Math.Max(1, Scale(1));
            _ = PInvoke.FillRect(item->hDC, &bounds, _line);
            return;
        }

        if ((item->itemState & ODS_FLAGS.ODS_SELECTED) != 0)
        {
            _ = PInvoke.FillRect(item->hDC, &bounds, _red);
        }

        bounds.left += Scale(18);
        var previous = PInvoke.SelectObject(item->hDC, _font);
        _ = PInvoke.SetBkMode(item->hDC, BACKGROUND_MODE.TRANSPARENT);
        PInvoke.SetTextColor(item->hDC, new COLORREF(Text));
        DrawLabel(item->hDC, item->itemID, &bounds, default);
        PInvoke.SelectObject(item->hDC, previous);
    }

    public void Dispose()
    {
        PInvoke.DeleteObject(_surface);
        PInvoke.DeleteObject(_red);
        PInvoke.DeleteObject(_line);
    }

    private void Append(HMENU menu, int id)
    {
        // Draw affiche le texte; le menu le garde aussi pour les lecteurs d'écran.
        fixed (char* text = Label((uint)id))
        {
            var item = new MENUITEMINFOW
            {
                cbSize = (uint)sizeof(MENUITEMINFOW),
                fMask = MENU_ITEM_MASK.MIIM_ID | MENU_ITEM_MASK.MIIM_FTYPE | MENU_ITEM_MASK.MIIM_STRING | MENU_ITEM_MASK.MIIM_STATE,
                fType = MENU_ITEM_TYPE.MFT_OWNERDRAW | (id == SeparatorId ? MENU_ITEM_TYPE.MFT_SEPARATOR : default),
                wID = (uint)id,
                dwTypeData = text,
            };
            PInvoke.InsertMenuItem(menu, uint.MaxValue, true, &item);
        }
    }

    private string Label(uint id) => (TrayCommand)id switch
    {
        TrayCommand.Open => Strings.MenuOpen,
        TrayCommand.Pause => _isPaused ? Strings.MenuResume : Strings.MenuPause,
        TrayCommand.Quit => Strings.MenuQuit,
        _ => string.Empty,
    };

    private void DrawLabel(HDC dc, uint id, RECT* bounds, DRAW_TEXT_FORMAT extra)
    {
        var label = Label(id);
        fixed (char* text = label)
        {
            _ = PInvoke.DrawText(
                dc, text, label.Length, bounds, DRAW_TEXT_FORMAT.DT_SINGLELINE | DRAW_TEXT_FORMAT.DT_VCENTER | extra);
        }
    }

    private static HFONT CreateMenuFont(uint dpi)
    {
        var metrics = new NONCLIENTMETRICSW { cbSize = (uint)sizeof(NONCLIENTMETRICSW) };
        PInvoke.SystemParametersInfoForDpi(
            (uint)SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETNONCLIENTMETRICS, metrics.cbSize, &metrics, 0, dpi);
        return PInvoke.CreateFontIndirect(&metrics.lfMenuFont);
    }

    private int Scale(int value) => (int)(value * _dpi / 96);
}
