using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace NuclearShift
{
    /// <summary>
    /// COMMENT L'OBJET SE PLACE DANS LA MAIN.
    /// Exemple : la tablette se tient par le bord, pas par son centre.
    /// - gripPosition : le point de l'objet qui vient dans la main (repère de l'objet).
    /// - rightEuler / leftEuler : la rotation de l'objet dans la main droite / gauche.
    /// - preservePickedPose : l'objet reste comme on l'a attrapé (pas de position imposée).
    /// - sideGrip : la main gauche utilise leftGripPosition (l'autre bord).
    /// </summary>
    public sealed class PlantGripPose : XRBaseGrabTransformer
    {
        public Vector3 gripPosition;
        public Vector3 rightEuler;
        public Vector3 leftEuler;
        public bool preservePickedPose;
        [Tooltip("La main gauche utilise leftGripPosition (ex. classeur tenu par le bord gauche ou droit selon la main).")]
        public bool sideGrip;
        public Vector3 leftGripPosition;

        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase,
            ref Pose targetPose, ref Vector3 localScale)
        {
            if (!grab.isSelected) return;
            var hand = grab.interactorsSelecting[0];
            var attach = hand.GetAttachTransform(grab);

            // Point tenu et rotation, dans le repère de l'objet.
            // Posé dans un emplacement (socket) : on garde le centre de l'objet, sans rotation.
            Vector3 heldPoint = Vector3.zero;
            Quaternion heldRotation = Quaternion.identity;

            if (!(hand is XRSocketInteractor))
            {
                if (preservePickedPose)
                {
                    var picked = grab.GetAttachTransform(hand);
                    heldPoint = grab.transform.InverseTransformPoint(picked.position);
                    heldRotation = Quaternion.Inverse(grab.transform.rotation) * picked.rotation;
                }
                else
                {
                    bool left = hand.handedness == InteractorHandedness.Left;
                    heldPoint = sideGrip && left ? leftGripPosition : gripPosition;
                    heldRotation = Quaternion.Euler(left ? leftEuler : rightEuler);
                }
            }

            // On tourne et on déplace l'objet pour que son point tenu tombe dans la main.
            targetPose.rotation = attach.rotation * Quaternion.Inverse(heldRotation);
            targetPose.position = attach.position - targetPose.rotation * Vector3.Scale(heldPoint, localScale);
        }
    }
}
