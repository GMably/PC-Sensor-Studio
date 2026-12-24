More sensors read by the app itself: processor cores, drive speeds and SSD health. / Plus de capteurs lus par l'application elle-même : cœurs du processeur, débits des disques et santé des SSD.

## English

**What's new in 2.1**

- Processor: clock speed of each thread, power of each core, effective clock and utility.
- Drives: activity, read and write speeds, totals since startup and extra temperatures.
- NVMe SSDs: remaining life, available spare, warning, total data written and read.
- Page file: size, used, usage.
- Widgets created with HWiNFO for these values find them again on their own when the match is certain.

**Still missing without HWiNFO**

- **Processor temperature and voltage, motherboard sensors, case and processor fans, memory timings and FPS**: Windows does not
  provide them without a driver or administrator rights. If you rely on them, turn on **Settings › Sensor reading › Add HWiNFO
  sensors** and keep HWiNFO64 open with "Shared Memory Support" enabled.

**If you are updating from 1.2.0**

- The app now reads the sensors on its own, and HWiNFO is optional (off by default).
- New **Taskbar** widget: a few values inside the Windows taskbar, on the monitor of your choice or on all of them.
- Your widgets are all kept. Where no sensor matches for certain, the value shows "—" and you can pick another one in the editor.
- The app uses more processor time than 1.2.0, since it now does the reading: a few percent of one core.

**Install**

1. From version 1.2.0 or later: **Settings › Update** inside the app. Otherwise, download **PC-Sensor-Studio-Setup-2.1.0.exe**
   below, then open it (the installer itself is in French).
2. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**: the installer does not have a
   paid signature, so Windows does not know who made it.
3. Follow the wizard. No administrator rights are needed, and .NET is included.

You need Windows 11 (64-bit); HWiNFO64 is optional.
An installed version is updated: your settings, widgets and profiles are kept.

## Français

**Nouveautés de la 2.1**

- Processeur : fréquence de chaque processeur logique, consommation de chaque cœur, fréquence effective et rendement.
- Disques : activité, vitesses de lecture et d'écriture, totaux depuis le démarrage et températures supplémentaires.
- SSD NVMe : durée de vie restante, réserve disponible, alerte, total des données écrites et lues.
- Fichier d'échange : taille, quantité utilisée, remplissage.
- Les widgets créés avec HWiNFO pour ces valeurs les retrouvent tout seuls quand la correspondance est sûre.

**Toujours absents sans HWiNFO**

- **Température et tension du processeur, capteurs de la carte mère, ventilateurs du boîtier et du processeur, réglages de la
  mémoire et FPS** : Windows ne les donne pas sans pilote ou sans droits administrateur. Si vous y tenez, activez
  **Paramètres › Lecture des capteurs › Ajouter les capteurs de HWiNFO** et gardez HWiNFO64 ouvert avec « Shared Memory
  Support » activé.

**Si vous venez de la 1.2.0**

- L'application lit maintenant les capteurs toute seule, et HWiNFO devient facultatif (désactivé au départ).
- Nouveau widget **Barre des tâches** : quelques valeurs dans la barre des tâches de Windows, sur l'écran de votre choix ou sur tous.
- Vos widgets sont tous conservés. Quand aucun capteur ne correspond à coup sûr, la valeur affiche « — » et vous pouvez en choisir
  un autre dans l'éditeur.
- L'application utilise plus de processeur que la 1.2.0, puisqu'elle fait maintenant la lecture : quelques pour cent d'un cœur.

**Installer**

1. Depuis la version 1.2.0 ou plus récente : **Paramètres › Mise à jour** dans l'application. Sinon, téléchargez
   **PC-Sensor-Studio-Setup-2.1.0.exe** ci-dessous, puis ouvrez-le.
2. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis sur
   **Exécuter quand même** : l'installateur n'a pas de signature payante, Windows ne connaît donc pas son auteur.
3. Suivez l'assistant. Aucun droit administrateur n'est nécessaire, et .NET est inclus.

Il faut Windows 11 (64 bits) ; HWiNFO64 est facultatif.
Une version déjà installée est mise à jour : vos réglages, widgets et profils sont conservés.
