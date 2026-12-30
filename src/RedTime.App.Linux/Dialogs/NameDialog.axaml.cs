using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia;
using RedTime.Core.Apps;

namespace RedTime.App.Dialogs;

/// <summary>Demande un nom.</summary>
public partial class NameDialog : DialogWindow
{
    private readonly Func<string, string?>? _accept;

    private NameDialog(string title, string label, string name, string action, Func<string, string?>? accept)
    {
        _accept = accept;
        InitializeComponent();
        Title = title;
        Label.Text = label;
        AutomationProperties.SetName(Value, label);
        Value.Text = name;
        Ok.Content = action;
        OnChanged(this, null);
        Loaded += (_, _) =>
        {
            Value.Focus();
            Value.SelectAll();
        };
    }

    private string Clean => AppName.Clean(Value.Text ?? string.Empty);

    /// <param name="accept">Enregistre le nom, et rend la raison si c'est impossible : l'utilisateur en choisit alors un autre.</param>
    /// <returns><c>null</c> si l'utilisateur a annulé.</returns>
    public static string? Ask(string title, string label, string name, string action, Func<string, string?>? accept = null)
    {
        var dialog = new NameDialog(title, label, name, action, accept);
        return dialog.Ask() ? dialog.Clean : null;
    }

    private void OnChanged(object? sender, TextChangedEventArgs? e)
    {
        Problem.Text = string.Empty;
        Problem.IsVisible = false;
        Ok.IsEnabled = Clean.Length > 0;
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        if (_accept?.Invoke(Clean) is { } problem)
        {
            Problem.Text = problem;
            Problem.IsVisible = true;
            Value.Focus();
            return;
        }

        DialogResult = true;
    }
}
