using Microsoft.Data.Sqlite;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RedTime.Agent;

internal static class Program
{
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(10);

    private static int Main(string[] args)
    {
        ErrorLog? log = null;
        try
        {
            if (Installation.Handle(args))
            {
                return 0;
            }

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

        var showWindow = !options.Background;
        while (RunUntilQuit(folder, log, showWindow) is { } backup)
        {
            Restore(folder, log, backup);
            showWindow = true;
        }
    }

    /// <summary>Remet une copie de la base. Plus rien ne l'utilise à ce moment : la fenêtre vient de se fermer.</summary>
    private static void Restore(DataFolder folder, ErrorLog log, string backup)
    {
        var deadline = Environment.TickCount64 + (long)CloseWait.TotalMilliseconds;
        while (InstanceSignal.IsRunning(InstanceRole.Ui, folder.InstanceId) && Environment.TickCount64 < deadline)
        {
            Thread.Sleep(50);
        }

        try
        {
            Backups.Restore(folder.DatabasePath, backup);
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log.Write("Restauration impossible", e);
            PInvoke.MessageBox(HWND.Null, Strings.RestoreFailed, Strings.AppName, MESSAGEBOX_STYLE.MB_ICONERROR);
        }
    }

    /// <returns>La copie à restaurer avant de repartir, ou <c>null</c> pour s'arrêter.</returns>
    private static string? RunUntilQuit(DataFolder folder, ErrorLog log, bool showWindow)
    {
        using var connection = Database.Open(folder.DatabasePath);
        var ui = new UiProcess(folder, log);
        var settings = new SettingsStore(connection);
        using var tracking = new TrackingService(new WindowsDesktop(), connection, settings, folder, log);
        using var window = new AgentWindow(folder.InstanceId, ui, tracking, settings, log);
        tracking.Start();

        if (showWindow)
        {
            ui.Show();
        }

        AgentWindow.RunMessageLoop();
        ui.Quit();
        return window.RestoreFrom;
    }
}
