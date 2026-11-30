# Sensations mécaniques — étape 8

Scène : `NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity`.

## Commandes

- Levier de puissance, vanne, curseur de débit et volume radio : 20 intervalles sur la course, soit un cran tous les 5 %. Un léger accrochage près de chaque cran laisse une course continue entre les crans.
- Capture à 0,75 % autour d'un cran, libération à 1,4 % : les petites oscillations de suivi ne produisent pas des clics répétés.
- Un clic bref accompagne un cran franchi ; une impulsion plus forte distingue l'arrivée en butée. Une rotation rapide traversant plusieurs crans est regroupée pour éviter une rafale de sons et de vibrations.
- Les changements effectués hors prise XR restent continus. Les dérives et mises à jour du jeu ne déclenchent pas de vibrations. Les valeurs et zones cibles des exercices ne sont pas modifiées.
- Trois interrupteurs de pompe : prise proche et déplacement autour du pivot ; action au passage de 65 % de la course, puis basculement vers la position réellement acceptée par le jeu. Un geste interrompu revient en place. Garder l'interrupteur saisi ne répète pas l'action.
- Deux clés d'urgence : rotation du poignet sur 90°, avec un passage franc. Les règles du SCRAM et les restrictions des différentes phases restent celles du jeu existant.
- Les appuis au doigt, les clics à distance et les commandes Desktop gardent leurs actions habituelles. Le retour haptique des boutons suit l'événement d'appui existant ; les poussoirs conservent leur course progressive de l'étape 3.

## Radio

Le bouton existant devient un vrai potentiomètre de volume. Sa course est de 270°, avec les mêmes crans doux. On peut tenir la radio d'une main et régler le volume avec l'autre. Le réglage ne change ni la piste ni la sourdine.

Le cylindre, les douze nervures et le repère déjà présents sont regroupés sous `RadioVolumeControl/VolumeKnobHandle`. Les nervures et le repère, auparavant décalés, sont replacés sur le bouton. Le bouton est écarté de la base de l'antenne. Le repère réutilise un matériau sombre existant pour être lisible. Aucun mesh, matériau, modèle ou texture supplémentaire n'est créé. [Aperçu du bouton réassemblé](MechanicalRadio.png). Une sphère de sélection de 2,5 cm de rayon est ajoutée au bouton ; elle n'est pas enregistrée comme poignée de la radio.

## Vibrations des manettes

`PlantMechanicalHaptics` utilise le `HapticImpulsePlayer` XRI existant lorsqu'il est présent, et respecte son multiplicateur d'amplitude et sa désactivation. Sinon, il utilise l'utilitaire haptique XRI pour la manette concernée. Aucun composant ni binding du rig n'est ajouté ou modifié.

Le côté est déduit du contrôleur qui effectue l'action. L'autre manette ne reçoit pas l'impulsion. Le routage vérifie la hiérarchie du gestionnaire de modalités XR : une interaction provenant des mains suivies ne fait pas vibrer une manette posée à proximité. Le suivi des mains conserve les crans visuels et sonores ; les mains seules n'ont pas de moteur de vibration.

Les impulsions sont courtes, avec une limitation par manette de 35 ms et une limitation des crans par commande de 45 ms. Elles ne sont pas envoyées en continu quand on maintient une commande immobile. Aucun effet de résistance physique réelle n'est simulé par les moteurs.

Réglages dans l'Inspector : `PlantMechanicalFeel` permet d'ajuster le nombre de crans, la largeur de capture/libération, le gain haptique et les clics sonores. `PlantMechanicalSwitch` règle le seuil de basculement et le gain. `PlantMechanicalPressFeedback` règle le gain des appuis. Mettre un gain à zéro désactive les impulsions correspondantes.

## Intégration et vérifications

L'installation est déjà appliquée à la scène livrée. Rouvrir `NuclearPlant` et attendre la compilation. Pour réinstaller sur une scène reconstruite, utiliser **Nuclear Shift > Interactions > Install mechanical detents and controller haptics**. Le menu sauvegarde la scène avant sa première application et réutilise les composants déjà installés.

Les tests Unity utilisent de vrais événements de sélection XRI et un fournisseur de canaux haptiques simulé : ils vérifient les impulsions demandées, leur côté, leur amplitude, les limitations de fréquence et les gestes. Ils ne mesurent pas la sensation du moteur d'une manette Quest.

Sur Quest 3, vérifier :

1. Les crans du levier, de la vanne et du débit, ainsi que leur stabilité lors du maintien dans les zones vertes.
2. Le basculement des pompes et des clés avec les manettes, puis avec le suivi des mains. Vérifier les gestes interrompus et le clic à distance.
3. Le volume de la radio avec les deux mains, puis en tenant la radio d'une main. Vérifier la sourdine et le changement de piste.
4. L'absence de vibrations à l'arrêt et dans la manette qui n'agit pas. Ajuster le gain si les impulsions sont trop discrètes ou trop fortes.
5. La cadence en situation complète. Cette étape ajoute un petit collider et quelques calculs sur les commandes ; aucune lumière ou particule supplémentaire. Les 80 images/s restent à mesurer sur le casque.

Les lancers, les supports et les appuis physiques de l'étape 3 font également l'objet d'un test de régression. Le profil graphique et l'ambiance de l'étape 4 sont conservés.

## Fichiers de cette étape

Créés :
- `Runtime/PlantMechanicalFeel.cs` : capture des crans, hystérésis et déclenchement des retours.
- `Runtime/PlantMechanicalHaptics.cs` : routage vers la manette active et limitation des impulsions.
- `Runtime/PlantMechanicalSwitch.cs` : course et basculement des interrupteurs/clés.
- `Runtime/PlantMechanicalPressFeedback.cs` : impulsion synchronisée avec les appuis.
- `Runtime/PlantRadioVolumeKnob.cs` : liaison entre le potentiomètre et le volume radio.
- `Editor/PlantMechanicalInstaller.cs` : installation reproductible et sauvegarde.
- `Outdoor/NuclearPlant_BeforeMechanicalFeel.unity` : sauvegarde avant modification.
- `tools/MechanicalFeelQA.cs`, `tools/MechanicalSceneQA.cs` : vérifications à placer dans un dossier Editor d'une copie de test.
- Ce document, `MechanicalFeelChecks.txt` et `MechanicalRadio.png` : résultats et aperçu.

Modifiés : `PlantLever.cs`, `RepairValve.cs`, `RepairFlowSlider.cs`, `RepairInputButton.cs`, `RepairAuxButton.cs`, `RadioPlayer.cs`, et la scène `NuclearPlant`.

Les scripts de simulation et de règles, le script XRKnob du template, le rig, ses actions d'entrée, les déplacements, la hauteur et la distance du poste restent conservés. Les fichiers existants ne sont pas supprimés.
