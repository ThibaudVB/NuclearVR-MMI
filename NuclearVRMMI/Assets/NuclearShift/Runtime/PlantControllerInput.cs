using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// Manettes Meta : la gâchette sélectionne (au lieu de la poignée) et le rayon peut manipuler
    /// les outils à distance tant que le repère de sélection est dessus. Les mains restent au toucher / pincer.
    /// </summary>
    public static class PlantControllerInput
    {
        /// <summary>Vrai si l'interacteur appartient à une manette (pas à une main suivie).</summary>
        public static bool IsController(IXRInteractor actor)
        {
            if (actor == null || (actor is Object unityActor && unityActor == null)) return false;
            var t = actor.transform;
            if (t == null) return false;
            var modality = t.GetComponentInParent<XRInputModalityManager>(true);
            if (modality == null) return false;
            return modality.leftController != null && t.IsChildOf(modality.leftController.transform) ||
                   modality.rightController != null && t.IsChildOf(modality.rightController.transform);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void UseTriggerToSelect()
        {
            // Inclut les manettes encore inactives : le gestionnaire de modalité les active plus tard.
            foreach (var interactor in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!IsController(interactor)) continue;
                XRInputButtonReader select = interactor.selectInput, trigger = interactor.activateInput;
                if (select == null || trigger == null) continue;
                if (select.inputSourceMode != XRInputButtonReader.InputSourceMode.InputActionReference ||
                    trigger.inputSourceMode != XRInputButtonReader.InputSourceMode.InputActionReference) continue;
                if (trigger.inputActionReferencePerformed == null) continue;
                select.inputActionReferencePerformed = trigger.inputActionReferencePerformed;
                select.inputActionReferenceValue = trigger.inputActionReferenceValue;
            }
        }
    }
}
