# Manipulation directe et écran sans gravité

Scène : `NuclearVRMMI/Assets/NuclearShift/Outdoor/NuclearPlant.unity`.

- Approcher la main d'un objet puis pincer pour le prendre avec le suivi des mains existant. Avec une manette, utiliser la commande de prise à proximité. La zone de détection du Near-Far Interactor est ramenée à 4 cm pour limiter les prises d'un objet voisin.
- Les quatre Near-Far Interactors des mains/manettes ont leur far casting désactivé et leurs traits masqués. Les interacteurs de téléportation, le suivi, les transformations du rig et les déplacements sont conservés.
- Les sept poussoirs physiques demandent le poke : index suivi ou pointe du poke interactor de la manette. Une pince ne déclenche plus ces boutons. La course, les seuils d'appui/relâchement et les retours existants sont conservés.
- Le moniteur se déplace toujours par sa poignée. Il reste à sa pose de relâchement, sans gravité ni élan. Les objets portables conservent leur gravité et leur lancer.
- Le menu utilise le poke UI existant. Il s'ouvre à 60 cm du regard et mesure environ 81 × 67,5 cm, pour rester accessible sans rayon de sélection. Le petit accès MENU est également rapproché pour le toucher. La souris et Échap sont conservés sur PC.

## Fichiers

Créés : `Editor/PlantDirectInteractionInstaller.cs` avec son `.meta`, `tools/DirectHandsAudioQA.cs`, `tools/InteractionAudioAudit.cs` et cette documentation.

Modifiés : `Runtime/PlantPhysicalProp.cs`, `Runtime/PlantButtonStroke.cs`, `Runtime/PlantMenuController.cs`, `Editor/PlantPhysicalInteractionInstaller.cs`, la scène `Outdoor/NuclearPlant.unity`, les attentes du test `tools/PhysicalInteractionQA.cs` et les guides de manipulation/menus.

L'installation est déjà appliquée. Pour la réappliquer dans Unity : **Nuclear Shift > Interactions > Use direct hands and stable monitor**. Cette commande conserve les objets et les réglages de déplacement.

## Validation

Test natif réussi avec Unity 6000.4.0f1, sur une copie isolée et avec des préférences QA distinctes :

- Quatre interacteurs en proximité seule ; traits de prise désactivés.
- Appui sur Paramètres par un vrai `XRPokeInteractor` et l'`XRUIInputModule`, sans événement de sélection injecté manuellement.
- Réouverture de l’accueil en touchant le petit accès MENU, sans rayon.
- Requête physique de poke sur un bouton radio : rien avant contact, action unique en fin de course, aucun doublon au maintien, retour du capot au retrait.
- Requête du caster de proximité et sélection par le manager XR : radio inaccessible à distance, prise par la poignée à proximité, gravité au lâcher.
- Moniteur déplacé par cette même prise puis relâché : aucune chute ni dérive pendant le test.
- Transformations du rig inchangées lors de l'installation.
- Compilation des scripts runtime avec la branche `UNITY_ANDROID`, sans `UNITY_EDITOR` ; ce contrôle ne constitue pas une build Android/IL2CPP complète.

Journaux : `/tmp/nuclear-direct-dock.log`, `/tmp/nuclear-direct-final.log`.

Le suivi optique des doigts, le confort et la précision doivent encore être testés sur Quest. Activer le suivi des mains dans le casque pour tester sans manettes. Aucune résistance réelle dans les doigts ne peut être produite par ces boutons virtuels.

## Problème audio signalé

Le contrôle natif confirme un AudioListener actif sur la caméra du joueur ; l'hypothèse initiale d'un écouteur absent est écartée. L'audio du projet est activé et les fichiers son existent. Aucun Quest n'est connecté et le casque n'est pas disponible pour le diagnostic USB : la cause du silence sur l'appareil n'est pas encore confirmée. Aucune correction du son sur Quest ne doit être déduite des tests de manipulation.

La capture de sortie de l'éditeur, essayée avec et sans mode batch, ne fournit pas d'échantillons dans l'environnement de test ; ce résultat ne permet pas de conclure que la build Quest est silencieuse. Pour écarter une valeur sauvegardée à zéro, utiliser **Paramètres > Réinitialiser** dans le casque. Si le silence persiste, vérifier ensuite les réglages audio et journaux de l'application sur le casque connecté.
