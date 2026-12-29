using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Storage;

namespace RedTime.App;

internal static class Program
{
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan AgentExitWait = TimeSpan.FromSeconds(10);

    [STAThread]
    private static int Main(string[] args)
    {
        ErrorLog? log = null;
        try
        {
            var options = LaunchOptions.Parse(args);
            var folder = DataFolder.Open(options.DataDir);
            log = new ErrorLog(folder.LogDirectory, "fenetre");
            Language.IsFrench = WindowsLanguage.IsFrench;
            Run(folder);
            return 0;
        }
        catch (Exception e)
        {
            log?.Write("Arrêt de la fenêtre", e);
            var details = log is null ? e.Message : $"{e.Message}\n\n{Strings.LogLocation}\n{log.FilePath}";
            MessageBox.Show(
                $"{Strings.StartupFailed}\n\n{details}", Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
    }

    private static void Run(DataFolder folder)
    {
        using var instance = SingleInstance.TryAcquire(InstanceRole.Ui, folder.InstanceId);
        if (instance is null)
        {
            InstanceSignal.Send(InstanceRole.Ui, folder.InstanceId, InstanceCommand.Show, StartupWait);
            return;
        }

        EnsureAgent(folder);

        // Dessin par le processeur : l'interface bouge peu, et la carte graphique reste toute au jeu.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var app = new App();
        app.InitializeComponent();
        using var connection = Database.Open(folder.DatabasePath);
        var services = new AppServices(folder, connection);
        services.Settings.ApplyLanguage();
        MainWindow window = null!;
        window = new MainWindow(services, Reopen);

        using var signals = new HwndSource(
            new HwndSourceParameters(InstanceSignal.WindowName(InstanceRole.Ui, folder.InstanceId), 0, 0) { WindowStyle = 0 });
        signals.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (InstanceSignal.TryParse((uint)message, out var command))
            {
                handled = true;
                switch (command)
                {
                    case InstanceCommand.Show:
                        window.BringToFront();
                        break;
                    case InstanceCommand.DataChanged:
                        window.OnDataChanged();
                        break;
                    case InstanceCommand.Quit:
                        app.Shutdown();
                        break;
                }
            }

            return 0;
        });

        app.Run(window);
        if (services.Updates.IsApplying)
        {
            // La mise à jour commence à la fin de ce programme, et l'agent doit avoir fini avant.
            SingleInstance.WaitForExit(InstanceRole.Agent, folder.InstanceId, AgentExitWait);
            return;
        }

        InstanceSignal.Send(InstanceRole.Agent, folder.InstanceId, InstanceCommand.UiClosed);

        void Reopen()
        {
            var old = window;
            window = new MainWindow(services, Reopen);
            window.TakeOver(old);
            app.MainWindow = window;
            window.Show();
            old.Close();
        }
    }

    /// <summary>RedTime.exe, dans le dossier au-dessus de celui de la fenêtre.</summary>
    internal static string AgentPath { get; } = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "RedTime.exe"));

    /// <summary>La fenêtre peut être lancée seule, par exemple si elle est épinglée à la barre des tâches.</summary>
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
}
