using static RedTime.Core.Language;

namespace RedTime.App;

/// <summary>Textes qui n'existent que sous Linux.</summary>
public static partial class Strings
{
    public static string UpdateWithSystem => Pick(
        "RedTime se met à jour avec le reste du système.", "RedTime updates with the rest of your system.");

    public static string EmulatorNotYet => Pick(
        "Ajouter un émulateur à la main n'est pas encore possible sous Linux. Les plus connus sont reconnus d'office.",
        "Adding an emulator by hand is not possible on Linux yet. The best-known ones are recognized automatically.");

    public static string FeedNeedsExtension => Pick(
        "GNOME ne dit pas quelle fenêtre est devant. Active la petite extension de RedTime, puis ferme ta session et reviens. En attendant, seul le temps d'ouverture est compté.",
        "GNOME does not tell which window is in front. Turn on RedTime's small extension, then log out and back in. Until then, only the time apps are open is counted.");

    public static string FeedUnsupported => Pick(
        "Ce bureau ne dit pas quelle fenêtre est devant. RedTime compte seulement le temps où les apps connues sont ouvertes.",
        "This desktop does not tell which window is in front. RedTime only counts the time known apps are open.");

    public static string FeedTurnOn => Pick("Activer", "Turn on");

    public static string FeedTurnedOn => Pick(
        "Extension activée. Ferme ta session et reviens pour qu'elle démarre.", "Extension turned on. Log out and back in to start it.");

    public static string FeedNotTurnedOn => Pick(
        "L'extension n'a pas pu être activée. Essaie depuis l'app « Extensions » de GNOME.",
        "The extension could not be turned on. Try from GNOME's Extensions app.");
}
