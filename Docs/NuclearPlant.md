# Nuclear Shift — environnement Unity

**Version initiale conservée pour référence.** La nouvelle version utilisant les modèles téléchargés se trouve dans `Assets/NuclearShift/Imported/NuclearPlant.unity`. Voir [le guide de la version importée](NuclearPlantImported.md).

Le projet Unity est **NuclearVRMMI/**, sous la racine du dépôt. Version analysée : Unity **6000.4.0f1**, URP **17.4.0**, XR Interaction Toolkit **3.4.1**. Aucun pack industriel n'est présent dans les assets inventoriés. Les modèles du template (totems, environnement de démonstration, objets à saisir, mains, contrôleurs) ne constituent pas du mobilier de centrale adapté.

Le générateur assemble donc une architecture stylisée et des **placeholders identifiables**, plus détaillés que des volumes de blocage, mais qui restent à remplacer pour atteindre la qualité des références. Les commandes et écrans ne contiennent aucune logique interactive. Les graphiques des écrans et les aiguilles de l'horloge sont statiques. La scène livrée dans `Assets/NuclearShift/Generated/NuclearPlant.unity` comprend déjà son éclairage précalculé. Elle peut être ouverte directement ; la procédure ci-dessous permet d'en produire une nouvelle version.

## Ouvrir et générer

1. Ouvrir **NuclearVRMMI/** dans Unity Hub avec Unity 6000.4.0f1. Laisser Unity terminer l'import et la compilation.
2. Choisir **Nuclear Shift > Build NuclearPlant**.
3. Conserver **BasicScene** comme scène source : le générateur en copie le rig, le manager XR et l'EventSystem, avec leurs références et leurs réglages. Il retire seulement le sol `Plane` et la lumière `Directional Light` dans la nouvelle copie.
4. Cliquer **Generate new map**. Une nouvelle scène `NuclearPlant.unity` est créée dans un nouveau dossier `Assets/NuclearShift/Generated…`. Le nom exact apparaît dans la Console ; `Generated 1`, etc., permettent de conserver les versions précédentes.
5. Lancer **Nuclear Shift > Validate open NuclearPlant** pour contrôler les parcours et la continuité des sols. Ce contrôle utilise une capsule de 44 cm de diamètre ; il ne remplace pas l'essai avec les dimensions réelles du CharacterController.
6. Pour une scène nouvellement générée ou après modification de la géométrie, dans **Window > Rendering > Lighting**, lancer **Generate Lighting**. Les lampes sont en mode Baked ; sans bake, l'ambient sert d'aperçu et les écrans restent visibles grâce aux shaders Unlit. Les matériaux lumineux n'exigent pas de bloom.
7. Pour le build Android, sélectionner explicitement cette nouvelle scène dans le Build Profile approprié. Le générateur laisse la liste de scènes existante et tous les réglages XR/URP du projet inchangés.

Une autre scène source peut être choisie, mais son environnement sera conservé, sauf les deux racines nommées ci-dessus. Vérifier les doublons de sols, lumières et caméras si elle contient plus que le système VR. Le placement du niveau est prévu pour le rig de BasicScene, à l'origine, face à +Z. Aucun déplacement du rig n'est imposé par le code.

## Implantation en mètres

```text
                      +Z
             SALLE REACTEUR 12 × 12
              x : -6..6 / z : 3..15
             passerelles au niveau du sol
                   coeur (0,9)
           entrée
           (-5,3)   baie d'observation
              |    ┌─────────────────┐      ┌─────────────────┐
    branche   |    │ CONTROLE 8 × 6  │      │ MAINTENANCE 8×6 │
    ouest     |    │ poste U / (0,0)│      │ centre (10,0)   │
              |    └───────┬─────────┘      └───────┬─────────┘
              └────────────┴────────────────────────┴─────────
                     couloir z : -5.4..-3
                     largeur 2.4 m / longueur 22 m
```

Salle de contrôle : hauteur 3,4 m ; réacteur : 6 m ; maintenance : 3,4 m ; couloir : 2,8 m libres. Les portes ont une ouverture de 1,4 × 2,4 m. Le poste U laisse l'arrière dégagé. Les commandes principales sont environ à 0,96 m du sol, autour du joueur ; la portée et le confort restent à régler selon les utilisateurs. Les grands écrans servent à la surveillance, les petits moniteurs sont des objets séparés sur chaque module.

La baie possède un encadrement et un **collider de vitrage invisible**. Ce choix évite une grande surface transparente pour la première version Quest ; importer un matériau de verre URP discret si un vitrage visible est souhaité. Les passerelles métalliques du réacteur sont au niveau du sol pour conserver la compatibilité avec les déplacements existants.

## Assets réutilisés

| Asset existant | Utilisation |
| --- | --- |
| `Assets/Scenes/BasicScene.unity` | Copie de la configuration VR existante dans la nouvelle scène |
| `Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab` | Référence de prefab conservée par la copie de BasicScene |
| `Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/DemoAssets/Models/PushButton.fbx` | Visuel des boutons, sans importer le prefab interactif de démonstration |
| `Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset` | Signalétique et écrans avec un atlas de police partagé |
| `Assets/VRTemplateAssets/Materials/Environment/Concrete Grey.mat` | Sol, si son shader est compatible URP ; sinon matériau de remplacement |

Les matériaux existants ne sont pas modifiés. La palette complémentaire partage onze matériaux simples : anthracite, acier, mur, orange, jaune, vert, noir, écran, vert lumineux, lumière chaude et blanc. La géométrie cylindrique créée utilise douze côtés et des normales facettées ; un seul mesh est partagé entre les tuyaux et les éléments cylindriques.

## Remplacer les placeholders

Créer un catalogue avec **Assets > Create > Nuclear Shift > Environment asset catalog**, y affecter les modèles/prefabs, puis le sélectionner dans la fenêtre du générateur. Fournir des prefabs **visuels uniquement**, sans MonoBehaviour ni Rigidbody. Le générateur refuse les prefabs scriptés afin de ne pas intégrer de gameplay. Préparer les modèles avec leur face visible vers **-Z**, comme les placeholders. Le pivot importé est recentré et posé au sol ; les moniteurs sont centrés sur leur point d'ancrage.

L'échelle est uniforme et respecte une boîte de réservation. Préparer un prefab intermédiaire si l'orientation ou les proportions de l'import ne conviennent pas. Un prefab de porte doit déjà être **ouvert**, avec un passage libre ; une porte pleine sera détectée comme bloquante lors de la validation. Les matériaux URP des imports sont conservés ; les matériaux non URP sont remplacés sur l'instance par l'acier partagé, sans modifier le modèle source.

| Modèle à importer | Réservation / détail demandé |
| --- | --- |
| Console industrielle modulaire | 1,25 × 0,93 × 0,65 m, commandes séparées, dessus accessible |
| Armoire électrique | 0,8–0,9 × 2,2 × 0,7–1 m, portes et grilles stylisées |
| Réacteur fictif | Environ 3,6 × 4,7 × 3,6 m, silhouette facettée, sans simulation |
| Générateur / pompe | Environ 1,8 × 1,4 × 1,5 m, moteur et refroidissement |
| Étagère industrielle | 1,2 × 2 × 0,5 m, bacs de pièces |
| Établi / bureau technique | 1,8 × 0,85 × 0,7 m |
| Porte industrielle ouverte | Encadrement env. 2,05 × 2,6 × 0,3 m, ouverture libre 1,4 m |
| Luminaire industriel | 1,1 × 0,12 × 0,26 m, diffuseur inférieur |
| Panneau d'outillage | 1,2 × 0,8 × 0,1 m, clés, pinces, tournevis |
| Horloge murale | Diamètre 0,42 m, épaisseur 0,07 m |
| Moniteur | 0,9 × 0,52 × 0,1 m, écran indépendant |
| Levier | 0,12 × 0,18 × 0,2 m, pivot à la base |
| Interrupteur | 0,08 × 0,07 × 0,08 m |
| Potentiomètre | 0,09 × 0,07 × 0,09 m |
| Bouton mieux assorti au style | 0,09 × 0,055 × 0,09 m ; modèle XR déjà utilisé en attendant |
| Verre d'observation facultatif | Une seule surface, matériau URP mobile ; éviter les réfractions |

Les éléments absents portent le préfixe `PLACEHOLDER_` dans leurs prefabs. Les boutons réutilisent le FBX existant ; leurs instances sont renommées `Button_1`, etc. Les commandes et moniteurs restent indépendants et non statiques, avec colliders. Aucun XR Grab Interactable, UnityEvent, Rigidbody ou script de simulation n'est ajouté.

## Organisation et performance

Les dossiers générés contiennent la scène, `Materials/`, `Meshes/`, `Prefabs/`, `NuclearPlantLighting.lighting` et `GenerationReport.txt`. La hiérarchie sépare contrôle, réacteur, maintenance, couloirs et éclairage. Les prefabs de consoles, commandes, armoires et machines sont partagés entre leurs instances.

Architecture et décor fixe : marquage static batching et contribution GI. Le batching statique Android est déjà activé dans ce projet. Les ombres des objets fixes sont destinées au bake ; les commandes ne projettent pas d'ombres. Pas de caméra de réflexion, post-traitement ajouté, lumière dynamique ajoutée, nouveau package ou texture industrielle lourde. Lightmaps non directionnelles, résolution de départ 16 texels/m, atlas 1024. Ces paramètres sont un point de départ à mesurer, pas une garantie de performance.

La géométrie décorative n'a pas de collider, sauf objets de taille pertinente. Les sols et parois utilisent des BoxCollider ; les corps cylindriques massifs utilisent des CapsuleCollider. Les barrières utilisent un volume simplifié. La scène ne contient aucun script d'environnement exécuté au runtime ; TextMeshPro est la seule exception pour l'affichage de texte. Les scripts XR présents dans la scène source restent inchangés.

Le rapport généré indique les chemins réellement utilisés, les modèles manquants, les renderers, les matériaux distincts et les triangles avec instances. Ces compteurs ne mesurent pas les draw calls effectifs. La génération ne lance pas de bake automatiquement et ne remplace pas les réglages de qualité du projet. La version livrée a été compilée, générée, validée et précalculée dans une copie temporaire du projet avec Unity 6000.4.0f1. Les trois salles ont fait l'objet d'un contrôle par rendu. Aucun essai sur casque ni build Android n'a été réalisé.

Version livrée : **16 950 triangles**, **544 MeshRenderer**, **17 matériaux distincts**, **213 sondes lumineuses**, **un atlas de lightmap non directionnel de 1024 pixels**. Tous les assets préexistants, fichiers Packages et ProjectSettings correspondent à la copie initiale, vérification par SHA-256. Les seuls ajouts sont `Assets/NuclearShift/` (générateur, catalogue, scène, prefabs, mesh partagé, matériaux, lightmap, LightingData et métadonnées), ce guide et les captures dans `Docs/NuclearPlantPreviews/`.

Captures de contrôle après bake : [poste opérateur](NuclearPlantPreviews/control.png), [réacteur](NuclearPlantPreviews/reactor.png), [maintenance](NuclearPlantPreviews/maintenance.png).

## Vérification sur Meta Quest 3

- Lisibilité des petits textes, contraste des écrans, aliasing et scintillement des marquages.
- Portée des boutons, leviers et potentiomètres en position assise et debout ; espace libre autour du poste U.
- Collision du contrôleur réel dans les trois portes et la branche ouest ; absence de blocage aux nez des consoles et aux passerelles.
- Comportement des déplacements existants. Les nouveaux sols possèdent des colliders, mais **aucune zone de téléportation XRI n'est ajoutée**. Si ton système nécessite des TeleportationArea, les affecter aux sols souhaités avec les mêmes couches/réglages que ton installation actuelle.
- Bake correct, pas de fuites de lumière, sondes convenables pour les mains et futurs objets mobiles. Vérifier particulièrement les pièces partagées autour de la baie.
- Mesures CPU/GPU, mémoire, batches et SetPass dans un build sur casque. Maintenir le budget de la fréquence choisie, par exemple 13,9 ms à 72 Hz ou 11,1 ms à 90 Hz. Mesurer la vue du réacteur depuis le poste : elle affiche les deux salles simultanément.
- Ajuster ensuite densité de décor, résolution des lightmaps et distance d'affichage avec le Profiler/Frame Debugger. Aucun résultat de performance sur appareil n'est revendiqué sans ce test.
