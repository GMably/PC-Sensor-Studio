Fonts: the real Semibold is used again for values and titles. / Polices : le vrai Semibold sert de nouveau aux valeurs et aux titres.

## English

**Fixed in 2.3.3**

- Fonts: when you add the Regular and Semibold files of a font together, values and titles use the real Semibold again. Version 2.3.2
  used Bold or an imitation instead. If you added a font with 2.3.2, add its Regular, Semibold and Bold files again, all at once.
- The font list of a panel element now follows the fonts you add or remove while the editor is open.
- You can add up to 1,000 fonts. Beyond 100, new ones were lost without a message.

**Fixed in 2.3.2**

- Fonts: each file you add now has its own entry, with its weight in the name ("Semibold", "Heavy"…). Files of the same family used to be
  merged under one name. If you already have a merged font, remove it and add its files again to separate them.
- After you remove a font, the default one is selected and you can pick another right away.
- **Use for all widgets** now also changes the font of the elements inside panels.
- Fewer fonts are offered by default. The others are still under **Choose a font from this PC**.

**Fixed in 2.3.1**

- When HWiNFO stops sharing its sensors (after 12 hours in its free version) or is closed, the widgets missing a value say so again,
  with the time it stopped. Only if **Add HWiNFO sensors** is on. The other values stay readable.
- Settings now credit LibreHardwareMonitor, the library that reads the sensors, with a link to its page.

**New in 2.3**

- **Processor temperature, motherboard, fans and memory temperature without HWiNFO.** Turn on **Settings › Sensor reading › Read the
  processor, motherboard and fans**. It is off by default.
- Windows only gives these to a driver. The app downloads PawnIO, open source and signed by Microsoft, from its official page (3.4 MB),
  checks it and installs it with your permission. A small Windows service then reads the sensors, so the app itself still has no
  administrator rights. To go back: **Remove the service** in the same place, then remove PawnIO from the installed apps in Windows.
- Some game anti-cheat systems may reject drivers of this kind. What can be read depends on your motherboard and processor.
- Widgets created with HWiNFO for the processor temperature find it again on their own.
- NVMe SSDs: the temperature now also shows on drives where it was missing.

**New in 2.2**

- **Layout** is now an interactive map: drag a widget on it and it moves on your desktop at the same time.
- A background moves with everything placed on it. Turn off **Move the whole block** to move a single widget.
- One-click placement in the corners or the center, move to another screen, arrow keys for fine adjustments, and undo.
- **Add a panel** is simpler: empty panel, background, or date and time. New panels now come with a background. The ready-made
  processor, graphics card and memory panels are no longer offered; the ones you already have are kept.
- "Delete this widget" is shown in red in the right-click menu.

**New in 2.1**

- Processor: clock speed of each thread, power of each core, effective clock and utility.
- Drives: activity, read and write speeds, totals since startup and extra temperatures.
- NVMe SSDs: remaining life, available spare, warning, total data written and read.
- Page file: size, used, usage.
- Widgets created with HWiNFO for these values find them again on their own when the match is certain.

**Still missing without HWiNFO**

- **FPS, memory timings and the temperature of each core.** If you rely on them, turn on **Settings › Sensor reading › Add HWiNFO
  sensors** and keep HWiNFO64 open with "Shared Memory Support" enabled.

**If you are updating from 1.2.0**

- The app now reads the sensors on its own, and HWiNFO is optional (off by default).
- New **Taskbar** widget: a few values inside the Windows taskbar, on the monitor of your choice or on all of them.
- Your widgets are all kept. Where no sensor matches for certain, the value shows "—" and you can pick another one in the editor.
- The app uses more processor time than 1.2.0, since it now does the reading: a few percent of one core.

**Install**

1. From version 1.2.0 or later: **Settings › Update** inside the app. Otherwise, download **PC-Sensor-Studio-Setup-2.3.3.exe**
   below, then open it (the installer itself is in French).
2. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**: the installer does not have a
   paid signature, so Windows does not know who made it.
3. Follow the wizard. No administrator rights are needed (only the new sensor option asks for them), and .NET is included.

You need Windows 11 (64-bit); HWiNFO64 is optional.
An installed version is updated: your settings, widgets and profiles are kept.

## Français

**Corrigé dans la 2.3.3**

- Polices : quand vous ajoutez ensemble les fichiers Regular et Semibold d'une police, les valeurs et les titres utilisent de nouveau le
  vrai Semibold. La 2.3.2 utilisait le Bold ou une imitation. Si vous avez ajouté une police avec la 2.3.2, ajoutez de nouveau ses
  fichiers Regular, Semibold et Bold, tous en même temps.
- La liste de polices d'un élément de panneau suit les polices ajoutées ou retirées pendant que l'éditeur est ouvert.
- Vous pouvez ajouter jusqu'à 1000 polices. Au-delà de 100, les nouvelles étaient perdues sans message.

**Corrigé dans la 2.3.2**

- Polices : chaque fichier ajouté a maintenant sa propre ligne, avec sa graisse dans le nom (« Semibold », « Heavy »…). Les fichiers d'une
  même famille étaient réunis sous un seul nom. Si vous avez déjà une police réunie, retirez-la puis ajoutez de nouveau ses fichiers
  pour les séparer.
- Après le retrait d'une police, celle par défaut est sélectionnée et vous pouvez tout de suite en choisir une autre.
- **Utiliser pour tous les widgets** change aussi la police des éléments placés dans les panneaux.
- Moins de polices sont proposées au départ. Les autres restent dans **Choisir une police du PC**.

**Corrigé dans la 2.3.1**

- Quand HWiNFO ne partage plus ses capteurs (au bout de 12 heures dans sa version gratuite) ou qu'il est fermé, les widgets auxquels il
  manque une valeur le signalent de nouveau, avec l'heure de la coupure. Seulement si **Ajouter les capteurs de HWiNFO** est activé. Les
  autres valeurs restent lisibles.
- Les paramètres présentent LibreHardwareMonitor, la bibliothèque qui lit les capteurs, avec un lien vers sa page.

**Nouveautés de la 2.3**

- **Température du processeur, carte mère, ventilateurs et température de la mémoire sans HWiNFO.** Activez **Paramètres › Lecture des
  capteurs › Lire le processeur, la carte mère et les ventilateurs**. L'option est désactivée au départ.
- Windows ne donne ces mesures qu'à un pilote. L'application télécharge PawnIO, libre et signé par Microsoft, depuis sa page officielle
  (3,4 Mo), le vérifie et l'installe avec votre accord. Un petit service Windows lit ensuite les capteurs : l'application reste donc sans
  droits administrateur. Pour revenir en arrière : **Retirer le service**, au même endroit, puis PawnIO dans les applications installées
  de Windows.
- Certains anti-triche de jeux peuvent refuser ce type de pilote. Ce qui est lu dépend de votre carte mère et de votre processeur.
- Les widgets créés avec HWiNFO pour la température du processeur la retrouvent tout seuls.
- SSD NVMe : la température s'affiche aussi sur ceux où elle manquait.

**Nouveautés de la 2.2**

- **Disposition** devient un plan interactif : faites glisser un widget dessus, il bouge en même temps sur votre bureau.
- Un fond se déplace avec tout ce qui est posé dessus. Désactivez **Déplacer le bloc entier** pour bouger un seul widget.
- Placement en un clic dans les coins ou au centre, passage à un autre écran, flèches du clavier pour régler finement, annulation.
- **Ajouter un panneau** est plus simple : panneau vide, fond, ou date et heure. Les nouveaux panneaux ont maintenant un fond. Les
  panneaux tout prêts du processeur, de la carte graphique et de la mémoire ne sont plus proposés ; ceux que vous avez déjà restent.
- « Supprimer ce widget » s'affiche en rouge dans le menu du clic droit.

**Nouveautés de la 2.1**

- Processeur : fréquence de chaque processeur logique, consommation de chaque cœur, fréquence effective et rendement.
- Disques : activité, vitesses de lecture et d'écriture, totaux depuis le démarrage et températures supplémentaires.
- SSD NVMe : durée de vie restante, réserve disponible, alerte, total des données écrites et lues.
- Fichier d'échange : taille, quantité utilisée, remplissage.
- Les widgets créés avec HWiNFO pour ces valeurs les retrouvent tout seuls quand la correspondance est sûre.

**Toujours absents sans HWiNFO**

- **FPS, réglages de la mémoire et température de chaque cœur.** Si vous y tenez, activez **Paramètres › Lecture des capteurs › Ajouter
  les capteurs de HWiNFO** et gardez HWiNFO64 ouvert avec « Shared Memory Support » activé.

**Si vous venez de la 1.2.0**

- L'application lit maintenant les capteurs toute seule, et HWiNFO devient facultatif (désactivé au départ).
- Nouveau widget **Barre des tâches** : quelques valeurs dans la barre des tâches de Windows, sur l'écran de votre choix ou sur tous.
- Vos widgets sont tous conservés. Quand aucun capteur ne correspond à coup sûr, la valeur affiche « — » et vous pouvez en choisir
  un autre dans l'éditeur.
- L'application utilise plus de processeur que la 1.2.0, puisqu'elle fait maintenant la lecture : quelques pour cent d'un cœur.

**Installer**

1. Depuis la version 1.2.0 ou plus récente : **Paramètres › Mise à jour** dans l'application. Sinon, téléchargez
   **PC-Sensor-Studio-Setup-2.3.3.exe** ci-dessous, puis ouvrez-le.
2. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis sur
   **Exécuter quand même** : l'installateur n'a pas de signature payante, Windows ne connaît donc pas son auteur.
3. Suivez l'assistant. Aucun droit administrateur n'est nécessaire (seule la nouvelle option de lecture en demande), et .NET est inclus.

Il faut Windows 11 (64 bits) ; HWiNFO64 est facultatif.
Une version déjà installée est mise à jour : vos réglages, widgets et profils sont conservés.
