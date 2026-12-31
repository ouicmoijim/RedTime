using RedTime.Platform.Storage;
using static RedTime.Core.Language;

namespace RedTime.App;

/// <summary>
/// Tous les textes affichés par la fenêtre, en français et en anglais. Ce sont des propriétés : elles
/// suivent la langue dès qu'elle change.
/// </summary>
public static class Strings
{
    public static string AppName => "RedTime";

    // Menu
    public static string NavHome => Pick("Accueil", "Home");
    public static string NavLibrary => Pick("Bibliothèque", "Library");
    public static string NavGroups => Pick("Groupes", "Groups");
    public static string NavJournal => Pick("Journal", "History");
    public static string NavYear => Pick("Bilan", "Year in review");
    public static string NavIgnored => Pick("Ignorées", "Ignored");
    public static string NavSettings => Pick("Réglages", "Settings");
    public static string NavLabel => "Pages";
    public static string Menu => "Menu";
    public static string MenuWithState => "Menu ({0})";
    public static string Back => Pick("Retour", "Back");
    public static string AgentRunning => Pick("En arrière-plan", "In the background");
    public static string AgentStopped => Pick("Arrêté", "Stopped");

    public static string AgentPaused => Pick("En pause", "Paused");
    public static string PauseStart => Pick("Mettre en pause", "Pause");
    public static string PauseStartText => Pick("RedTime reste ouvert, mais rien ne compte jusqu'à la reprise.", "RedTime stays open, but nothing counts until you resume.");
    public static string PauseEnd => Pick("Reprendre le suivi", "Resume");
    public static string PauseEndText => Pick("Le temps recommence à compter.", "Time starts counting again.");
    public static string PausedMessage => Pick("RedTime est en pause : rien ne compte. La pause se termine aussi quand RedTime redémarre.", "RedTime is paused: nothing counts. The pause also ends when RedTime restarts.");
    public static string ResumedMessage => Pick("Le suivi a repris.", "Tracking resumed.");
    public static string PowerLabel => Pick("Arrière-plan ou éteindre", "Background or turn off");
    public static string PowerBackground => Pick("Mettre en arrière-plan", "Keep running in the background");
    public static string PowerBackgroundText => Pick("Mode économe : la fenêtre se ferme, le temps continue de compter.", "Light mode: this window closes and time keeps counting.");
    public static string PowerOff => Pick("Éteindre", "Turn off");
    public static string PowerOffText => Pick("RedTime s'arrête et ne compte plus rien.", "RedTime stops and no longer counts anything.");

    // Mots communs
    public static string Save => Pick("Enregistrer", "Save");
    public static string Cancel => Pick("Annuler", "Cancel");
    public static string Undo => Pick("Annuler", "Undo");
    public static string Close => Pick("Fermer", "Close");
    public static string Edit => Pick("Modifier", "Edit");
    public static string Delete => Pick("Supprimer", "Delete");
    public static string Rename => Pick("Renommer", "Rename");
    public static string Refresh => Pick("Actualiser", "Refresh");
    public static string Search => Pick("Rechercher", "Search");
    public static string NameLabel => Pick("Nom", "Name");
    public static string Games => Pick("Jeux", "Games");
    public static string Software => Pick("Logiciels", "Software");
    public static string KindGame => Pick("Jeu", "Game");
    public static string KindSoftware => Pick("Logiciel", "Software");
    public static string KindEmulator => Pick("Émulateur", "Emulator");
    public static string KindAll => Pick("Tout", "All");

    // Dates et périodes
    public static string Today => Pick("Aujourd'hui", "Today");
    public static string Yesterday => Pick("Hier", "Yesterday");
    public static string UsedToday => Pick("Utilisé aujourd'hui", "Used today");
    public static string UsedYesterday => Pick("Utilisé hier", "Used yesterday");
    public static string UsedDaysAgo => Pick("Utilisé il y a {0} jours", "Used {0} days ago");
    public static string UsedOn => Pick("Utilisé le {0}", "Used {0}");
    public static string NeverSeen => Pick("Pas encore utilisé", "Not used yet");
    public static string ThisWeek => Pick("Cette semaine", "This week");
    public static string WeekOf => Pick("Semaine du {0}", "Week of {0}");
    public static string PeriodLabel => Pick("Période", "Period");
    public static string PeriodDay => Pick("Jour", "Day");
    public static string PeriodWeek => Pick("Semaine", "Week");
    public static string PeriodMonth => Pick("Mois", "Month");
    public static string PeriodYear => Pick("Année", "Year");
    public static string PeriodAll => Pick("Depuis toujours", "All time");
    public static string PeriodCustom => Pick("Dates…", "Dates…");
    public static string PeriodPrevious => Pick("Période précédente", "Previous period");
    public static string PeriodNext => Pick("Période suivante", "Next period");
    public static string DateFrom => Pick("Du", "From");
    public static string DateTo => Pick("Au", "To");
    public static string PreviousMonth => Pick("Mois précédent", "Previous month");
    public static string NextMonth => Pick("Mois suivant", "Next month");
    public static string PreviousYear => Pick("Année précédente", "Previous year");
    public static string NextYear => Pick("Année suivante", "Next year");

    // Statistiques
    public static string ScreenTime => Pick("Temps d'écran", "Screen time");
    public static string Average => Pick("Moyenne par jour", "Daily average");
    public static string Sessions => "Sessions";
    public static string Longest => Pick("Plus longue session", "Longest session");
    public static string Streak => Pick("Jours de suite", "Days in a row");
    public static string OneSession => Pick("1 session", "1 session");
    public static string ManySessions => "{0} sessions";
    public static string More => Pick("{0} de plus que {1}", "{0} more than {1}");
    public static string Less => Pick("{0} de moins que {1}", "{0} less than {1}");
    public static string Same => Pick("Autant que {1}", "Same as {1}");
    public static string PreviousDayName => Pick("la veille", "the day before");
    public static string PreviousWeekName => Pick("la semaine précédente", "the previous week");
    public static string PreviousMonthName => Pick("le mois précédent", "the previous month");
    public static string PreviousYearName => Pick("l'année précédente", "the previous year");
    public static string PreviousPeriodName => Pick("la période précédente", "the previous period");
    public static string AtThisPoint => Pick(" au même moment", " at this point");
    public static string Undated => Pick("Non daté", "No date");
    public static string ChartLabel => Pick("Temps par période", "Time per period");
    public static string ChartHelp => Pick("Flèches gauche et droite pour lire chaque barre, Entrée pour l'ouvrir.", "Left and right arrows to read each bar, Enter to open it.");

    // Accueil
    public static string HomeTitle => Pick("Aucune heure pour l'instant", "No time recorded yet");
    public static string HomeText => Pick("Ouvre un jeu, un logiciel ou un dossier : tout compte d'office, et son temps s'affichera ici. Ce que tu ne veux pas compter s'enlève avec « Ignorer ».", "Open a game, an app or a folder: everything counts, and its time shows up here. Remove what you do not want to count with “Ignore”.");
    public static string PeriodEmptyTitle => Pick("Rien pour cette période", "Nothing in this period");
    public static string PeriodEmptyText => Pick("Choisis une autre période, ou retire un filtre.", "Pick another period, or remove a filter.");
    public static string LegendRunning => Pick("En cours", "Running");
    public static string NowTitle => Pick("En ce moment", "Right now");
    public static string TimeAgo => Pick("Il y a {0}", "{0} ago");
    public static string InFront => Pick("Au premier plan", "In front");
    public static string WhileOpen => Pick("Ouverte", "Open");
    public static string OpenFor => Pick("ouverte {0}", "open {0}");
    public static string JustNow => Pick("À l'instant", "Just now");
    public static string OpenSince => Pick("ouvert depuis {0}", "open since {0}");
    public static string OnHost => Pick("{0} sur {1}", "{0} on {1}");
    public static string PeriodOnHost => Pick("{0}, sur {1}", "{0}, on {1}");
    public static string NoGameDetected => Pick("Émulateur, aucun jeu détecté", "Emulator, no game detected");
    public static string RankingTitle => Pick("Classement", "Ranking");
    public static string RankingApps => "Apps";
    public static string RankingMore => Pick("Voir les autres ({0})", "Show the others ({0})");
    public static string AllGroups => Pick("Tous les groupes", "All groups");
    public static string GroupFilter => Pick("Groupe", "Group");
    public static string KindFilter => Pick("Type", "Type");
    public static string CountingNote => Pick("C'est le temps passé avec chaque app au premier plan. Le temps où une app est simplement ouverte se trouve dans sa fiche.", "This is the time each app spent in front. The time an app was simply open is on its own page.");

    // Mode essentiel
    public static string Essential => Pick("Mode essentiel", "Essential mode");
    public static string EssentialTip => Pick("Ne montrer que l'app active, ton temps d'écran d'aujourd'hui et le graphique.", "Show only the active app, your screen time today and the chart.");
    public static string ScreenTimeToday => Pick("Temps d'écran aujourd'hui", "Screen time today");
    public static string OpenBetween => Pick("ouvert de {0} à {1}", "open {0} to {1}");

    // Bibliothèque
    public static string LibraryEmptyTitle => Pick("Tes jeux et tes logiciels, au même endroit", "Your games and software in one place");
    public static string LibraryEmptyText => Pick("Chaque app utilisée aura sa fiche ici, avec son temps total et ses sessions.", "Every app you use gets its own page here, with its total time and sessions.");
    public static string LibraryNoMatch => Pick("Aucune app ne correspond.", "No app matches.");
    public static string SortLabel => Pick("Trier par", "Sort by");
    public static string SortTime => Pick("Temps total", "Total time");
    public static string SortRecent => Pick("Dernière utilisation", "Last used");
    public static string SortName => Pick("Nom", "Name");
    public static string NoApp => Pick("0 app", "0 apps");
    public static string OneApp => Pick("1 app", "1 app");
    public static string ManyApps => "{0} apps";

    // Fiche d'une app
    public static string AllTimeTotal => Pick("{0} au premier plan et {1} ouverte depuis toujours", "{0} in front and {1} open, all time");
    public static string SessionsOfPeriod => Pick("Sessions de la période", "Sessions in this period");
    public static string SessionsLimit => Pick("Les {0} plus récentes sont affichées. Choisis une période plus courte pour voir les autres.", "Showing the latest {0}. Pick a shorter period to see the others.");
    public static string NoSession => Pick("Aucune session dans cette période.", "No session in this period.");
    public static string AppSettings => Pick("Réglages de l'app", "App settings");
    public static string KindTitle => Pick("Type", "Type");
    public static string EmulatorEllipsis => Pick("Émulateur…", "Emulator…");
    public static string ImageTitle => Pick("Image", "Image");
    public static string ImageChoose => Pick("Choisir une image", "Choose an image");
    public static string ImageReset => Pick("Reprendre l'icône du programme", "Use the program icon");
    public static string ImageFilter => Pick("Images", "Images");
    public static string ImageFailed => Pick("Cette image ne peut pas être lue. Choisis un fichier PNG, JPG ou BMP.", "This image cannot be read. Choose a PNG, JPG or BMP file.");
    public static string MergeTitle => Pick("Fusionner avec une autre app", "Merge with another app");
    public static string MergeHelp => Pick("Utile pour un jeu joué à la fois sur PC et dans un émulateur.", "Handy for a game you play both on PC and in an emulator.");
    public static string MergeButton => Pick("Fusionner…", "Merge…");
    public static string MergePick => Pick("Choisis l'app à ajouter à « {0} »", "Choose the app to add to “{0}”");
    public static string MergeWarning => Pick("Tout son temps ira à « {0} », puis elle disparaîtra de la bibliothèque. Une fusion ne peut pas être annulée.", "All its time goes to “{0}” and it disappears from the library. A merge cannot be undone.");
    public static string MergeConfirm => Pick("Fusionner", "Merge");
    public static string EraseTitle => Pick("Effacer cette app", "Erase this app");
    public static string EraseHelp => Pick("Son temps sera effacé pour de bon et elle ne sera plus comptée. « Ignorer », en haut de la page, garde son temps.", "Its time will be erased for good and it will no longer be counted. “Ignore”, at the top of this page, keeps its time.");
    public static string EraseButton => Pick("Effacer…", "Erase…");
    public static string EraseConfirmTitle => Pick("Effacer « {0} » ?", "Erase “{0}”?");
    public static string EraseConfirmText => Pick("Ses {0} enregistrées seront effacées pour de bon.", "Its {0} of recorded time will be erased for good.");
    public static string EraseConfirm => Pick("Effacer pour de bon", "Erase for good");

    // Groupes
    public static string GroupsHelp => Pick("Range tes apps comme tu veux. Une app peut être dans plusieurs groupes.", "Organize your apps your way. An app can be in several groups.");
    public static string GroupsOverlap => Pick("Une app dans deux groupes compte dans les deux : leur somme peut dépasser ton temps total.", "An app in two groups counts in both, so groups can add up to more than your total time.");
    public static string GroupsEmptyTitle => Pick("Crée ton premier groupe", "Create your first group");
    public static string GroupsSuggestions => Pick("Suggestions", "Suggestions");
    public static string GroupsSuggestionsHelp => Pick("Un clic crée le groupe avec les apps que RedTime reconnaît.", "One click creates the group with the apps RedTime recognizes.");
    public static string GroupNew => Pick("Nouveau groupe", "New group");
    public static string GroupName => Pick("Nom du groupe", "Group name");
    public static string GroupNameTaken => Pick("Tu as déjà un groupe de ce nom.", "You already have a group with this name.");
    public static string GroupCreate => Pick("Créer", "Create");
    public static string GroupNoTime => Pick("Aucun temps dans cette période", "No time in this period");
    public static string GroupNoApp => Pick("Aucune app pour l'instant", "No apps yet");
    public static string GroupApps => Pick("Apps du groupe", "Apps in this group");
    public static string GroupAppsHelp => Pick("Coche celles qui en font partie.", "Check the ones that belong to it.");
    public static string GroupAddsGames => Pick("Ajouter aussi chaque nouveau jeu", "Also add every new game");
    public static string GroupAddsGamesHelp => Pick("Un jeu que tu lances pour la première fois entrera dans ce groupe tout seul.", "A game you play for the first time joins this group on its own.");
    public static string GroupDeleteTitle => Pick("Supprimer le groupe « {0} » ?", "Delete the group “{0}”?");
    public static string GroupDeleteText => Pick("Ses apps et leur temps restent dans RedTime.", "Its apps and their time stay in RedTime.");
    public static string GroupGaming => "Gaming";
    public static string GroupPhoto => Pick("Photographie", "Photography");
    public static string GroupArt => "Art";
    public static string GroupSchool => Pick("École", "School");
    public static string GroupCode => Pick("Programmation", "Programming");
    public static string GroupMedia => Pick("Musique et vidéo", "Music and video");
    public static string GroupAi => Pick("IA", "AI");

    // Démarrage, inactivité, sauvegardes et export
    public static string StartupTitle => Pick("Démarrage", "Startup");
    public static string StartupSwitch => Pick("Démarrer RedTime avec Windows", "Start RedTime with Windows");
    public static string StartupHelp => Pick("Il se lance en arrière-plan, pour ne rien manquer.", "It starts in the background, so nothing is missed.");
    public static string StartupWindow => Pick("Ouvrir aussi la fenêtre", "Open the window too");
    public static string StartupWindowHelp => Pick("RedTime s'affiche dès l'ouverture de Windows, au lieu de rester caché près de l'horloge.", "RedTime shows up as soon as Windows opens, instead of staying hidden near the clock.");
    public static string StartupTrial => Pick("Indisponible ici : cette fenêtre se sert d'un dossier de données d'essai.", "Not available here: this window uses a trial data folder.");
    public static string StartupNotChanged => Pick("Windows a refusé ce changement.", "Windows refused this change.");
    public static string IdleTitle => Pick("Pause sans clavier ni souris", "Stop counting when idle");
    public static string IdleHelp => Pick("Un logiciel laissé au premier plan cesse de compter après ce délai, sauf pendant une vidéo ou un appel. Avec « Jamais », il compte tant qu'il est devant et que l'ordinateur n'est ni en veille ni verrouillé. Les jeux ne sont pas touchés, car Windows ne voit pas les manettes. Le changement vaut pour la suite.", "Software left in front stops counting after this long, except during a video or a call. With “Never”, it counts as long as it is in front and the computer is not asleep or locked. Games are not affected, because Windows cannot see controllers. The change applies from now on.");
    public static string IdleNever => Pick("Jamais", "Never");
    public static string BackupTitle => Pick("Sauvegardes", "Backups");
    public static string BackupHelp => Pick("RedTime garde une copie par jour, pour les 14 derniers jours d'utilisation.", "RedTime keeps one copy a day, for the last 14 days of use.");
    public static string BackupLast => Pick("Dernière copie : {0}.", "Last copy: {0}.");
    public static string BackupNone => Pick("Aucune copie pour l'instant.", "No copy yet.");
    public static string BackupRestore => Pick("Restaurer…", "Restore…");
    public static string BackupBeforeUpdate => Pick("avant une mise à jour", "before an update");
    public static string BackupBeforeRestore => Pick("avant une restauration", "before a restore");
    public static string RestoreTitle => Pick("Restaurer une sauvegarde", "Restore a backup");
    public static string RestoreHelp => Pick("RedTime se ferme, revient à l'état de cette copie, puis se rouvre. Tes données actuelles sont gardées dans une copie de plus, donc tu pourras revenir en arrière.", "RedTime closes, goes back to that copy, then opens again. Your current data is kept as one more copy, so you can undo this.");
    public static string RestoreConfirm => Pick("Restaurer", "Restore");
    public static string ExportTitle => Pick("Exporter mes données", "Export my data");
    public static string ExportHelp => Pick("Un tableau pour Excel (CSV), ou un fichier JSON pour d'autres programmes.", "A table for spreadsheets (CSV), or a JSON file for other programs.");
    public static string ExportButton => Pick("Exporter…", "Export…");
    public static string ExportCsv => Pick("Tableau CSV", "CSV table");
    public static string ExportJson => Pick("Fichier JSON", "JSON file");
    public static string ExportDone => Pick("Données exportées dans « {0} ».", "Data exported to “{0}”.");
    public static string ExportFailed => Pick("Le fichier n'a pas pu être écrit. Il est peut-être ouvert dans un autre programme.", "The file could not be written. It may be open in another program.");

    public static ExportWords ExportWords => new(
        [
            Pick("App", "App"), Pick("Type", "Type"), Pick("Émulateur", "Emulator"), Pick("Début", "Start"), Pick("Fin", "End"),
            Pick("Heures ouvertes", "Open hours"), Pick("Heures actives", "Active hours"), Pick("Origine", "Source"),
        ],
        KindGame, KindSoftware, KindEmulator, Pick("Mesuré", "Measured"), AddedTag, AddedFromSteam);

    // Touches K et L
    public static string KeysTitle => Pick("Raccourcis", "Shortcuts");
    public static string KeyKeep => Pick("Compter de nouveau une app ignorée (Keep)", "Keep: count an ignored app again");
    public static string KeyIgnore => Pick("Ignorer : l'app n'est plus comptée (Loose)", "Loose: ignore the app, so it is no longer counted");
    public static string KeysHelp => Pick("Pointe une app avec la souris, ou choisis-la avec Tab, puis appuie sur la touche. Si tu étais en train d'écrire, appuie d'abord sur Entrée.", "Point at an app with the mouse, or select it with Tab, then press the key. If you were typing, press Enter first.");
    public static string KeysNoApp => Pick("Pointe d'abord une app avec la souris, puis appuie sur L pour l'ignorer ou K pour la compter de nouveau.", "First point at an app with the mouse, then press L to ignore it or K to count it again.");
    public static string KeepDone => Pick("« {0} » est de nouveau compté, avec tout son temps.", "“{0}” is counted again, with all its time.");
    public static string KeepAlready => Pick("« {0} » est déjà compté.", "“{0}” is already counted.");
    public static string IgnoreDone => Pick("« {0} » est ignoré et ne compte plus. Son temps est gardé dans « Ignorées ».", "“{0}” is ignored and no longer counts. Its time is kept under “Ignored”.");
    public static string IgnoreAlready => Pick("« {0} » est déjà ignoré.", "“{0}” is already ignored.");
    public static string LibraryHelp => Pick("Temps passé au premier plan. Clique sur une app pour voir aussi son temps ouvert.", "Time spent in front. Click an app to see how long it was open too.");

    // Temps ajouté
    public static string AddTime => Pick("Ajouter du temps", "Add time");
    public static string AddTimeApp => Pick("Jeu ou logiciel", "Game or software");
    public static string AddTimeNewApp => Pick("Nouvelle app…", "New app…");
    public static string AddTimeDuration => Pick("Durée", "Duration");
    public static string AddTimeDurationHint => Pick("Par exemple 2 h 30, 90 min ou 120 h", "For example 2 h 30, 90 min or 120 h");
    public static string AddTimeWhen => Pick("Quand ?", "When?");
    public static string AddTimeExact => Pick("Un jour précis", "On a day");
    public static string AddTimeRange => Pick("Sur une période", "Over a period");
    public static string AddTimeUndated => Pick("Je ne sais plus", "Not sure");
    public static string AddTimeFrom => Pick("à partir de", "starting at");
    public static string AddTimeNoApp => Pick("Choisis d'abord l'app.", "Choose the app first.");
    public static string AddTimeNoName => Pick("Écris le nom de l'app.", "Type the app name.");
    public static string AddTimeNoDuration => Pick("Écris la durée, par exemple 2 h 30.", "Type the duration, for example 2 h 30.");
    public static string AddTimeTooLong => Pick("Cette durée est trop longue.", "This duration is too long.");
    public static string AddTimeNoStart => Pick("Écris l'heure du début, comme 20:10.", "Type the start time, like 8:10 PM.");
    public static string AddTimeOverDay => Pick("Plus de 24 heures d'un coup : choisis plutôt une période.", "Longer than 24 hours in one go: choose a period instead.");
    public static string AddTimeBadRange => Pick("La fin doit être après le début.", "The end must be after the start.");
    public static string AddTimeRangeInFuture => Pick("La période ne peut pas finir dans le futur.", "The period cannot end in the future.");
    public static string AddTimeRangeTooShort => Pick("Cette durée ne tient pas dans la période choisie.", "This duration does not fit in the chosen period.");
    public static string AddTimeResultExact => Pick("{1}, de {2} à {3} : {0}.", "{1}, {2} to {3}: {0}.");
    public static string AddTimeResultRange => Pick("{0}, soit environ {1} par jour.", "{0}, about {1} a day.");
    public static string AddTimeResultUndated => Pick("{0}, seulement dans « Depuis toujours ».", "{0}, shown only in “All time”.");
    public static string AddTimeOverlap => Pick("RedTime a déjà compté {0} pour cette app à ce moment. Les deux s'additionneront.", "RedTime already counted {0} for this app at that time. Both will add up.");
    public static string AddTimeHasSteam => Pick("Cette app a déjà des heures importées de Steam. Les deux s'additionneront.", "This app already has hours imported from Steam. Both will add up.");
    public static string AddedDone => Pick("Temps ajouté : {0}.", "Added time: {0}.");
    public static string AddedChanged => Pick("Temps ajouté modifié.", "Added time changed.");
    public static string AddedDeleted => Pick("Temps ajouté supprimé.", "Added time deleted.");
    public static string AddedTitle => Pick("Temps ajouté", "Added time");
    public static string AddedHelp => Pick("Des heures que RedTime n'a pas mesurées. Elles sont rayées dans le graphique.", "Hours RedTime did not measure itself. They are striped in the chart.");
    public static string AddedTile => Pick("Temps ajouté", "Added time");
    public static string AddedUndatedPart => Pick("dont {0} sans date", "{0} with no date");
    public static string AddedPart => Pick("dont {0} de temps ajouté", "{0} added");
    public static string AddedTag => Pick("Ajouté", "Added");
    public static string AddedFromSteam => "Steam";
    public static string AddedRange => Pick("Réparti : {0}", "Spread over {0}");

    // Import Steam
    public static string SteamButton => Pick("Importer de Steam", "Import from Steam");
    public static string SteamSettings => Pick("Reprends les heures que Steam a déjà comptées. Tu peux refaire l'import quand tu veux : il remplace le précédent, sans jamais doubler tes heures.", "Bring in the hours Steam already counted. Import again whenever you like: it replaces the previous one and never doubles your hours.");
    public static string SteamTitle => Pick("Importer mes heures de Steam", "Import my Steam hours");
    public static string SteamHelp => Pick("RedTime ajoute seulement ce qu'il n'a pas déjà compté : le total sera le même que dans Steam. Ces heures n'ont pas de date, donc elles paraissent dans « Depuis toujours ».", "RedTime only adds what it has not counted already, so the total matches Steam. These hours have no date, so they show up in “All time”.");
    public static string SteamLate => Pick("Un total en retard sur Steam ? Ferme Steam, puis recommence l'import.", "Is a total behind Steam? Close Steam, then import again.");
    public static string SteamAccountLabel => Pick("Compte Steam", "Steam account");
    public static string SteamReading => Pick("Lecture de Steam…", "Reading Steam…");
    public static string SteamNotFound => Pick("RedTime n'a pas trouvé Steam sur cet ordinateur. Tu peux ajouter tes heures à la main.", "RedTime could not find Steam on this computer. You can add your hours by hand.");
    public static string SteamNoTime => Pick("Ce compte n'a pas encore de temps de jeu sur cet ordinateur.", "This account has no playtime on this computer yet.");
    public static string SteamAll => Pick("Tout cocher", "Select all");
    public static string SteamUpToDate => Pick("Déjà à jour", "Already up to date");
    public static string SteamRemoved => Pick("Ignoré. Coche-le pour le compter de nouveau.", "Ignored. Check it to count it again.");
    public static string SteamHasManual => Pick("Tu as déjà ajouté du temps à la main. Coche seulement si ce ne sont pas les mêmes heures.", "You already added time by hand. Check it only if those are different hours.");
    public static string SteamTracked => Pick("{0} déjà comptées par RedTime, {1} à ajouter", "{0} already counted by RedTime, {1} to add");
    public static string SteamImport => Pick("Importer", "Import");
    public static string SteamImportOne => Pick("Importer 1 titre", "Import 1 title");
    public static string SteamImportMany => Pick("Importer {0} titres", "Import {0} titles");
    public static string SteamDoneOne => Pick("1 titre importé de Steam.", "1 title imported from Steam.");
    public static string SteamDoneMany => Pick("{0} titres importés de Steam.", "{0} titles imported from Steam.");

    // Journal
    public static string JournalEmpty => Pick("Aucune session ce jour-là.", "No session on this day.");
    public static string StripLabel => Pick("Frise de la journée", "Day timeline");
    public static string StripHelp => Pick("Flèches gauche et droite pour lire chaque moment, Entrée pour ouvrir l'app. Les sessions sont listées dessous.", "Left and right arrows to read each moment, Enter to open the app. Sessions are listed below.");
    public static string StripOthers => Pick("Autres apps", "Other apps");
    public static string PreviousDay => Pick("Jour précédent", "Previous day");
    public static string NextDay => Pick("Jour suivant", "Next day");
    public static string Ongoing => Pick("en cours", "running");
    public static string LongOne => Pick("Une session dure plus de 12 heures. L'app est peut-être restée ouverte.", "One session is longer than 12 hours. The app may have been left open.");
    public static string LongMany => Pick("{0} sessions durent plus de 12 heures. Des apps sont peut-être restées ouvertes.", "{0} sessions are longer than 12 hours. Some apps may have been left open.");
    public static string LongShow => Pick("Voir", "Show");
    public static string LongTag => Pick("Plus de 12 heures", "Over 12 hours");
    public static string LongConfirm => Pick("C'est bon", "It's right");
    public static string CheckedTag => Pick("Vérifiée", "Checked");
    public static string SessionDeleted => Pick("Session supprimée.", "Session deleted.");
    public static string SessionChanged => Pick("Session modifiée.", "Session changed.");
    public static string SessionLocked => Pick("Cette session est encore en cours. Réessaie une fois l'app fermée.", "This session is still running. Try again once the app is closed.");
    public static string SessionTitle => Pick("Modifier la session", "Edit session");
    public static string SessionStart => Pick("Début", "Start");
    public static string SessionEnd => Pick("Fin", "End");
    public static string TimeHint => Pick("Heure, par exemple 20:10", "Time, for example 8:10 PM");
    public static string SessionBadTime => Pick("Écris l'heure comme 20:10.", "Write the time like 8:10 PM.");
    public static string SessionBadOrder => Pick("La fin doit être après le début.", "The end must be after the start.");
    public static string SessionInFuture => Pick("La fin ne peut pas être dans le futur.", "The end cannot be in the future.");
    public static string SessionNew => Pick("Durée : {0}", "Duration: {0}");
    public static string SessionUsedNote => Pick("Le temps ajouté compte comme du temps utilisé.", "Added time counts as time used.");

    // Bilan de l'année
    public static string YearTitle => Pick("Ton année {0}", "{0} in review");
    public static string YearCardTitle => Pick("Mon année {0}", "My {0} in review");
    public static string YearSoFar => Pick("jusqu'au {0}", "up to {0}");
    public static string YearOnlyGames => Pick("Jeux seulement", "Games only");
    public static string YearOnlySoftware => Pick("Logiciels seulement", "Software only");
    public static string BusiestMonth => Pick("Mois le plus chargé", "Busiest month");
    public static string LongestStreak => Pick("Plus longue série", "Longest streak");
    public static string OneDay => Pick("1 jour", "1 day");
    public static string ManyDays => Pick("{0} jours", "{0} days");
    public static string DayToDay => Pick("{0} au {1}", "{0} – {1}");
    public static string AppsUsed => Pick("Apps utilisées", "Apps used");
    public static string YearMonths => Pick("Mois par mois", "Month by month");
    public static string YearTop => Pick("Apps les plus utilisées", "Most used apps");
    public static string YearEmpty => Pick("Rien en {0}", "Nothing in {0}");
    public static string YearEmptyText => Pick("Choisis une autre année, ou retire le filtre.", "Pick another year, or remove the filter.");
    public static string YearSave => Pick("Enregistrer en image", "Save as image");
    public static string YearImageKind => Pick("Image PNG", "PNG image");
    public static string YearImageNote => Pick("L'image montre ce qui est sur cette page, noms des apps compris. Elle reste sur ton ordinateur : c'est toi qui choisis de la partager.", "The image shows what is on this page, app names included. It stays on your computer: sharing it is up to you.");
    public static string YearSaved => Pick("Image enregistrée : {0}", "Image saved: {0}");
    public static string YearSaveFailed => Pick("L'image n'a pas pu être enregistrée. Essaie un autre dossier.", "The image could not be saved. Try another folder.");

    // Apps ignorées
    public static string Ignore => Pick("Ignorer", "Ignore");
    public static string IgnoreTip => Pick("Ne plus compter cette app. Son temps est gardé.", "Stop counting this app. Its time is kept.");
    public static string IgnoredTitle => Pick("Apps ignorées", "Ignored apps");
    public static string IgnoredHelp => Pick("Elles ne comptent plus. Leur temps d'avant est gardé et revient avec elles.", "They no longer count. Their earlier time is kept and comes back with them.");
    public static string IgnoredEmptyTitle => Pick("Tu n'ignores aucune app", "You are not ignoring any app");
    public static string IgnoredEmptyText => Pick("Tout ce que tu ouvres compte. Pour enlever une app, clique sur « Ignorer » à côté de son nom, dans l'accueil ou la bibliothèque. Elle attendra ici, avec son temps.", "Everything you open counts. To remove an app, click “Ignore” next to its name on the home page or in the library. It will wait here, with its time.");
    public static string IgnoredKept => Pick("Gardé : {0} au premier plan, {1} ouverte", "Kept: {0} in front, {1} open");
    public static string CountAgain => Pick("Compter de nouveau", "Count again");
    public static string AppNameLabel => Pick("Nom de l'app", "App name");

    // Réglages

    public static string AnimationsTitle => "Animations";
    public static string AnimationsAll => Pick("Toutes", "All");
    public static string AnimationsOpening => Pick("À l'ouverture seulement", "Only when opening");
    public static string AnimationsNone => Pick("Aucune", "None");
    public static string AnimationsHelp => Pick("« Toutes » ajoute de petits mouvements permanents. Ils s'arrêtent dès qu'une autre fenêtre est devant.", "“All” adds small, endless movements. They stop as soon as another window is in front.");
    public static string WeekStartTitle => Pick("Premier jour de la semaine", "First day of the week");
    public static string LanguageTitle => Pick("Langue", "Language");
    public static string LanguageAuto => Pick("Comme Windows", "Same as Windows");
    public static string LanguageFrench => "Français";
    public static string LanguageEnglish => "English";

    public static string EmulatorsTitle => Pick("Émulateurs", "Emulators");
    public static string EmulatorsHelp => Pick("Leur temps va au jeu lancé dedans. Les plus connus sont reconnus dès leur première ouverture. Pour un autre, ajoute-le ici.", "Their time goes to the game running inside. Popular ones are recognized the first time you open them. Add any other one here.");
    public static string EmulatorAdd => Pick("Ajouter un émulateur", "Add an emulator");
    public static string EmulatorFolderName => Pick("Si le titre ne donne pas le jeu, utiliser le nom du dossier", "If the title does not name the game, use the folder name");
    public static string EmulatorStep1 => Pick("1. Montre la fenêtre de l'émulateur", "1. Point to the emulator window");
    public static string EmulatorStep1Help => Pick("Lance d'abord un jeu dedans, puis choisis sa fenêtre dans la liste.", "Start a game in it first, then choose its window from the list.");
    public static string EmulatorNoWindow => Pick("Aucune fenêtre trouvée. Ouvre l'émulateur avec un jeu, puis actualise.", "No window found. Open the emulator with a game, then refresh.");
    public static string EmulatorStep2 => Pick("2. Sélectionne le nom du jeu dans le titre", "2. Select the game name in the title");
    public static string EmulatorStep2Help => Pick("Glisse la souris sur le nom. RedTime trouvera les autres jeux de la même façon.", "Drag the mouse over the name. RedTime will find your other games the same way.");
    public static string EmulatorDetected => Pick("Jeu trouvé : {0}", "Game found: {0}");
    public static string EmulatorBadSelection => Pick("Cette partie du titre ne suffit pas pour trouver le jeu. Sélectionne le nom au complet.", "This part of the title is not enough to find the game. Select the full name.");
    public static string EmulatorNoSelection => Pick("Aucun nom sélectionné.", "No name selected.");
    public static string EmulatorStep3 => Pick("3. Donne un nom à l'émulateur", "3. Name the emulator");

    public static string SettingsData => Pick("Tes données", "Your data");
    public static string SettingsDataText => Pick("Tout reste sur cet ordinateur, dans ce dossier.", "Everything stays on this computer, in this folder.");
    public static string SettingsOpenFolder => Pick("Ouvrir le dossier", "Open folder");
    public static string SettingsAbout => "Version";
    public static string MadeBy => Pick("Créé par ocmj", "Made by ocmj");

    public static string UpdateCheck => Pick("Chercher une mise à jour", "Check for updates");
    public static string UpdateChecking => Pick("Recherche…", "Checking…");
    public static string UpdateNone => Pick("Tu as la dernière version.", "You have the latest version.");
    public static string UpdateFound => Pick("RedTime {0} est disponible.", "RedTime {0} is available.");
    public static string UpdateFoundOnOpen => Pick("{0} Tu peux l'installer au bas des réglages.", "{0} You can install it at the bottom of the settings.");
    public static string UpdateInstall => Pick("Installer et redémarrer", "Install and restart");
    public static string UpdateDownloading => Pick("Téléchargement… {0} %", "Downloading… {0}%");
    public static string UpdateRestarting => Pick("RedTime redémarre…", "RedTime is restarting…");
    public static string UpdateCheckFailed => Pick("Impossible de chercher une mise à jour. Vérifie ta connexion, puis réessaie.", "Could not check for updates. Check your connection, then try again.");
    public static string UpdateFailed => Pick("La mise à jour n'a pas pu être installée. Rien n'a changé.", "The update could not be installed. Nothing has changed.");
    public static string UpdateSwitch => Pick("Chercher les mises à jour à l'ouverture de la fenêtre", "Check for updates when the window opens");
    public static string UpdateHelp => Pick("Au plus une fois par jour. RedTime demande seulement à GitHub quelle est la dernière version : tes données ne sont jamais envoyées.", "At most once a day. RedTime only asks GitHub for the latest version. Your data is never sent.");
    public static string UpdateNotInstalled => Pick("Cette copie n'a pas été installée : elle ne se met pas à jour.", "This copy was not installed, so it does not update.");

    // Erreurs
    public static string StartupFailed => Pick("La fenêtre de RedTime n'a pas pu s'ouvrir.", "The RedTime window could not open.");
    public static string LogLocation => Pick("Détails dans le journal :", "Details in the log:");
}
