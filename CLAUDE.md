# RedTime

Application Windows qui mesure le temps passé sur les jeux **et** les logiciels, y compris ce que Steam ne voit pas : jeux lancés dans un émulateur, Lightroom, Affinity, etc. Elle tourne en arrière-plan et s'ouvre pour montrer des statistiques.

**État : conception terminée, aucun code écrit.** Le plan de réalisation est dans [docs/PLAN.md](docs/PLAN.md). Mettre cette ligne à jour à la fin de chaque phase.

## Pourquoi ce projet existe

Steam compte bien le temps de ses propres jeux, mais rien d'autre. Le besoin précis :

1. **Émulateurs.** Un seul programme (ex. Fritchii) fait tourner un jeu, puis un autre. Le temps doit aller au **jeu**, pas à l'émulateur. C'est la fonction la plus importante du projet.
2. **Logiciels hors Steam.** Lightroom Classic, Affinity et autres.
3. **Temps déjà joué.** Pouvoir ajouter du temps à la main, par exemple les heures déjà accumulées sur un jeu Steam.
4. **Une belle interface**, avec des statistiques par jour, semaine, mois, année, depuis toujours, ou sur une période choisie.

## Vocabulaire

| Terme | Sens |
|---|---|
| **App** | Tout ce qui est suivi. Son type est `game`, `software` ou `emulator`. |
| **Émulateur** | Une app conteneur. Son temps est attribué au jeu détecté dedans. |
| **Session** | Une période continue où une app est ouverte (début, fin). |
| **Temps ouvert** | L'app tourne, peu importe la fenêtre au premier plan. C'est ce que Steam compte. |
| **Temps actif** | La fenêtre est au premier plan. Pour un logiciel, il faut aussi une activité clavier/souris récente. |
| **Entrée manuelle** | Temps ajouté par l'utilisateur ou importé de Steam. Datée, étalée sur une période, ou non datée. |
| **À classer** | App détectée mais pas encore acceptée ni ignorée par l'utilisateur. |

## Règles de comptage

Ces règles définissent le produit. Ne pas les changer sans l'accord de l'utilisateur.

- **Jeux : temps ouvert par défaut. Logiciels : temps actif par défaut.** Les deux mesures sont toujours enregistrées; le réglage choisit seulement laquelle afficher, et il se change app par app.
- **Pas de détection d'inactivité pour les jeux.** `GetLastInputInfo` ignore les manettes : un joueur à la manette paraîtrait inactif.
- **Logiciels : pause après 5 minutes** sans clavier ni souris (réglable).
- **Veille, hibernation ou session verrouillée : rien ne compte.**
- **Le temps non daté n'apparaît que dans « Depuis toujours ».** Il ne doit jamais gonfler une semaine ou une année.
- **Le total est la somme des apps.** Deux apps ouvertes en même temps comptent toutes les deux, comme sur Steam.
- **Un import Steam se remplace, il ne s'additionne pas.** Réimporter ne doit jamais doubler les heures.
- **Une session coupée par un plantage** se termine au dernier battement enregistré, jamais à l'heure du redémarrage.

## Pile technique

| Besoin | Choix |
|---|---|
| Langage et runtime | C# sur **.NET 10 (LTS)** |
| Interface | WPF, avec WPF-UI pour le style Windows 11 |
| Architecture UI | MVVM avec CommunityToolkit.Mvvm |
| Graphiques | LiveCharts2 (SkiaSharp) |
| Icône près de l'horloge | H.NotifyIcon.Wpf |
| Données | SQLite (Microsoft.Data.Sqlite) + Dapper |
| Appels Windows | CsWin32 (génère les P/Invoke) |
| Tests | xUnit v3 |
| Installateur et mises à jour | Velopack + GitHub Releases |

Rester sur .NET 10 et les paquets `Microsoft.*` en **10.0.x**. NuGet propose déjà la version 11, qui n'est pas LTS.

**Pourquoi pas Electron ou un service Windows ?** L'app reste ouverte pendant les jeux, donc elle doit être légère. Un service Windows tourne dans une session isolée et ne voit pas les fenêtres de l'utilisateur, ce qui empêche de lire le titre des émulateurs.

## Architecture

Un seul processus, une seule instance. Une seconde ouverture affiche la fenêtre de la première.

```
src/RedTime.Core      net10.0          Règles de comptage, moteur de suivi, statistiques. Aucun appel Windows.
src/RedTime.Platform  net10.0-windows  Processus et fenêtres, SQLite, lecture de Steam.
src/RedTime.App       net10.0-windows  WPF : icône, fenêtre, pages, réglages.
tests/RedTime.Tests                    Tests, surtout sur Core.
```

Dépendances permises : `App → Platform → Core`. `Core` ne dépend de rien, ce qui permet de tester tout le comptage avec une horloge simulée.

Trajet d'une mesure :

```
Windows → SystemSnapshot (toutes les 2 s) → AppResolver (quelle app ? quel jeu ?)
        → TrackerEngine (ouvre, prolonge, ferme) → SQLite → StatsService → interface
```

## Pièges connus

Vérifiés sur la machine cible le 2026-12-28, sauf mention contraire.

- **Fritchii s'exécute sous le nom `lichii.exe`**, sans nom de produit dans ses métadonnées. Format du titre avec un jeu lancé :
  `Fritchii | v5.7 | Clang 22.1.8 | <Nom du jeu> (64-bit) | Nvidia`
- **Un même émulateur peut être installé en plusieurs copies**, une par dossier de jeu. Le reconnaître par **nom d'exécutable**, jamais par chemin complet.
- **Affinity est une app du Microsoft Store (MSIX).** Son chemin contient le numéro de version et change à chaque mise à jour. L'identifier par *package family name* : `Canva.Affinity_8a0j1tnjnt4a4`.
- **Steam garde les temps de jeu en local** dans `userdata/<id>/config/localconfig.vdf` (clés `Playtime` et `LastPlayed`). Aucune clé d'API requise. Fichier en lecture seule pour nous.
- **Un PID est réutilisé par Windows.** Identifier un processus par `(PID, heure de création)`.
- **Données de développement.** Lancée depuis l'app de bureau Claude, RedTime verrait une copie privée de `%LOCALAPPDATA%` et du registre `HKCU`. En développement, toujours passer `--data-dir .devdata`, et faire tester le démarrage automatique par l'utilisateur depuis son propre terminal.

## Interdits

- **Ne jamais injecter de code dans un autre processus ni lire sa mémoire.** Un anti-triche pourrait bannir l'utilisateur. Seuls accès permis : liste des processus, `PROCESS_QUERY_LIMITED_INFORMATION`, titre de fenêtre, hooks `WINEVENT_OUTOFCONTEXT`.
- **Ne jamais demander les droits administrateur.**
- **Ne jamais écrire dans les fichiers de Steam.**
- **Ne jamais enregistrer le titre des fenêtres** hors émulateurs : il peut contenir un nom de document ou de contact. Pour un émulateur, garder seulement le nom du jeu extrait.
- **Aucune donnée ne quitte l'ordinateur** sans une action explicite de l'utilisateur.
- **Ne jamais commiter** de base de données, de journal ou de donnée personnelle : le dépôt est public.

## Conventions

- Code, noms de fichiers et de tables en **anglais**. Textes de l'interface, documentation et commits en **français**.
- Textes de l'interface dans `Strings.resx`, jamais écrits en dur dans le XAML.
- Dates stockées en **UTC** (secondes Unix). Conversion en heure locale seulement pour l'affichage et le découpage en jours.
- Durées mesurées avec une horloge monotone, pas en soustrayant deux heures système.
- `Nullable` activé et avertissements traités comme des erreurs.
- Toute règle de comptage a un test dans `RedTime.Tests`, avec une horloge simulée.
- Tout changement de schéma passe par une migration numérotée (`PRAGMA user_version`).

## Commandes

Valides à partir de la fin de la phase 0 :

```powershell
dotnet build
dotnet test
dotnet run --project src/RedTime.App -- --data-dir .devdata
```

## Façon de travailler

- Suivre les phases de [docs/PLAN.md](docs/PLAN.md) dans l'ordre et cocher les cases au fur et à mesure.
- Une phase est finie quand **tous** ses critères de réussite sont vérifiés dans la vraie app, pas seulement par les tests.
- Si une décision change, mettre à jour ce fichier et le plan dans le même commit.
- L'utilisateur parle français; lui répondre en français, sans jargon inutile.
