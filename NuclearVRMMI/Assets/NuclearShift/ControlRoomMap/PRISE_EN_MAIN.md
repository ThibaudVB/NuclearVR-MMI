# Nouvelle salle de contrôle

Scène à ouvrir : `Assets/NuclearShift/Outdoor/NuclearPlant.unity`.
La salle demi-circulaire du ZIP remplace l'ancien environnement actif. La première sauvegarde de l'ancienne carte est `Assets/NuclearShift/Outdoor/NuclearPlant_BeforeControlRoomMap.unity`. Les exports et documents reçus sont conservés dans `ReferenceImports/CentraleVR` ; leurs scripts ne sont pas utilisés dans le jeu.

## Jouer

Sur le rebord intérieur du pupitre, **PRÊT** démarre une partie ; **TUTORIEL** lance une partie d'entraînement sans chauffe ni horloge, qui se termine quand les cinq instruments sont bons. PRÊT permet aussi de quitter le tutoriel.

Le joueur doit tenir de **6h55 à 7h00** sans que le réacteur atteigne **800 °C**. Au départ, l'horloge affiche 6:55:00, le réacteur est à 600 °C et trois des cinq instruments sont déjà déréglés. Tant qu'au moins un instrument n'est pas dans son bon état, la température monte ; elle ne redescend (jusqu'à 500 °C) que quand les cinq sont bons. Des instruments se dérèglent tout seuls, de plus en plus souvent vers 7h00, et un instrument oublié trop longtemps dérègle son voisin.

Le bon état de chaque instrument est tiré au hasard à chaque partie et affiché sur la **tablette** (le carnet, flèches pour changer de fiche, une fiche visible à la fois). Elle ne dit jamais ce qui est déréglé : il faut comparer le pupitre à la tablette. Aucune lampe n'indique le poste en panne.

| Instrument | Geste | Les 3 états possibles |
| --- | --- | --- |
| Puissance | Tirer le levier | BAS 25 % · MILIEU 50 % · HAUT 75 % (±8 %) |
| Pompes | Basculer les 3 interrupteurs | P1 coupée · P2 coupée · P3 coupée |
| Fusible | Poser un fusible du bac dans le logement | ROUGE · BLEU · VERT (le jaune n'est jamais bon) |
| Capteurs | Appuyer sur un des 3 cadrans (choix exclusif) | Référence T1 · T2 · SECOURS allumée |
| Vanne | Tourner la roue | BASSE 5 bar · MOYENNE 10 bar · HAUTE 15 bar (±1,5 bar) |

Un petit son confirme qu'un instrument est revenu dans son bon état. Les deux clés déclenchent le **SCRAM** une fois par partie : −60 °C et 8 s sans chauffe. Battements de cœur à partir de 700 °C, sirène et lumières rouges à partir de 750 °C. Le bouton orange acquitte l'alarme ; le bouton vert SECOURS POMPES n'a plus de rôle dans cette version.

Victoire : 7h00 avant 800 °C. Défaite : 800 °C avant 7h00, la centrale explose (l'heure de l'explosion s'affiche). Règles chiffrées et équilibrage : `Repairs/RepairGuide.txt` et le document « Nuclear Shift — Boucle de jeu & équilibrage ».

## Vérification

`Nuclear Shift > Test detailed repair interactions` vérifie dans Unity les trajectoires de contact/saisie simulées, l'horloge, les cinq instruments, l'explosion, le tutoriel et les commandes auxiliaires. Résultats : `PlayChecks.txt`. Les règles du jeu ont également des vérifications indépendantes dans `RepairRoundChecks` (graines fixes : ne rien faire explose avant 6h59, jamais sous 500 °C, deux graines = deux tablettes, cascade après 45 s).

Le rig Quest Link / Air Link avec mains et manettes est conservé. Lors de la vérification de cette carte, aucun suivi matériel n'était actif : les tests d'interaction passent avec des interacteurs simulés, mais les gestes et le confort dans le casque restent à vérifier sur cette nouvelle disposition.

Les surfaces courbes endommagées par l'export FBX reprennent les triangles du GLB fourni. Les normales du pupitre et les faces dupliquées des tours ont été corrigées ; les autres objets conservent leur géométrie FBX.

Le moniteur central se déplace en saisissant la poignée sous son cadre. À la souris, glisser cette poignée. La vanne utilise une prise élargie et une course de 240 degrés par plage complète. Les cadrans sont avancés devant les écrans et les commandes sont dégagées de la surface du pupitre.


Le moniteur suit maintenant aussi la rotation de la main, sans délai de prise. Le décor comprend des surfaces texturées, des panneaux de maintenance ventilés, un câble de téléphone, des réservoirs, tuyauteries, supports et joints des tours, de la vapeur et des éclairages de service. Le coût de rendu en casque reste à mesurer sur Quest Link.
