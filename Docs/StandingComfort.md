**Révision annulée à la demande du joueur :** les positions et dimensions précédentes du poste ont été restaurées dans Outdoor/NuclearPlant.unity. Le feedback audio et visuel est conservé, ainsi que la chaise garée sur le côté. La description ci-dessous concerne l’essai de rapprochement désormais annulé.

# Étape 1 — confort du poste debout

Scène : Assets/NuclearShift/Outdoor/NuclearPlant.unity. Révision adaptée au retour « debout, encore trop petit ». Le suivi réel et la hauteur du casque ne sont pas modifiés : le confort en situation nécessite un essai sur Quest.

L'audit de cette scène (après les modifications de la branche radio) mesure une caméra de référence à 1,65 m et un rig d'échelle 1. Les 23 commandes actives étaient entre 0,82 et 1,22 m horizontalement du point opérateur. La révision rapproche le poste : elles sont désormais entre 0,54 et 0,85 m. Ces distances sont mesurées depuis le point opérateur, pas depuis les épaules du joueur ; elles ne garantissent pas qu'une personne de toute morphologie atteindra chaque commande sans se déplacer.

Le corps du pupitre est compacté horizontalement, avec sa hauteur conservée. Les commandes, la radio et les accessoires sont déplacés en conservant leurs dimensions. Les interrupteurs voisins, les cadrans, le bac et ses fusibles, ainsi que la boîte et son socket se déplacent en groupes rigides pour conserver leurs espacements. Le téléphone, les poignées et les références de gameplay sont conservés. Le fauteuil est garé sur le côté pour libérer la zone debout. Aucun texte de décor ni élément de gameplay n'a été ajouté.

Contrôles Editor effectués : compilation Unity 6000.4.0f1, audit des 23 commandes actives, conservation de la position/échelle du rig et de la caméra, absence de collision du nouveau poste avec une capsule centrale de 44 cm de diamètre, contrôle par rendu. Aucun changement des réglages XR, des scripts de déplacement ou de la taille du CharacterController.

Les résultats chiffrés sont dans StandingComfortAudit.json et la vue de contrôle dans StandingComfort.png. Le fichier Outdoor/NuclearPlant_BeforeStandingComfort.unity conserve la scène précédente.

Menus : Nuclear Shift > Audit VR comfort pour une mesure en lecture seule de la scène ouverte ; Nuclear Shift > Comfort > Apply compact standing workstation pour appliquer la modification à la scène Outdoor. Un marqueur empêche de l'appliquer deux fois. Une régénération complète du niveau peut nécessiter de réappliquer la révision.

## Validation avant l'étape 2

Recharger la scène Outdoor/NuclearPlant, attendre la compilation et relancer Build And Run. Debout, vérifier : hauteur perçue ; déclenchement de PRÊT ; manipulation du levier et de la vanne ; prise et insertion des quatre fusibles ; accès au carnet et à la radio ; espace libre en se tournant au centre du poste. Noter les commandes qui demandent encore de se pencher ou qui sont trop proches.

L'étape suivante portera sur le feedback visuel. Cette étape n'ajoute ni haptique ni nouvelles animations.
