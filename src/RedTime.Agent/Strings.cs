using static RedTime.Core.Language;

namespace RedTime.Agent;

/// <summary>Tous les textes affichés par l'agent, en français et en anglais.</summary>
internal static class Strings
{
    public static string AppName => "RedTime";
    public static string MenuOpen => Pick("Ouvrir RedTime", "Open RedTime");
    public static string MenuQuit => Pick("Éteindre RedTime", "Turn off RedTime");
    public static string StillRunningTitle => Pick("RedTime continue en arrière-plan", "RedTime is still running");
    public static string StillRunningText => Pick("Clique sur l'icône pour rouvrir la fenêtre. Clic droit, puis Éteindre, pour tout arrêter.", "Click the icon to open the window again. Right-click, then Turn off, to stop everything.");
    public static string StartupFailed => Pick("RedTime n'a pas pu démarrer.", "RedTime could not start.");
    public static string LogLocation => Pick("Détails dans le journal :", "Details in the log:");
}
