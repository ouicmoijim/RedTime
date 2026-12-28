using System.Windows;
using RedTime.App.Dialogs;
using RedTime.App.Pages;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>Corrections faites par l'utilisateur, et le message qui permet d'annuler la dernière.</summary>
public sealed class SessionCorrections(AppServices services) : ObservableModel
{
    private SessionBackup? _backup;

    public string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    public bool CanUndo => _backup is not null;

    public void Edit(SessionGroup group)
    {
        var dialog = new SessionDialog(group) { Owner = Application.Current.MainWindow };
        if (dialog.ShowDialog() == true)
        {
            Finish(services.SessionEditor.ChangeTimes(group.Sessions, dialog.Range), Strings.SessionChanged);
        }
    }

    public void Delete(SessionGroup group) => Finish(services.SessionEditor.Delete(group.Sessions), Strings.SessionDeleted);

    /// <summary>La longue session est juste : ne plus la signaler.</summary>
    public void Confirm(SessionGroup group)
    {
        services.SessionEditor.Confirm(group.Sessions);
        services.NotifyChanged();
    }

    public void Undo()
    {
        if (_backup is { } backup)
        {
            services.SessionEditor.Restore(backup);
            Dismiss();

            // L'app a pu être fusionnée ou ignorée entre-temps : l'agent remet la session à sa place.
            services.NotifyConfigChanged();
        }
    }

    public void Dismiss() => Show(string.Empty, null);

    private void Finish(SessionBackup? backup, string message)
    {
        Show(backup is null ? Strings.SessionLocked : message, backup);
        services.NotifyChanged();
    }

    private void Show(string message, SessionBackup? backup)
    {
        (Message, _backup) = (message, backup);
        NotifyAll();
    }
}
