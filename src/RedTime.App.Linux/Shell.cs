using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace RedTime.App;

/// <summary>Ce que les pages demandent au bureau.</summary>
internal static class Shell
{
    /// <summary>Quelques textes nomment Windows, ou en dépendent.</summary>
    public const bool IsLinux = true;

    public static MainWindow? Main { get; set; }

    /// <summary>Demande où enregistrer un fichier.</summary>
    /// <param name="folder">Dossier proposé, ou <c>null</c>.</param>
    /// <returns><c>null</c> si l'utilisateur change d'avis.</returns>
    public static string? AskSavePath(string name, FileKind[] kinds, string? folder = null) => Main is not { } window ? null : Wait(async () =>
    {
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = name,
            DefaultExtension = kinds[0].Extension,
            FileTypeChoices = [.. kinds.Select(k => new FilePickerFileType(k.Title) { Patterns = [$"*.{k.Extension}"] })],
            SuggestedStartLocation = string.IsNullOrEmpty(folder) ? null : await window.StorageProvider.TryGetFolderFromPathAsync(folder),
        });

        // Certains bureaux ne complètent pas le nom écrit par l'utilisateur.
        return file?.TryGetLocalPath() is not { } path ? null
            : kinds.Any(k => path.EndsWith($".{k.Extension}", StringComparison.OrdinalIgnoreCase)) ? path
            : $"{path}.{kinds[0].Extension}";
    });

    /// <summary>Demande une image à l'utilisateur.</summary>
    public static string? AskImage(string title, string kind) => Main is not { } window ? null : Wait(async () =>
    {
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [new FilePickerFileType(kind) { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.ico", "*.webp"] }],
        });
        return files is [var file, ..] ? file.TryGetLocalPath() : null;
    });

    /// <summary>Après ce qui est en cours : l'écran a le temps de se mettre à jour.</summary>
    public static void Later(Action action) => Dispatcher.UIThread.Post(action);

    public static void Quit() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();

    /// <summary>
    /// Attend une réponse sans figer la fenêtre. Les pages posent leurs questions l'une après l'autre, comme sous
    /// Windows, au lieu d'être coupées en morceaux.
    /// </summary>
    public static T Wait<T>(Func<Task<T>> ask)
    {
        var frame = new DispatcherFrame();
        var task = ask();
        task.ContinueWith(_ => frame.Continue = false, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        if (!task.IsCompleted)
        {
            Dispatcher.UIThread.PushFrame(frame);
        }

        return task.GetAwaiter().GetResult();
    }
}
