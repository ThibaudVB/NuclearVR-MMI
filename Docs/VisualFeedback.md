# Étape 2 — feedback visuel des commandes

Ouvrir la scène habituelle **Assets/NuclearShift/Outdoor/NuclearPlant.unity**, laisser Unity compiler, puis lancer Play ou Build And Run. L'installation se fait automatiquement au chargement des scènes, sur les interactables appartenant aux contrôleurs Nuclear Shift. Les scènes et réglages XR ne sont pas modifiés par cette étape.

## Langage commun

- **Survol : anneau cyan et légère teinte de la commande** si elle est pertinente pour la tâche courante ; gris si elle est inactive. Le survol ne révèle pas l'ordre correct d'une procédure ni le capteur fautif.
- **Prise/sélection : anneau renforcé et trait central**, suivant l'objet. Les icônes restent orientées vers la caméra du joueur et sont positionnées près de la commande, sans prendre la place d'un HUD plein écran.
- **Action validée : coche verte** pendant environ 0,65 s, avec une petite variation de taille qui se stabilise. Déclenchée par le résultat réel de l'action.
- **Erreur : croix rouge** pendant environ 0,85 s, distincte par sa forme autant que par sa couleur.
- **Action indisponible : tiret ambre**, distinct d'une erreur de procédure. Un bouton de page en bout de carnet ne prétend plus qu'une page a été tournée.
- **Levier/vanne : progression circulaire du maintien** pendant la prise. Dans la plage cible, l'arc se remplit en vert en lisant Hold/HoldTarget. En dehors de cette plage, un cercle et un tiret ambres invitent à corriger. La validation effective produit ensuite la coche. Les règles et durées du maintien restent celles de RepairRound.
- **Fusibles : retour rouge lors de la présentation d'une mauvaise couleur au socket actif ; validation verte lors de l'insertion acceptée.** Les fusibles ne sont pas marqués comme bons à distance.
- **Boutons : enfoncement maintenu pendant la sélection, puis retour progressif** du capuchon. Seule la partie déjà animée bouge ; ni le poste ni la caméra ne tremblent.

Les commandes auxiliaires, le carnet et les boutons de radio utilisent les mêmes conventions. Le téléphone confirme la réponse lorsqu'il sonnait. Les interactions souris bénéficient du survol et des mêmes résultats ; les commandes analogiques glissées à la souris gardent leur indicateur pendant le déplacement.

## Implémentation et limites

`Runtime/PlantVisualFeedback.cs` gère la présentation et les événements XRI. Il ne lance aucune action de jeu, ne modifie ni colliders, ni règles de sélection, ni déplacements. Les scripts des boutons transmettent leur résultat après leur action existante ; le levier et la vanne observent la validation de leur tâche.

Un matériau URP Unlit partagé est conservé dans **Resources/NuclearShiftFeedback/VisualFeedbackInk.mat** pour référencer le shader dans le build Android. Le menu **Nuclear Shift > Feedback > Prepare visual feedback material** permet de le recréer si nécessaire. Les teintes des commandes passent par MaterialPropertyBlock et sont restaurées ; les matériaux partagés, les textes, surfaces transparentes et voyants de jeu ne sont pas remplacés.

Les pictogrammes utilisent trois LineRenderer au maximum par interaction, créés une fois. Ils sont masqués au repos et ne possèdent pas de colliders. Aucun nouveau texte, bloom, lumière dynamique, caméra, haptique ou package n'est ajouté au jeu. Cette étape n'est pas un système d'outline plein écran et n'ajoute pas d'indication à travers les murs : l'occlusion normale reste active.

## Vérifications

Unity 6000.4.0f1, Play Mode dans une copie du projet :

- Erreur, validation et indisponibilité distinctes, y compris après de vraies actions de procédure dans NuclearPlant.
- Installation automatique après chargement de la scène, composant unique après notifications répétées.
- Résultat du jeu conservé ; aucun nouveau collider ; matériau partagé inchangé.
- Retour progressif des boutons, expiration des résultats, disparition à la désactivation.
- Couleur transmise au shader vérifiée, rendu du banc de test et du poste contrôlé visuellement.
- Pas d'exception provenant du feedback pendant ces tests.

Le test reproductible est **tools/VisualFeedbackQA.cs** : le copier dans un dossier Editor d'une copie du projet et lancer Unity avec `-batchmode -executeMethod VisualFeedbackQA.Run`, sans `-quit`. Il utilise une scène vide puis la scène NuclearPlant, et ferme l'éditeur après les vérifications. Les captures sont écrites dans le dossier temporaire système. Les captures conservées dans Docs/visual-states.png et Docs/visual-workstation.png montrent les résultats des tests.

À vérifier sur Quest 3 : taille et contraste des symboles, lecture en périphérie, occlusion par les mains, stabilité en mouvement, comportement à deux mains et coût CPU/GPU réel. Aucun résultat de performance ni de test sur casque n'est revendiqué ici.
