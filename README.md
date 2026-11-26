# Nuclear Shift

Projet Unity VR pour Meta Quest 3.

## Ouvrir le projet

1. Cloner ce dépôt.
2. Dans Unity Hub, ajouter le dossier **NuclearVRMMI**, contenant Assets, Packages et ProjectSettings.
3. Utiliser **Unity 6000.4.0f1**, avec le module Android Build Support pour compiler sur Quest.
4. Laisser Unity importer les assets et résoudre les packages.
5. Ouvrir **Assets/NuclearShift/Outdoor/NuclearPlant.unity**.

La scène comprend le poste de contrôle, une baie donnant sur l'extérieur, le réacteur incandescent à droite et la maintenance à gauche. Le décor est à 90 % de son échelle initiale ; les textes décoratifs ont été retirés. Le système VR existant est conservé.

Pour le build : menu **Nuclear Shift > Use NuclearPlant for builds**, puis vérifier la liste de scènes du profil Android et lancer Build And Run.

Les dossiers Library, Temp, Logs, les fichiers IDE et les APK ne sont pas versionnés. Unity les régénère localement. Les assets, métadonnées, lightmaps, packages et paramètres du projet sont inclus.

Documentation : [extérieur et utilisation](Docs/NuclearPlantOutdoor.md), [assets importés et licences](Docs/NuclearPlantImported.md). Les licences des modèles tiers sont conservées dans Assets/NuclearShift/ThirdParty.
