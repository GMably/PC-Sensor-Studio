The app now reads the sensors itself: HWiNFO becomes optional. / L'application lit maintenant les capteurs elle-même : HWiNFO devient facultatif.

## English

**What's new**

- The app reads the sensors on its own: no other program, no driver and no administrator rights.
- HWiNFO is now optional: **Settings › Sensor reading › Add HWiNFO sensors** (off by default).
- New **Taskbar** widget: a few values inside the Windows taskbar, on the monitor of your choice or on all of them.

**Before you update**

- **Processor temperature and voltage, motherboard sensors, case and processor fans and FPS still need HWiNFO**: Windows does not
  provide them without a driver. If you rely on them, turn on **Add HWiNFO sensors** after the update and keep HWiNFO64 open, as
  before.
- Your widgets are all kept. Without HWiNFO, they find their sensors again when the match is certain; otherwise the value shows
  "—" and you can pick another sensor in the editor. This mostly concerns network speeds on a PC with several network cards.
- The app uses more processor time than before, since it now does the reading: a few percent of one core.

**Install**

1. From version 1.2.0: **Settings › Update** inside the app. Otherwise, download **PC-Sensor-Studio-Setup-2.0.1.exe** below, then
   open it (the installer itself is in French).
2. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**: the installer does not have a
   paid signature, so Windows does not know who made it.
3. Follow the wizard. No administrator rights are needed, and .NET is included.

You need Windows 11 (64-bit); HWiNFO64 is optional.
An installed version is updated: your settings, widgets and profiles are kept.

## Français

**Nouveautés**

- L'application lit les capteurs toute seule : sans autre logiciel, sans pilote et sans droits administrateur.
- HWiNFO devient facultatif : **Paramètres › Lecture des capteurs › Ajouter les capteurs de HWiNFO** (désactivé au départ).
- Nouveau widget **Barre des tâches** : quelques valeurs dans la barre des tâches de Windows, sur l'écran de votre choix ou sur tous.

**Avant de mettre à jour**

- **La température et la tension du processeur, les capteurs de la carte mère, les ventilateurs du boîtier et du processeur et les
  FPS demandent toujours HWiNFO** : Windows ne les donne pas sans pilote. Si vous y tenez, activez **Ajouter les capteurs de
  HWiNFO** après la mise à jour et gardez HWiNFO64 ouvert, comme avant.
- Vos widgets sont tous conservés. Sans HWiNFO, ils retrouvent leurs capteurs quand la correspondance est sûre ; sinon la valeur
  affiche « — » et vous pouvez choisir un autre capteur dans l'éditeur. Cela concerne surtout le débit réseau sur un PC à plusieurs
  cartes réseau.
- L'application utilise plus de processeur qu'avant, puisqu'elle fait maintenant la lecture : quelques pour cent d'un cœur.

**Installer**

1. Depuis la version 1.2.0 : **Paramètres › Mise à jour** dans l'application. Sinon, téléchargez
   **PC-Sensor-Studio-Setup-2.0.1.exe** ci-dessous, puis ouvrez-le.
2. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis sur
   **Exécuter quand même** : l'installateur n'a pas de signature payante, Windows ne connaît donc pas son auteur.
3. Suivez l'assistant. Aucun droit administrateur n'est nécessaire, et .NET est inclus.

Il faut Windows 11 (64 bits) ; HWiNFO64 est facultatif.
Une version déjà installée est mise à jour : vos réglages, widgets et profils sont conservés.
