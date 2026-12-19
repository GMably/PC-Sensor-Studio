# PC Sensor Studio

Application Windows de widgets de bureau pour le monitoring matériel.
Les capteurs proviennent exclusivement de la mémoire partagée de HWiNFO.

## Prérequis

- Windows 11 x64
- SDK .NET 10 (version figée dans `global.json`)
- HWiNFO64 lancé, avec l'option « Shared Memory Support » activée.
  Dans la version gratuite de HWiNFO, cette option se désactive au bout de 12 heures
  et doit être réactivée à la main.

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
| `tools/New-AppIcon.ps1` | Génère l'icône de l'application (`Assets/AppIcon.ico`), à lancer avec PowerShell 7 (`pwsh`). |

Les versions des paquets NuGet sont centralisées dans `Directory.Packages.props`,
les paramètres de compilation communs dans `Directory.Build.props`.

## Fichiers de l'application

- Paramètres : `%APPDATA%\PC Sensor Studio\settings.json`
- Widgets : `%APPDATA%\PC Sensor Studio\widgets.json` (position en pixels de l'écran, taille, capteurs affichés)
- Démarrage avec Windows : valeur « PC Sensor Studio » dans `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`,
  lancée avec `--background` (sans fenêtre, seulement les widgets et l'icône près de l'horloge)
- Journal : `%LOCALAPPDATA%\PC Sensor Studio\logs\app.log`

## Avancement

- [x] Phase 0 : structure de la solution
- [x] Phase 1 : lecture HWiNFO (interface 2), détection et catégorisation des capteurs,
      reconnexion automatique, fenêtre principale (thèmes sombre et clair), section Capteurs en temps réel
- [x] Phase 2 : widgets (fenêtres indépendantes, panoramique, jauge, texte),
      icône dans la zone de notification, démarrage automatique en arrière-plan
- [ ] Phase 3 : éditeur, graphiques, apparence des widgets, profils
- [ ] Phase 4 : multi-écrans avancé, optimisations (mémoire, rendu)
