using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace NuclearShift
{
    // Object-side poses leave the rig and the interactor's own attach transform untouched.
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
            // Sockets retain the original root pose used by the fuse installation.
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            if (!(hand is XRSocketInteractor))
            {
                if (preservePickedPose)
                {
                    var picked = grab.GetAttachTransform(hand);
                    position = grab.transform.InverseTransformPoint(picked.position);
                    rotation = Quaternion.Inverse(grab.transform.rotation) * picked.rotation;
                }
                else
                {
                    bool left = hand.handedness == InteractorHandedness.Left;
                    position = sideGrip && left ? leftGripPosition : gripPosition;
                    rotation = Quaternion.Euler(left ? leftEuler : rightEuler);
                }
            }
            targetPose.rotation = attach.rotation * Quaternion.Inverse(rotation);
            targetPose.position = attach.position - targetPose.rotation * Vector3.Scale(position, localScale);
        }
    }
}
