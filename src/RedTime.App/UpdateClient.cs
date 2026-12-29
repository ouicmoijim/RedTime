using System.IO;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace RedTime.App;

/// <summary>
/// Seule classe à se servir de Velopack. Sa bibliothèque n'est donc chargée que si l'utilisateur cherche une
/// mise à jour.
/// </summary>
internal sealed class UpdateClient
{
    private const string Repository = "https://github.com/ouicmoijim/RedTime";

    // Pour essayer une mise à jour sans rien publier : un dossier rempli par build/package.ps1.
    private const string SourceVariable = "REDTIME_UPDATE_SOURCE";

    private readonly UpdateManager _manager;
    private UpdateInfo? _update;

    public UpdateClient()
    {
        var folder = Environment.GetEnvironmentVariable(SourceVariable);
        IUpdateSource source = string.IsNullOrWhiteSpace(folder)
            ? new GithubSource(Repository, accessToken: null, prerelease: false)
            : new SimpleFileSource(new DirectoryInfo(folder));
        _manager = new UpdateManager(source, null, VelopackLocator.CreateDefaultForPlatform());
    }

    /// <returns>La nouvelle version, ou <c>null</c> si celle-ci est la dernière.</returns>
    public async Task<string?> FindAsync()
    {
        _update = await _manager.CheckForUpdatesAsync();
        return _update?.TargetFullRelease.Version.ToString();
    }

    public Task DownloadAsync(Action<int> progress) => _manager.DownloadUpdatesAsync(_update!, progress);

    /// <summary>
    /// Lance le programme de mise à jour, qui attend la fin de cette fenêtre, remplace RedTime, puis le rouvre.
    /// </summary>
    public void ApplyAfterExit(string[] restartArguments) =>
        _manager.WaitExitThenApplyUpdates(_update!.TargetFullRelease, silent: false, restart: true, restartArguments);
}
