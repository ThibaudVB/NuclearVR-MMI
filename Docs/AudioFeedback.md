# Feedback audio des interactions

Les scripts existants déclenchent maintenant des sons même si aucun clip de clic n'est affecté dans l'Inspector. Aucun changement de scène ou nouvel installer n'est nécessaire : laisser Unity importer les fichiers, puis lancer Play ou reconstruire l'APK.

## Retours ajoutés

- Boutons : clic physique, y compris quand une commande n'est pas disponible ; signal distinct pour une action refusée.
- Procédure : confirmation d'étape et son d'erreur ; la logique de validation et l'ordre demandé restent inchangés.
- Levier de puissance, vanne et débit : crans uniquement lors des appels de manipulation, proportionnels au déplacement cumulé, limités à un son toutes les 90 ms. Les mises à jour visuelles et la dérive simulée ne déclenchent pas ces sons.
- Fusibles : prise en main, enclenchement et mauvais fusible détecté par le survol du socket actif, avec délai anti-répétition.
- Carnet : froissement de page.
- Téléphone : prise du combiné et retour automatique sur son support.
- Radio : clic distinct sur précédent/suivant/sourdine, indépendant de sa propre sourdine. Les pistes et le comportement de lecture restent inchangés.
- Début de partie/tutoriel et fin réussie : confirmations courtes. Sans PlantSoundscape actif sur le contrôleur, confirmations de réparation, nouvelles pannes et échecs reçoivent des signaux de secours. Avec ce système présent, ses alertes et sa confirmation de score sont conservées sans ajouter un doublon.

## Fichiers et mixage

`Runtime/PlantFeedbackAudio.cs` charge 14 petits WAV originaux dans `Resources/NuclearShiftFeedback`. Les sons mécaniques sont positionnés en 3D à l'emplacement de la commande ; les notifications globales sont en 2D. Aucun AudioListener supplémentaire n'est créé. Les voix, ambiances et alarmes existantes gardent leurs sources.

Huit AudioSource sont réutilisées : aucun objet n'est instancié à chaque clic. Le pool démarre à la première utilisation, filtre les doublons par objet et par son, limite son historique à 512 entrées et reste unique entre les scènes. Les voix ont une priorité inférieure à celle des AudioSource par défaut pour préserver notamment la radio.

Le niveau du feedback est réglé par le champ `volume` de `InteractionAudio` pendant Play (valeur initiale 0,65). Les clics affectés manuellement restent prioritaires sur le clic de secours et passent par le même pool. Aucun changement de volume n'est imposé aux pistes radio. Les valeurs sont un premier mix à confirmer à l'écoute sur casque, pas une mesure de loudness calibrée.

Les WAV sont mono, 22 050 Hz, PCM 16 bits, totalisant environ 144 Kio de données audio. Ils sont synthétisés hors exécution par `tools/generate_feedback_audio.py` (bibliothèque standard Python uniquement). Pas de nouvelle dépendance ou de licence de sons tiers.

## Vérifications

Compilation avec Unity 6000.4.0f1 et tests Play Mode dans une copie isolée : ressources disponibles, commandes immobiles silencieuses, mouvement sonore, anti-doublon, pool borné sous entrées rapides, radio muette avec feedback indépendant, erreurs/confirmations de procédure sans modification du résultat de jeu. Vérification des WAV : mono, fréquence, pics sans écrêtage et fins de sons proches de zéro. `git diff --check` passe.

Le test reproductible est dans `tools/AudioFeedbackQA.cs` : le copier dans un dossier Editor **d'une copie de test** du projet, puis lancer Unity en batchmode avec `-executeMethod AudioFeedbackQA.Run`, sans `-quit`. Il ouvre une scène vide et ferme Unity à la fin du test ; ne pas le lancer dans une session de travail contenant des modifications non sauvegardées.

À vérifier sur Meta Quest 3 : audibilité et localisation des crans, proximité des sources, équilibre avec la radio et les sirènes, absence de clics répétés involontaires avec les mains et insertion réelle des fusibles. Aucun test sur appareil n'a été effectué ici.
