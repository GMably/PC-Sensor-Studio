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
| `tests/*` | Tests xUnit. |

Les versions des paquets NuGet sont centralisées dans `Directory.Packages.props`,
les paramètres de compilation communs dans `Directory.Build.props`.
