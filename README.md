# PC Sensor Studio

Application Windows de widgets de bureau pour le monitoring matériel.
Les capteurs proviennent exclusivement de la mémoire partagée de HWiNFO.

## Prérequis

- Windows 11 x64
- SDK .NET 10 (version figée dans `global.json`)
- HWiNFO64 lancé, avec l'option « Shared Memory Support » activée.
  Dans la version gratuite de HWiNFO, cette option se désactive au bout de 12 heures
  et doit être réactivée à la main. Les widgets qui affichent un capteur le signalent alors
  (« Contact perdu avec HWiNFO ») ; l'application se reconnecte toute seule.

## Installer

Double-cliquer sur **`Installer PC Sensor Studio.cmd`** à la racine du projet (ou lancer
`tools/Install-PcSensorStudio.ps1`). Le script compile la version Release, ferme l'application si elle est
ouverte, la copie dans `%LOCALAPPDATA%\Programs\PC Sensor Studio`, crée le raccourci du menu Démarrer et
l'inscrit dans **Paramètres › Applications › Applications installées**, d'où elle se désinstalle
(`Desinstaller.ps1`, copié dans le dossier de l'application). Aucun droit administrateur n'est nécessaire.

- Mise à jour : relancer l'installation après une modification du code.
- Les réglages, widgets et profils (`%APPDATA%\PC Sensor Studio`) ne sont jamais touchés par l'installation ;
  la désinstallation demande s'il faut les supprimer.
- Si le lancement au démarrage de Windows est activé, il pointe vers la version installée. Une copie de
  développement lancée depuis le projet ne le détourne pas.
- L'application installée utilise le « .NET Desktop Runtime 10 », fourni avec le SDK .NET 10. Sur un autre PC
  sans SDK, ce runtime doit être installé.

## Mode live (développement)

Double-cliquer sur **`Mode live.cmd`** : la version « PC Sensor Studio Dev » s'ouvre et suit les modifications du
code, soit à chaud, soit en se relançant toute seule. Elle tourne à côté de la version installée, avec ses propres
réglages et widgets (`%APPDATA%\PC Sensor Studio Dev`, copiés de la version installée au premier lancement).
Toute compilation Debug est une version Dev. Une fois le résultat validé, relancer l'installation.

À chaque relance, la fenêtre s'ouvre derrière les autres pour ne pas interrompre l'utilisateur.

Pour tester l'interface sans déranger, `tools\Invoke-HiddenTest.ps1 -Script <test.ps1> -Out <dossier>` ouvre une copie de la
version Dev sur un bureau Windows invisible, avec ses propres réglages (effacés à la fin).

## Compiler et tester

```powershell
dotnet build PcSensorStudio.slnx
dotnet test PcSensorStudio.slnx
dotnet run --project src/PcSensorStudio.App
```

## Structure

| Projet | Rôle |
|---|---|
| `src/PcSensorStudio.Core` | Modèles de capteurs, registre, catégorisation, historique, modèle des widgets et des profils. Aucune dépendance à WPF. |
| `src/PcSensorStudio.HWiNFO` | Lecture de la mémoire partagée HWiNFO v2, états de connexion, reconnexion. |
| `src/PcSensorStudio.Storage` | Paramètres et profils en JSON, import et export. |
| `src/PcSensorStudio.App` | Application WPF : fenêtre principale, widgets, éditeur, thèmes, intégration Windows. |
| `tests/*` | Tests xUnit. Les tests HWiNFO s'appuient sur une capture réelle de la mémoire partagée. |
| `tools/Capture-HwinfoSnapshot.ps1` | Capture la mémoire partagée de HWiNFO (lecture seule, numéros de série des disques masqués). |
| `tools/Install-PcSensorStudio.ps1`, `tools/Uninstall-PcSensorStudio.ps1` | Installation et désinstallation pour l'utilisateur courant (voir « Installer »). |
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

| | Avant la phase 4 | Après |
|---|---|---|
| Processeur (moyenne sur 8 à 12 minutes) | ≈ 0,9 % d'un cœur | ≈ 0,35 % d'un cœur |
| Carte graphique | 0,04 % | 0 % |
| Mémoire privée | 122 → 145 Mo (en dents de scie) | 99 à 109 Mo, stable |
| Mémoire privée après fermeture de la fenêtre principale | 176 Mo | 118 Mo |

Avec cinq panneaux (31 éléments, dont cinq courbes d'une heure déjà pleines), la date, un fond et le volume, fenêtre principale
fermée, sur 8 minutes : ≈ 0,36 % d'un cœur (0,55 % avant de ne redessiner que les courbes qui changent) et 117 à 126 Mo de mémoire
privée, stable.

- La lecture de HWiNFO est presque gratuite (widgets masqués : moins de 0,01 % d'un cœur) : seuls les
  relevés dont la description a changé sont décodés à nouveau.
- Les widgets sont dessinés par le processeur : pour une petite fenêtre transparente, c'est moins coûteux que
  le dessin par la carte graphique suivi d'une recopie à chaque image.
- Seuls les widgets affichés sont mis à jour, et seulement les textes et les courbes qui ont changé.
- Quand seule la partie widgets tourne, l'application fait le ménage de sa mémoire une fois par minute
  (environ 10 ms) et rend à Windows celle de la fenêtre principale à sa fermeture.

## Avancement

- [x] Phase 0 : structure de la solution
- [x] Phase 1 : lecture HWiNFO (interface 2), détection et catégorisation des capteurs,
      reconnexion automatique, fenêtre principale (thèmes sombre et clair), section Capteurs en temps réel
- [x] Phase 2 : widgets (fenêtres indépendantes, panoramique, jauge, texte),
      icône dans la zone de notification, démarrage automatique en arrière-plan
- [x] Phase 3 : éditeur de widget, courbes (historique), fiche détaillée, widget personnalisé,
      apparence par widget (thème, couleur proposée ou libre, police, fond, coins), profils (modèles, export, import)
- [x] Panneaux : plusieurs capteurs, courbes lissées, textes et dates placés à la souris dans un même widget,
      modèles prêts à l'emploi (processeur, carte graphique, mémoires, date), et « fonds » à étirer derrière eux ;
      échelle et dégradé des courbes, réglages et position au clavier, simulation des capteurs
- [x] Volume de Windows : barre réglable à la molette ou d'un clic, icône au survol pour couper le son
- [x] Phase 4 : écrans débranchés et rebranchés, optimisations mesurées (processeur, carte graphique, mémoire)
