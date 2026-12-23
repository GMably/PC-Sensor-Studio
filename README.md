# PC Sensor Studio

Application Windows qui affiche les capteurs de votre PC directement sur le bureau, dans des widgets que vous composez
vous-même : températures, utilisation, fréquences, consommation, FPS, mémoire, réseau, heure et volume.
Les mesures proviennent exclusivement de la mémoire partagée de HWiNFO.

![Présentation animée : les capteurs choisis arrivent sur le bureau, un widget se compose à la souris, les thèmes changent](docs/images/presentation.webp)

## Ce que l'application sait faire

### Des widgets pour chaque usage

![Barre panoramique, fiche détaillée, courbes, jauge, valeurs texte, panneaux et volume](docs/images/widgets.png)

- **Barre panoramique** : l'heure et les mesures essentielles côte à côte.
- **Jauge**, **valeurs texte**, **courbes** et **fiche détaillée** (minimum, moyenne, maximum).
- **Panneau** : plusieurs capteurs, des textes, l'heure et des courbes, placés où vous voulez dans un même cadre.
- **Fond** : un cadre à étirer derrière plusieurs panneaux pour les réunir.
- **Volume** : le son de Windows, réglable à la molette ou d'un clic, avec une icône au survol pour le couper.
- **Personnalisé** : pour chaque capteur, une valeur, une barre ou une courbe.

Chaque widget se déplace et s'agrandit à la souris, peut être verrouillé, rester sur le bureau ou au-dessus des autres
fenêtres, et laisser passer les clics.

### Un éditeur à la souris

![Éditeur d'un panneau : éléments, position et disposition](docs/images/editeur.png)

- Les éléments d'un panneau se placent à la souris, s'alignent entre eux et se règlent au pixel près avec le clavier.
- Les courbes couvrent de 1 minute à 1 heure, lissées ou non, avec un dégradé et une échelle réglables.
- « Simuler les capteurs » fait bouger les widgets avec des valeurs inventées, pour les régler sans lancer de jeu.

### Tous les capteurs de HWiNFO

![Liste des capteurs, classés par composant](docs/images/capteurs.png)

- Recherche et filtres par composant, avec valeur actuelle, minimum, maximum et moyenne.
- Un capteur s'ajoute à un widget directement depuis la liste.
- Actualisation toutes les 0,5, 1, 2 ou 5 secondes.
- Si HWiNFO ne répond plus, les widgets concernés le signalent, puis l'application se reconnecte toute seule.

### Une apparence à votre goût

![Page Apparence : thèmes sombre et clair, thèmes personnalisés et polices](docs/images/apparence.png)

- Thèmes sombre et clair, et vos propres thèmes en six couleurs.
- Polices du PC ou ajoutées depuis un fichier.
- Pour chaque widget : thème, couleurs, police, transparence et arrondi des coins.

### Des profils pour changer de bureau

![Page Profils : profils enregistrés et profils prêts à l'emploi](docs/images/profils.png)

- Un profil garde tous les widgets, avec leur position, leur taille et leur apparence, et le thème si vous le souhaitez.
- Cinq profils prêts à l'emploi : Minimaliste, Monitoring complet, Gaming, Bureau et Températures.
- Export et import dans un fichier.

### Discrète au quotidien

- Démarre avec Windows, sans fenêtre : seuls les widgets et une icône près de l'horloge apparaissent.
- Environ 0,6 % d'un cœur du processeur, mesuré avec huit widgets (voir « Consommation »).
- Gère plusieurs écrans, même débranchés puis rebranchés.

*Les courbes et les FPS de ces images sont des exemples.*

## Prérequis

- Windows 11 x64
- SDK .NET 10 (version figée dans `global.json`)
- HWiNFO64 lancé, avec l'option « Shared Memory Support » activée.
  Dans la version gratuite de HWiNFO, cette option se désactive au bout de 12 heures
  et doit être réactivée à la main. Les widgets qui affichent un capteur le signalent alors
  (« Contact perdu avec HWiNFO ») ; l'application se reconnecte toute seule.

## Installer

1. Télécharger **`PC-Sensor-Studio-Setup-….exe`** sur la page
   [Releases](https://github.com/GMably/PC-Sensor-Studio/releases/latest), puis l'ouvrir.
2. Si Windows affiche « Windows a protégé votre ordinateur », cliquer sur **Informations complémentaires**, puis sur
   **Exécuter quand même** : l'installateur n'a pas de signature payante, Windows ne connaît donc pas son auteur.
3. Suivre l'assistant. Aucun droit administrateur n'est nécessaire, et .NET est inclus.

Il faut Windows 11 (64 bits) et HWiNFO64 ouvert, avec l'option « Shared Memory Support » activée.

- Mise à jour : ouvrir le nouvel installateur, il remplace la version installée (et la ferme si elle est ouverte).
- Les réglages, widgets et profils (`%APPDATA%\PC Sensor Studio`) ne sont jamais touchés par l'installation.
- Désinstallation : **Paramètres › Applications › Applications installées**. Elle demande s'il faut aussi supprimer
  les réglages.
- Si le lancement au démarrage de Windows est activé, il pointe vers la version installée.

## Compiler et tester

```powershell
dotnet build PcSensorStudio.slnx
dotnet test PcSensorStudio.slnx
dotnet run --project src/PcSensorStudio.App
```

Pour installer directement depuis le code source, sans passer par l'installateur : `Installer PC Sensor Studio.cmd`
(le SDK .NET 10 est nécessaire).

### Publier une nouvelle version

1. Changer `<Version>` dans `Directory.Build.props` et décrire les nouveautés dans `installer/NOTES.md`.
2. Envoyer l'étiquette correspondante, par exemple `v1.0.1`.

GitHub lance alors les tests, fabrique l'installateur, l'essaie sur un Windows neuf (installation, mise à jour,
désinstallation), puis le publie dans « Releases » (`.github/workflows/release.yml`).

## Structure

| Projet | Rôle |
|---|---|
| `src/PcSensorStudio.Core` | Modèles de capteurs, registre, catégorisation, historique, modèle des widgets et des profils. Aucune dépendance à WPF. |
| `src/PcSensorStudio.HWiNFO` | Lecture de la mémoire partagée HWiNFO v2, états de connexion, reconnexion. |
| `src/PcSensorStudio.Storage` | Paramètres et profils en JSON, import et export. |
| `src/PcSensorStudio.App` | Application WPF : fenêtre principale, widgets, éditeur, thèmes, intégration Windows. |
| `tests/*` | Tests xUnit. Les tests HWiNFO s'appuient sur une capture réelle de la mémoire partagée. |
| `tools/Capture-HwinfoSnapshot.ps1` | Capture la mémoire partagée de HWiNFO (lecture seule, numéros de série des disques masqués). |
| `installer/*` | Installateur (Inno Setup), sa fabrication et son essai automatique. |
| `tools/Install-PcSensorStudio.ps1`, `tools/Uninstall-PcSensorStudio.ps1` | Installation et désinstallation depuis le code source. |
| `tools/New-AppIcon.ps1` | Génère l'icône de l'application (`Assets/AppIcon.ico`), à lancer avec PowerShell 7 (`pwsh`). |

Les versions des paquets NuGet sont centralisées dans `Directory.Packages.props`,
les paramètres de compilation communs dans `Directory.Build.props`.

## Fichiers de l'application

- Paramètres : `%APPDATA%\PC Sensor Studio\settings.json`
- Widgets : `%APPDATA%\PC Sensor Studio\widgets.json` (position en pixels de l'écran, taille, capteurs affichés, apparence)
- Thèmes personnalisés : dans `settings.json` (six couleurs « #RRVVBB » par thème, les autres en sont déduites) ;
  un profil enregistré avec le thème de l'application contient aussi son thème personnalisé
- Polices ajoutées depuis un fichier : `%APPDATA%\PC Sensor Studio\fonts` (un sous-dossier par police, sans installation
  dans Windows). Un profil exporté ne contient pas les polices.
- Profils : un fichier JSON par profil dans `%APPDATA%\PC Sensor Studio\profiles`
  (format `pc-sensor-studio-profile`, version de schéma 1 ; c'est aussi le format des fichiers exportés)
- Historique des courbes : en mémoire uniquement (3 600 mesures au plus par capteur affiché, soit une heure
  à la cadence par défaut). HWiNFO ne partage que la valeur actuelle, le minimum, le maximum et la moyenne :
  les courbes se remplissent à partir du lancement de l'application.
- Démarrage avec Windows : valeur « PC Sensor Studio » dans `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`,
  lancée avec `--background` (sans fenêtre, seulement les widgets et l'icône près de l'horloge)
- Journal : `%LOCALAPPDATA%\PC Sensor Studio\logs\app.log`

## Écrans multiples

Les positions des widgets sont enregistrées en pixels de l'écran, y compris sur un écran placé à gauche
de l'écran principal (coordonnées négatives). Si un écran est débranché, ses widgets s'affichent
provisoirement sur l'écran principal sans perdre leur place enregistrée, puis y retournent dès que l'écran
est rebranché. Un widget provisoire déplacé à la main prend sa nouvelle place.

## Consommation

Mesurée en version Release (`dotnet build -c Release`) sur Ryzen 7 7800X3D, HWiNFO actualisé chaque seconde,
trois widgets (panoramique, jauge, texte), fenêtre principale fermée :

| | Avant optimisation | Après |
|---|---|---|
| Processeur (moyenne sur 8 à 12 minutes) | ≈ 0,9 % d'un cœur | ≈ 0,35 % d'un cœur |
| Carte graphique | 0,04 % | 0 % |
| Mémoire privée | 122 → 145 Mo (en dents de scie) | 99 à 109 Mo, stable |
| Mémoire privée après fermeture de la fenêtre principale | 176 Mo | 118 Mo |

Avec cinq panneaux (31 éléments, dont cinq courbes d'une heure déjà pleines), la date, un fond et le volume, fenêtre principale
fermée, sur 8 minutes : ≈ 0,36 % d'un cœur et 117 à 126 Mo de mémoire privée, stable (version 1.0.0). Depuis la version 1.0.1,
les courbes sont redessinées à chaque mesure : ≈ 0,6 % d'un cœur, mesuré sur 50 secondes avec des courbes de 30 minutes.

- La lecture de HWiNFO est presque gratuite (widgets masqués : moins de 0,01 % d'un cœur) : seuls les
  relevés dont la description a changé sont décodés à nouveau.
- Les widgets sont dessinés par le processeur : pour une petite fenêtre transparente, c'est moins coûteux que
  le dessin par la carte graphique suivi d'une recopie à chaque image.
- Seuls les widgets affichés sont mis à jour, et seulement les textes qui ont changé ; les courbes avancent à chaque mesure.
- Quand seule la partie widgets tourne, l'application fait le ménage de sa mémoire une fois par minute
  (environ 10 ms) et rend à Windows celle de la fenêtre principale à sa fermeture.
