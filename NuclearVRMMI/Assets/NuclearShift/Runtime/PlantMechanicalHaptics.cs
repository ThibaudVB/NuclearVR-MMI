using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    public static class PlantMechanicalHaptics
    {
        static float nextLeft, nextRight;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { nextLeft = nextRight = 0; }

        public static bool Pulse(IXRInteractor actor, float amplitude, float duration)
        {
            if (!Application.isPlaying || actor == null || amplitude <= 0 || duration <= 0) return false;
            if(actor is Object unityActor&&unityActor==null)return false;
            float settingsGain=PlantPlayerSettings.HapticGain;
            if(settingsGain<=0)return false;
            var t = actor.transform;
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            var side = actor.handedness;
            var modality = t.GetComponentInParent<XRInputModalityManager>(true);
            if (modality != null)
            {
                // A hand-tracking interaction must never vibrate an idle controller lying nearby.
                if (modality.leftController != null && modality.leftController.activeInHierarchy && t.IsChildOf(modality.leftController.transform))
                    side = InteractorHandedness.Left;
                else if (modality.rightController != null && modality.rightController.activeInHierarchy && t.IsChildOf(modality.rightController.transform))
                    side = InteractorHandedness.Right;
                else return false;
            }
            if (side != InteractorHandedness.Left && side != InteractorHandedness.Right) return false;
            float now = Time.unscaledTime;
            if (now < (side == InteractorHandedness.Left ? nextLeft : nextRight)) return false;
            bool sent;
            var player = t.GetComponentInParent<HapticImpulsePlayer>(true);
            // Respect the existing player's settings, including its mute/disabled state. Do not add components to the rig.
            if (player != null)
            {
                if(PlantPlayerSettings.Current!=null)PlantPlayerSettings.Current.ApplyHapticPlayer(player);
                sent = player.isActiveAndEnabled && player.SendHapticImpulse(Mathf.Clamp01(amplitude), Mathf.Clamp(duration,.005f,.08f));
            }
            else sent = HapticsUtility.SendHapticImpulse(Mathf.Clamp01(amplitude*settingsGain),Mathf.Clamp(duration,.005f,.08f),
                side == InteractorHandedness.Left ? HapticsUtility.Controller.Left : HapticsUtility.Controller.Right);
            if (sent)
            {
                if (side == InteractorHandedness.Left) nextLeft = now + .035f; else nextRight = now + .035f;
            }
            return sent;
        }
    }
}
