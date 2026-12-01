using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// Petite vibration dans la manette quand on appuie sur un bouton.
    /// (Les interrupteurs qu'on bascule physiquement vibrent déjà d'eux-mêmes : on les saute.)
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMechanicalPressFeedback : MonoBehaviour
    {
        [Tooltip("Force de la vibration.")]
        [Range(0, 1)] public float gain = .7f;

        XRSimpleInteractable interaction;
        PlantMechanicalSwitch toggle;
        float nextPulse;

        void Awake()
        {
            interaction = GetComponent<XRSimpleInteractable>();
            toggle = GetComponent<PlantMechanicalSwitch>();
        }

        void OnEnable() => interaction.selectEntered.AddListener(OnPress);

        void OnDisable() => interaction.selectEntered.RemoveListener(OnPress);

        void OnPress(SelectEnterEventArgs args)
        {
            if (toggle != null && toggle.UsesPhysicalInput(args.interactorObject)) return;
            if (Time.unscaledTime < nextPulse) return;
            nextPulse = Time.unscaledTime + .12f;
            PlantMechanicalHaptics.Pulse(args.interactorObject, gain * .36f, .025f);
        }
    }
}
