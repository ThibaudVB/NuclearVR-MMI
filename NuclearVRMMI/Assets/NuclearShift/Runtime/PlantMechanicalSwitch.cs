using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    // Mounted toggle: one action per gesture, then settles onto the state accepted by the existing game.
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMechanicalSwitch : MonoBehaviour
    {
        public Transform handle;
        public Vector3 rotationAxis = Vector3.right;
        public float offAngle=35,onAngle=-35;
        public bool useWristRotation;
        [Range(.2f,.9f)] public float engageTravel=.65f;
        [Range(0,1)] public float hapticGain=.7f;
        XRSimpleInteractable interaction;
        RepairInputButton input;
        RepairAuxButton auxiliary;
        IXRSelectInteractor hand;
        Quaternion baseRotation;
        Vector3 initialVector;
        float angle,preview,gestureAngle;
        bool initialOn, fired;
        bool useUpDirection;
        public bool IsOn
        {
            get
            {
                if(input!=null && input.game!=null)
                {
                    var r=input.game.Round;int i=input.index,step=i==0?1:i==2?2:3;
                    return r.JournalMode||input.game.backupProcedure?r.IsPumpOn(i):r.Task==RepairTask.Procedure&&r.Step>=step;
                }
                if(auxiliary!=null&&auxiliary.systems!=null)
                {
                    int key=auxiliary.action==RepairAuxAction.KeyOne?0:1;
                    var round=auxiliary.systems.game?.Round;
                    return round!=null&&round.JournalMode?round.KeyFlat(key):auxiliary.systems.KeyTurned[key];
                }
                return false;
            }
        }
        void Awake()
        {
            interaction=GetComponent<XRSimpleInteractable>();input=GetComponent<RepairInputButton>();auxiliary=GetComponent<RepairAuxButton>();
            // Current pump/key poses are already driven to an endpoint by the controller at scene startup.
            baseRotation=Quaternion.identity;angle=preview=IsOn?onAngle:offAngle;
        }
        void OnEnable(){interaction.selectEntered.AddListener(Begin);interaction.selectExited.AddListener(End);}
        void OnDisable(){interaction.selectEntered.RemoveListener(Begin);interaction.selectExited.RemoveListener(End);hand=null;if(handle!=null)handle.localRotation=baseRotation*Quaternion.AngleAxis(IsOn?onAngle:offAngle,rotationAxis);}
        public bool UsesPhysicalInput(IXRSelectInteractor actor)
        {
            if(!isActiveAndEnabled || actor is XRPokeInteractor || actor is XRRayInteractor)return false;
            // Manette : le geste marche aussi à distance, en suivant le point visé par le rayon.
            return !(actor is NearFarInteractor nearFar) || nearFar.selectionRegion.Value!=NearFarInteractor.Region.Far || PlantControllerInput.IsController(actor);
        }
        Vector3 HandVector()
        {
            if(useWristRotation)
            {
                Quaternion local=Quaternion.Inverse(transform.rotation)*hand.GetAttachTransform(interaction).rotation;
                return Vector3.ProjectOnPlane(local*(useUpDirection?Vector3.up:Vector3.forward),rotationAxis.normalized);
            }
            Vector3 vector=transform.InverseTransformPoint(hand.GetAttachTransform(interaction).position)-transform.InverseTransformPoint(handle.position);
            return Vector3.ProjectOnPlane(vector,rotationAxis.normalized);
        }
        void Begin(SelectEnterEventArgs args)
        {
            if(!UsesPhysicalInput(args.interactorObject)||handle==null)return;
            hand=args.interactorObject;initialOn=IsOn;gestureAngle=initialOn?onAngle:offAngle;preview=gestureAngle;fired=false;
            useUpDirection=false;if(useWristRotation&&HandVector().sqrMagnitude<.01f)useUpDirection=true;
            initialVector=HandVector();
        }
        void End(SelectExitEventArgs args){if(hand==args.interactorObject)hand=null;}
        void LateUpdate()
        {
            if(handle==null)return;
            float target=IsOn?onAngle:offAngle;
            if(hand!=null&&!fired)
            {
                Vector3 vector=HandVector();
                if(initialVector.sqrMagnitude>.0001f&&vector.sqrMagnitude>.0001f)
                {
                    float displacement=Vector3.SignedAngle(initialVector,vector,rotationAxis);
                    preview=Mathf.Clamp(gestureAngle+displacement,Mathf.Min(offAngle,onAngle),Mathf.Max(offAngle,onAngle));
                    float destination=initialOn?offAngle:onAngle;
                    float progress=Mathf.InverseLerp(gestureAngle,destination,preview);
                    if(progress>=engageTravel)
                    {
                        fired=true;bool before=IsOn;
                        if(input!=null)input.Press();else if(auxiliary!=null)auxiliary.Press();
                        PlantMechanicalHaptics.Pulse(hand,hapticGain*(IsOn!=before?.48f:.22f),.035f);
                        target=IsOn?onAngle:offAngle;
                    }
                    else target=preview;
                }
            }
            angle=Mathf.MoveTowards(angle,target,Time.unscaledDeltaTime*(fired||hand==null?600:420));
            handle.localRotation=baseRotation*Quaternion.AngleAxis(angle,rotationAxis);
        }
    }
}
