Correction des courbes.

## Installer

1. Téléchargez **PC-Sensor-Studio-Setup-1.0.1.exe** ci-dessous, puis ouvrez-le.
2. Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires**, puis sur
   **Exécuter quand même** : l'installateur n'a pas de signature payante, Windows ne connaît donc pas son auteur.
3. Suivez l'assistant. Aucun droit administrateur n'est nécessaire, et .NET est inclus.

Il faut Windows 11 (64 bits) et HWiNFO64 ouvert, avec l'option « Shared Memory Support » activée.

Une version déjà installée est mise à jour : vos réglages, widgets et profils sont conservés.

## Ce que contient cette version

- Les courbes avancent à chaque mesure, même sur une longue durée. Avant, une courbe de 30 minutes pouvait attendre 18 secondes.
- Les valeurs agitées, comme les FPS, ne forment plus de dents de scie ; les vrais pics restent visibles.
- La courbe des FPS ignore les zéros de quelques secondes que HWiNFO envoie parfois pendant un jeu.
- Une échelle choisie à la main s'adapte quand les valeurs la dépassent longtemps, au lieu d'écraser la courbe contre le bord.
