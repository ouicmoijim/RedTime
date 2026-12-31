# RedTime

Application Windows qui mesure le temps passé sur les jeux **et** les logiciels, y compris ce que Steam ne voit pas : jeux lancés dans un émulateur, Lightroom, Affinity, etc. Elle tourne en arrière-plan et s'ouvre pour montrer des statistiques.

**État : version 1.1.0 pour Windows (menu qui se range, mode essentiel, ouverture de la fenêtre avec Windows). L'utilisateur considère l'app comme finie depuis la 1.0.0, première version publique; la suite arrive par mises à jour.** Il a confirmé par de vrais essais les émulateurs, l'import Steam, la veille, le verrouillage et la mémoire sur 24 heures. Restent à voir : l'installation sur un compte Windows neuf, une première mise à jour depuis GitHub et la reprise après un redémarrage ([docs/essais.md](docs/essais.md)). La version Linux avance à part, dans la branche `linux`. Tout ce qui a une fenêtre compte d'office : jeux, logiciels, boutiques, dossiers. « Ignorer » enlève une app. RedTime connaît par leur nom une trentaine d'émulateurs, les jeux des principales boutiques et plus de cent logiciels. Le plan de réalisation est dans [docs/PLAN.md](docs/PLAN.md). Mettre cette ligne à jour à la fin de chaque phase.

## Pourquoi ce projet existe

Steam compte bien le temps de ses propres jeux, mais rien d'autre. Le besoin précis :

1. **Émulateurs.** Un seul programme (ex. Fritchii) fait tourner un jeu, puis un autre. Le temps doit aller au **jeu**, pas à l'émulateur. C'est la fonction la plus importante du projet.
2. **Logiciels hors Steam.** Lightroom Classic, Affinity et autres.
3. **Temps déjà joué.** Pouvoir ajouter du temps à la main, par exemple les heures déjà accumulées sur un jeu Steam.
4. **Une belle interface**, avec des statistiques par jour, semaine, mois, année, depuis toujours, ou sur une période choisie.
5. **Des groupes** créés par l'utilisateur (photographie, gaming, école), avec leur récapitulatif.

Le projet est né d'un besoin personnel, mais il est public : il doit servir à n'importe qui dès l'installation, sans réglage.

**Licence : MIT**, choisie pour que chacun puisse prendre le code et le modifier à son goût. Toute nouvelle dépendance doit être compatible et ajoutée à `THIRD-PARTY-NOTICES.txt`. **Le logo et le nom « ocmj » en sont exclus** (`TRADEMARKS.md`) : ne pas toucher au texte de `LICENSE`, pour que GitHub continue de reconnaître la licence.

## Vocabulaire

| Terme | Sens |
|---|---|
| **App** | Tout ce qui est suivi. Son type est `game`, `software` ou `emulator`. |
| **Émulateur** | Une app conteneur. Son temps est attribué au jeu détecté dedans. |
| **Session** | Une période continue où une app est ouverte (début, fin). |
| **Temps ouvert** | L'app tourne, peu importe la fenêtre au premier plan. C'est ce que Steam compte. Montré dans la fiche de l'app. |
| **Temps au premier plan** | La fenêtre est devant (`Active` dans le code). Pour un logiciel, il faut aussi un geste récent au clavier ou à la souris, ou une vidéo en cours. |
| **Temps d'écran** | La somme des temps au premier plan de toutes les apps. C'est le total de l'accueil. |
| **Frise** | La bande de 0 h à 24 h du journal : l'app au premier plan à chaque moment (`DayTimeline`). |
| **Mode essentiel** | L'accueil réduit à l'app active (sinon la dernière), au temps d'écran du jour et au graphique. Une case près du graphique l'active, et le choix est gardé. |
| **Tiroir** | Le menu de gauche, rangé hors de la fenêtre (`Drawer`). |
| **Bilan** | La page d'une année, que l'utilisateur peut enregistrer en image. |
| **Entrée manuelle** | Temps ajouté par l'utilisateur ou importé de Steam. Datée, étalée sur une période, ou non datée. |
| **Ignorer** | Bouton sur chaque app, ou touche **L** (Loose) sur l'app pointée. Elle n'est plus comptée, mais son temps est gardé. La page « Ignorées » ou la touche **K** (Keep) la ramène. |
| **Effacer** | Ne plus compter une app et supprimer son temps pour de bon. Seulement depuis sa fiche, après confirmation. |
| **Groupe** | Des apps rangées ensemble par l'utilisateur. Une app peut être dans plusieurs groupes. |
| **Fusion** | Deux apps qui n'en font plus qu'une, avec la somme de leurs temps. Sans retour possible. |

## Règles de comptage

Ces règles définissent le produit. Ne pas les changer sans l'accord de l'utilisateur.

- **Tout compte d'office.** Une app inconnue entre dans la bibliothèque dès qu'elle montre une fenêtre, sans rien demander. L'utilisateur ignore ce qu'il ne veut pas. Ne sont pas des apps : RedTime, les installateurs, les rouages de Windows et ce qui s'affiche par-dessus un jeu.
- **Explorateur, outils de Windows et navigateurs : ouverts seulement tant qu'ils ont une fenêtre.** Leur programme tourne souvent sans que l'utilisateur l'ait ouvert.
- **L'accueil montre le temps au premier plan, la fiche d'une app montre les deux temps.** L'accueil dit sur quoi l'utilisateur travaille et donne ses heures d'écran; la fiche ajoute le temps où l'app est simplement ouverte. C'est le choix de l'utilisateur depuis la version 0.2.0. La bibliothèque, les groupes et le journal suivent l'accueil. Les deux temps sont enregistrés depuis le début : rien à régler, et le passé suit la même règle.
- **Pas de détection d'inactivité pour les jeux.** `GetLastInputInfo` ignore les manettes : un joueur à la manette paraîtrait inactif.
- **Un logiciel laissé au premier plan cesse de compter après 5 minutes** sans clavier ni souris (réglable), sauf pendant une vidéo ou un appel. Sans effet sur le temps ouvert. Avec le choix « Jamais », il compte tant qu'il est devant, sauf en veille ou verrouillé.
- **Une session de plus de 12 heures est signalée** : temps ouvert pour un jeu, temps au premier plan pour un logiciel. Laisser sa messagerie ouverte toute la journée est normal.
- **Veille, hibernation ou session verrouillée : rien ne compte.**
- **Le temps non daté n'apparaît que dans « Depuis toujours ».** Il ne doit jamais gonfler une semaine ou une année.
- **Le temps d'écran ne dépasse jamais les heures écoulées** : une seule app est au premier plan à la fois. Les temps ouverts, eux, se chevauchent. Seul le temps ajouté à la main peut s'y superposer. Il compte dans les deux temps.
- **Une app dans deux groupes compte dans les deux.** La somme des groupes peut donc dépasser le total.
- **Un import Steam se remplace, il ne s'additionne pas.** Réimporter ne doit jamais doubler les heures.
- **Une app ignorée n'est ni comptée ni enregistrée** tant qu'elle l'est. Son temps d'avant revient avec elle.
- **La frise donne chaque tranche de 5 minutes à l'app la plus utilisée.** Son infobulle dit combien de temps les autres y ont pris, pour que rien ne disparaisse. Une pause de moins de 5 minutes ne s'y voit pas. Le temps ajouté à la main y paraît rayé s'il a une heure de début, sans jamais cacher ce que RedTime a mesuré.
- **Le mode essentiel suit les mêmes règles que l'accueil.** Le compteur est le temps au premier plan de la session en cours, le total est celui de la journée. Les filtres sont ignorés, puisqu'on ne les y voit pas.
- **Une pause demandée arrête tout** jusqu'à la reprise, ou jusqu'au prochain démarrage de RedTime : une pause oubliée ferait perdre des jours.
- **Une session coupée par un plantage** se termine au dernier battement enregistré, jamais à l'heure du redémarrage.

## Pile technique

| Besoin | Choix |
|---|---|
| Langage et runtime | C# sur **.NET 10 (LTS)** |
| Agent d'arrière-plan | Win32 direct, compilé en natif (**NativeAOT**) |
| Fenêtre | WPF, styles et graphiques écrits à la main, sans bibliothèque d'interface |
| Données | SQLite (Microsoft.Data.Sqlite), SQL direct sans ORM |
| Appels Windows | CsWin32 (génère les P/Invoke), `allowMarshaling: false` |
| Tests | xUnit v3 |
| Installateur et mises à jour | Velopack + GitHub Releases. La fenêtre embarque .NET : l'installer à part demanderait les droits administrateur |

Rester sur .NET 10 et les paquets `Microsoft.*` en **10.0.x**. NuGet propose déjà la version 11, qui n'est pas LTS.

**Pourquoi pas un service Windows ?** Il tourne dans une session isolée et ne voit pas les fenêtres de l'utilisateur, ce qui empêche de lire le titre des émulateurs.

## Légèreté

RedTime reste ouverte pendant les jeux : consommer peu est une exigence du produit, pas une finition. Mémoire privée mesurée le 2026-12-28, en arrière-plan :

| Architecture | RAM |
|---|---|
| Un seul programme avec WPF-UI et LiveCharts2 (plan d'origine) | 68,5 Mo |
| Un seul programme WPF sans bibliothèque | 18 à 22 Mo |
| **Agent natif séparé (retenu)** | **2,3 Mo**, 0 ms de processeur sur 25 s |

Avec tout ce qui a été ajouté jusqu'à l'étape 7, l'agent occupe **3,1 Mo** au repos (4,9 Mo réservés auprès de Windows), 16 ms de processeur sur 20 s. Sous une charge extrême, 3,5 Mo (5,3 Mo réservés). Mesuré le 2026-12-29. Compter toute app dès sa fenêtre (0.1.1) n'a rien ajouté : 3,2 Mo pour les deux versions, mesurées côte à côte sur le vrai bureau. Version 0.2.0 : 3,3 Mo et 47 ms de processeur sur 63 s, avec de vraies apps ouvertes. Version 0.3.0 : 3,4 Mo. Version 1.0.0 : 3,4 Mo (5,3 Mo réservés).

Il y a deux façons de mesurer, à ne pas mélanger : la mémoire **occupée** (`WorkingSetPrivate`, celle du Gestionnaire des tâches), qui sert pour la limite, et la mémoire **réservée** (`PrivateBytes`), qui sert à voir si elle grimpe avec le temps.

Limites à respecter, à remesurer à la fin de chaque étape : **agent sous 5 Mo de RAM privée et sous 0,1 % du processeur**, aucune écriture sur le disque quand rien n'est suivi.

- **L'agent ne charge jamais WPF.** La fenêtre est un autre programme, qui se termine quand on la ferme.
- **Attendre plutôt que vérifier en boucle.** Préférer un événement Windows à une minuterie. Une minuterie doit être tolérante (`SetCoalescableTimer`) et s'arrêter quand elle ne sert à rien.
- **Pas de nouvelle dépendance** sans mesurer son coût. Dans `Core` et `Platform`, rien qui exige la réflexion : l'agent est compilé en natif.
- **Fenêtre : dessin par le processeur** (`SoftwareOnly`), pour laisser la carte graphique au jeu. Pas d'ombre floue ni de fenêtre transparente. Pinceaux figés, listes virtualisées.
- **Animations : toutes passent par `Motion`**, dans la fenêtre seulement. Les permanentes ne changent que l'opacité ou un angle, à 15 ou 30 images par seconde, et s'arrêtent dès qu'une autre fenêtre est devant. Pendant un changement de page, l'ancienne n'est plus qu'une image et la nouvelle est mise en cache (`PageStage`). Fenêtre au repos : 1,3 % d'un seul cœur, mesuré le 2026-12-29. En mode essentiel, une app au premier plan : 1,5 %, mesuré le 2026-12-31. Ce mode reste ouvert toute la journée : entre deux relevés, son compteur avance sans relire la base.

## Palette

Choisie par l'utilisateur pour **toute** l'interface. Il n'y a pas de thème clair.

| Couleur | Rôle |
|---|---|
| `#801616` | Couleur principale : sélection, boutons, bordure de la fenêtre, jeux |
| `#000000` | Fond |
| `#161680` | Logiciels, en petite quantité |
| `#168016` | En cours, en petite quantité |

Sur du noir, `#801616` et `#161680` sont trop sombres pour un trait fin (contraste de 2,0 et 1,5). Pour les **graphiques et petits repères seulement**, utiliser les mêmes teintes plus vives, `#B52424` et `#4A4AE6`, validées pour le daltonisme. Le texte est toujours presque blanc, jamais coloré.

Source unique : `src/RedTime.App/Theme/Palette.xaml`. Le menu de l'agent et la barre de titre en recopient quelques valeurs.

**Logo « ocmj »**, la marque de l'utilisateur : `assets/ocmj.svg`, recopié dans `SettingsView.xaml`. Il paraît une seule fois, au bas des réglages. Il reste en `#801616` malgré ses traits fins : c'est le choix de l'utilisateur, et le nom est écrit dessous.

## Architecture

Deux programmes, une seule instance de chacun par dossier de données.

```
src/RedTime.Core      net10.0          Règles de comptage, moteur de suivi, statistiques. Aucun appel Windows.
src/RedTime.Platform  net10.0-windows  SQLite, dossier de données, échanges entre programmes, processus, Steam.
src/RedTime.Agent     net10.0-windows  RedTime.exe : natif, toujours ouvert. Icône, menu, suivi.
src/RedTime.App       net10.0-windows  ui/RedTime.UI.exe : la fenêtre WPF, ouverte à la demande.
tests/RedTime.Tests                    Tests, surtout sur Core.
tools/SampleData.cs                    Cinq ans de données inventées, pour le développement.
```

Dépendances permises : `Agent → Platform → Core` et `App → Platform → Core`. `Agent` et `App` ne se référencent pas. `Core` ne dépend de rien, ce qui permet de tester tout le comptage avec une horloge simulée.

**Échanges.** Chaque programme a une fenêtre invisible au nom connu, et l'autre lui poste un message (`InstanceSignal`). Les données passent par la base SQLite en mode WAL : l'agent écrit les sessions, la fenêtre écrit les réglages, le choix des apps, les groupes et le temps ajouté, puis le signale (`ConfigChanged`). La fenêtre peut aussi corriger une session, seulement si elle est terminée.

- Lancer `RedTime.exe` une seconde fois ramène la fenêtre du premier.
- Fermer la fenêtre ne quitte pas RedTime. « Éteindre », dans le menu de l'icône ou sous le bouton d'alimentation de la fenêtre, arrête les deux programmes.
- La fenêtre lancée seule démarre l'agent.
- Le démarrage avec Windows tient dans une seule entrée du registre : `RedTime.exe --background` pour l'icône seule, `RedTime.exe` pour ouvrir aussi la fenêtre. Il n'y a pas d'autre réglage à tenir d'accord avec elle (`StartupEntry`).
- Une mise à jour se fait depuis les réglages : la fenêtre télécharge, arrête l'agent, attend qu'il ait tout enregistré, puis laisse Velopack remplacer les fichiers et relancer RedTime.
- L'installateur lance `RedTime.exe` avec `--veloapp-…`. L'agent y répond lui-même (`Installation.cs`), sans charger Velopack. À la désinstallation, une copie de l'agent dans `%TEMP%` demande s'il faut garder les données (`--farewell`).
- Une restauration se fait quand plus rien n'a la base ouverte : la fenêtre note la copie choisie, l'agent ferme tout, remplace la base, puis repart (`InstanceCommand.Restore`).

Trajet d'une mesure :

```
Windows → ProcessTable (qu'est-ce qui tourne ?) → AppResolver (quelle app ? quel jeu ?)
        → TrackerEngine (ouvre, ferme) → SessionRecorder → SQLite → SessionReader → fenêtre
```

## Pièges connus

Vérifiés sur la machine cible le 2026-12-28, sauf mention contraire.

- **Fritchii s'exécute sous le nom `lichii.exe`**, sans nom de produit dans ses métadonnées. Format du titre avec un jeu lancé :
  `Fritchii | v5.7 | Clang 22.1.8 | <Nom du jeu> (64-bit) | Nvidia`
- **Le titre de Fritchii suit le même format que celui de yuzu.** Il est fait de morceaux séparés par `|`, dont le nombre change avec les versions : chercher `Jeu (64-bit)`, jamais une position.
- **Une propriété animée doit avoir sa valeur finale comme valeur de base.** Hors de l'écran (image du bilan) ou sans animations, le contrôle se dessine alors tout de suite à sa place. Un graphique ne remonte de zéro que si la page s'ouvre ou si la période change, jamais à une simple mise à jour.
- **Une vue qui calcule ses tailles le fait dans `MeasureOverride`**, pas après l'affichage : sinon elle est dessinée une première fois sans taille, et `FormattedText` plante avec une police de 0.
- **Un menu WPF qui s'ouvre prend la souris avant d'annoncer qu'il est ouvert.** La fenêtre croit que la souris est partie : tout ce qui se ferme à ce moment doit pouvoir annuler sa fermeture (`Drawer.IsHeld`).
- **Windows peut avoir ses propres animations désactivées** (`ClientAreaAnimation`), comme sur la machine cible. RedTime ne suit pas ce réglage, sinon les animations demandées par l'utilisateur ne se verraient jamais chez lui. Elle a le sien, « Animations ».
- **Un même émulateur peut être installé en plusieurs copies**, une par dossier de jeu. Le reconnaître par **nom d'exécutable**, jamais par chemin complet.
- **Affinity est une app du Microsoft Store (MSIX).** Son chemin contient le numéro de version et change à chaque mise à jour. L'identifier par *package family name* : `Canva.Affinity_8a0j1tnjnt4a4`.
- **Steam garde les temps de jeu en local** dans `userdata/<id>/config/localconfig.vdf` (clé `Playtime`, en minutes). Aucune clé d'API requise. Fichier en lecture seule pour nous. Steam ne l'écrit pas aussitôt : il peut être en retard tant que Steam est ouvert.
- **Les noms des jeux Steam** sont dans `appcache/appinfo/appinfo_XX.vdf`, un format binaire : index, table de textes, puis une fiche par titre précédée d'une empreinte de 20 octets. Une entrée de l'index peut être plus longue que les autres : la suivante se retrouve par la position annoncée des données. Voir `SteamAppInfo`.
- **SQLite ne met en minuscules que les lettres sans accent.** Pour comparer des noms, le faire en C# (`OrdinalIgnoreCase`).
- **MATLAB a deux exécutables** : `MATLAB.exe` (calcul et fenêtre principale) et `MATLABWindow.exe` (autres fenêtres). `MathWorksServiceHost` tourne en permanence, même sans MATLAB : ne pas le suivre.
- **Le PID 0 veut dire deux choses** : aucune fenêtre au premier plan, et le processus inactif de Windows. Ne jamais l'associer à une app.
- **Un PID est réutilisé par Windows.** `ProcessTable` garde un accès ouvert sur chaque processus suivi, ce qui réserve son numéro et donne son heure de fin exacte.
- **Windows fait tourner ses propres programmes sous l'identité d'une app du Store** (`RuntimeBroker.exe`, `dllhost.exe`). Ils survivent 30 secondes à l'app, ou tournent sans elle pour un aperçu de fichier. `AppResolver` ignore l'identité de tout ce qui vient de `System32` ou `SysWOW64`.
- **uTorrent Web n'a aucune fenêtre** : son écran s'ouvre dans le navigateur. Il n'a donc que du temps ouvert, visible dans la bibliothèque et dans sa fiche. Un programme inconnu du même genre, avec seulement une icône près de l'horloge, n'est pas détecté.
- **Windows dit qu'une app garde l'écran allumé, sans dire laquelle** (`CallNtPowerInformation`, `SystemExecutionState`, bit `ES_DISPLAY_REQUIRED`). C'est ainsi que RedTime devine une vidéo ou un appel, sans droits administrateur. Un outil qui empêche l'écran de s'éteindre toute la journée supprime donc la pause.
- **Une fenêtre sur un autre bureau virtuel est « cachée » par Windows** (`DWMWA_CLOAKED` = 2), comme une app du Store en veille. La première est ouverte, pas la seconde. Voir `OpenWindows`.
- **La fenêtre de Steam appartient à `steamwebhelper.exe`**, pas à `steam.exe`.
- **Steam vend aussi des logiciels** (Blender, Krita). Ils seraient comptés comme des jeux sans la liste de `KnownApps`.
- **Les titres des émulateurs ajoutés d'office viennent de leur code source**, pas d'un vrai jeu lancé ici. RetroArch, melonDS, DeSmuME, xemu, bsnes, BlueStacks et LDPlayer n'affichent pas le nom du jeu.
- **L'automatisation de Windows (UIA) attend 2 secondes à chaque clic simulé** sur un bureau séparé. Ne pas y voir une lenteur de RedTime : mesurer un affichage avec une touche postée et une capture.
- **Données de développement.** Lancée depuis l'app de bureau Claude, RedTime verrait une copie privée de `%LOCALAPPDATA%` et du registre `HKCU`. En développement, toujours passer `--data-dir .devdata`. Deux dossiers différents donnent deux instances indépendantes. Faire tester le démarrage automatique par l'utilisateur depuis son propre terminal.
- **La compilation native appelle les outils C++ de Visual Studio**, qui cherchent `vswhere.exe` dans le PATH. `build/publish.ps1` l'ajoute.
- **L'identifiant Velopack est `RedTimeApp`, jamais `RedTime`.** Velopack s'installe dans `%LOCALAPPDATA%\<identifiant>` et efface tout ce dossier à la désinstallation, alors que les données sont dans `%LOCALAPPDATA%\RedTime`.
- **Velopack tue tout ce qui tourne dans le dossier d'installation.** Tout programme qui doit survivre à une désinstallation tourne ailleurs.
- **.NET attend longtemps avant de libérer la mémoire.** Son seuil dépend du cache du processeur : jusqu'à 20 Mo sur un modèle récent. L'agent montait donc peu à peu pendant les longues parties. `System.GC.Gen0MaxBudget`, dans `RedTime.Agent.csproj`, le fixe à 256 Ko. Une mesure de 30 secondes ne montre pas ce genre de défaut.
- **L'heure des fichiers avance par bonds.** Deux écritures de suite portent souvent la même date : une égalité ne prouve pas que rien n'a changé.
- **Le compilateur natif fourni avec le SDK 10.0.300 a une faille connue** (GHSA-p3jp-9v83-76w9). `RedTime.Agent.csproj` force une version corrigée.

## Interdits

- **Ne jamais injecter de code dans un autre processus ni lire sa mémoire.** Un anti-triche pourrait bannir l'utilisateur. Seuls accès permis : liste des processus, `PROCESS_QUERY_LIMITED_INFORMATION`, titre de fenêtre, hooks `WINEVENT_OUTOFCONTEXT`.
- **Ne jamais demander les droits administrateur.**
- **Ne jamais écrire dans les fichiers de Steam.**
- **Ne jamais enregistrer le titre des fenêtres** hors émulateurs : il peut contenir un nom de document ou de contact. Pour un émulateur, garder seulement le nom du jeu extrait.
- **Aucune donnée ne quitte l'ordinateur** sans une action explicite de l'utilisateur. Chercher une mise à jour se fait sur un clic, ou à l'ouverture de la fenêtre si l'utilisateur l'a demandé dans les réglages.
- **Ne jamais commiter** de base de données, de journal ou de donnée personnelle : le dépôt est public. Cela comprend le vrai nom, le courriel et les dossiers de l'utilisateur, et la liste de ses jeux. Seule exception, voulue par l'utilisateur : le lien vers son site au bas du README, dont l'adresse contient son nom. Les commits portent son pseudonyme et son adresse anonyme GitHub. Une version `Release` ne contient pas le chemin du code source (`PathMap`).

## Conventions

- **Langue.** Ce qui présente RedTime au public est en **anglais** : README, page du dépôt, notes de version. L'interface existe dans les **deux langues**, selon Windows ou le réglage. Le reste est en **français** : commentaires, `docs/`, ce fichier, commits. Les noms dans le code (classes, fichiers, tables) restent en anglais.
- **Le README reste général** : ne nommer ni boutique, ni jeu, ni émulateur, ni logiciel suivi. Y annoncer seulement ce qui marche déjà, et mettre le reste sous « Coming next ».
- Textes de l'interface dans le fichier `Strings.cs` de chaque programme, sous la forme `Pick("français", "English")`, jamais en dur dans le XAML ni ailleurs dans le code. Pas de `.resx`, pour ne rien charger à l'exécution.
- Dates stockées en **UTC** (secondes Unix). Conversion en heure locale seulement pour l'affichage et le découpage en jours.
- Une horloge monotone surveille l'heure système : si les deux divergent de plus de 5 secondes, la session est coupée. Une durée ne dépend donc jamais d'un changement d'heure.
- `Nullable` activé et avertissements traités comme des erreurs.
- Toute règle de comptage a un test dans `RedTime.Tests`, avec une horloge simulée.
- Tout changement de schéma passe par une migration numérotée (`PRAGMA user_version`).

## Commandes

```powershell
dotnet build
dotnet test
dotnet run --project src/RedTime.Agent -- --data-dir .devdata
dotnet run tools/SampleData.cs -- .devdata   # données inventées, dans un dossier sans base
./build/publish.ps1               # version finale dans artifacts/RedTime, agent natif compris
./build/publish.ps1 -Name Essai   # à part, quand l'utilisateur se sert de artifacts/RedTime
./build/package.ps1               # installateur dans Releases, sans rien publier
```

**Publier une version.** Changer `Version` dans `Directory.Build.props`, récrire `docs/release-notes.md` (en anglais, seulement la nouvelle version), attendre que la vérification de `main` soit verte, puis pousser un tag `v` suivi de ce numéro. GitHub fabrique l'installateur et prépare une version **en brouillon** : seul l'utilisateur la rend publique.

**Essayer une mise à jour sans GitHub.** `REDTIME_UPDATE_SOURCE` remplace GitHub par un dossier d'installateurs, et `REDTIME_DATA_DIR` remplace `--data-dir` quand c'est l'installateur qui lance RedTime.

Publier depuis PowerShell : Git Bash perd la variable `ProgramFiles(x86)`, et la compilation native échoue. Mesurer les ressources seulement sur la version publiée.

L'utilisateur se sert souvent de la version dans `artifacts/RedTime` : ne pas l'arrêter ni la remplacer sans son accord.

## Façon de travailler

- Suivre les phases de [docs/PLAN.md](docs/PLAN.md) dans l'ordre et cocher les cases au fur et à mesure.
- Une phase est finie quand **tous** ses critères de réussite sont vérifiés dans la vraie app, pas seulement par les tests.
- Si une décision change, mettre à jour ce fichier et le plan dans le même commit.
- L'utilisateur parle français; lui répondre en français, sans jargon inutile.
