using System.IO;
using System.Windows;
using RedTime.App.Pages;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App;

/// <summary>
/// Mises à jour de RedTime. Rien n'est demandé à GitHub sans un geste de l'utilisateur : un clic, ou le réglage
/// qui autorise la vérification à l'ouverture.
/// </summary>
public sealed class Updates(AppServices services) : ObservableModel
{
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromHours(20);

    private readonly ErrorLog _log = new(services.Folder.LogDirectory, "fenetre");
    private UpdateClient? _client;
    private string? _found;
    private bool _isBusy;

    /// <summary>
    /// Une copie compilée à la main n'a pas ce programme, placé par l'installateur au-dessus du dossier de RedTime.
    /// </summary>
    public bool CanUpdate { get; } =
        File.Exists(Path.Combine(Path.GetDirectoryName(Program.AgentPath)!, "..", "Update.exe"));

    public bool CannotUpdate => !CanUpdate;

    public bool IsIdle => !_isBusy;

    public string State { get; private set; } = string.Empty;

    public bool HasState => State.Length > 0;

    public string Action => _found is null ? Strings.UpdateCheck : Strings.UpdateInstall;

    /// <summary>La fenêtre se ferme pour laisser la place à la nouvelle version.</summary>
    public bool IsApplying { get; private set; }

    /// <summary>Désactivé tant que l'utilisateur ne l'a pas demandé.</summary>
    public bool ChecksOnOpen
    {
        get => services.Settings.GetChecksUpdates();
        set
        {
            services.Settings.SetChecksUpdates(value);
            NotifyAll();
        }
    }

    /// <summary>À l'ouverture de la fenêtre, au plus une fois par jour, et sans déranger si tout est à jour.</summary>
    public async Task CheckOnOpenAsync()
    {
        var now = DateTimeOffset.UtcNow;
        if (!CanUpdate || !ChecksOnOpen || now - services.Settings.GetLastUpdateCheck() < s_checkInterval)
        {
            return;
        }

        await CheckAsync();
        if (_found is not null)
        {
            services.Corrections.Tell(Format.Text(Strings.UpdateFoundOnOpen, State));
        }
    }

    /// <summary>Le bouton des réglages : cherche, puis installe ce qui a été trouvé.</summary>
    public Task RunAsync() => _found is null ? CheckAsync() : InstallAsync();

    private Task CheckAsync() => TryAsync(Strings.UpdateChecking, Strings.UpdateCheckFailed, async () =>
    {
        _client ??= new UpdateClient();
        _found = await _client.FindAsync();
        services.Settings.SetLastUpdateCheck(DateTimeOffset.UtcNow);
        return _found is null ? Strings.UpdateNone : Format.Text(Strings.UpdateFound, _found);
    });

    private Task InstallAsync() => TryAsync(Format.Text(Strings.UpdateDownloading, 0), Strings.UpdateFailed, async () =>
    {
        var dispatcher = Application.Current.Dispatcher;
        await _client!.DownloadAsync(percent =>
            dispatcher.BeginInvoke(() => Show(Format.Text(Strings.UpdateDownloading, percent))));

        _client.ApplyAfterExit(services.Folder.IsDefault ? [] : [LaunchOptions.DataDirFlag, services.Folder.Path]);

        // L'agent enregistre ses sessions et se termine de lui-même : le programme de mise à jour n'a rien à forcer.
        IsApplying = true;
        InstanceSignal.Send(InstanceRole.Agent, services.Folder.InstanceId, InstanceCommand.Quit);
        Application.Current.Shutdown();
        return Strings.UpdateRestarting;
    });

    private async Task TryAsync(string start, string failure, Func<Task<string>> action)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        Show(start);
        var result = failure;
        try
        {
            result = await action();
        }
        catch (Exception e)
        {
            // Pas de réseau, réponse illisible, disque plein : RedTime continue avec la version actuelle.
            _log.Write("Mise à jour", e);
        }

        _isBusy = false;
        Show(result);
    }

    private void Show(string state)
    {
        State = state;
        NotifyAll();
    }
}
