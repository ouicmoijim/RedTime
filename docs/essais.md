# Essayer RedTime soi-même

Trois façons de faire. La première ne touche à rien de tes vraies données. Les cases cochées ont été confirmées pour la version 1.0.0, le 2026-12-30. Refaire les essais qui touchent à ce qui change avant de publier une mise à jour.

## 1. Avec des données inventées

RedTime s'ouvre sur cinq ans de temps inventé, dans un dossier à part (`.devdata\essai`). Ta version habituelle peut rester ouverte à côté. Pour repartir de zéro : « Éteindre » cet essai, puis supprimer le dossier `.devdata\essai` et refaire les commandes. La première fabrique la version à essayer.

```powershell
./build/publish.ps1 -Name Essai
```

```powershell
dotnet run tools/SampleData.cs -- .devdata/essai
```

```powershell
& .\artifacts\Essai\RedTime.exe --data-dir .devdata\essai
```

### Ignorer une app

- [ ] **Bibliothèque** : cliquer sur « Ignorer » sur une carte. L'app disparaît et le total de l'accueil baisse. « Annuler », en bas, la ramène.
- [ ] Même chose depuis le classement de l'accueil, et depuis la fiche d'une app.
- [ ] **Ignorées** : l'app y est, avec son temps. « Compter de nouveau » la ramène avec toutes ses heures.
- [ ] Au clavier : pointer une app avec la souris, puis **L** l'ignore. Sur la page « Ignorées », **K** la ramène.
- [ ] Écrire « kl » dans la recherche de la bibliothèque : rien n'est ignoré.

### Ajouter du temps

- [ ] **Bibliothèque**, « Ajouter du temps » : 120 h, « Je ne sais plus ». Le total change dans « Depuis toujours », mais pas dans la semaine, le mois ou l'année.
- [ ] La même chose « Sur une période » : les barres de ces jours montent, avec une partie rayée.
- [ ] **Journal**, « Ajouter du temps » : la ligne porte la marque « Ajouté ». Le crayon la modifie, la corbeille la supprime.

### Frise et bilan

- [ ] **Journal** : la bande montre la journée. Passer la souris sur un bloc donne l'app, ses heures et son temps. Un clic ouvre sa fiche.
- [ ] Reculer de quelques jours : les journées passées ont aussi leur bande.
- [ ] **Bilan** : comparer le total de l'année avec celui de l'accueil, période « Année ». C'est le même.
- [ ] **Bilan**, « Enregistrer en image » : choisir un dossier, puis ouvrir l'image. Refaire avec « Jeux » : elle ne montre que les jeux.

### Menu et mode essentiel

- [ ] Approcher la souris du bord gauche : le menu glisse par-dessus la page. L'éloigner : il se range. Passer vite près du bord ne l'ouvre pas.
- [ ] Cliquer sur les trois barres, en haut à gauche : le menu reste ouvert, même la souris au loin. Échap, un clic à côté ou le choix d'une page le range.
- [ ] Cocher « Mode essentiel », à côté du graphique : il ne reste que l'app active, le temps d'écran du jour et le graphique. Agrandir la fenêtre : les chiffres grandissent.
- [ ] Fermer la fenêtre puis la rouvrir : le mode essentiel est toujours là. Décocher la case ramène l'accueil complet.

### Animations

- [ ] Passer d'une section à l'autre dans le menu : l'ancienne page part vers le haut, la nouvelle arrive par le bas, puis le graphique monte. Aucun clignotement ni saut.
- [ ] Ouvrir la fiche d'une app, puis « Retour » : elle vient de la droite et repart par là.
- [ ] Laisser l'accueil ouvert quelques minutes : les points verts qui respirent ne dérangent pas.
- [ ] **Réglages**, « Animations » : essayer les trois choix. « Aucune » rend tout immédiat.

### Pause, sauvegarde, export

- [ ] Bouton d'alimentation, « Mettre en pause » : le point devient rouge et rien ne compte. « Reprendre le suivi » relance tout.
- [ ] **Réglages**, « Restaurer… » : ignorer une app, restaurer la copie du jour, et la retrouver après la réouverture.
- [ ] **Réglages**, « Exporter… » : ouvrir le fichier CSV dans Excel.
- [ ] **Réglages**, « Premier jour de la semaine » : choisir dimanche. La semaine de l'accueil commence le dimanche, et le calendrier aussi.

## 2. Avec tes vraies données

**Repartir de zéro**, si tu veux effacer les heures déjà enregistrées :

1. Dans RedTime : bouton d'alimentation, puis « Éteindre ».
2. Touches **Windows + R**, écrire `%LOCALAPPDATA%`, puis Entrée.
3. Renommer le dossier `RedTime` en `RedTime-ancien`. RedTime en crée un neuf à la prochaine ouverture.

Pour revenir en arrière, éteindre RedTime, supprimer le nouveau dossier `RedTime` et redonner son nom à l'ancien.

**Essayer une version pas encore publiée**

1. Dans ton RedTime installé : bouton d'alimentation, puis « Éteindre ».
2. Dans l'**Explorateur de fichiers**, ouvrir `artifacts\Essai` et double-cliquer sur `RedTime.exe`. Ne pas passer par le terminal de Claude : Windows lui montre une copie privée de tes données.

RedTime garde une copie de tes données avant de les adapter à la nouvelle version, dans `%LOCALAPPDATA%\RedTime\sauvegardes`. L'ancienne version de RedTime ne sait pas lire les données adaptées : pour revenir à elle, il faut remettre cette copie.

- [x] **Import Steam** : « Bibliothèque », « Importer de Steam ». Comparer cinq jeux avec les heures affichées dans Steam. C'est la vérification la plus utile.
- [ ] Refaire l'import : « Déjà à jour » partout, et aucun total ne change.
- [ ] **Démarrage** : cocher « Démarrer RedTime avec Windows », redémarrer l'ordinateur, vérifier l'icône près de l'horloge.
- [ ] **Démarrage avec la fenêtre** : cocher aussi « Ouvrir aussi la fenêtre », redémarrer. Cette fois, RedTime s'affiche.
- [ ] **Mode essentiel** : le laisser ouvert sur un autre écran pendant une partie. L'app affichée est la bonne, et change dès que tu en changes.
- [x] **Émulateur** : jouer 10 minutes à un jeu, puis 10 minutes à un autre dans le même émulateur. Chacun a ses 10 minutes.
- [x] **Veille et verrouillage** : mettre l'ordinateur en veille, puis le verrouiller (**Windows + L**). Ce temps ne compte pas.
- [x] **Mémoire** : laisser RedTime ouverte 24 heures, fenêtre fermée. Dans le Gestionnaire des tâches, `RedTime` reste sous 5 Mo.
- [ ] **Tout compte** : ouvrir Discord, Spotify, Steam, uTorrent Web, Modrinth App et un dossier. Chacun apparaît dans la bibliothèque en moins de 15 secondes.
- [ ] **Temps d'écran** : travailler 10 minutes dans un logiciel avec de la musique ouverte derrière. L'accueil monte de 10 minutes, pas de 20, et le logiciel les reçoit.
- [ ] **Deux temps** : ouvrir la fiche de l'app de musique. « Ouverte » a pris 10 minutes, « Au premier plan » presque rien.
- [ ] **Vidéo** : regarder une vidéo de plus de 10 minutes sans toucher à rien. Tout son temps compte. Laisser ensuite un document ouvert 10 minutes sans y toucher : ce temps-là ne compte pas.
- [ ] **Sans pause** : dans les réglages, mettre « Pause sans clavier ni souris » à « Jamais », puis laisser le même document ouvert 10 minutes. Cette fois, tout compte.

## 3. Avec l'installateur

C'est ainsi que les autres reçoivent RedTime. L'installateur se sert de tes vraies données : éteindre l'autre RedTime avant.

1. Télécharger l'installateur depuis la [page des versions](https://github.com/ouicmoijim/RedTime/releases/latest). Pour en essayer un avant de publier, le fabriquer dans le dossier `Releases` :

```powershell
./build/package.ps1
```

2. Double-cliquer sur `RedTimeApp-win-Setup.exe`. Windows affiche un avertissement, parce que le fichier n'est pas signé : « Informations complémentaires », puis « Exécuter quand même ».

- [ ] RedTime s'ouvre avec toutes tes heures, et se trouve dans le menu Démarrer.
- [ ] **Réglages**, « Chercher une mise à jour » : avec une version plus ancienne, la nouvelle est proposée. « Installer et redémarrer » la met en place, et toutes tes heures sont encore là. Avec la plus récente : « Tu as la dernière version. »
- [ ] Désinstaller depuis les paramètres de Windows : RedTime demande s'il faut garder les données. Répondre de les garder.
- [ ] Réinstaller : toutes tes heures sont encore là.
