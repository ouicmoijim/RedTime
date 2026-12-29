# Essayer RedTime soi-même

Trois façons de faire. La première ne touche à rien de tes vraies données.

## 1. Avec des données inventées

RedTime s'ouvre sur cinq ans de temps inventé, dans un dossier à part (`.devdata\essai`). Ta version habituelle peut rester ouverte à côté. Pour repartir de zéro : « Éteindre » cet essai, puis supprimer le dossier `.devdata\essai` et refaire les deux commandes.

```powershell
dotnet run tools/SampleData.cs -- .devdata/essai
```

```powershell
& .\artifacts\Essai\RedTime.exe --data-dir .devdata\essai
```

### Garder et retirer (K et L)

- [ ] **À classer** : appuyer sur **K** garde l'app entourée en rouge, et la suivante est entourée à son tour. **L** la retire.
- [ ] « Annuler », en bas, défait le dernier choix.
- [ ] **Bibliothèque** : pointer une app avec la souris, puis **L**. Elle disparaît et le total de l'accueil baisse.
- [ ] La retrouver au bas de « À classer », avec son temps. La pointer, puis **K** : elle revient avec toutes ses heures.
- [ ] Écrire « kl » dans la recherche de la bibliothèque : rien n'est gardé ni retiré.
- [ ] Chercher une app, appuyer sur **Entrée** pour sortir de la case, la pointer, puis **L** : elle est retirée.

### Ajouter du temps

- [ ] **Bibliothèque**, « Ajouter du temps » : 120 h, « Je ne sais plus ». Le total change dans « Depuis toujours », mais pas dans la semaine, le mois ou l'année.
- [ ] La même chose « Sur une période » : les barres de ces jours montent, avec une partie rayée.
- [ ] **Journal**, « Ajouter du temps » : la ligne porte la marque « Ajouté ». Le crayon la modifie, la corbeille la supprime.

### Pause, sauvegarde, export

- [ ] Bouton d'alimentation, « Mettre en pause » : le point devient rouge et rien ne compte. « Reprendre le suivi » relance tout.
- [ ] **Réglages**, « Restaurer… » : retirer une app, restaurer la copie du jour, et la retrouver après la réouverture.
- [ ] **Réglages**, « Exporter… » : ouvrir le fichier CSV dans Excel.
- [ ] **Réglages**, « Premier jour de la semaine » : choisir dimanche. La semaine de l'accueil commence le dimanche, et le calendrier aussi.

## 2. Avec tes vraies données

**Repartir de zéro**, si tu veux effacer les heures déjà enregistrées :

1. Dans RedTime : bouton d'alimentation, puis « Éteindre ».
2. Touches **Windows + R**, écrire `%LOCALAPPDATA%`, puis Entrée.
3. Renommer le dossier `RedTime` en `RedTime-ancien`. RedTime en crée un neuf à la prochaine ouverture.

Pour revenir en arrière, éteindre RedTime, supprimer le nouveau dossier `RedTime` et redonner son nom à l'ancien.

**Ouvrir RedTime**

1. Dans ta version actuelle : bouton d'alimentation, puis « Éteindre ».
2. Dans l'**Explorateur de fichiers**, ouvrir `artifacts\Essai` et double-cliquer sur `RedTime.exe`. Ne pas passer par le terminal de Claude : Windows lui montre une copie privée de tes données.

RedTime garde une copie de tes données avant de les adapter à la nouvelle version, dans `%LOCALAPPDATA%\RedTime\sauvegardes`. L'ancienne version de RedTime ne sait pas lire les données adaptées : pour revenir à elle, il faut remettre cette copie.

- [ ] **Import Steam** : « Bibliothèque », « Importer de Steam ». Comparer cinq jeux avec les heures affichées dans Steam. C'est la vérification la plus utile.
- [ ] Refaire l'import : « Déjà à jour » partout, et aucun total ne change.
- [ ] **Démarrage** : cocher « Démarrer RedTime avec Windows », redémarrer l'ordinateur, vérifier l'icône près de l'horloge.
- [ ] **Émulateur** : jouer 10 minutes à un jeu, puis 10 minutes à un autre dans le même émulateur. Chacun a ses 10 minutes.
- [ ] **Logiciel** : s'en servir 10 minutes, le laisser derrière une autre fenêtre 10 minutes. Seules les 10 premières comptent.

## 3. Avec l'installateur

C'est ainsi que les autres recevront RedTime. L'installateur se sert de tes vraies données : faire d'abord la partie 2, et éteindre l'autre RedTime avant.

1. L'installateur est déjà dans le dossier `Releases`. Pour le refaire après un changement :

```powershell
./build/package.ps1
```

2. Dans l'**Explorateur de fichiers**, ouvrir `Releases` et double-cliquer sur `RedTimeApp-win-Setup.exe`. Windows affiche un avertissement, parce que le fichier n'est pas signé : « Informations complémentaires », puis « Exécuter quand même ».

- [ ] RedTime s'ouvre avec toutes tes heures, et se trouve dans le menu Démarrer.
- [ ] **Réglages**, « Chercher une mise à jour » : « Tu as la dernière version. » C'est normal tant qu'aucune version n'est publiée.
- [ ] Désinstaller depuis les paramètres de Windows : RedTime demande s'il faut garder les données. Répondre de les garder.
- [ ] Réinstaller : toutes tes heures sont encore là.
