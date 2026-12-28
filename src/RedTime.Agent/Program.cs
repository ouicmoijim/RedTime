using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

internal static class Program
{
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(3);

    private static int Main(string[] args)
    {
        ErrorLog? log = null;
        try
        {
            var options = LaunchOptions.Parse(args);
            var folder = DataFolder.Open(options.DataDir);
            log = new ErrorLog(folder.LogDirectory, "agent");
            AppDomain.CurrentDomain.UnhandledException +=
                (_, e) => log.Write("Erreur non gérée", e.ExceptionObject as Exception);

            Run(options, folder, log);
            return 0;
        }
        catch (Exception e)
        {
            log?.Write("Arrêt de l'agent", e);
            var details = log is null ? e.Message : $"{e.Message}\n\n{Strings.LogLocation}\n{log.FilePath}";
            PInvoke.MessageBox(
                HWND.Null, $"{Strings.StartupFailed}\n\n{details}", Strings.AppName, MESSAGEBOX_STYLE.MB_ICONERROR);
            return 1;
        }
    }

    private static void Run(LaunchOptions options, DataFolder folder, ErrorLog log)
    {
        using var instance = SingleInstance.TryAcquire(InstanceRole.Agent, folder.InstanceId);
        if (instance is null)
        {
            if (!options.Background)
            {
                InstanceSignal.Send(InstanceRole.Agent, folder.InstanceId, InstanceCommand.Show, StartupWait);
            }

            return;
        }

        EfficiencyMode.Enable();

        using var connection = Database.Open(folder.DatabasePath);
        var ui = new UiProcess(folder, log);
        var settings = new SettingsStore(connection);
        using var tracking = new TrackingService(connection, settings, folder.InstanceId, log);
        using var window = new AgentWindow(folder.InstanceId, ui, tracking, settings, log);
        tracking.Start();

        if (!options.Background)
        {
            ui.Show();
        }

        AgentWindow.RunMessageLoop();
        ui.Quit();
    }
}
