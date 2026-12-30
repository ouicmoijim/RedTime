using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using RedTime.Core;
using RedTime.Platform;
using RedTime.Platform.Observation;
using RedTime.Platform.Storage;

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
            Console.Error.WriteLine($"{Strings.StartupFailed} {e.Message}");
            if (log is not null)
            {
                Console.Error.WriteLine($"{Strings.LogLocation} {log.FilePath}");
            }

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
        SingleInstance.WaitForExit(InstanceRole.Ui, folder.InstanceId, CloseWait);
        try
        {
            Backups.Restore(folder.DatabasePath, backup);
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log.Write("Restauration impossible", e);
            Console.Error.WriteLine(Strings.RestoreFailed);
        }
    }

    /// <returns>La copie à restaurer avant de repartir, ou <c>null</c> pour s'arrêter.</returns>
    private static string? RunUntilQuit(DataFolder folder, ErrorLog log, bool showWindow)
    {
        using var connection = Database.Open(folder.DatabasePath);
        using var loop = new AgentLoop(e => log.Write("Suivi", e));
        var ui = new UiProcess(folder, log);
        var settings = new SettingsStore(connection);
        var desktop = new LinuxDesktop(new ProcFiles(), new DesktopEntries());
        using var tracking = new TrackingService(desktop, connection, settings, folder, log);
        using var agent = new Agent(folder, ui, desktop, tracking, settings, loop, log);
        using var listener = new InstanceListener(InstanceRole.Agent, folder.InstanceId, c => loop.Post(() => agent.OnCommand(c)));

        // Fermeture de la session ou de l'ordinateur : tout enregistrer avant de partir.
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Quit);
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Quit);
        using var hangup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Quit);

        agent.Connect();
        tracking.Start();
        if (showWindow)
        {
            ui.Show();
        }

        loop.Run();

        // Avant de couper les connexions, pour que la dernière fenêtre garde sa propre app.
        tracking.Stop();
        ui.Quit();
        return agent.RestoreFrom;

        void Quit(PosixSignalContext context)
        {
            context.Cancel = true;
            loop.Quit();
        }
    }
}
