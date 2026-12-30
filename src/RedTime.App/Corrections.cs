using System.Windows;
using RedTime.App.Dialogs;
using RedTime.App.Pages;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>Changements faits par l'utilisateur, et le message qui permet d'annuler le dernier.</summary>
public sealed class Corrections(AppServices services) : ObservableModel
{
    private Action? _undo;

    public string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    public bool CanUndo => _undo is not null;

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

    /// <summary>« Ignorer », ou touche L. Le temps de l'app est gardé, donc rien n'est à confirmer.</summary>
    public void Ignore(long appId)
    {
        if (services.Apps.ChoiceOf(appId) is not { } before)
        {
            return;
        }

        if (before.Status == AppStatus.Ignored)
        {
            Tell(Format.Text(Strings.IgnoreAlready, before.Name));
            return;
        }

        services.Apps.Ignore(appId);
        Done(Format.Text(Strings.IgnoreDone, before.Name), before);
    }

    /// <summary>« Compter de nouveau », ou touche K.</summary>
    public void Keep(long appId)
    {
        if (services.Apps.ChoiceOf(appId) is not { } before)
        {
            return;
        }

        if (before.Status == AppStatus.Tracked)
        {
            Tell(Format.Text(Strings.KeepAlready, before.Name));
            return;
        }

        services.Apps.BringBack(appId);
        Done(Format.Text(Strings.KeepDone, before.Name), before);
    }

    /// <summary>Ouvre « Ajouter du temps ».</summary>
    /// <param name="appId">App déjà choisie, ou <c>null</c>.</param>
    /// <param name="day">Jour proposé, ou <c>null</c>.</param>
    public void AddTime(long? appId = null, DateOnly? day = null)
    {
        if (AddTimeDialog.Ask(services, appId, day) is { } time)
        {
            services.Entries.Add(time);
            var added = services.Entries.List(time.AppId)[0];
            Show(Format.Text(Strings.AddedDone, DurationText.Compact(TimeSpan.FromSeconds(time.Seconds))), () => services.Entries.Delete(added.Id));
            services.NotifyConfigChanged();
        }
    }

    public void Edit(ManualEntry entry)
    {
        if (AddTimeDialog.Ask(services, entry.Time.AppId, null, entry) is { } time)
        {
            services.Entries.Change(entry.Id, time);
            Show(Strings.AddedChanged, () => services.Entries.Restore(entry));
            services.NotifyConfigChanged();
        }
    }

    public void Delete(ManualEntry entry)
    {
        services.Entries.Delete(entry.Id);
        Show(Strings.AddedDeleted, () => services.Entries.Restore(entry));
        services.NotifyChanged();
    }

    public void ImportSteam()
    {
        if (SteamDialog.Ask(services) is { Count: > 0 } lines)
        {
            var backup = services.Steam.Apply(lines);
            Show(
                Format.Text(lines.Count == 1 ? Strings.SteamDoneOne : Strings.SteamDoneMany, lines.Count),
                () => services.Steam.Undo(backup));
            services.NotifyConfigChanged();
        }
    }

    public void Undo()
    {
        if (_undo is { } undo)
        {
            undo();
            Dismiss();

            // L'agent peut avoir à reprendre une app, ou à remettre une session à sa place.
            services.NotifyConfigChanged();
        }
    }

    public void Dismiss() => Show(string.Empty, null);

    public void Tell(string message) => Show(message, null);

    private void Done(string message, AppChoice before)
    {
        Show(message, () => services.Apps.Undo(before));
        services.NotifyConfigChanged();
    }

    private void Finish(SessionBackup? backup, string message)
    {
        Show(backup is null ? Strings.SessionLocked : message, backup is null ? null : () => services.SessionEditor.Restore(backup));
        services.NotifyChanged();
    }

    private void Show(string message, Action? undo)
    {
        (Message, _undo) = (message, undo);
        NotifyAll();
    }
}
