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
    public static string NavInbox => Pick("À classer", "To sort");
    public static string NavSettings => Pick("Réglages", "Settings");
    public static string NavLabel => "Pages";
    public static string Back => Pick("Retour", "Back");
    public static string AgentRunning => Pick("En arrière-plan", "In the background");
    public static string AgentStopped => Pick("Arrêté", "Stopped");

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
    public static string Total => Pick("Temps total", "Total time");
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
    public static string HomeText => Pick("Ouvre un jeu ou un logiciel : son temps s'affichera ici. Une app que RedTime ne connaît pas encore ira dans « À classer ».", "Open a game or an app and its time will show up here. Anything RedTime does not know yet goes to “To sort”.");
    public static string PeriodEmptyTitle => Pick("Rien pour cette période", "Nothing in this period");
    public static string PeriodEmptyText => Pick("Choisis une autre période, ou retire un filtre.", "Pick another period, or remove a filter.");
    public static string LegendRunning => Pick("En cours", "Running");
    public static string NowTitle => Pick("En ce moment", "Right now");
    public static string StatePaused => Pick("En pause", "Paused");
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
    public static string CountingNoteActive => Pick("Un jeu compte tant qu'il est ouvert. Un logiciel compte seulement quand tu t'en sers.", "A game counts while it is open. Software counts only while you use it.");
    public static string CountingNoteOpen => Pick("Un jeu ou un logiciel compte tant qu'il est ouvert.", "Games and software count while they are open.");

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
    public static string AllTimeTotal => Pick("{0} depuis toujours", "{0} all time");
    public static string SessionsOfPeriod => Pick("Sessions de la période", "Sessions in this period");
    public static string SessionsLimit => Pick("Les {0} plus récentes sont affichées. Choisis une période plus courte pour voir les autres.", "Showing the latest {0}. Pick a shorter period to see the others.");
    public static string NoSession => Pick("Aucune session dans cette période.", "No session in this period.");
    public static string AppSettings => Pick("Réglages de l'app", "App settings");
    public static string KindTitle => Pick("Type", "Type");
    public static string EmulatorEllipsis => Pick("Émulateur…", "Emulator…");
    public static string CountWhenUsed => Pick("Compter seulement quand sa fenêtre est devant", "Count only while its window is in front");
    public static string CountWhenUsedHelp => Pick("Désactivé, elle compte tant qu'elle est ouverte. Le changement s'applique aussi au temps déjà enregistré.", "When off, it counts for as long as it is open. This also applies to time already recorded.");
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
    public static string IgnoreTitle => Pick("Ne plus suivre cette app", "Stop tracking this app");
    public static string IgnoreHelp => Pick("Son temps enregistré sera effacé. Tu pourras la reprendre dans « À classer ».", "Its recorded time will be erased. You can bring it back from “To sort”.");
    public static string IgnoreButton => Pick("Ignorer…", "Ignore…");
    public static string IgnoreConfirmTitle => Pick("Ignorer « {0} » ?", "Ignore “{0}”?");
    public static string IgnoreConfirmText => Pick("Ses {0} enregistrées seront effacées pour de bon.", "Its {0} of recorded time will be erased for good.");
    public static string IgnoreConfirm => Pick("Effacer et ignorer", "Erase and ignore");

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

    // Journal
    public static string JournalEmpty => Pick("Aucune session ce jour-là.", "No session on this day.");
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

    // À classer
    public static string InboxTitle => Pick("Rien à classer", "Nothing to sort");
    public static string InboxText => Pick("Quand tu te seras servi d'une app inconnue pendant une minute, avec sa fenêtre devant, elle attendra ici. Tu diras si c'est un jeu, un logiciel ou un émulateur, ou tu l'ignoreras.", "Once you have used an unknown app for a minute with its window in front, it will wait here. You say whether it is a game, software or an emulator, or you ignore it.");
    public static string InboxHelp => Pick("Dis à RedTime ce que sont ces apps, et renomme-les si tu veux. Leur temps est déjà enregistré : il apparaîtra dès que tu auras choisi.", "Tell RedTime what these apps are, and rename them if you like. Their time is already recorded and shows up as soon as you choose.");
    public static string InboxNameLabel => Pick("Nom de l'app", "App name");
    public static string InboxDetails => Pick("{0}, ouvert {1}, utilisé {2}", "{0}, open {1}, used {2}");
    public static string InboxIgnore => Pick("Ignorer", "Ignore");
    public static string InboxIgnoredTitle => Pick("Apps ignorées", "Ignored apps");
    public static string InboxProposeAgain => Pick("Reprendre", "Bring back");

    // Réglages
    public static string CountingTitle => Pick("Façon de compter", "How time is counted");
    public static string CountingSwitch => Pick("Compter un logiciel seulement quand je m'en sers", "Count software only while I use it");
    public static string CountingHelp => Pick("Une fenêtre laissée derrière une autre ne compte pas. Désactivé, un logiciel compte tant qu'il est ouvert. Le changement s'applique aussi au temps déjà enregistré. Les jeux comptent tant qu'ils sont ouverts, sauf si tu changes ça dans leur fiche.", "A window left behind another one does not count. When off, software counts for as long as it is open. This also applies to time already recorded. Games count while they are open, unless you change that on their page.");
    public static string CountingPerApp => Pick("Ou choisis pour un logiciel en particulier :", "Or choose for a specific app:");
    public static string CountingNoSoftware => Pick("Tes logiciels apparaîtront ici après leur première ouverture.", "Your software will show up here after you first open it.");
    public static string CountingWhenUsed => Pick("Compte quand tu t'en sers", "Counts while you use it");
    public static string CountingWhenOpen => Pick("Compte tant qu'il est ouvert", "Counts while it is open");
    public static string CountingException => Pick(", réglage propre à cette app", ", set for this app only");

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

    // Erreurs
    public static string StartupFailed => Pick("La fenêtre de RedTime n'a pas pu s'ouvrir.", "The RedTime window could not open.");
    public static string LogLocation => Pick("Détails dans le journal :", "Details in the log:");
}
