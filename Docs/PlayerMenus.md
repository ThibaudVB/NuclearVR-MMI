# Accueil et paramètres

La scène `NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity` contient les menus. Ouvrir cette scène et lancer Play : l'accueil apparaît devant le regard, sans lancer automatiquement le service.

## Utilisation

- **Jouer** et **Tutoriel** appellent les actions de démarrage existantes.
- **Paramètres** permet de régler le volume général, la radio, les machines, les alertes, les sons des commandes et l'intensité des vibrations.
- Les boutons **− / +** changent la valeur par pas de 5 %. Maintenir permet de répéter. **Réinitialiser** restaure les valeurs initiales.
- **Quitter** demande confirmation ; dans l'éditeur, il termine Play, et dans le casque il ferme l'application.
- **Fermer** masque le panneau. Le bouton **MENU**, à gauche sur le poste, le rouvre. Sur ordinateur, la souris et **Échap** sont disponibles.
- Pendant un service, **Reprendre** ferme le menu sans redémarrer la partie. Le service continue pendant les réglages.

Les réglages sont conservés localement avec `PlayerPrefs`, clé `NuclearShift.Options.v1`, après une courte temporisation, à la fermeture du panneau ou lors de la perte de focus. Le volume radio suit aussi les changements de sa commande physique.

## Présentation et intégration

Panneaux World Space bleu acier/blanc cassé, police Inter déjà présente, survol, enfoncement et clic. Les nouveaux Canvas utilisent `TrackedDeviceGraphicRaycaster` et les événements de pointeur de l'EventSystem XR existant, pour les événements de pointeur et le poke. Les colliders de menu sont des triggers. La hauteur du joueur, les déplacements et l'écartement du poste sont conservés. La prise à distance des interacteurs Near-Far est désactivée par la configuration de manipulation directe.

Le panneau se place une fois devant le regard à son ouverture, à 60 cm, sans suivre continuellement la tête. Il mesure environ 0,81 × 0,675 m. Le petit accès MENU reste fixé au poste.

Un AudioMixer dédié sépare machines, alertes et effets sans écraser les volumes pilotés par le jeu. La radio conserve sa commande propre. L'affectation des sources et le facteur haptique se font à l'exécution et sont restaurés lors de la destruction du composant. Aucun modèle, son, package ou asset externe supplémentaire.

## Fichiers de cette étape

Créés, avec leurs `.meta` Unity :

- `Assets/NuclearShift/Runtime/PlantPlayerSettings.cs` : réglages, sauvegarde, volumes et gain haptique.
- `Assets/NuclearShift/Runtime/PlantMenuController.cs` : pages et liens vers les actions existantes.
- `Assets/NuclearShift/Runtime/PlantMenuControl.cs` : contrôles XR/souris et retours.
- `Assets/NuclearShift/Editor/PlantMenuAudioAssets.cs` : création du mixer dans l'éditeur.
- `Assets/NuclearShift/Editor/PlantMenusInstaller.cs` : assemblage natif de la scène.
- `Assets/NuclearShift/Menus/NuclearShiftAudio.mixer` : trois groupes audio sous Master.
- `Assets/NuclearShift/Outdoor/NuclearPlant_BeforeMenus.unity` : sauvegarde de la scène avant installation.
- `tools/PlayerMenusQA.cs`, `tools/PlayerMenusSceneQA.cs` : contrôles exécutés sur une copie de test.
- Cette documentation, `PlayerMenusChecks.txt`, `WelcomeMenu.png` et `SettingsMenu.png`.

Modifiés :

- `Assets/NuclearShift/Outdoor/NuclearPlant.unity` : ajout de `PlayerMenus`, sous le contrôleur existant.
- `PlantDesktopPointer.cs` : ciblage souris du menu et priorité aux pages ouvertes.
- `PlantVisualFeedback.cs` : exclusion des boutons de menu du décor de feedback des commandes.
- `PlantFeedbackAudio.cs` et `PlantIndustrialAtmosphere.cs` : routage immédiat des sources créées à l'exécution.
- `PlantMechanicalHaptics.cs` : prise en compte du réglage utilisateur et protection si un interactor est détruit avant l'impulsion.

Les autres modifications déjà présentes dans le dépôt appartiennent aux étapes précédentes.

## Dans Unity

1. Laisser Unity importer les fichiers, puis ouvrir `Assets/NuclearShift/Outdoor/NuclearPlant.unity`.
2. Lancer Play pour afficher l'accueil. Le menu est déjà installé : aucune génération supplémentaire nécessaire.
3. Pour un build Quest, utiliser cette scène dans le profil de build actif.

L'interface conserve un seul titre par page et les libellés utiles, sans sous-titre d'accueil ni notes de sauvegarde.

Le menu `Nuclear Shift > Menus > Install welcome and settings` sert à installer les menus sur une scène qui ne les possède pas. Il n'ajoute pas de doublon s'ils sont déjà présents. `Nuclear Shift > Menus > Refresh appearance` applique la palette et les libellés actuels à un menu déjà installé.

## Vérifications restantes sur Quest 3

- Tester chaque bouton au poke avec les deux mains et les pointes des manettes, y compris un appui maintenu sur − / +.
- Vérifier lisibilité, distance du panneau, confort debout et accès au bouton MENU avec la taille réelle du joueur.
- Vérifier la sauvegarde après fermeture complète puis relance de l'application.
- Écouter chaque catégorie séparément et tester les vibrations à 0 %, 50 % et 100 % sur les manettes.
- Vérifier Quitter et Annuler dans l'application installée.
- Mesurer les temps CPU/GPU dans une build Quest, menu ouvert et fermé ; l'objectif 80 images/s nécessite cette mesure sur matériel.

Les contrôles natifs sur Mac valident la scène, les événements XR UI, les actions, la sauvegarde et les gains. Ils ne valident pas le suivi des mains, les sensations haptiques ou les performances du casque.
