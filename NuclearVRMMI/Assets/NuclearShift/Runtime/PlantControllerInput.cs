using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// MANETTES META QUEST : on attrape avec la GÂCHETTE (index) au lieu du bouton de poignée.
    /// Au lancement de la scène, on remplace l'entrée « sélection » de chaque manette
    /// par l'entrée de la gâchette. Les mains suivies, elles, gardent le toucher / pincer.
    /// </summary>
    public static class PlantControllerInput
    {
        /// <summary>Vrai si l'interacteur appartient à une manette (et pas à une main suivie).</summary>
        public static bool IsController(IXRInteractor actor)
        {
            if (actor == null) return false;
            if (actor is Object unityObject && unityObject == null) return false; // objet détruit

            var hand = actor.transform;
            if (hand == null) return false;

            var modality = hand.GetComponentInParent<XRInputModalityManager>(true);
            if (modality == null) return false;

            bool inLeft = modality.leftController != null && hand.IsChildOf(modality.leftController.transform);
            bool inRight = modality.rightController != null && hand.IsChildOf(modality.rightController.transform);
            return inLeft || inRight;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void UseTriggerToSelect()
        {
            // On inclut les manettes encore cachées : elles s'activent plus tard.
            var all = Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var interactor in all)
            {
                if (!IsController(interactor)) continue;

                var select = interactor.selectInput;
                var trigger = interactor.activateInput;
                if (select == null || trigger == null) continue;

                var fromAction = XRInputButtonReader.InputSourceMode.InputActionReference;
                if (select.inputSourceMode != fromAction || trigger.inputSourceMode != fromAction) continue;
                if (trigger.inputActionReferencePerformed == null) continue;

                select.inputActionReferencePerformed = trigger.inputActionReferencePerformed;
                select.inputActionReferenceValue = trigger.inputActionReferenceValue;
            }
        }
    }
}
