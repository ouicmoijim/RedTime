using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App;

internal static class Program
{
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(5);

    /// <summary>« redtime », dans le dossier au-dessus de celui de la fenêtre.</summary>
    internal static string AgentPath { get; } =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", OperatingSystem.IsWindows() ? "redtime.exe" : "redtime"));

    [STAThread]
    private static int Main(string[] args)
    {
        ErrorLog? log = null;
        try
        {
            var options = LaunchOptions.Parse(args);
            var folder = DataFolder.Open(options.DataDir);
            log = new ErrorLog(folder.LogDirectory, "fenetre");
            Language.IsFrench = SystemLanguage.IsFrench;
            Run(folder);
            return 0;
        }
        catch (Exception e)
        {
            log?.Write("Arrêt de la fenêtre", e);
            Console.Error.WriteLine($"{Strings.StartupFailed} {e.Message}");
            if (log is not null)
            {
                Console.Error.WriteLine($"{Strings.LogLocation} {log.FilePath}");
            }

            return 1;
        }
    }

    /// <summary>La fenêtre peut être lancée seule.</summary>
    internal static void EnsureAgent(DataFolder folder)
    {
        if (InstanceSignal.IsRunning(InstanceRole.Agent, folder.InstanceId) || !File.Exists(AgentPath))
        {
            return;
        }

        var start = new ProcessStartInfo(AgentPath) { UseShellExecute = false };
        start.ArgumentList.Add(LaunchOptions.BackgroundFlag);
        start.ArgumentList.Add(LaunchOptions.DataDirFlag);
        start.ArgumentList.Add(folder.Path);
        Process.Start(start)?.Dispose();
    }

    /// <summary>Dessin par le processeur : l'interface bouge peu, et la carte graphique reste toute au jeu.</summary>
    internal static AppBuilder Configure(Func<App> create) => AppBuilder.Configure(create)
        .UsePlatformDetect()
        .With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software], WmClass = "io.github.ouicmoijim.RedTime" })
        .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
        .WithInterFont();

    private static void Run(DataFolder folder)
    {
        using var instance = SingleInstance.TryAcquire(InstanceRole.Ui, folder.InstanceId);
        if (instance is null)
        {
            InstanceSignal.Send(InstanceRole.Ui, folder.InstanceId, InstanceCommand.Show, StartupWait);
            return;
        }

        EnsureAgent(folder);
        using var connection = Database.Open(folder.DatabasePath);
        InstanceListener? listener = null;
        Configure(() => new App
        {
            Started = desktop =>
            {
                var services = new AppServices(folder, connection);
                services.Settings.ApplyLanguage();
                Open(services, desktop);
                listener = new InstanceListener(InstanceRole.Ui, folder.InstanceId, c => Dispatcher.UIThread.Post(() => OnCommand(c)));
            },
        }).StartWithClassicDesktopLifetime([], ShutdownMode.OnMainWindowClose);
        listener?.Dispose();
        InstanceSignal.Send(InstanceRole.Agent, folder.InstanceId, InstanceCommand.UiClosed);
    }

    private static void Open(AppServices services, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var old = Shell.Main;
        var window = new MainWindow(services, () => Open(services, desktop));
        Shell.Main = window;
        desktop.MainWindow = window;
        if (old is not null)
        {
            window.TakeOver(old);
            window.Show();
            old.Close();
        }
    }

    private static void OnCommand(InstanceCommand command)
    {
        switch (command)
        {
            case InstanceCommand.Show:
                Shell.Main?.BringToFront();
                break;
            case InstanceCommand.DataChanged:
                Shell.Main?.OnDataChanged();
                break;
            case InstanceCommand.Quit:
                Shell.Quit();
                break;
        }
    }
}
