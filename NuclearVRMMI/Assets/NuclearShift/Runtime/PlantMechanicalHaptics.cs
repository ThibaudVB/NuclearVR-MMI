using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// VIBRATIONS DES MANETTES.
    /// PlantMechanicalHaptics.Pulse(main, force, durée) fait vibrer la manette qui tient l'objet.
    /// - Si le joueur utilise ses mains (sans manette), rien ne vibre.
    /// - Pas plus d'une vibration toutes les 35 ms par manette.
    /// - Le réglage « vibrations » du menu est respecté.
    /// </summary>
    public static class PlantMechanicalHaptics
    {
        static float nextLeft, nextRight; // moment où chaque manette pourra revibrer

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            nextLeft = 0;
            nextRight = 0;
        }

        public static bool Pulse(IXRInteractor actor, float amplitude, float duration)
        {
            if (!Application.isPlaying || actor == null || amplitude <= 0 || duration <= 0) return false;
            if (actor is Object unityObject && unityObject == null) return false; // objet détruit
            if (PlantPlayerSettings.HapticGain <= 0) return false; // vibrations coupées dans le menu

            var hand = actor.transform;
            if (hand == null || !hand.gameObject.activeInHierarchy) return false;

            var side = FindSide(actor, hand);
            if (side != InteractorHandedness.Left && side != InteractorHandedness.Right) return false;

            float now = Time.unscaledTime;
            bool left = side == InteractorHandedness.Left;
            if (now < (left ? nextLeft : nextRight)) return false;

            amplitude = Mathf.Clamp01(amplitude);
            duration = Mathf.Clamp(duration, .005f, .08f);

            bool sent;
            var player = hand.GetComponentInParent<HapticImpulsePlayer>(true);
            if (player != null)
            {
                // Le lecteur de vibrations du rig : on lui applique le réglage du menu.
                if (PlantPlayerSettings.Current != null) PlantPlayerSettings.Current.ApplyHapticPlayer(player);
                sent = player.isActiveAndEnabled && player.SendHapticImpulse(amplitude, duration);
            }
            else
            {
                var controller = left ? HapticsUtility.Controller.Left : HapticsUtility.Controller.Right;
                sent = HapticsUtility.SendHapticImpulse(amplitude * PlantPlayerSettings.HapticGain, duration, controller);
            }

            if (sent)
            {
                if (left) nextLeft = now + .035f;
                else nextRight = now + .035f;
            }
            return sent;
        }

        // Gauche ou droite ? Si la main fait partie d'une main suivie (pas d'une manette), on répond « aucune »,
        // pour ne jamais faire vibrer une manette posée sur la table.
        static InteractorHandedness FindSide(IXRInteractor actor, Transform hand)
        {
            var modality = hand.GetComponentInParent<XRInputModalityManager>(true);
            if (modality == null) return actor.handedness;

            var leftController = modality.leftController;
            var rightController = modality.rightController;
            if (leftController != null && leftController.activeInHierarchy && hand.IsChildOf(leftController.transform))
                return InteractorHandedness.Left;
            if (rightController != null && rightController.activeInHierarchy && hand.IsChildOf(rightController.transform))
                return InteractorHandedness.Right;
            return InteractorHandedness.None;
        }
    }
}
