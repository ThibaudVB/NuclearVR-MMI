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
        float grabOffset;
        public float Value => game == null ? 0 : game.repairs != null && game.repairs.enabled ? game.repairs.Round.LeverValue : (float)(control == PlantControl.Power ? game.Simulation.PowerSetpoint : control == PlantControl.Cooling ? game.Simulation.CoolingSetpoint : game.Simulation.TurbineSetpoint);
        protected override void OnEnable() { base.OnEnable(); if (game != null) game.StateChanged += Refresh; Refresh(); }
        protected override void OnDisable() { if (game != null) game.StateChanged -= Refresh; hand = null; base.OnDisable(); }
        void Start() { Refresh(); }
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject;
            grabOffset = HandAngle() - Mathf.Lerp(-40, 40, Value);
        }
        protected override void OnSelectExited(SelectExitEventArgs args) { hand = null; base.OnSelectExited(args); }
        float HandAngle()
        {
            Vector3 p = transform.InverseTransformPoint(hand.GetAttachTransform(this).position);
            return Mathf.Atan2(p.z, p.y) * Mathf.Rad2Deg;
        }
        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic && hand != null)
                SetValue(Mathf.InverseLerp(-40, 40, Mathf.DeltaAngle(0, HandAngle() - grabOffset)));
        }
        public void SetValue(float value) { if (game != null) game.SetControl(control, Mathf.Clamp01(value)); Refresh(); }
        void Refresh()
        {
            if (handle != null) handle.localRotation = Quaternion.Euler(Mathf.Lerp(-40, 40, Value), 0, 0);
            if (readout != null) readout.text = Mathf.RoundToInt(Value * 100) + " %";
        }
    }
}
