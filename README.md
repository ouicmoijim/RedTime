# RedTime

**Le compteur d'heures de Steam, mais pour tout le reste.**

RedTime mesure le temps passé sur tes jeux et tes logiciels Windows, même ceux que Steam ne connaît pas : jeux sur émulateur, Lightroom, Affinity et autres. L'app tourne discrètement en arrière-plan et s'ouvre quand tu veux voir tes statistiques.

> **État du projet : en construction.** RedTime compte déjà les jeux Steam, les jeux lancés dans Fritchii, yuzu et Ryujinx, et les logiciels de ton choix. Les statistiques détaillées arrivent à la prochaine étape. Il n'y a rien à télécharger pour l'instant.

## Ce que RedTime fera

- **Reconnaître le jeu dans l'émulateur.** Si Fritchii lance un jeu, puis un autre, chaque jeu reçoit son propre temps.
- **Suivre les logiciels.** Seul le temps où tu les utilises vraiment compte. Un réglage permet de compter aussi les heures où ils restent ouverts derrière.
- **Ajouter du temps passé.** À la main, ou en important les heures déjà affichées dans Steam.
- **Montrer des statistiques claires.** Par jour, semaine, mois, année, depuis toujours, ou entre deux dates.
- **Rester léger.** La partie qui tourne pendant que tu joues utilise environ 3 Mo de mémoire. La fenêtre est un programme séparé, qui disparaît quand tu la fermes.

## Comment le temps est compté

| | Ce qui compte par défaut |
|---|---|
| **Jeux** | Tout le temps où le jeu est ouvert, comme sur Steam |
| **Jeux sur émulateur** | Pareil, attribué au jeu et non à l'émulateur |
| **Logiciels** | Seulement quand la fenêtre est devant et que tu es actif |

Le temps s'arrête quand l'ordinateur est en veille ou verrouillé. Le mode de comptage des logiciels se change dans les réglages, pour tous ou un par un.

## Vie privée

Tout reste sur ton ordinateur, dans un seul fichier. Pas de compte, pas de serveur, pas de télémétrie. RedTime ne modifie aucun jeu et ne lit pas leur mémoire.

## Documentation

| Fichier | Pour qui |
|---|---|
| [docs/plan-resume.html](docs/plan-resume.html) | Le plan résumé et illustré. À télécharger puis ouvrir dans un navigateur : GitHub n'affiche que son code. |
| [docs/PLAN.md](docs/PLAN.md) | Le plan technique détaillé, phase par phase |
| [CLAUDE.md](CLAUDE.md) | La description complète du projet et ses règles |

## Technologies

C# et .NET 10 (agent compilé en natif), WPF, SQLite. Windows 10 et 11.

## Compiler le projet

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) :

```powershell
git clone https://github.com/ouicmoijim/RedTime.git
cd RedTime
dotnet run --project src/RedTime.Agent
```

Pour la version finale avec l'agent natif, il faut aussi les outils C++ de Visual Studio :

```powershell
./build/publish.ps1
```
