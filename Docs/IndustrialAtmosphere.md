# Ambiance industrielle — étape 4

Scène : `NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity`.

## Ambiance

- Ventilation localisée dans les conduites arrière et sur une grille du pupitre. La piste importée `01_ambiance_salle_controle.mp3` est réutilisée ; une seule voix secondaire la complète avec un décalage de lecture.
- Pompe localisée à droite du poste, avec la piste existante `02_pompe_refroidissement.mp3`. Ses variations de régime restent commandées par le jeu existant.
- Filtrage léger lorsque la géométrie masque une source : trois rayons à 4 Hz, aucun système acoustique externe. Les voix d'ambiance ont une priorité inférieure aux interactions.
- Quatre panneaux techniques vibrent de 0,35 mm maximum sur leur axe local. Aucun collider, commande, objet tenu ou élément du rig ne bouge pour cet effet.
- Deux balises vertes issues du prefab importé `UserAssets/Converted/Gyrophare/Gyrophare.prefab`, avec une respiration lumineuse lente. Elles ne servent pas d'indicateurs de réussite ou d'incident.
- Trois petits souffles de vapeur de service, près des tuyaux arrière, latéraux et extérieurs. Les deux panaches des tours déjà présents sont conservés. Texture existante `ControlRoomMap/Textures/Vapour.png`, matériau existant réutilisé comme base.
- Les effets décoratifs s'effacent lorsque la séquence finale prend la main sur l'éclairage. Les alarmes et règles de jeu existantes sont conservées.

Aucun modèle, texture ou son externe supplémentaire à importer. Les deux nouveaux matériaux dérivent d'assets déjà présents ; aucun meuble ni machine n'est recréé.

## Objectif Quest 3 : 80 images/s natives

80 Hz correspond à un budget de **12,5 ms par image**. Le composant demande uniquement cette fréquence si le runtime la déclare disponible, via les Display Utilities Meta OpenXR déjà installées et activées. `Application.targetFrameRate` seul ne garantit pas la fréquence XR. Aucun réglage de suivi ou de déplacement n'est modifié.

Le profil `Atmosphere/Quest80Quality.asset` est une copie dédiée du profil URP existant :

| Réglage | Valeur |
| --- | --- |
| Échelle de rendu | 1,0, inchangée pendant la session |
| Anticrénelage | MSAA 4× |
| Ombre du soleil | 2048, une cascade, distance 18 m |
| Lumières additionnelles | 4 par objet au niveau maximal |
| Ombres des lumières additionnelles | Désactivées |
| HDR, texture opaque et texture de profondeur de caméra | Désactivés |
| SRP Batcher | Activé |
| Particules | Plafond de 122 pour les cinq systèmes |
| Modules de particules | Pas de collisions, lumières, traînées ni ombres |
| Lumières de balises | 2 ponctuelles, portée 1,2 m, sans ombres |

Le profil est cloné en mémoire uniquement dans le lecteur Android. Le profil partagé du projet n'est pas modifié. Il est restauré à la désactivation du composant ; la cible d'images/s précédente est également restaurée. Aucun changement répété de résolution ou d'anticrénelage n'est réalisé, pour garder les textes nets et éviter des réallocations de textures pendant les interactions.

Le gestionnaire observe le temps GPU XR lorsqu'il est disponible et la durée des images. Après une surcharge durable, il réduit progressivement la vapeur et les lumières additionnelles par objet (4 → 3 → 2). Les deux petites lumières des balises s'éteignent au dernier niveau, tandis que leurs lentilles restent visibles. La mise à jour des microvibrations passe de chaque image à 45 puis 30 Hz. Après une marge GPU durable, il rétablit progressivement la qualité. Une temporisation empêche les changements incessants. Sans mesure GPU, il ne déduit pas une marge de calcul du seul plafonnement à 80 images/s.

Les systèmes de vapeur éloignés sont arrêtés et vidés. Le budget décoratif ne modifie ni les collisions, ni les interactions, ni la physique, ni le déroulement des incidents. Il ne peut pas compenser à lui seul un problème de coût dans ces autres systèmes ou dans la scène complète.

## Vérification sur le casque

Le résultat doit être mesuré sur un Quest 3 autonome : **80 images/s ne sont pas certifiées par les essais Desktop**. Les tests avec des temps GPU synthétiques vérifient la politique d'adaptation, pas la puissance réelle du casque. Aucun casque ni environnement de build Android complet n'est disponible dans cette session.

1. Rouvrir `NuclearPlant`, attendre la compilation et inclure cette scène dans le profil Android utilisé pour Build And Run.
2. Faire une première capture de diagnostic en Development Build, puis confirmer les performances dans une version sans outils de diagnostic.
3. Dans Meta Quest Developer Hub, afficher les métriques de performance : fréquence réellement obtenue, FPS de l'application, temps CPU/GPU et images perdues. Chercher 80 FPS d'application, pas un résultat obtenu par une reprojection à demi-fréquence.
4. Jouer au moins 15 minutes : regarder les tours à travers la vitre, tourner rapidement la tête, manipuler plusieurs objets, écouter la radio et déclencher les alarmes et la séquence finale. Vérifier la chauffe et la stabilité après la montée en température.
5. Viser des temps CPU et GPU sous 12,5 ms, avec une marge souhaitable vers 11 ms. Le journal des builds de développement contient une ligne `[NuclearShift Quest]` toutes les dix secondes : fréquence demandée/réelle, FPS moyens, dernier temps GPU disponible, nombre d'images lentes et niveau décoratif.
6. Si le dernier niveau décoratif ne suffit pas, profiler la scène complète avant d'augmenter les effets ou la résolution. Les pics de compilation de shaders, chargements, physique et explosions peuvent réclamer un travail distinct.

Les longues images restent incluses dans les mesures de cadence. Pas de panneau technique supplémentaire visible dans le jeu.

Aperçus Unity Desktop avec le profil graphique : [poste de contrôle](IndustrialAtmosphereWorkstation.png), [balises et conduites](IndustrialAtmosphereServices.png).

## Fichiers

Créés :
- `Runtime/PlantIndustrialAtmosphere.cs` : audio complémentaire, filtrage, microvibrations, balises et gestion des panaches.
- `Runtime/PlantQuestFrameBudget.cs` : profil Android de session, demande 80 Hz, mesures XR et ajustement du décor.
- `Editor/PlantIndustrialAtmosphereInstaller.cs` : installation reproductible à partir des assets existants, avec sauvegarde.
- `Atmosphere/Quest80Quality.asset`, `ServiceSteam.mat`, `ServiceBeaconLens.mat` et leurs métadonnées.
- `Outdoor/NuclearPlant_BeforeIndustrialAtmosphere.unity` et sa métadonnée : sauvegarde avant cette étape.
- `tools/IndustrialAtmosphereQA.cs` et `tools/IndustrialAtmosphereSceneQA.cs` : vérifications Unity, à copier dans un dossier Editor d'une copie de test.
- Ce document et `IndustrialAtmosphereChecks.txt` : résultats et limites des vérifications.

Modifiée : la scène `Outdoor/NuclearPlant.unity`. Aucun script de gameplay ou de déplacement n'est modifié pour cette étape. Les paramètres URP globaux et les réglages OpenXR du projet restent conservés.

L'installation est déjà appliquée à la scène livrée. Pour une scène reconstruite ultérieurement, utiliser **Nuclear Shift > Atmosphere > Install industrial ambience and Quest 80 profile**. Le menu ne duplique pas une ambiance déjà installée.

Sources techniques : [Display Utilities Meta OpenXR 2.5](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/features/display-utilities.html), [mesure GPU du sous-système XR Unity](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/XR.XRDisplaySubsystem.TryGetAppGPUTimeLastFrame.html), [fréquences prises en charge et mesure avec les métriques Meta](https://developers.meta.com/vr/documentation/unity/unity-set-disp-freq/).
