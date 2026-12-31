# Plan détaillé de RedTime

Plan de réalisation destiné à Claude. Les règles de comptage, la pile technique, les pièges et les interdits sont dans [CLAUDE.md](../CLAUDE.md) et ne sont pas répétés ici. La version courte pour l'utilisateur est [plan-resume.html](plan-resume.html).

**Avancement**

- [x] Phase 0 : Squelette
- [x] Phase 1 : Moteur de suivi
- [x] Phase 2 : Émulateurs et classement
- [x] Phase 3 : Interface et statistiques
- [x] Phase 4 : Bibliothèque et corrections
- [x] Phase 5 : Ajout de temps et import Steam
- [x] Phase 6 : Réglages et finition
- [x] Phase 7 : Installateur et version 1.0

Le 2026-12-30, l'utilisateur a déclaré l'app finie en version 1.0.0. La suite arrive par mises à jour. Quelques essais réels n'ont pas encore été faits : chaque phase les nomme sous « Pas encore essayé ».

**Ordre choisi.** Le suivi passe avant l'interface, parce que le temps non enregistré est perdu alors qu'un écran peut attendre. À la fin de la phase 2, RedTime accumule déjà de vraies heures. À la fin de la phase 3, elle est utilisable au quotidien.

---

## 1. Conception

### 1.1 Observer Windows

`Core` décide, `Platform` lui montre Windows à travers trois interfaces : `IProcessSource` (processus), `ISteamLibrary` (jeux installés) et `IAppCatalog` (apps connues). Les tests les remplacent par des versions simulées.

- **`ProcessTable`** garde la liste des processus suivis. Un processus inconnu est examiné une seule fois. Un processus suivi garde un accès ouvert jusqu'à sa fin : Windows ne peut pas réutiliser son numéro entre-temps, et il donne l'heure exacte de sa fermeture même si RedTime la constate 10 secondes plus tard.
- **`Observation`** est ce que reçoit le moteur : les deux horloges, les apps ouvertes, celles qui viennent de se fermer, l'app au premier plan et le temps d'inactivité.

| Besoin | API Windows |
|---|---|
| Liste des processus | `CreateToolhelp32Snapshot` |
| Chemin, heures de début et de fin | `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)`, `QueryFullProcessImageName`, `GetProcessTimes`, `GetExitCodeProcess` |
| App du Store | `GetPackageFamilyName` |
| Fenêtre au premier plan | `GetForegroundWindow`, `GetWindowThreadProcessId` |
| Titre d'un émulateur | `EnumWindows` et `GetWindowText`, sur ses fenêtres visibles de premier niveau |
| Inactivité | `GetLastInputInfo` |
| Veille et verrouillage | `WM_POWERBROADCAST`, `WTSRegisterSessionNotification`, `WTSQuerySessionInformation` |

**Quand observer.** L'agent dort et se réveille seulement dans ces cas, pour respecter les limites de « Légèreté » dans CLAUDE.md :

| Réveil | Mécanisme |
|---|---|
| Changement de fenêtre au premier plan | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`, hors processus |
| Changement de titre d'un émulateur ouvert | `EVENT_OBJECT_NAMECHANGE`, limité au processus de l'émulateur, puis un regard 0,3 seconde plus tard |
| Nouveau titre à confirmer | Un regard quand les 5 secondes de stabilité sont écoulées |
| Réglage changé dans la fenêtre | Message `ConfigChanged`, qui fait relire le catalogue |
| App lancée ou fermée sans passer au premier plan, inactivité | Minuterie de 10 secondes, tolérante d'une seconde (`SetCoalescableTimer`) |
| App du Store en train de s'afficher | Second regard 2 secondes plus tard, une seule fois |
| Veille, verrouillage, fermeture de Windows | Messages Windows |

Le retard d'une observation ne fausse pas les durées : le début, la fin et la dernière activité viennent de Windows. Seule exception, un jeu protégé qui refuse tout accès : sa fin est l'heure du constat, à 11 secondes près.

Une vérification déjà prévue n'est jamais repoussée par une autre : un émulateur qui change son titre sans arrêt (compteur d'images) ne peut pas empêcher la confirmation.

La liste complète est relue toutes les 10 secondes et quand un programme inconnu passe au premier plan. Un relevé prend environ 5 ms.

Pour une app du Store, la fenêtre au premier plan peut appartenir à `ApplicationFrameHost.exe`. Dans ce cas, chercher sa fenêtre enfant `Windows.UI.Core.CoreWindow`, qui n'apparaît qu'un instant après.

### 1.2 Trouver l'app et le jeu

`AppResolver` essaie dans cet ordre et s'arrête à la première réponse :

1. App ignorée : ne rien faire.
2. *Package family name* connu.
3. Chemin complet connu.
4. Nom d'exécutable connu.
5. Préréglage intégré (`Presets`), ajouté à la base la première fois qu'il est vu.
6. Exécutable situé dans `steamapps\common\<dossier>` : jeu Steam. L'identifiant vient du `appmanifest_*.acf` dont `installdir` correspond. Steam vend aussi des logiciels (Blender, Krita) : `KnownApps` en connaît beaucoup, le reste se corrige dans la fiche de l'app.
7. Sinon, l'app est inconnue (voir 1.5).

Si l'app trouvée est un émulateur, `TitleParser` cherche ensuite le jeu :

1. Appliquer les règles de titre de cet émulateur, par priorité.
2. Si aucune ne donne de jeu et que l'option est activée pour cet émulateur : utiliser le nom du dossier qui contient l'exécutable. Utile quand chaque jeu a sa propre copie de l'émulateur.
3. Sinon, compter le temps sur l'émulateur lui-même, affiché « Menu ».

Les règles sont des **données**, pas du code. Une règle est une expression régulière avec un groupe `game`. Préréglage Fritchii :

```regex
\| (?<game>[^|]+) \((?:32|64)-bit\)(?: \||$)
```

Elle ne dépend ni de la version, ni du compilateur, ni de la carte graphique affichés dans le titre. Une règle peut venir de l'utilisateur : la recherche s'arrête après 50 ms et une règle trop lente est abandonnée. `RegexOptions.NonBacktracking` donnerait la même sécurité, mais faisait passer l'agent de 3 à 9 Mo de RAM (mesuré le 2026-12-28).

Titres des autres émulateurs reconnus :

| Émulateur | Avec un jeu | Sans jeu |
|---|---|---|
| yuzu | `yuzu 1734 \| Jeu (64-bit) \| 1.0.0 \| NVIDIA` | `yuzu 1734` |
| yuzu, anciennes versions | `yuzu 1230\| Jeu \| 1.0.0 \| HEAD-abcdef` | `yuzu 1230\| HEAD-abcdef` |
| Ryujinx | `Ryujinx 1.1.0 - Jeu v1.0.0 (16 chiffres hexadécimaux) (64-bit)` | `Ryujinx 1.1.0` |

Ces formats viennent des textes contenus dans les programmes, pas encore d'un jeu réellement lancé.

`KnownApps` contient aussi les règles d'une trentaine d'autres émulateurs (consoles de salon, portables, arcade, Android). Leurs formats viennent de leur code source public et sont tous couverts par `TitleTests`, mais aucun n'a été essayé avec un vrai jeu. RetroArch, melonDS, DeSmuME, xemu, bsnes, BlueStacks et LDPlayer n'écrivent pas le nom du jeu dans leur titre : leur temps reste sur l'émulateur.

**Assistant.** `TitleRule.Build` fabrique la règle à partir de la partie du titre que l'utilisateur a sélectionnée. Il s'appuie sur les séparateurs qui l'entourent, pas sur les textes voisins, qui changent d'une version à l'autre.

**Normalisation** du nom extrait : retirer ™ ® ©, réduire les espaces, comparer sans tenir compte de la casse. La table `title_aliases` associe plusieurs noms au même jeu (versions française et anglaise, deux émulateurs différents).

**Changement de jeu.** Un nouveau titre doit rester stable 5 secondes avant de changer de jeu. La nouvelle session est alors antidatée au premier instant où le titre est apparu. Cela évite les fausses sessions pendant un chargement. Le premier jeu compte depuis le lancement de l'émulateur : le chargement en fait partie.

### 1.3 Compter

`TrackerEngine` est une machine à états pure : elle reçoit une `Observation` et renvoie des événements (`SessionOpened`, `ActiveOpened`, `ActiveClosed`, `SessionClosed`, `Heartbeat`). Aucun accès disque, aucune horloge interne.

- **Session** : ouverte quand l'app apparaît, fermée quand son dernier processus disparaît. Plusieurs processus de la même app forment une seule session.
- **Reprise** : si une app revient moins de 60 secondes après sa fermeture, l'interface montre une seule session, sans compter l'intervalle (voir la fin de 1.4).
- **Plage active** : ouverte quand la fenêtre est au premier plan. Pour un `software`, elle se ferme quand l'inactivité dépasse le seuil, à l'heure de la **dernière activité** et non à l'heure du constat. Sans seuil (choix « Jamais »), elle ne se ferme pas pour cette raison. Une vidéo ou un appel vaut une activité : Windows signale qu'une app garde l'écran allumé (`UserActivity.IsDisplayRequired`).
- **Veille** : fermer sessions et plages au signal de mise en veille. Filet de sécurité : si plus de 30 secondes séparent deux observations, tout fermer à la précédente.
- **Verrouillage** : fermer sessions et plages, puis rouvrir au déverrouillage.
- **Changement d'heure système** : les durées viennent de `MonotonicMs`. Si l'heure UTC et l'horloge monotone divergent de plus de 5 secondes, couper la session et en ouvrir une nouvelle.

**Battement.** `last_seen_utc` est enregistré au premier relevé qui suit 18 secondes sans écriture, donc toutes les 20 secondes environ, et seulement si une session est ouverte. Au démarrage, toute session sans fin se ferme à son `last_seen_utc`. Un plantage coûte donc moins de 30 secondes.

### 1.4 Base de données

SQLite en mode WAL, un seul fichier : `%LOCALAPPDATA%\RedTime\redtime.db`, ou le dossier donné par `--data-dir`. Le schéma ci-dessous est la migration `0001_initial.sql`. Toute modification passe par une nouvelle migration. Avant d'en appliquer une, `Database.Open` garde une copie de la base dans `sauvegardes/` :

| Migration | Ajoute |
|---|---|
| `0002_folder_names.sql` | `apps.uses_folder_name` : nom du dossier utilisé à la place du titre |
| `0003_groups.sql` | `user_groups` et `user_group_apps` : les groupes, une app pouvant être dans plusieurs. `apps.exe_path` : où prendre l'icône. `apps.merged_into` : app gardée après une fusion. Deux déclencheurs font entrer chaque nouveau jeu dans les groupes qui le demandent (`adds_games`) |
| `0004_removed.sql` | `apps.removed_from` : rempli pour une app ignorée dont le temps est gardé, vide pour une app effacée pour de bon |
| `0005_all_apps.sql` | Les apps qui attendaient d'être classées sont comptées. `pending` n'est plus utilisé |

```sql
CREATE TABLE apps (
  id            INTEGER PRIMARY KEY,
  kind          TEXT NOT NULL CHECK (kind IN ('game','software','emulator')),
  name          TEXT NOT NULL,
  status        TEXT NOT NULL CHECK (status IN ('tracked','pending','ignored')),
  counting_mode TEXT CHECK (counting_mode IN ('open','active')), -- plus lu depuis la version 0.2.0
  steam_appid   INTEGER UNIQUE,
  icon_file     TEXT,
  created_utc   INTEGER NOT NULL
);

CREATE TABLE app_matchers (
  id     INTEGER PRIMARY KEY,
  app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  type   TEXT NOT NULL CHECK (type IN ('package','path','exe')),
  value  TEXT NOT NULL COLLATE NOCASE,
  UNIQUE (type, value)
);

CREATE TABLE title_rules (
  id              INTEGER PRIMARY KEY,
  emulator_app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  pattern         TEXT NOT NULL,
  priority        INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE title_aliases (
  raw_title   TEXT PRIMARY KEY COLLATE NOCASE,
  game_app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE
);

CREATE TABLE sessions (
  id            INTEGER PRIMARY KEY,
  app_id        INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  host_app_id   INTEGER REFERENCES apps(id) ON DELETE SET NULL, -- l'émulateur, s'il y a lieu
  start_utc     INTEGER NOT NULL,
  end_utc       INTEGER,          -- NULL = en cours
  last_seen_utc INTEGER NOT NULL,
  edited        INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE active_spans (
  id         INTEGER PRIMARY KEY,
  session_id INTEGER NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
  start_utc  INTEGER NOT NULL,
  end_utc    INTEGER
);

CREATE TABLE manual_entries (
  id          INTEGER PRIMARY KEY,
  app_id      INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  source      TEXT NOT NULL CHECK (source IN ('manual','steam')),
  dating      TEXT NOT NULL CHECK (dating IN ('exact','range','undated')),
  seconds     INTEGER NOT NULL CHECK (seconds > 0),
  start_utc   INTEGER,            -- dating = 'exact'
  date_from   TEXT,               -- dating = 'range', AAAA-MM-JJ
  date_to     TEXT,
  note        TEXT,
  created_utc INTEGER NOT NULL
);

CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);

CREATE INDEX ix_sessions_range ON sessions (start_utc, end_utc);
CREATE INDEX ix_sessions_app   ON sessions (app_id, start_utc);
CREATE INDEX ix_spans_session  ON active_spans (session_id, start_utc);
CREATE UNIQUE INDEX ux_one_steam_import ON manual_entries (app_id) WHERE source = 'steam';
```

`PRAGMA foreign_keys = ON` à chaque connexion. L'index `ux_one_steam_import` rend impossible le double comptage d'un import Steam.

Une app qui revient en moins de 60 secondes crée une nouvelle ligne `sessions`. Le regroupement se fait à la lecture : les lignes de la même app séparées de moins de 60 secondes comptent pour une session, et le trou reste exclu du temps ouvert.

### 1.5 Apps inconnues

Tout compte d'office. Une app inconnue entre au catalogue dès qu'elle montre une fenêtre, au premier plan ou non (`ProcessTable.Discover`). Son temps ouvert part de son lancement, son temps actif du moment où elle est vue. Elle est un jeu si le dossier du programme en a l'air (`GameFolder`), un logiciel sinon. Son type se change dans sa fiche.

`OpenWindows` suit à peu près la règle de la barre des tâches de Windows : fenêtre visible, sans propriétaire, ni outil ni menu. Une fenêtre réduite ou sur un autre bureau virtuel compte. Aucun titre n'est lu.

Une app est reconnue ensuite par son paquet, sinon par son nom d'exécutable. Si ce nom est trop courant (`Launcher.exe`, `java.exe`), par son chemin complet.

**Ignorer**, bouton présent sur chaque app : elle n'est plus comptée ni montrée, mais son temps est gardé. La page « Ignorées » la ramène avec « Compter de nouveau ». C'est réversible, donc rien n'est à confirmer.

**K et L.** L ignore l'app visée et K la compte de nouveau, sur toutes les pages : celle sous la souris si la souris a servi en dernier, sinon celle qui a le focus, sinon celle de la fiche ouverte. Elles ne font rien pendant qu'on écrit : Entrée, ou un clic à côté, sort d'abord de la case. Une touche tenue ne compte qu'une fois. Chaque action s'annule dans la barre du bas.

**Effacer**, depuis la fiche de l'app, est la seule action qui supprime son temps.

La fenêtre écrit les réglages, le choix des apps, les groupes et les corrections de sessions **terminées**. L'agent reste seul à écrire une session en cours. Après une fusion ou une app effacée, il range ou supprime les sessions qu'il écrivait encore (`SessionRecorder.ApplyChoices`).

`Presets` et `KnownApps` reconnaissent les programmes courants pour que RedTime serve à tout le monde dès l'installation :

| Programme | Ce que RedTime en fait |
|---|---|
| Émulateurs, jeux, logiciels, messageries, musique et boutiques connus | Suivis dès que leur programme tourne, même réduits près de l'horloge |
| Navigateurs, Explorateur et outils de Windows (`NeedsWindow`) | Suivis tant qu'ils ont une fenêtre |
| Tout autre programme qui montre une fenêtre | Suivi, sous le nom écrit dans le programme |
| Rouages de Windows, installateurs, affichages par-dessus un jeu, RedTime | Jamais suivis |

Chaque logiciel connu a un sujet (`AppTopic`), qui sert seulement à préparer les groupes suggérés.

### 1.6 Statistiques

`StatsReader` charge les données de la période, puis `StatsService.Compute` fait tout le calcul, sans accès au disque :

1. Convertir la période locale en bornes UTC. Un jour de changement d'heure dure 23 ou 25 heures : passer par `TimeZoneInfo`, jamais par « + 24 h ».
2. Charger les intervalles qui **chevauchent** la période, puis les couper à ses bornes.
3. Couper aussi à chaque tranche du graphique. Une session de 23 h à 1 h donne une heure à chaque jour.
4. Additionner les plages actives (`CountingMode.Active`), ou les sessions entières pour le temps ouvert d'une fiche (`CountingMode.Open`).
5. Ajouter les entrées manuelles : `exact` comme une session, `range` répartie également entre ses jours, `undated` seulement si la période est « Depuis toujours ».

| Période | Tranches du graphique |
|---|---|
| Jour | Heures |
| Semaine (commence le lundi, réglable) | Jours |
| Mois | Jours |
| Année | Mois |
| Depuis toujours | Mois tant que l'historique est court, années ensuite, plus une barre « Non daté » |
| Personnalisée | Jours jusqu'à 31 jours, semaines jusqu'à 180 jours, mois au-delà |

Valeurs calculées : total, moyenne par jour, comparaison avec la période précédente, nombre de sessions, plus longue session, jours de suite, classement des apps. Filtres : jeux ou logiciels, une app, avec ou sans temps ajouté.

**Groupes** : `StatsResult.By(groups)` additionne les apps de chaque groupe. Une app dans deux groupes compte dans les deux; la somme des groupes peut donc dépasser le total, et l'écran le dit.

Pour une période en cours, comparer à la **même portion** de la période précédente (du lundi au mercredi avec du lundi au mercredi).

### 1.7 Import Steam

1. Dossier de Steam : `HKCU\Software\Valve\Steam`, valeur `SteamPath`.
2. Lire `userdata/<id>/config/localconfig.vdf`, section `Software/Valve/Steam/apps/<appid>` : `Playtime` et `LastPlayed`. S'il y a plusieurs comptes, demander lequel.
3. Trouver les noms : le cache de Steam (`appcache/appinfo/`), qui connaît tous les titres du compte, puis `appmanifest_*.acf` pour les jeux installés. Aucune recherche en ligne. Un titre sans nom devient « Steam 12345 », à renommer.
4. Montrer la liste avec des cases à cocher. Rien n'est importé sans confirmation.
5. Pour chaque jeu coché, créer ou remplacer l'unique entrée `steam`, non datée :

```
import = max(0, total Steam − sessions suivies par RedTime pour ce jeu hors émulateur)
```

Le total affiché égale alors celui de Steam, même après plusieurs imports. Si le jeu a déjà une entrée `manual`, avertir l'utilisateur : il a peut-être déjà saisi ces heures.

Un titre Steam rejoint l'app qui porte son numéro, sinon celle du même nom et du même type. Une app ignorée ou qui a déjà du temps à la main n'est pas cochée d'office. L'import s'annule d'un clic.

`Playtime` est en minutes. L'utilisateur a comparé les heures importées avec celles de Steam le 2026-12-30 : elles concordent.

### 1.8 Interface

Palette et règles de légèreté : voir CLAUDE.md. Texte en Segoe UI Variable, titres en Bahnschrift. Les deux sont fournies avec Windows.

Les graphiques sont dessinés par un élément WPF maison (`OnRender`) : des barres empilées, des axes et une infobulle ne justifient pas une bibliothèque. WPF-UI et LiveCharts2 ensemble ajoutaient environ 47 Mo de RAM au prototype.

| Page | Contenu |
|---|---|
| **Accueil** | App au premier plan et celles des 10 dernières minutes avec chrono, sélecteur de période, temps d'écran, comparaison, graphique empilé jeux et logiciels, classement par app ou par groupe. En mode essentiel : l'app active, le temps d'écran du jour et le graphique |
| **Bibliothèque** | Grille des apps avec icône et total, recherche, tri, filtre par type |
| **Fiche d'une app** | Temps au premier plan et temps ouvert, graphique des deux, sessions, groupes, type, image, temps ajouté, renommer, fusionner, effacer |
| **Groupes** | Récapitulatif de chaque groupe pour la période, suggestions prêtes à créer. La fiche d'un groupe a ses statistiques et la liste de ses apps |
| **Journal** | Frise de la journée, puis toutes les sessions du jour; modifier, supprimer, annuler, ajouter du temps |
| **Bilan** | Une année : temps d'écran, mois par mois, mois le plus chargé, plus longue session, plus longue série de jours, cinq apps les plus utilisées. S'enregistre en image PNG de 1200 sur 1500 points |
| **Ignorées** | Apps qui ne comptent plus, avec leur temps gardé et « Compter de nouveau » |
| **Réglages** | Pause sans clavier ni souris, démarrage, émulateurs, import Steam, raccourcis, langue, premier jour de la semaine, sauvegardes, export, mises à jour |

**Menu.** Rangé hors de la fenêtre pour laisser toute la place à la page. Il glisse par-dessus elle, sans la déplacer, quand la souris s'attarde à moins de 60 points du bord gauche, et repart quand elle s'éloigne. Le bouton à trois barres, en haut à gauche, l'ouvre pour de bon : il se range alors avec le même bouton, Échap, un clic à côté ou le choix d'une page. Un point rouge sur ce bouton dit que rien ne compte (pause ou agent arrêté), puisque l'état du suivi est dans le menu.

**Mode essentiel.** Une case à côté du graphique, la même sur les deux écrans. À gauche, une seule app : celle au premier plan, avec le temps de sa session qui avance, sinon la dernière active, avec un compteur plus pâle et depuis quand. À droite, le temps d'écran du jour. Dessous, le graphique de la période choisie avant de cocher la case, sur toute la place qui reste. Rien ne défile, et les chiffres grandissent avec la fenêtre. Les filtres sont ignorés et les barres ne se cliquent pas : il n'y aurait rien à l'écran pour revenir en arrière.

**Frise.** Dessinée depuis les plages au premier plan, enregistrées depuis la première version : les journées passées s'affichent aussi, sans rien changer à la base. Deux couleurs seulement, jeux et logiciels; l'icône de l'app est dans le bloc dès qu'il a la place, et son nom s'il tient en entier. Le calcul est dans `DayTimeline`, le dessin dans `DayStrip`.

**Image du bilan.** `YearCard` n'est jamais montrée dans la fenêtre : elle est dessinée au moment d'enregistrer, avec les données de la page. Le filtre « Jeux » ou « Logiciels » s'applique aussi à l'image, qui le dit. En janvier, la page s'ouvre sur l'année qui vient de finir.

**Animations.** Une section du menu chasse l'autre vers le haut; une fiche vient de la droite et repart par là. Ensuite les graphiques montent de zéro, en vague, les barres s'allongent, la frise se déroule et les totaux défilent. Le fond rouge glisse d'un choix à l'autre. Trois mouvements sont permanents : les points verts de ce qui est en cours respirent, l'heure qu'il est respire sur la frise, et les yeux du logo font un tour toutes les 9 secondes. Avant la première mesure, l'anneau de RedTime tourne aussi. Rien n'est animé dans les longues listes qu'on fait défiler. Réglage : toutes, à l'ouverture seulement, aucune.

**Langue.** Français ou anglais, d'après Windows, avec un réglage. Changer de langue reconstruit la fenêtre sur la même page. Une base créée avant ce choix reste en français.

**Construction.** Chaque page est une classe `Page` avec sa vue. Les pages partagent `AppServices` : la base, les icônes, la période choisie et le signal « quelque chose a changé ». `Rows.Sync` met les listes à jour ligne par ligne, pour ne pas faire perdre sa place au clavier ni aux lecteurs d'écran.

**Icône près de l'horloge.** Clic : ouvrir. Clic droit : « Ouvrir RedTime », « Mettre en pause », « Éteindre RedTime ». Fermer la fenêtre termine son programme et rend toute sa mémoire; l'agent continue le suivi. Un message l'explique la première fois.

**Bouton d'alimentation**, en bas à gauche : « Mettre en arrière-plan » ferme la fenêtre et garde l'agent, « Mettre en pause » suspend le comptage, « Éteindre » arrête les deux programmes.

### 1.9 Installer, mettre à jour, désinstaller

Velopack fabrique l'installateur et les mises à jour. Il s'installe pour l'utilisateur seulement, dans `%LOCALAPPDATA%\RedTimeApp`, sans droits administrateur. Les données restent à part, dans `%LOCALAPPDATA%\RedTime`.

| Moment | Ce qui se passe |
|---|---|
| **Installation** | Raccourci dans le menu Démarrer, puis RedTime s'ouvre. L'accueil propose de démarrer avec Windows; rien n'est activé sans réponse. Un second réglage ouvre aussi la fenêtre |
| **Mise à jour** | Bouton au bas des réglages. Un réglage, désactivé par défaut, la cherche aussi à l'ouverture de la fenêtre, une fois par jour au plus. L'agent enregistre et s'arrête avant le remplacement des fichiers |
| **Désinstallation** | L'entrée de démarrage est retirée, puis une question : garder les données (choix par défaut, aussi si on ferme la question) ou tout supprimer. Seuls les fichiers de RedTime sont supprimés, jamais un autre fichier du même dossier |

**.NET est embarqué dans la fenêtre.** L'installer à part demanderait les droits administrateur. Le prix : un installateur d'environ 74 Mo et 142 Mo sur le disque. Une mise à jour ne télécharge que ce qui a changé.

**Publication.** Un tag `v1.0.0` lance `release.yml`, qui teste, fabrique l'installateur et prépare une version en brouillon sur GitHub. Elle n'est proposée à personne tant que l'utilisateur ne la publie pas.

---

## 2. Phases

Chaque phase finit par un commit, une app qui fonctionne et tous ses critères vérifiés.

### Phase 0 : Squelette

- [x] `RedTime.slnx` avec les projets de CLAUDE.md, `Directory.Build.props`, versions centralisées dans `Directory.Packages.props`
- [x] Mesurer WPF-UI, LiveCharts2 et les autres architectures possibles. Résultat : deux programmes, sans ces bibliothèques
- [x] Fenêtre avec la palette, icône et menu près de l'horloge, instance unique
- [x] `--data-dir`, journal d'erreurs tournant, base créée par une première migration
- [x] GitHub Actions : compilation, tests et publication native sur `windows-latest`

**Réussite :** `dotnet run` affiche la fenêtre; fermer la fenêtre laisse l'icône; un second lancement rouvre la première; la vérification GitHub est verte.

### Phase 1 : Moteur de suivi

- [x] Observation de Windows : processus, premier plan, inactivité, veille, verrouillage
- [x] `AppResolver` (paquet, chemin, exécutable, dossier Steam)
- [x] `TrackerEngine` avec toutes les règles de 1.3
- [x] Enregistrement, battement, récupération après plantage
- [x] Préréglages Lightroom Classic et Affinity
- [x] Accueil provisoire : apps ouvertes, état, chrono, sessions du jour

**Tests obligatoires :** ouverture et fermeture, deux processus pour une app, PID réutilisé, reprise avant 60 s, veille avec et sans signal, verrouillage, inactivité pour un logiciel et non pour un jeu, passage de minuit, recul de l'heure système, plantage.

**Réussite :** 10 minutes dans Lightroom et dans Affinity donnent la bonne durée à 5 secondes près; tuer RedTime puis la relancer perd au plus 30 secondes; l'agent reste sous 5 Mo de RAM privée et 0,1 % du processeur avec un jeu ouvert.

**Vérifié le 2026-12-28** sur la version publiée : début et fin exacts à la seconde pour un faux jeu Steam, un faux `Lightroom.exe`, la Calculatrice (app du Store) et la vraie Affinity; plantage forcé, 1 seconde perdue; 2,7 Mo de RAM et 0,004 % du processeur avec un jeu et un logiciel suivis.

**Confirmé par l'utilisateur le 2026-12-30** : une vraie mise en veille et un vrai verrouillage ne comptent pas.

**Pas encore essayé** : 10 minutes chronométrées dans le vrai Lightroom et dans Affinity.

### Phase 2 : Émulateurs et classement

- [x] `TitleParser`, alias, repli sur le nom du dossier, délai de stabilité
- [x] Préréglage Fritchii
- [x] Préréglages d'autres émulateurs : yuzu et Ryujinx
- [x] Deux vrais jeux l'un après l'autre dans le même émulateur (essai de l'utilisateur)
- [x] Assistant « Ajouter un émulateur » : choisir une fenêtre ouverte, sélectionner le nom du jeu dans son titre, et l'app écrit la règle
- [x] Apps inconnues, d'abord dans une page « À classer », puis comptées d'office depuis la version 0.1.1
- [x] Plusieurs apps ouvertes en même temps sont toutes suivies, depuis la version 0.1.2
- [x] Temps d'écran à l'accueil et deux temps dans chaque fiche, depuis la version 0.2.0. Le réglage « ouvert ou utilisé » n'a plus de raison d'être
- [x] Demandes de l'utilisateur : réglage pour compter un logiciel même en arrière-plan, MATLAB, bouton d'alimentation

**Tests obligatoires :** titres Fritchii avec versions et cartes graphiques différentes, nom de jeu contenant `:`, `-` ou des parenthèses, titre sans jeu, titre qui clignote pendant un chargement, deux copies du même émulateur.

**Réussite :** lancer un jeu puis un autre dans Fritchii donne deux sessions au bon nom, et rien sur l'émulateur sauf le temps au menu.

**Vérifié le 2026-12-28** sur la version publiée, avec de faux émulateurs aux titres réels : deux jeux l'un après l'autre, titre qui clignote, retour au menu, deux copies de Fritchii en même temps que yuzu et Ryujinx, début et fin exacts à la seconde. Émulateur inconnu ajouté par l'assistant, app classée, ignorée puis reprise, réglage de comptage, les deux choix du bouton d'alimentation. Vrai MATLAB R2026b : 21 secondes mesurées sur 21. Agent à 3,2 Mo de RAM avec trois émulateurs ouverts et 100 changements de titre.

**Confirmé par l'utilisateur le 2026-12-30** : deux vrais jeux lancés dans le même émulateur ont chacun leur temps.

**Pas encore essayé** : un vrai jeu dans chacun des autres émulateurs. Leurs titres viennent de leur code source.

### Phase 3 : Interface et statistiques

- [x] `StatsService` complet et ses tests, dont les deux jours de changement d'heure
- [x] Accueil : chrono, périodes, comparaison, graphique, classement
- [x] Choix de dates personnalisées, flèches période précédente et suivante
- [x] États vides soignés : première ouverture, période sans données
- [x] Générateur de données d'exemple, réservé au développement (`tools/SampleData.cs`)
- [x] Demandes de l'utilisateur : programmes courants reconnus d'office, groupes et leur récapitulatif, interface en anglais
- [x] Frise de la journée dans le journal, depuis la version 0.3.0
- [x] Bilan de l'année et son image, depuis la version 0.3.0
- [x] Logo « ocmj » au bas des réglages, depuis la version 0.3.0
- [x] Animations, depuis la version 0.4.0

**Réussite :** le total de chaque période correspond à un calcul fait à la main; l'année s'affiche en moins de 200 ms avec 5 ans de données; l'utilisateur approuve l'apparence.

**Vérifié le 2026-12-28** sur la version publiée, avec cinq ans de données inventées (4 358 sessions) : les totaux du mois, de l'année et depuis toujours égalent un calcul séparé fait en Python sur la base. Le jour et la semaine étaient vides dans ces données : leur calcul est couvert par les tests. L'année s'affiche 25 ms après l'appui sur une touche. Base de l'étape 2 convertie sans perte, faux Fritchii avec deux jeux suivi en direct, petite fenêtre, français et anglais. Agent entre 2,9 et 3,4 Mo de RAM; fenêtre entre 47 et 94 Mo pendant qu'elle est ouverte.

**Frise et bilan, vérifiés le 2026-12-29** sur la version publiée, avec cinq ans de données inventées : total, mois le plus chargé, plus longue session, plus longue série, nombre d'apps et de sessions égaux à un calcul séparé fait en Python; frise lue au clavier; image enregistrée par la boîte de Windows. Le passage de la souris a été vérifié bloc par bloc dans le code, pas avec une vraie souris.

L'utilisateur a déclaré l'app finie le 2026-12-30, sans demander d'autre changement d'apparence.

### Phase 4 : Bibliothèque et corrections

- [x] Bibliothèque et fiche d'app
- [x] Journal : modifier, supprimer, avec annulation
- [x] Fusionner deux apps, par exemple un jeu joué sur Steam et sur émulateur
- [x] Icônes extraites des exécutables, image personnalisée au choix
- [x] Signaler les sessions de plus de 12 heures, souvent un jeu oublié ouvert

**Réussite :** corriger une session met à jour tous les totaux; une fusion conserve exactement la somme des deux temps.

**Vérifié le 2026-12-28** sur la version publiée, en comparant chaque fois l'accueil à un calcul séparé sur la base : session raccourcie puis annulée, session supprimée puis annulée, fusion (81 h 15 et 45 h 18 donnent 126 h 33, total inchangé), app renommée, app comptée autrement, app ignorée, groupes créés et modifiés.

### Phase 5 : Ajout de temps et import Steam

- [x] Fenêtre « Ajouter du temps » : app, durée, puis date précise, période ou « je ne sais plus quand »
- [x] Possibilité de créer sur place une app jamais détectée
- [x] Lecteur VDF tolérant et import décrit en 1.7
- [x] Marque visuelle distincte pour le temps ajouté, partout où il paraît : des rayures
- [x] Bouton « Ignorer » sur chaque app, page « Ignorées », raccourcis K et L
- [x] Comparer les jeux importés avec Steam (essai de l'utilisateur, 2026-12-30)

**Réussite :** cinq jeux importés affichent le même total que Steam; un second import ne change rien; le temps non daté est absent de la semaine, du mois et de l'année.

### Phase 6 : Réglages et finition

- [x] Démarrage avec Windows, sans fenêtre (`HKCU\...\Run` avec `--background`)
- [x] Pause du suivi et seuil d'inactivité, avec le choix « Jamais »
- [x] Choix du premier jour de la semaine : lundi, dimanche ou samedi
- [x] Sauvegarde quotidienne avec `VACUUM INTO`, 14 copies conservées, restauration
- [x] Export CSV et JSON
- [x] Navigation au clavier, noms pour lecteurs d'écran, mise à l'échelle de 100 à 200 %
- [x] Mémoire, fenêtre fermée, sur 24 heures (essai de l'utilisateur, 2026-12-30)

**Réussite :** après un redémarrage de l'ordinateur, le suivi reprend seul; une sauvegarde restaurée redonne les mêmes totaux; la mémoire ne grimpe pas sur 24 heures.

**Vérifié le 2026-12-29** sur toutes les pages, en français et en anglais, de 100 à 200 % et jusqu'à la plus petite fenêtre permise : aucun contrôle sans nom, aucun texte coupé, tout s'atteint avec Tab et l'élément choisi est toujours entouré. Mémoire de l'agent : elle grimpait lentement, et dépassait 7 Mo réservés après 8 minutes d'une charge extrême (un lancement toutes les 1,3 seconde, titres qui changent sans arrêt). Après correction, elle s'arrête à 5,3 Mo réservés et 3,5 Mo occupés, sans bouger de la 6e à la 11e minute, avec 0,005 % du processeur.

**« Jamais », vérifié le 2026-12-30** : deux agents côte à côte pendant 45 secondes sans aucun geste, 45 secondes comptées avec « Jamais » et 0 avec un délai de 4 secondes.

**Pas encore essayé** : la reprise du suivi après un vrai redémarrage de l'ordinateur.

### Phase 7 : Installateur et version 1.0

- [x] Installateur Velopack sans droits administrateur, mises à jour par GitHub Releases
- [x] Décider si la fenêtre embarque .NET ou l'installe au besoin : elle l'embarque (voir 1.9)
- [x] Désinstallation qui demande s'il faut garder les données
- [x] README en anglais, avec captures d'écran et données d'exemple
- [x] README : lien de téléchargement, mises à jour, désinstallation et explication de l'avertissement de Windows
- [x] Notes de version en anglais (`docs/release-notes.md`), affichées sur la page de la version
- [x] Choix d'une licence par l'utilisateur : MIT, sauf le logo et le nom « ocmj » (`TRADEMARKS.md`)

**Réussite :** installer, mettre à jour et désinstaller fonctionnent sur un compte Windows neuf, et une mise à jour garde les données.

**Vérifié le 2026-12-29**, dans un dossier d'essai de la machine de développement : installation en 2 secondes, mise à jour de 0.1.0 à 0.1.1 lancée depuis les réglages (5 secondes, données gardées, fenêtre rouverte), désinstallation avec les deux réponses. L'entrée de démarrage est retirée elle aussi. La recherche de mise à jour a interrogé le vrai GitHub, qui n'a encore aucune version à proposer.

**Pas encore essayé** : la même chose sur un compte Windows neuf, et une mise à jour depuis une vraie version publiée sur GitHub. La première occasion est le passage de 0.4.0 à 1.0.0 sur la machine de l'utilisateur.

L'installateur n'est pas signé : Windows affiche un avertissement SmartScreen au premier lancement. C'est le choix de l'utilisateur, car un certificat est payant. Le README l'explique.

### Version 1.1.0

Demandes de l'utilisateur du 2026-12-31 :

- [x] Démarrer avec Windows et ouvrir aussi la fenêtre, au choix
- [x] Menu de gauche rangé, qui paraît à l'approche de la souris ou par un bouton à trois barres
- [x] Mode essentiel sur l'accueil

**Réussite :** après un redémarrage, la fenêtre s'ouvre si le réglage le demande; le menu ne gêne jamais et s'atteint aussi au clavier; le mode essentiel montre une seule app, la bonne, et reste choisi d'une ouverture à l'autre.

**Vérifié le 2026-12-31**, sur la version publiée et des données inventées, avec une souris simulée : ouverture et fermeture du menu de toutes les façons prévues, mode essentiel de 620 sur 440 à 1920 sur 1040 points, app au premier plan, changement d'app affiché en moins d'une seconde, dernière app active, choix gardé après un redémarrage de RedTime. L'agent n'a pas grossi : 3,3 Mo.

**Pas encore essayé** : l'ouverture de la fenêtre après un vrai redémarrage de Windows, et le menu avec une vraie souris.

---

## 3. Risques

| Risque | Réponse |
|---|---|
| Un émulateur change le format de son titre | Règles modifiables par l'utilisateur, repli sur le dossier, temps gardé sous « Menu » et réattribuable |
| Un jeu protégé refuse l'accès à son chemin | Se contenter du nom d'exécutable, toujours lisible |
| Steam change `localconfig.vdf` | Lecteur tolérant, message clair, saisie à la main toujours possible |
| Une app oubliée ouverte gonfle les heures | Signalement après 12 heures pour un jeu, session modifiable, et réglage pour ne compter un logiciel que lorsqu'il sert |
| Perte de la base | WAL, sauvegardes quotidiennes, export |

## 4. Hors de la version 1.0

Synchronisation entre ordinateurs, application mobile, suivi des sites web, limites de temps, statut Discord, suivi sur consoles. Ne rien construire pour ces idées sans demande de l'utilisateur.

## 5. Questions ouvertes

Aucune.
