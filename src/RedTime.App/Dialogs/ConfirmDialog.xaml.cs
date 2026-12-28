using System.Windows;

namespace RedTime.App.Dialogs;

/// <summary>Une question avant un geste sans retour, ou un simple message.</summary>
public partial class ConfirmDialog : DialogWindow
{
    private ConfirmDialog(string question, string text, string action, bool canCancel)
    {
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        Question.Text = question;
        Text.Text = text;
        Yes.Content = action;
        No.Visibility = canCancel ? Visibility.Visible : Visibility.Collapsed;

        // Entrée ne doit pas effacer par réflexe : le focus est sur le choix sans danger.
        Loaded += (_, _) => (canCancel ? No : Yes).Focus();
    }

    public static bool Ask(string question, string text, string action) =>
        new ConfirmDialog(question, text, action, canCancel: true).ShowDialog() == true;

    public static void Tell(string title, string text) =>
        new ConfirmDialog(title, text, Strings.Close, canCancel: false).ShowDialog();

    private void OnYes(object sender, RoutedEventArgs e) => DialogResult = true;
}
