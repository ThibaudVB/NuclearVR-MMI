# Prise en main et commandes physiques — étape 3

Scène : `NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity`.

## Objets portables

Huit objets du poste existant : radio, combiné téléphonique, quatre fusibles, classeur et moniteur mobile. Le combiné existant était désactivé ; il est réactivé avec son socle. Aucun modèle ou matériau supplémentaire n'est nécessaire.

- Radio : prise sur la poignée ; collision du boîtier ramenée aux dimensions du modèle, plus poignée et antenne.
- Téléphone : prise au centre du combiné, orientations distinctes pour main gauche/droite.
- Fusibles : axe de prise orienté dans la main. Leur pose d'insertion reste celle du logement.
- Classeur et moniteur : conservation du point de prise choisi. Le moniteur conserve sa poignée inférieure et reçoit une collision du cadre.
- Corps dynamiques pendant la prise, suivi XR par vitesse ; gravité, vitesse de lancer et rotation au lâcher pour les objets portables. Le moniteur reste sans gravité, sans lancer : sa pose est conservée au relâchement. Collisions continues et interpolation ; masses de 80 g à 1,8 kg.
- Les boutons de radio et les onglets du classeur gardent leurs propres interactions.

Les supports sont des repères vides dans `SalleDeControle/PropSupports`. Les objets y restent stables au démarrage. Un dépôt proche, suffisamment lent et orienté vers le support déclenche un court réalignement. Un lancer loin du support reste au sol : le rappel du téléphone après une seconde et celui des fusibles sous le pupitre sont désactivés lorsqu'un `PlantPhysicalProp` est installé. Le retour de fusibles prévu par les changements de manche reste conservé. Un objet sorti de la zone jouable (2 m sous le niveau du poste ou à plus de 15 m de son support pendant 1,5 s) est récupéré.

`PlantPhysicalProp` : rayon, angle et vitesse de dépôt réglables ; `ReturnToSupport()` refuse tout rappel d'un objet tenu, y compris dans un logement XR. La prise interrompt un retour en cours. Les chocs utilisent les sons déjà présents, avec seuil de vitesse et limitation de fréquence.

## Boutons et levier

Sept poussoirs : prêt, tutoriel, secours pompes, acquittement et trois boutons radio. `PlantButtonStroke` fournit le filtre de poke XRI : enfoncement selon la position du doigt dans l'axe local, action à 80 % de la course, relâchement à 35 %, retour visuel amorti. L'approche doit commencer devant la face. Un doigt qui apparaît directement derrière le bouton ne déclenche pas une action. Le collider de contact reste fixe, indépendamment du capot qui bouge. Les anciens filtres de ces sept boutons sont conservés mais désactivés. Les poussoirs demandent un appui du poke interactor (index suivi ou pointe de la manette), plutôt qu'une pince. La souris reste disponible sur PC.

Le levier suit le déplacement angulaire de la main autour du pivot, avec butées de −40° à +40°. L'accumulation angulaire évite un saut d'une butée à l'autre en passant derrière le pivot. La zone tout près du pivot est ignorée. La vanne et le curseur conservent leur manipulation guidée existante.

Les meubles, sols et commandes fixées restent des éléments montés sur le poste. Les mains suivies pilotent les mécanismes ; le casque ne fournit pas de résistance mécanique réelle dans les doigts. Aucun système de gameplay ou de déplacement supplémentaire n'est ajouté.

## Fichiers de cette étape

Créés :
- `Runtime/PlantPhysicalProp.cs` : supports, corps physiques et sons de choc.
- `Runtime/PlantGripPose.cs` : poses de prise et conservation de la pose des logements.
- `Runtime/PlantButtonStroke.cs` : course et filtre des poussoirs.
- `Editor/PlantPhysicalInteractionInstaller.cs` : installation reproductible et sauvegarde de scène.
- `tools/PhysicalInteractionQA.cs` et `tools/PhysicalSceneValidation.cs` : essais en mode jeu et comparaison des scènes, à placer dans un dossier Editor d'une copie de test.
- `Docs/PhysicalInteractionChecks.txt` : résultats de validation.
- `Outdoor/NuclearPlant_BeforePhysicalInteractions.unity` : sauvegarde avant installation.

Adaptés : `PlantLever`, `PlantPushButton`, `RepairInputButton`, `RepairAuxButton`, `RadioPlayer`, `RepairPhoneReceiver`, `RepairFuse`, et la scène `NuclearPlant`. Leurs sons, feedbacks visuels et actions existants sont conservés.

## Dans Unity et sur Quest 3

Ouvrir la scène indiquée, laisser terminer la compilation, puis Play ou Build And Run avec cette scène dans le profil de build. L'installation est déjà appliquée à la scène livrée. Pour une scène reconstruite par un ancien générateur, utiliser **Nuclear Shift > Interactions > Install physical props and button travel**. L'installateur conserve les fichiers existants et sauvegarde la scène avant la première application. Il ne modifie ni les réglages de déplacement, ni la distance du pupitre. Le complément **Nuclear Shift > Interactions > Use direct hands and stable monitor** désactive le far casting et ses traits sur les quatre interacteurs mains/manettes, en conservant la prise de proximité, le poke et la téléportation existante. Il prépare aussi le moniteur sans gravité et un menu de taille réduite à portée du doigt.

Sur le casque, vérifier les poses avec les deux mains, la prise/pince près des petits fusibles, les lancers et le ramassage au sol, le dépôt sur support, l'insertion d'un fusible puis la manche suivante, et un appui prolongé sur chaque type de bouton. Tester aussi avec les contrôleurs et avec une main masquant l'autre. Ajuster les poses d'objet et les seuils de dépôt si nécessaire selon le suivi réel. Mesurer la stabilité de la fréquence d'images lors des collisions de plusieurs objets.

Les essais automatisés n'évaluent pas le confort et la précision du suivi optique du Quest. Le câble décoratif du téléphone ne constitue pas une contrainte physique du combiné.
