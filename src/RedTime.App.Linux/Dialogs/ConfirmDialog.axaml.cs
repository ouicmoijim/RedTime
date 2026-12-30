using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;

namespace RedTime.App.Dialogs;

/// <summary>Une question avant un geste sans retour, ou un simple message.</summary>
public partial class ConfirmDialog : DialogWindow
{
    private ConfirmDialog(string question, string text, string action, bool canCancel)
    {
        InitializeComponent();
        Question.Text = question;
        Details.Text = text;
        Yes.Content = action;
        No.IsVisible = canCancel;

        // Entrée ne doit pas effacer par réflexe : le focus est sur le choix sans danger.
        Loaded += (_, _) => (canCancel ? No : Yes).Focus();
    }

    public static bool Ask(string question, string text, string action) =>
        new ConfirmDialog(question, text, action, canCancel: true).Ask();

    public static void Tell(string title, string text) =>
        new ConfirmDialog(title, text, Strings.Close, canCancel: false).Ask();

    private void OnYes(object? sender, RoutedEventArgs e) => DialogResult = true;
}
