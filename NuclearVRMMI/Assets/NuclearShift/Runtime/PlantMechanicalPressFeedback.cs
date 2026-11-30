using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMechanicalPressFeedback : MonoBehaviour
    {
        [Range(0,1)] public float gain=.7f;
        XRSimpleInteractable interaction;
        PlantMechanicalSwitch toggle;
        float next;
        void Awake(){interaction=GetComponent<XRSimpleInteractable>();toggle=GetComponent<PlantMechanicalSwitch>();}
        void OnEnable(){interaction.selectEntered.AddListener(Press);}
        void OnDisable(){interaction.selectEntered.RemoveListener(Press);}
        void Press(SelectEnterEventArgs args)
        {
            if(toggle!=null&&toggle.UsesPhysicalInput(args.interactorObject)||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.12f;
            PlantMechanicalHaptics.Pulse(args.interactorObject,gain*.36f,.025f);
        }
    }
}
