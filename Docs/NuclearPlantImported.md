# NuclearPlant — version avec modèles importés

Cette version remplace visuellement le premier assemblage de placeholders. Ouvrir **Assets/NuclearShift/Imported/NuclearPlant.unity** dans le projet **NuclearVRMMI**. L'ancienne scène reste disponible dans Generated et n'a pas été écrasée.

Tous les meshes visibles de cette version proviennent de modèles téléchargés. Aucun meuble, machine, mur, tuyau ou sol n'a été modélisé ni généré procéduralement pour cette version. Le travail réalisé consiste en l'assemblage, le placement et la mise à l'échelle des modèles, la conversion de leurs matériaux en URP, les colliders, la signalétique TextMeshPro et l'éclairage. Les modèles sont référencés par des prefabs réutilisables.

## Provenance

- **Kenney Space Station Kit 1.0** : https://kenney.nl/assets/space-station-kit ; archive récupérée depuis la publication de Kenney https://opengameart.org/content/space-station-kit . Consoles et moniteurs, cloisons, planchers, portes ouvertes, tuyaux, mobilier, barrières, conteneurs.
- **Kenney Space Kit 2.0** : https://kenney.nl/assets/space-kit ; archive récupérée depuis https://opengameart.org/content/space-kit-remade . Bureaux techniques, générateurs et cuve.
- Les deux packs sont **CC0**, autorisant l'utilisation commerciale. Les fichiers License.txt d'origine sont conservés dans `Assets/NuclearShift/ThirdParty/KenneySpaceStation/` et `KenneySpace/`.
- `BasicScene.unity` et sa configuration XR sont copiés dans la nouvelle scène, sans modification du fichier source. Police Inter existante pour la signalétique.

Le fichier **AssetsAndLicense.txt** à côté de la scène liste les modèles effectivement employés. Les modèles non utilisés du pack ne sont pas référencés par la scène et Unity ne les inclut pas automatiquement dans un build normal.

## Utilisation

1. Laisser Unity importer les nouveaux assets et compiler les scripts Editor.
2. Ouvrir la scène Imported/NuclearPlant. Son éclairage est livré précalculé.
3. Le menu **Nuclear Shift > Build imported edition (Kenney)** produit une nouvelle version dans un dossier Imported numéroté, sans écraser la précédente. Il génère les UV secondaires nécessaires au bake sur les imports Kenney.
4. Après une nouvelle génération ou un changement de décor, lancer **Window > Rendering > Lighting > Generate Lighting**. Le générateur ne lance pas automatiquement le bake.
5. Choisir explicitement cette scène dans le Build Profile Android utilisé pour le Quest. Aucun réglage XR ni liste de scènes existante n'est modifié automatiquement.

Le script d'assemblage est `Assets/NuclearShift/Editor/NuclearPlantImportedBuilder.cs`. Les sous-dossiers Imported/Prefabs et Imported/Materials contiennent les variantes d'assemblage et matériaux URP dérivés des matériaux/palettes d'origine. Aucun nouveau package n'est nécessaire.

## Limites des assets gratuits retenus

Le style est celui des packs Kenney, plus science-fiction que la centrale analogique de la référence. Les écrans sont des surfaces de présentation statiques, sans simulation ni données de gameplay.

Le pack ne fournit pas de **réacteur nucléaire dédié** : `machine_barrelLarge` est réutilisé, agrandi, comme cuve de confinement fictive. Les `computer-system` jouent le rôle d'équipements techniques, sans être des armoires électriques réalistes. Les interrupteurs sont des modèles indépendants ; le pack ne comprend pas un jeu complet de leviers et potentiomètres mécaniques séparés. Il manque aussi des outils de maintenance spécifiques, une horloge industrielle et des luminaires correspondant exactement à la référence. Ces manques ne sont pas remplacés par des modèles inventés.

Pour reproduire précisément la référence, importer un pack de pupitres analogiques, commandes mécaniques et équipements de centrale plus spécifique. La présente version ne doit pas être présentée comme une reproduction fidèle de cette image.

## Quest 3

Éclairage Baked, matériaux partagés, géométrie fixe marquée pour le batching et la GI. Les écrans et les commandes restent séparés et peuvent recevoir du code ultérieurement. Pas de logique interactive ajoutée. Les colliders des murs et sols sont des volumes simplifiés invisibles ; ils ne créent aucune géométrie visible.

Vérifier sur appareil : portée des commandes et circulation autour du U, passage des portes avec le CharacterController réel, contraste et lisibilité, mémoire des lightmaps, temps CPU/GPU et draw calls. Les tests Editor ne constituent pas une mesure sur Quest. Aucune TeleportationArea n'est ajoutée : si ton déplacement l'exige, utiliser tes réglages actuels sur les nouveaux sols.
