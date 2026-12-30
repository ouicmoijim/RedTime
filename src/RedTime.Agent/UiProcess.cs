using System.ComponentModel;
using System.Diagnostics;
using RedTime.Core;
using RedTime.Platform;

namespace RedTime.Agent;

/// <summary>Ouvre et ferme la fenêtre, qui est un programme séparé.</summary>
internal sealed class UiProcess(DataFolder folder, ErrorLog log)
{
    private static readonly string ExecutablePath =
        Path.Combine(AppContext.BaseDirectory, "ui", OperatingSystem.IsWindows() ? "RedTime.UI.exe" : "redtime-ui");

    /// <summary>Affiche la fenêtre existante, ou en lance une.</summary>
    public void Show()
    {
        if (InstanceSignal.Send(InstanceRole.Ui, folder.InstanceId, InstanceCommand.Show))
        {
            return;
        }

        var start = new ProcessStartInfo(ExecutablePath) { UseShellExecute = false };
        start.ArgumentList.Add(LaunchOptions.DataDirFlag);
        start.ArgumentList.Add(folder.Path);
        try
        {
            using var process = Process.Start(start);
        }
        catch (Win32Exception e)
        {
            // Le suivi doit continuer même si la fenêtre ne s'ouvre pas.
            log.Write($"Impossible d'ouvrir {ExecutablePath}", e);
        }
    }

    public void Quit() => InstanceSignal.Send(InstanceRole.Ui, folder.InstanceId, InstanceCommand.Quit);
}
