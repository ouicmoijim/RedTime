using static RedTime.Core.Language;

namespace RedTime.Agent;

/// <summary>Tous les textes affichés par l'agent, en français et en anglais.</summary>
internal static partial class Strings
{
    public static string AppName => "RedTime";
    public static string MenuOpen => Pick("Ouvrir RedTime", "Open RedTime");
    public static string MenuPause => Pick("Mettre en pause", "Pause");
    public static string MenuResume => Pick("Reprendre le suivi", "Resume");
    public static string PausedTip => Pick("RedTime (en pause)", "RedTime (paused)");
    public static string RestoreFailed => Pick("La copie n'a pas pu être remise en place. Tes données n'ont pas changé.", "The backup could not be restored. Your data has not changed.");
    public static string MenuQuit => Pick("Éteindre RedTime", "Turn off RedTime");
    public static string StillRunningTitle => Pick("RedTime continue en arrière-plan", "RedTime is still running");
    public static string StillRunningText => Pick("Clique sur l'icône pour rouvrir la fenêtre. Clic droit, puis Éteindre, pour tout arrêter.", "Click the icon to open the window again. Right-click, then Turn off, to stop everything.");
    public static string StartupFailed => Pick("RedTime n'a pas pu démarrer.", "RedTime could not start.");
    public static string FarewellTitle => Pick("Garder tes heures ?", "Keep your hours?");
    public static string FarewellText => Pick("RedTime est désinstallé. Tes heures, tes groupes et tes sauvegardes sont encore dans ce dossier :", "RedTime is uninstalled. Your hours, groups and backups are still in this folder:");
    public static string FarewellKeep => Pick("Garder mes données\nSi tu réinstalles RedTime, tu retrouveras tout.", "Keep my data\nIf you install RedTime again, everything will be there.");
    public static string FarewellErase => Pick("Tout supprimer\nTes heures et leurs sauvegardes seront perdues pour de bon.", "Delete everything\nYour hours and their backups will be gone for good.");
    public static string EraseFailed => Pick("Tes données n'ont pas pu être supprimées. Tu peux supprimer ce dossier toi-même :", "Your data could not be deleted. You can delete this folder yourself:");
    public static string LogLocation => Pick("Détails dans le journal :", "Details in the log:");
}
