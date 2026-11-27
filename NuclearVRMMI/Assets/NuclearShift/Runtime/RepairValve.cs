using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace NuclearShift
{
    public sealed class RepairValve : XRBaseInteractable
    {
        public RepairGameController game;
        public Transform wheel;
        IXRSelectInteractor hand;
        float lastAngle,rotation; public Vector3 gripCenter; public float degreesPerRange=240f; bool validAngle;
        public float Value=>game==null?.15f:game.Round.ValveValue;
        float HandAngle(){var p=transform.InverseTransformPoint(hand.GetAttachTransform(this).position)-gripCenter;validAngle=new Vector2(p.x,p.z).sqrMagnitude>.0025f;return Mathf.Atan2(p.z,p.x)*Mathf.Rad2Deg;}
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);hand=args.interactorObject;lastAngle=HandAngle();}
        protected override void OnSelectExited(SelectExitEventArgs args){hand=null;base.OnSelectExited(args);}
        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if(phase==XRInteractionUpdateOrder.UpdatePhase.Dynamic&&hand!=null){float angle=HandAngle();if(validAngle)SetValue(Value+Mathf.Clamp(Mathf.DeltaAngle(lastAngle,angle),-25,25)/degreesPerRange);lastAngle=angle;}
        }
        public void SetValue(float value){if(game!=null)game.Round.SetValve(value);}
        // Same scale and direction as the hand: HandAngle grows from +X toward +Z, a positive Unity Y rotation goes the other way.
        void Update(){rotation=-Value*degreesPerRange;if(wheel!=null)wheel.localRotation=Quaternion.Euler(0,rotation,0);}
    }
}

