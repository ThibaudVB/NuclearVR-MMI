using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace NuclearShift
{
    public sealed class RepairFlowSlider : XRBaseInteractable
    {
        public RepairMapSystems systems;
        public Transform grip;
        IXRSelectInteractor hand;
        Vector3 rest;
        float offset;
        PlantControlDetents audioDetents;
        PlantMechanicalFeel mechanical;
        public float Value=>systems==null?.65f:systems.Cooling;
        void Start(){rest=grip.localPosition;mechanical=GetComponent<PlantMechanicalFeel>();}
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);hand=args.interactorObject;offset=transform.InverseTransformPoint(hand.GetAttachTransform(this).position).z-Mathf.Lerp(-.065f,.065f,Value);}
        protected override void OnSelectExited(SelectExitEventArgs args){hand=null;base.OnSelectExited(args);}
        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase){base.ProcessInteractable(phase);if(phase==XRInteractionUpdateOrder.UpdatePhase.Dynamic&&hand!=null)SetValue(Mathf.InverseLerp(-.065f,.065f,transform.InverseTransformPoint(hand.GetAttachTransform(this).position).z-offset));}
        public void SetValue(float value){float before=Value;if(mechanical!=null)value=mechanical.FilterInput(value);if(systems!=null)systems.SetCooling(value);if(mechanical!=null)mechanical.Observe(Value);else audioDetents.Tick(transform,before,Value);}
        void Update(){if(grip!=null)grip.localPosition=rest+Vector3.forward*(Mathf.Lerp(-.065f,.065f,Value)-Mathf.Lerp(-.065f,.065f,.65f));}
    }
}
