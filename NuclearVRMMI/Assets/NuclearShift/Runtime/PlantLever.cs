using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    public sealed class PlantLever : XRBaseInteractable
    {
        public PlantGameController game;
        public PlantControl control;
        public Transform handle;
        public TMP_Text readout;
        IXRSelectInteractor hand;
        float previousHandAngle, drivenAngle;
        PlantControlDetents audioDetents;
        PlantMechanicalFeel mechanical;
        public float Value => game == null ? 0 : game.repairs != null && game.repairs.enabled ? game.repairs.Round.LeverValue : (float)(control == PlantControl.Power ? game.Simulation.PowerSetpoint : control == PlantControl.Cooling ? game.Simulation.CoolingSetpoint : game.Simulation.TurbineSetpoint);
        protected override void OnEnable() { base.OnEnable(); mechanical=GetComponent<PlantMechanicalFeel>(); if (game != null) game.StateChanged += Refresh; Refresh(); }
        protected override void OnDisable() { if (game != null) game.StateChanged -= Refresh; hand = null; base.OnDisable(); }
        void Start() { Refresh(); }
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject;
            if (Repairs != null) Repairs.Round.LeverHeld = true;
            previousHandAngle = HandAngle();
            drivenAngle = Mathf.Lerp(-40, 40, Value);
        }
        protected override void OnSelectExited(SelectExitEventArgs args) { hand = null; if (Repairs != null) Repairs.Round.LeverHeld = false; base.OnSelectExited(args); }
        RepairGameController Repairs => game != null && game.repairs != null && game.repairs.enabled ? game.repairs : null;
        float HandAngle()
        {
            Vector3 p = transform.InverseTransformPoint(hand.GetAttachTransform(this).position);
            return Mathf.Atan2(p.z, p.y) * Mathf.Rad2Deg;
        }
        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic && hand != null)
            {
                Vector3 p = transform.InverseTransformPoint(hand.GetAttachTransform(this).position);
                if (new Vector2(p.y,p.z).sqrMagnitude < .0025f) return;
                float angle = HandAngle();
                drivenAngle = Mathf.Clamp(drivenAngle + Mathf.DeltaAngle(previousHandAngle, angle), -40, 40);
                previousHandAngle = angle;
                SetValue(Mathf.InverseLerp(-40, 40, drivenAngle));
            }
        }
        public void SetValue(float value) { float before=Value;if(mechanical!=null)value=mechanical.FilterInput(value);if (game != null) game.SetControl(control, Mathf.Clamp01(value)); if(mechanical!=null)mechanical.Observe(Value);else audioDetents.Tick(transform,before,Value);Refresh(); }
        void Refresh()
        {
            if (handle != null) handle.localRotation = Quaternion.Euler(Mathf.Lerp(-40, 40, Value), 0, 0);
            if (readout != null) readout.text = Mathf.RoundToInt(Value * 100) + " %";
        }
    }
}
