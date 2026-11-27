# Centrale VR – salle de contrôle (modèles 3D + Unity)

## Nouvelle proposition : pupitre en demi-cercle avec écrans

`Modeles3D/fbx/salle_demi_cercle.fbx` (et `.glb`) : le pupitre entoure le joueur en demi-cercle. Les valeurs importantes s'affichent sur **5 écrans** faciles à lire : TENSION (kV), PRESSION (bar), PUISSANCE (%), TEMPÉRATURE (°C), DÉBIT D'EAU (m³/s), chacun avec une barre de niveau. Les commandes sont les mêmes que dans le tableau ci-dessous, réparties sur l'arc. Les chiffres des écrans sont des textes 3D : dans Unity, les remplacer par des **TextMeshPro** reliés aux valeurs du jeu pour qu'ils changent en direct.

Le script `ConstructeurSalle` construit encore la version en U : pour le demi-cercle, importer le .fbx et ajouter `ElementInteractif` sur les commandes.

## Les commandes du tableau (version simplifiée : peu de commandes, toutes fonctionnelles)

| Où | Commande | Ce qu'elle fait | Danger |
| --- | --- | --- | --- |
| Centre | Levier de puissance | Monte la puissance du réacteur | Poussé à fond = surchauffe |
| Centre | 3 interrupteurs pompes P1 P2 P3 | Refroidissent le réacteur (allumés au départ) | En couper un = danger |
| Centre | Curseur débit d'eau | Règle le refroidissement | – |
| Centre | Bouton vert | Lance la pompe de secours | – |
| Centre | Bouton orange | Acquitte l'alarme (coupe la sirène) | – |
| Gauche | Téléphone de la direction | Sonne pour mettre la pression, se décroche | – |
| Gauche | 3 fusibles | Alimentation électrique | En retirer un = panne |
| Droite | Vanne | Ferme la fuite pendant la crise | Tournée sans raison = pression |
| Droite | 2 clés d'urgence | Les 2 tournées = arrêt d'urgence, la centrale est sauvée | – |
| Partout | 4 cadrans, écran, panneau de voyants, schéma lumineux | Indicateurs (on les lit, on ne les touche pas) | – |

## Les mini-jeux (script `MiniJeux.cs`)

La partie déclenche des incidents les uns après les autres (temps réglables dans l'inspecteur) :

| Quand | Mini-jeu | Comment on le réussit |
| --- | --- | --- |
| Tout le temps | **Levier de puissance** | Chaque poussée monte d'un cran. Il faut garder la jauge lumineuse à côté dans la **zone verte**. Trop haut = danger. |
| ~45 s | **Fusibles** | Un fusible de la boîte disparaît (panne). Toucher le fusible de **même couleur** dans le bac de rechange. |
| ~2 min | **Procédure pompes** | La pompe 1 surchauffe (voyant orange). Il faut **d'abord** appuyer sur le bouton vert (pompe de secours), **puis** couper P1. Mauvais ordre = danger qui reste. |
| ~3 min 20 | **Jauge qui ment** | L'aiguille de T2 s'affole. Comparer avec SECOURS et **toucher la jauge fausse**. |
| ~5 min | **Fuite + vanne** | La pression monte. Tourner la vanne **calmement** (tourner trop vite la fait remonter). Puis tourner les **2 clés** = centrale sauvée. |

Le téléphone de la direction sonne vers 2 min 40 pour mettre la pression.

## Le temps qui passe (script `CycleJourNuit.cs`)

La partie commence à **23 h (nuit)** et finit à **6 h 30 (lever du jour)** : le soleil se lève derrière les tours, la lumière passe du bleu nuit à l'orange de l'aube puis au jour. Durée réglable (`dureePartie`, 600 s par défaut). Si la caméra est en fond « Solid Color », le ciel change de couleur tout seul.

Dehors, par la grande vitre : **deux tours de refroidissement**. Leurs projecteurs passent du blanc au **rouge** quand le joueur provoque un incident (3 manipulations dangereuses ou plus).

## Ce qu'il y a dedans

| Dossier | Contenu |
| --- | --- |
| `Modeles3D/glb/salle_finale.glb` et `Modeles3D/fbx/salle_finale.fbx` | **Version finale** avec les inscriptions (PUISSANCE, POMPES, ARRÊT D'URGENCE…), les bords biseautés et les éléments des mini-jeux. |
| `Modeles3D/glb/salle_v2_complete.glb` | Version précédente sans inscriptions : salle compacte 5 × 4,4 m, bureau en U avec les commandes ci-dessus, grande baie vitrée avec les deux tours, schéma lumineux, armoires, étagère, tuyaux, sol carrelé, plafond à néons. ~55 000 triangles (léger pour Quest). |
| `Modeles3D/fbx/salle_v2_complete.fbx` | La même en FBX (import natif Unity, conseillé). |
| `Modeles3D/glb/salle_de_controle.glb` | Première version, plus simple : bureau en U, ~150 commandes, schéma lumineux, chaise, porte, fenêtre, tours de refroidissement. ~800 objets nommés, ~56 000 triangles (léger pour Quest). |
| `Modeles3D/glb/objets/` | Les 17 objets séparés : interrupteur, bouton lumineux, molette, curseur, levier, vanne, cadran, écran CRT, boîte à fusibles, panneau d'urgence 2 clés, téléphone, classeur, post-it, chaise, pupitre, schéma lumineux, gyrophare. |
| `Modeles3D/obj/` | Les mêmes en .obj + .mtl (import natif Unity, sans plugin). |
| `Modeles3D/generer_modeles.py` | Le script Python (trimesh) qui génère les modèles, pour les modifier ou en ajouter. |
| `Unity/Assets/Centrale/` | Scripts Unity : construction automatique d'une salle jouable + interactions + incidents. |
| `Apercus/` | Rendus des modèles. |

Unités : mètres. Le joueur est assis à l'origine (0, 0, 0) et regarde vers +Z.

## Option A – importer les modèles 3D

- **.obj** : glisser le dossier `obj` dans `Assets/`. Marche directement.
- **.glb** (garde mieux les matériaux et l'émission des voyants) : installer le package **glTFast** (Package Manager > Add package by name > `com.unity.cloud.gltfast`), puis glisser les .glb dans `Assets/`.
- Ouvrable aussi dans Blender (File > Import > glTF / OBJ) pour retoucher.

## Pour avoir la même ambiance que les rendus (important)

Le rendu dépend surtout de la lumière. Dans Unity (URP conseillé) :
1. **Lumière** : ambiant bleu sombre (`Window > Rendering > Lighting > Environment`, Ambient Color ≈ #1A1F2B), quelques lumières froides au plafond peu fortes, une lumière chaude au-dessus du pupitre. Le script `ConstructeurSalle` le règle déjà.
2. **Matériaux des voyants, écrans et néons** : cocher *Emission* (intensité 2 à 4).
3. **Post-processing** (Global Volume) : **Bloom** (seuil ~1, intensité ~0.6) pour le halo des voyants, **Tonemapping ACES**, **Ambient Occlusion** (SSAO dans le Renderer URP), petite **Vignette**.
4. **Ombres douces** activées sur les lumières principales, et si possible **éclairage baké** (Static + Generate Lighting) pour un bon rendu sur Quest.
5. **Mode crise** : couper les néons à ~20 %, allumer des spots rouges qui tournent (le gyrophare), voyants rouges en émission forte.

## Option B – construire une salle jouable en 1 clic

1. Copier `Unity/Assets/Centrale` dans le dossier `Assets` du projet.
2. Dans Unity : menu **Centrale > Construire la salle de controle**.
3. Placer le **XR Origin** sur l'objet `PositionJoueur`.
4. Sur chaque main (ou manette) : ajouter un **collider**, un **Rigidbody (Is Kinematic coché)** et le composant **MainJoueur**.
5. Play : toucher un bouton, un interrupteur, une molette, un curseur, le levier, la vanne, un fusible ou une clé le fait changer d'état. Au-delà de 3 manipulations dangereuses actives, l'alarme se déclenche (gyrophare rouge, lignes du schéma en rouge, voyant du téléphone qui clignote).

Les scripts :
- `ElementInteractif.cs` : un élément touchable (type, état, visuel, événement `auChangement`). `Basculer()` peut aussi être branché sur un événement *Select Entered* du XR Interaction Toolkit.
- `GestionIncidents.cs` : règle simple d'incident (seuil réglable), à enrichir.
- `MainJoueur.cs` : marqueur à mettre sur les mains.
- `Editor/ConstructeurSalle.cs` : construit la greybox (primitives Unity, même disposition que les modèles 3D). On peut ensuite remplacer les primitives par les modèles .glb/.obj.

Testé : les scripts compilent (vérifiés hors Unity). À tester dans votre version d'Unity (2022 LTS ou Unity 6, URP ou Built-in).
