namespace RedTime.App;

/// <summary>Tous les textes affichés par la fenêtre.</summary>
public static class Strings
{
    public const string AppName = "RedTime";

    public const string NavHome = "Accueil";
    public const string NavLibrary = "Bibliothèque";
    public const string NavJournal = "Journal";
    public const string NavInbox = "À classer";
    public const string NavSettings = "Réglages";
    public const string NavLabel = "Pages";

    public const string AgentRunning = "En arrière-plan";
    public const string AgentStopped = "Arrêté";

    public const string HomeTitle = "Aucune heure aujourd'hui";
    public const string HomeText = "Ouvre un jeu ou un logiciel : son temps s'affichera ici. Une app que RedTime ne connaît pas encore ira dans « À classer ».";
    public const string LegendGames = "Jeux";
    public const string LegendSoftware = "Logiciels";
    public const string LegendRunning = "En cours";
    public const string NowTitle = "En ce moment";
    public const string TodayTitle = "Aujourd'hui";
    public const string ColumnOpen = "Ouvert";
    public const string ColumnActive = "Actif";
    public const string StatePaused = "En pause";
    public const string KindGame = "Jeu";
    public const string KindSoftware = "Logiciel";
    public const string KindEmulator = "Émulateur";
    public const string EmulatorMenu = " (menu)";
    public const string On = "sur";
    public const string OpenSince = "ouvert depuis";
    public const string Ongoing = "en cours";
    public const string CountingNoteActive = "Un jeu compte tant qu'il est ouvert. Un logiciel compte seulement quand tu t'en sers. Tu peux changer ça dans les réglages.";
    public const string CountingNoteOpen = "Un jeu ou un logiciel compte tant qu'il est ouvert. Tu peux changer ça dans les réglages.";

    public const string LibraryTitle = "Tes jeux et tes logiciels, au même endroit";
    public const string LibraryText = "Chaque app aura sa fiche, avec son temps total et ses sessions. Prévu à l'étape 4.";
    public const string JournalTitle = "Toutes tes sessions, jour par jour";
    public const string JournalText = "Tu pourras corriger une session, la supprimer ou en ajouter une. Prévu à l'étape 4.";
    public const string InboxTitle = "Rien à classer";
    public const string InboxText = "Quand tu te seras servi d'une app inconnue pendant une minute, elle attendra ici. Tu diras si c'est un jeu, un logiciel ou un émulateur.";
    public const string InboxHelp = "Dis à RedTime ce que sont ces apps. Leur temps est déjà enregistré : il apparaîtra dès que tu auras choisi.";
    public const string InboxNameLabel = "Nom de l'app";
    public const string InboxOpen = "ouvert";
    public const string InboxActive = "utilisé";
    public const string InboxIgnore = "Ignorer";
    public const string InboxIgnoredTitle = "Apps ignorées";
    public const string InboxProposeAgain = "Reprendre";

    public const string PowerLabel = "Arrière-plan ou éteindre";
    public const string PowerBackground = "Mettre en arrière-plan";
    public const string PowerBackgroundText = "Mode économe : la fenêtre se ferme, le temps continue de compter.";
    public const string PowerOff = "Éteindre";
    public const string PowerOffText = "RedTime s'arrête et ne compte plus rien.";

    public const string CountingTitle = "Façon de compter";
    public const string CountingSwitch = "Compter un logiciel seulement quand je m'en sers";
    public const string CountingHelp = "Désactivé, un logiciel compte tant qu'il est ouvert, même derrière une autre fenêtre. Le changement s'applique aussi au temps déjà enregistré. Les jeux comptent toujours tant qu'ils sont ouverts.";
    public const string CountingPerApp = "Ou choisis pour un logiciel en particulier :";
    public const string CountingNoSoftware = "Tes logiciels apparaîtront ici après leur première ouverture.";
    public const string CountingWhenUsed = "Compte quand tu t'en sers";
    public const string CountingWhenOpen = "Compte tant qu'il est ouvert";
    public const string CountingException = ", réglage propre à cette app";

    public const string EmulatorsTitle = "Émulateurs";
    public const string EmulatorsHelp = "Leur temps va au jeu lancé dedans. Fritchii, yuzu et Ryujinx sont reconnus dès leur première ouverture. Pour un autre, ajoute-le ici.";
    public const string EmulatorAdd = "Ajouter un émulateur";
    public const string EmulatorFolderName = "Si le titre ne donne pas le jeu, utiliser le nom du dossier";
    public const string EmulatorStep1 = "1. Montre la fenêtre de l'émulateur";
    public const string EmulatorStep1Help = "Lance d'abord un jeu dedans, puis choisis sa fenêtre dans la liste.";
    public const string EmulatorNoWindow = "Aucune fenêtre trouvée. Ouvre l'émulateur avec un jeu, puis actualise.";
    public const string EmulatorStep2 = "2. Sélectionne le nom du jeu dans le titre";
    public const string EmulatorStep2Help = "Glisse la souris sur le nom. RedTime trouvera les autres jeux de la même façon.";
    public const string EmulatorDetected = "Jeu trouvé :";
    public const string EmulatorBadSelection = "Cette partie du titre ne suffit pas pour trouver le jeu. Sélectionne le nom au complet.";
    public const string EmulatorNoSelection = "Aucun nom sélectionné.";
    public const string EmulatorStep3 = "3. Donne un nom à l'émulateur";
    public const string Save = "Enregistrer";
    public const string Cancel = "Annuler";
    public const string Refresh = "Actualiser";

    public const string SettingsData = "Tes données";
    public const string SettingsDataText = "Tout reste sur cet ordinateur, dans ce dossier.";
    public const string SettingsOpenFolder = "Ouvrir le dossier";
    public const string SettingsAbout = "Version";

    public const string StartupFailed = "La fenêtre de RedTime n'a pas pu s'ouvrir.";
    public const string LogLocation = "Détails dans le journal :";
}
