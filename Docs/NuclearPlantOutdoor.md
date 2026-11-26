# NuclearPlant — extérieur sous ciel bleu

**Révision de confort :** décor complet réduit à 90 % autour de l’origine, sans modifier le rig ni les déplacements. Le pupitre fait environ 85 cm de haut. Les 11 textes décoratifs ajoutés ont été retirés, éclairage recalculé. Le groupe `Environment_HumanScale` permet de voir ce facteur dans l’Inspector. La scène précédente est conservée dans `Outdoor/NuclearPlant_BeforeComfort.unity`. Après une régénération complète, le menu `Nuclear Shift > Apply human scale and remove decorative text` réapplique cette révision à Outdoor/NuclearPlant ; recalculer ensuite l’éclairage. Les dimensions ci-dessous décrivent l’assemblage avant ce facteur de 0,9.

Ouvrir **NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity**. Cette scène reprend les assets de la version Imported, avec un agencement révisé et un extérieur. Depuis le poste : **baie extérieure en face (+Z), salle fermée du réacteur à droite (+X), maintenance à gauche (-X)**. Le réacteur incandescent est uniquement un effet visuel statique, sans simulation. Les deux anciennes versions sont conservées. Aucun script de déplacement ni réglage XR n'est modifié.

## Extérieur ajouté

- Terrain de 600 × 600 m, ciel bleu Unity et soleil.
- Deux sites nucléaires complets importés, comprenant au total quatre tours de refroidissement, bâtiments de confinement, halls de turbines et postes électriques. Ce sont des modèles de décor ; leurs bâtiments ne possèdent pas d'intérieur visitable.
- Zone proche avec usines, hangars, réservoirs, conteneurs, conduites et routes de service.
- Sortie extérieure à l'extrémité est du couloir : depuis le poste opérateur, sortir derrière soi, tourner à gauche vers la maintenance et poursuivre vers l'extrémité du couloir, coordonnées (16, 0, -4).
- Baie principale devant le poste donnant directement sur le parc industriel et le ciel. Baie latérale à droite donnant sur la salle de confinement du réacteur.

Le joueur conserve son point de départ intérieur. Les colliders de sol permettent les déplacements physiques existants dans la cour ; les nouveaux sols ne reçoivent pas de TeleportationArea automatiquement. Les sites lointains sont un arrière-plan visuel, avec une collision simplifiée uniquement sur les équipements proches. Ils ne sont pas prévus pour une visite de leurs intérieurs.

## Modèles et licences

- **Innerscene — Nuclear power plant site with two cooling towers** : https://www.innerscene.com/tools/library/3d-parts/nuclear-power-plant-site-with-two-cooling-towers-a866e863 . Licence CC0 déclarée sur la page du modèle. GLB original conservé dans ThirdParty/Exterior/NuclearSite ; conversion en FBX avec Blender, sans remodelage. Deux instances de ce modèle constituent les deux sites.
- **Kenney — City Kit Industrial 2.0** : https://kenney.nl/assets/city-kit-industrial ; téléchargement depuis la publication de Kenney https://opengameart.org/content/city-kit-industrial . Fichier License.txt CC0 d'origine conservé dans ThirdParty/KenneyIndustrial.
- **Kenney Space Kit et Space Station Kit** déjà importés : terrain, routes, surfaces de voirie, encadrements et tuyaux.

Un modèle de tour isolée Tevy a également été téléchargé et archivé dans ThirdParty/Exterior/CoolingTower, mais n'est pas utilisé par la scène : le modèle complet Innerscene contient déjà ses tours. Il n'ajoute donc pas de charge au rendu.

Tous les meshes visibles proviennent d'assets téléchargés. La création se limite à l'assemblage, aux variantes de matériaux URP, au ciel Unity, à l'éclairage et aux volumes de collision invisibles. Les listes de modèles réellement employés et les triangles extérieurs figurent dans **Outdoor/ExteriorReport.txt**.

## Génération et Unity

Le menu **Nuclear Shift > Build blue-sky exterior** crée une nouvelle scène dans un dossier Outdoor numéroté à partir de la version Imported. Le script est **Assets/NuclearShift/Editor/NuclearPlantExteriorBuilder.cs** ; il applique ensuite **NuclearPlantLayoutEditor.cs** pour obtenir la baie extérieure en face et le réacteur à droite. Après une nouvelle génération, recalculer l’éclairage dans la fenêtre Lighting. La scène livrée comprend déjà ce bake. Les prefabs, matériaux et rapport sont placés à côté de la scène.

L'éclairage de la scène Outdoor a été recalculé après le déplacement des salles. La version Imported et ses lightmaps restent préservées. Conserver Imported pour les prefabs et matériaux référencés. Une sauvegarde de l'agencement précédent se trouve dans Outdoor/NuclearPlant_BeforeLayout.unity. Les éléments extérieurs reçoivent un soleil temps réel sans ombres et utilisent la couche Unity intégrée 2 pour limiter cette lumière à leur rendu. Les colliders restent sur la couche 0 ; aucun réglage de couches du projet n'est modifié. Le ciel est un matériau Skybox/Procedural Unity, sans nouvelle dépendance ni texture HDR volumineuse.

Avant le build Android, sélectionner explicitement cette nouvelle scène dans le Build Profile. Tester sur Quest 3 : fréquence CPU/GPU, distance de visibilité, volumes visibles simultanément, lisibilité de l'horizon, accès à la sortie, collisions dans la cour et comportement des déplacements existants. Les vérifications Editor et les captures ne remplacent pas un essai sur casque.

Le menu **Nuclear Shift > Apply front exterior window and right reactor** permet d’appliquer la correction à la scène Outdoor initiale. Il détecte les scènes déjà corrigées pour ne pas déplacer les salles deux fois. Les assets supplémentaires sont dans FrontWindowLayout (dossier éventuellement numéroté). Les vues de contrôle sont conservées dans Docs/NuclearPlantLayoutPreviews.
