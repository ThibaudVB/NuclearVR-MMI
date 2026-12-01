using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// CURSEUR DE DÉBIT (à côté de la vanne).
    /// Le joueur attrape la poignée et la fait glisser d'avant en arrière sur 13 cm.
    /// La valeur (0..1) part vers RepairMapSystems, qui la transmet au jeu (5 crans).
    /// Il ne fait pas partie du réglage à respecter : c'est surtout pour l'ambiance.
    /// </summary>
    public sealed class RepairFlowSlider : XRBaseInteractable
    {
        public RepairMapSystems systems;
        [Tooltip("La poignée qui glisse.")]
        public Transform grip;

        const float HalfTravel = .065f; // la poignée va de -6,5 cm à +6,5 cm
        const float RestValue = .65f;   // position de la poignée dans le modèle 3D

        IXRSelectInteractor hand;
        Vector3 gripRestPosition;
        float grabOffset;
        PlantMechanicalFeel mechanical;
        PlantControlDetents audioDetents;

        public float Value => systems == null ? RestValue : systems.Cooling;

        void Start()
        {
            gripRestPosition = grip.localPosition;
            mechanical = GetComponent<PlantMechanicalFeel>();
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject;
            // On garde l'écart entre la main et la poignée, pour que la poignée ne « saute » pas dans la main.
            grabOffset = HandPosition() - Mathf.Lerp(-HalfTravel, HalfTravel, Value);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            hand = null;
            base.OnSelectExited(args);
        }

        float HandPosition() => transform.InverseTransformPoint(hand.GetAttachTransform(this).position).z;

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic && hand != null)
                SetValue(Mathf.InverseLerp(-HalfTravel, HalfTravel, HandPosition() - grabOffset));
        }

        public void SetValue(float value)
        {
            float before = Value;
            if (mechanical != null) value = mechanical.FilterInput(value);
            if (systems != null) systems.SetCooling(value);
            if (mechanical != null) mechanical.Observe(Value);
            else audioDetents.Tick(transform, before, Value);
        }

        // La poignée suit la valeur du jeu.
        void Update()
        {
            if (grip == null) return;
            float shift = Mathf.Lerp(-HalfTravel, HalfTravel, Value) - Mathf.Lerp(-HalfTravel, HalfTravel, RestValue);
            grip.localPosition = gripRestPosition + Vector3.forward * shift;
        }
    }
}
