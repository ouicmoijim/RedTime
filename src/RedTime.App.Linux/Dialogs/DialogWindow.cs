using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace RedTime.App.Dialogs;

/// <summary>Petite fenêtre posée devant la principale, aux mêmes couleurs.</summary>
public class DialogWindow : Window
{
    private bool _isAccepted;

    public DialogWindow()
    {
        ShowInTaskbar = false;
        CanResize = false;
        CanMinimize = false;
        SizeToContent = SizeToContent.Height;
        Width = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    protected override Type StyleKeyOverride => typeof(Window);

    /// <summary>« Oui » ferme la fenêtre.</summary>
    protected bool DialogResult
    {
        set
        {
            _isAccepted = value;
            Close();
        }
    }

    /// <summary>Montre la question et attend la réponse, sans figer la fenêtre derrière.</summary>
    /// <returns>Faux si l'utilisateur a annulé.</returns>
    public bool Ask()
    {
        if (Shell.Main is not { } owner)
        {
            return false;
        }

        var frame = new DispatcherFrame();
        Closed += (_, _) => frame.Continue = false;
        _ = ShowDialog(owner);
        Dispatcher.UIThread.PushFrame(frame);
        return _isAccepted;
    }

    protected void OnCancel(object? sender, RoutedEventArgs e) => Close();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e is { Handled: false, Key: Key.Escape })
        {
            Close();
        }
    }
}
