using Windows.Win32;
using Windows.Win32.Foundation;

namespace RedTime.Platform;

public enum InstanceRole
{
    Agent,
    Ui,
}

/// <summary>Messages échangés entre l'agent et la fenêtre. Valeurs relatives à <c>WM_APP</c>.</summary>
public enum InstanceCommand
{
    /// <summary>Vers l'agent : ouvrir la fenêtre. Vers la fenêtre : passer au premier plan.</summary>
    Show = 1,

    /// <summary>Vers l'agent : l'utilisateur vient de fermer la fenêtre.</summary>
    UiClosed = 2,

    /// <summary>Vers la fenêtre : RedTime s'arrête.</summary>
    Quit = 3,

    /// <summary>Vers la fenêtre : une session vient de changer dans la base.</summary>
    DataChanged = 4,

    /// <summary>Vers l'agent : l'utilisateur a changé un réglage ou classé une app.</summary>
    ConfigChanged = 5,

    /// <summary>Vers l'agent : fermer la fenêtre, remettre la copie choisie dans les réglages, puis repartir.</summary>
    Restore = 6,
}

/// <summary>
/// Communication entre les deux programmes. Chacun possède une fenêtre invisible au nom connu;
/// l'autre lui poste un message. Rien ne tourne en attendant.
/// </summary>
public static class InstanceSignal
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    public static string WindowName(InstanceRole role, string instanceId) => $"RedTime.{role}.{instanceId}";

    public static bool IsRunning(InstanceRole role, string instanceId) => !Find(role, instanceId).IsNull;

    /// <param name="wait">Temps laissé à un programme qui démarre pour créer sa fenêtre.</param>
    /// <returns><c>false</c> si le destinataire est introuvable.</returns>
    public static unsafe bool Send(InstanceRole role, string instanceId, InstanceCommand command, TimeSpan wait = default)
    {
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        HWND target;
        while ((target = Find(role, instanceId)).IsNull)
        {
            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(RetryDelay);
        }

        if (command == InstanceCommand.Show)
        {
            // Sans cette permission, Windows ferait seulement clignoter la fenêtre dans la barre des tâches.
            uint processId;
            _ = PInvoke.GetWindowThreadProcessId(target, &processId);
            PInvoke.AllowSetForegroundWindow(processId);
        }

        return PInvoke.PostMessage(target, ToMessage(command), default, default);
    }

    public static uint ToMessage(InstanceCommand command) => PInvoke.WM_APP + (uint)command;

    public static bool TryParse(uint message, out InstanceCommand command)
    {
        command = (InstanceCommand)(message - PInvoke.WM_APP);
        return command is >= InstanceCommand.Show and <= InstanceCommand.Restore;
    }

    private static HWND Find(InstanceRole role, string instanceId) =>
        PInvoke.FindWindow(null, WindowName(role, instanceId));
}
