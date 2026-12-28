using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace RedTime.App.Dialogs;

/// <summary>Petite fenêtre posée devant la principale, aux mêmes couleurs.</summary>
public class DialogWindow : Window
{
    public DialogWindow()
    {
        Background = (Brush)FindResource("Black");
        Foreground = (Brush)FindResource("Text");
        FontFamily = (FontFamily)FindResource("TextFont");
        FontSize = 15;
        UseLayoutRounding = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBar.Paint(new WindowInteropHelper(this).Handle);
    }
}
