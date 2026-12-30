# RedTime pour Linux

Plan de la version Linux, destiné à Claude. Les règles de comptage de [CLAUDE.md](../CLAUDE.md) s'appliquent sans changement : une heure vaut la même chose sur les deux systèmes.

**Avancement**

Tout ce qui est coché est écrit, compilé et testé sous Windows : faux `/proc`, faux bureaux, fenêtre dessinée sans écran. **Rien n'a encore tourné sur un vrai Linux.** Une étape n'est finie que lorsque sa réussite est vérifiée sur un vrai système.

- [x] Étape L0 : Code commun séparé de Windows
- [ ] Étape L1 : Agent Linux
- [ ] Étape L2 : Bureaux pris en charge
- [ ] Étape L3 : Fenêtre
- [ ] Étape L4 : Paquets pour Fedora et CachyOS
- [ ] Étape L5 : Première version publique

## 1. Réponses prises en l'absence de l'utilisateur

L'utilisateur a demandé de supposer ses réponses, en restant « le plus général et ouvert au public ». Chacune peut encore changer.

| Question | Réponse prise | Pourquoi |
|---|---|---|
| Un autre dépôt ? | Non, le même | Une règle de comptage corrigée l'est partout. Même licence, mêmes tests |
| Quels bureaux ? | KDE Plasma et GNOME d'abord, puis Hyprland, Sway, Niri et X11 | CachyOS propose Plasma par défaut, Fedora propose GNOME et Plasma |
| Quelle interface ? | Avalonia pour Linux, WPF reste pour Windows | WPF n'existe pas sur Linux. La fenêtre de Windows marche et plaît : ne pas la remplacer |
| Quels paquets ? | RPM pour Fedora, PKGBUILD pour CachyOS et Arch, archive avec script pour les autres | Ce que chaque public utilise déjà |
| Flatpak ? | Non, au moins au début | Un Flatpak ne voit pas les autres programmes : RedTime ne pourrait rien mesurer |
| Quels processeurs ? | x86-64 d'abord, ARM64 ensuite | Tout le code le permet déjà |
| Droits administrateur ? | Jamais, comme sur Windows | Seule l'installation d'un paquet les demande, comme pour toute app |
| Mises à jour ? | Par le gestionnaire de paquets | C'est l'usage. Le bouton des réglages reste propre à Windows |
| Passer d'un système à l'autre ? | La base est la même | Quelqu'un qui a les deux systèmes peut copier son dossier de données |

## 2. Ce qui change, et ce qui ne change pas

| Partie | Linux |
|---|---|
| Moteur de comptage, statistiques, émulateurs, base, sauvegardes, export, import Steam | Le même code |
| Processus, fenêtres, inactivité, veille | À écrire : `RedTime.Platform/Linux` |
| Agent : icône, menu, boucle d'attente | À écrire : `RedTime.Agent.Linux` |
| Pages : ce qu'elles calculent | Le même code, lié depuis `RedTime.App` |
| Pages : leur dessin | À réécrire en Avalonia : `RedTime.App.Linux` |

```
src/RedTime.Platform      net10.0-windows et net10.0. Le dossier Windows va dans la première version, Linux dans la seconde.
src/RedTime.Agent.Linux   net10.0  redtime : natif, toujours ouvert.
src/RedTime.App.Linux     net10.0  ui/redtime-ui : la fenêtre Avalonia, ouverte à la demande.
packaging/                Fedora, Arch, extension GNOME, script d'installation.
```

Un même type porte le même nom dans `Windows` et dans `Linux` (`InstanceSignal`, `SingleInstance`, `StartupEntry`) : le code commun ne sait pas sur quel système il tourne. La version `net10.0` se compile et se teste aussi sur Windows, avec un faux `/proc`.

## 3. Observer Linux

### Processus

`/proc` suffit, sans droits particuliers.

| Besoin | Source |
|---|---|
| Liste | Les dossiers numérotés de `/proc` |
| Programme | Le lien `/proc/<pid>/exe`. Illisible pour les processus des autres : ils ne nous intéressent pas |
| Début | Champ 22 de `/proc/<pid>/stat`, en centièmes de seconde depuis le démarrage |
| Fin | Le processus a disparu, ou son heure de début a changé. Heure du constat : une fenêtre qui se ferme provoque un second regard |
| Flatpak, Snap, app du bureau | `/proc/<pid>/cgroup` : `app-flatpak-<id>-<pid>.scope`, `app-gnome-<id>-<pid>.scope` |
| Jeu Windows (Wine, Proton) | La ligne de commande commence par le chemin Windows du jeu |
| Jeu Steam | Un ancêtre nommé `reaper`, lancé avec `SteamLaunch AppId=<numéro>` |
| Nom lisible, genre | Le fichier `.desktop` : `Name`, `Categories=Game` |

**Ne pas lire `/proc/<pid>/environ` ni `/proc/<pid>/mem`.** La ligne de commande peut contenir un mot de passe : la lire seulement pour Wine et `reaper`, et n'en garder que le chemin ou le numéro.

Contrairement à Windows, un programme peut en devenir un autre sans changer de numéro (`exec`) : un script de lancement devient le jeu. Un processus de moins d'une minute est donc relu à chaque relevé.

### Fenêtre au premier plan

Wayland ne le dit à personne, par prudence. Chaque bureau a sa propre porte d'entrée, officielle :

| Bureau | Moyen | Réglage à faire |
|---|---|---|
| KDE Plasma | Un petit script donné à KWin par D-Bus. Il prévient RedTime à chaque changement | Aucun |
| GNOME | Une petite extension fournie avec RedTime | L'activer, puis rouvrir la session une fois |
| Hyprland, Sway, i3, Niri | Leur connexion prévue pour les outils | Aucun |
| X11 | `_NET_ACTIVE_WINDOW` et `_NET_CLIENT_LIST` | Aucun |

Le titre d'une fenêtre n'est demandé que pour un émulateur : sur KDE et GNOME, les autres ne quittent même pas le bureau.

### Inactivité, vidéo, veille

| Besoin | Source |
|---|---|
| Clavier et souris | `ext-idle-notify-v1` (KDE, Hyprland, Sway, Niri), `org.gnome.Mutter.IdleMonitor` (GNOME), `XScreenSaver` (X11) |
| Vidéo ou appel | `org.kde.Solid.PowerManagement.PolicyAgent`, `org.gnome.SessionManager`, et les demandes que Wayland prend déjà en compte |
| Veille | Signal `PrepareForSleep` de logind |
| Verrouillage | `LockedHint` de la session logind |
| Horloge monotone | `CLOCK_BOOTTIME`. Celle de .NET s'arrête pendant la veille |

### Icône près de l'horloge

`StatusNotifierItem`, reconnu par KDE et par la plupart des barres. GNOME n'en affiche pas sans extension : RedTime s'ouvre alors depuis la liste des apps, et s'éteint depuis sa fenêtre.

## 4. Étapes

### Étape L0 : Code commun séparé de Windows

- [x] `RedTime.Platform` en deux versions, `TrackingService` partagé entre les deux agents
- [x] Tests exécutés pour les deux versions
- [x] Noms Linux et identifiants Flatpak des apps connues

**Réussite :** la version Windows se comporte et pèse exactement comme avant.

### Étape L1 : Agent Linux

- [x] Lecture de `/proc`, Wine, Proton, Steam, Flatpak, fichiers `.desktop`
- [x] Une seule instance, messages entre les deux programmes (socket Unix), démarrage automatique (XDG)
- [x] Veille, verrouillage, inactivité, arrêt propre
- [x] Icône, menu, notification
- [ ] Compilation native et mémoire mesurée, sur Linux

**Réussite :** sur Fedora et sur CachyOS, un jeu et un logiciel suivis une heure donnent la bonne durée à 2 secondes près. Agent sous 10 Mo de RAM privée et 0,1 % du processeur. La limite est plus haute que sur Windows : la bibliothèque D-Bus a son propre coût, à mesurer.

### Étape L2 : Bureaux pris en charge

- [x] KDE Plasma : script donné à KWin
- [x] GNOME : extension, versions 45 à 51
- [x] Hyprland, Sway, i3, Niri
- [ ] X11, pour les bureaux qui ne sont pas dans cette liste (Plasma et GNOME passent par le même moyen que sous Wayland)
- [ ] COSMIC

**Réussite :** pour chacun, changer dix fois de fenêtre donne la bonne app chaque fois.

### Étape L3 : Fenêtre

- [x] Thème, menu, accueil
- [x] Bibliothèque, fiche d'une app, groupes, ignorées
- [x] Journal, bilan, ajout de temps, import Steam
- [x] Réglages, sauvegardes, export
- [x] Animations
- [x] Avis sur GNOME : activer l'extension en un clic
- [ ] Assistant « Ajouter un émulateur » : seul l'agent voit les fenêtres, il devra donc les donner à la fenêtre
- [ ] Icônes en SVG, icônes des jeux Steam et des programmes Windows. En attendant, la première lettre du nom les remplace

**Réussite :** chaque page montre les mêmes chiffres que la version Windows avec la même base.

### Étape L4 : Paquets

- [x] Fedora : `packaging/fedora/redtime.spec`
- [x] CachyOS et Arch : `packaging/arch/PKGBUILD`
- [x] Autres : archive et `install.sh`, sans droits administrateur
- [x] `.github/workflows/linux.yml` : à chaque envoi, GitHub fabrique les trois, les installe sur Fedora et Arch, et essaie RedTime dans Sway, Plasma et GNOME sans écran
- [ ] Ajouter les paquets aux versions publiées (`release.yml`). À faire seulement après un premier essai réel

**Réussite :** installation et désinstallation propres sur une Fedora et une CachyOS neuves.

### Étape L5 : Première version publique

- [ ] Essais réels par l'utilisateur ou des volontaires sur les deux systèmes
- [ ] README et page du dépôt
- [ ] Dépôts COPR (Fedora) et AUR (Arch), pour recevoir les mises à jour

Créer les comptes COPR et AUR revient à l'utilisateur.

## 5. Comment c'est fait

**Pages partagées.** `RedTime.App.Linux` compile les mêmes fichiers `Pages/*.cs` que `RedTime.App` : calculs, textes, boutons. Seul le dessin (`.axaml`) est écrit deux fois. Pour que cela marche, une page ne nomme jamais WPF : elle passe par `Shell` (choisir un fichier, attendre) et par les noms de `Toolkit.cs`, que chaque projet associe à sa bibliothèque.

**Voir la fenêtre Linux depuis Windows.** Avalonia tourne sur les deux : `dotnet run --project src/RedTime.App.Linux -- --data-dir <dossier>`. L'agent, lui, ne tourne que sur Linux.

**Fabriquer.** `build/publish-linux.sh`, sur Linux seulement : la compilation native ne se fait pas depuis Windows. Il laisse dans `artifacts/linux` l'archive, le `.spec` et le `PKGBUILD` remplis.

**Pièges d'Avalonia.**

- Un thème Avalonia garde le dessus sur nos styles dès qu'un état change (survol, sélection). `App.axaml` vide donc les thèmes des contrôles que nous dessinons.
- Une liste qui se remplit annonce d'abord « rien » à sa page. Un réglage doit ignorer cette valeur, sinon ouvrir la page le modifierait. Un test le vérifie.
- Une liste fait défiler toute la page jusqu'à son choix actif (`AutoScrollToSelectedItem`). C'est coupé pour les choix côte à côte.

## 6. Risques

| Risque | Parade |
|---|---|
| Aucun Linux sur la machine de développement | Lecture de `/proc` testée avec de faux fichiers. GitHub compile et essaie le reste sur Fedora et Arch à chaque envoi. Rien n'est annoncé comme fonctionnel avant un essai réel |
| GNOME change à chaque version, tous les six mois | Extension minuscule, qui n'utilise que des fonctions stables. Sans elle, le temps ouvert des apps connues compte encore |
| Un émulateur Flatpak donne un numéro de processus qui n'est pas le vrai | Le reconnaître par son identifiant d'app |
| Le bureau redémarre sans fermer la session | Se rebrancher quand il revient |
