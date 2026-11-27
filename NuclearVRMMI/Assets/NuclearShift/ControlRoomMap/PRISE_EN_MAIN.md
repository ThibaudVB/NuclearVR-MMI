# Nouvelle salle de contrôle

Scène à ouvrir : `Assets/NuclearShift/Outdoor/NuclearPlant.unity`.
La salle demi-circulaire du ZIP remplace l'ancien environnement actif. La première sauvegarde de l'ancienne carte est `Assets/NuclearShift/Outdoor/NuclearPlant_BeforeControlRoomMap.unity`. Les exports et documents reçus sont conservés dans `ReferenceImports/CentraleVR` ; leurs scripts ne sont pas utilisés dans le jeu.

## Jouer

Sur le rebord intérieur du pupitre, **PRÊT** démarre le quart ; **TUTORIEL** lance cinq exercices sans chronomètre. PRÊT permet aussi de quitter le tutoriel. Le jeu propose six interventions successives, trois chances et une limite globale de cinq minutes. Une panne apparaît à la fois ; la lampe orange indique le poste à utiliser. Le délai se raccourcit avec la progression.

| Poste | Geste attendu |
| --- | --- |
| Puissance | Saisir le levier ; maintenir la puissance dans la zone verte pendant quatre secondes. |
| Pompes | Lire le classeur : lancer le secours avec le bouton vert, puis basculer P1. Laisser P2 et P3 en marche. |
| Fusibles | Prendre dans le bac le fusible de la couleur indiquée et le déposer dans le logement éclairé. |
| Capteurs | Comparer les trois cadrans et toucher celui dont la lecture diverge. |
| Pression | Saisir la roue et la tourner pour maintenir la pression dans le vert pendant trois secondes. |

Le curseur règle le débit et influence la dérive de pression pendant la réparation de la vanne. Le bouton orange acquitte l'alarme. Décrocher le téléphone arrête sa sonnerie ; le combiné revient sur son support après relâchement. Actionner les deux clés termine le quart par un arrêt sécurisé ; une clé seule ne suffit pas.

Les écrans affichent les valeurs et unités en direct. Les voyants indiquent le poste actif, les éclairages passent au rouge en situation critique, et la lumière extérieure évolue vers l'aube pendant le quart.

## Vérification

`Nuclear Shift > Test detailed repair interactions` vérifie dans Unity les trajectoires de contact/saisie simulées, le chronomètre, les cinq réparations, la victoire, le tutoriel et les commandes auxiliaires. Résultats : `PlayChecks.txt`. Les règles du jeu ont également 27 assertions indépendantes dans `RepairRoundChecks`.

Le rig Quest Link / Air Link avec mains et manettes est conservé. Lors de la vérification de cette carte, aucun suivi matériel n'était actif : les tests d'interaction passent avec des interacteurs simulés, mais les gestes et le confort dans le casque restent à vérifier sur cette nouvelle disposition.

Les surfaces courbes endommagées par l'export FBX reprennent les triangles du GLB fourni. Les normales du pupitre et les faces dupliquées des tours ont été corrigées ; les autres objets conservent leur géométrie FBX.

Le moniteur central se déplace en saisissant la poignée sous son cadre. À la souris, glisser cette poignée. La vanne utilise une prise élargie et une course de 240 degrés par plage complète. Les cadrans sont avancés devant les écrans et les commandes sont dégagées de la surface du pupitre.

Le bouton vert SECOURS POMPES lance la pompe de secours dans la procédure. Le bouton orange ACQUIT. ALARME coupe l'alerte sonore sans réparer la panne. Le carnet se saisit avec la main ; les flèches en bas changent de fiche (5 pages).

Le moniteur suit maintenant aussi la rotation de la main, sans délai de prise. Le décor comprend des surfaces texturées, des panneaux de maintenance ventilés, un câble de téléphone, des réservoirs, tuyauteries, supports et joints des tours, de la vapeur et des éclairages de service. Le coût de rendu en casque reste à mesurer sur Quest Link.
