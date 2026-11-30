using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public sealed class RepairFuse : MonoBehaviour
    {
        public int color;
        public RepairGameController game;
        internal JournalFuseRack JournalRack { get; set; }
        Vector3 home;Quaternion orientation;
        Rigidbody body;XRGrabInteractable grab;PlantPhysicalProp physical;
        void Awake(){physical=GetComponent<PlantPhysicalProp>();home=transform.localPosition;orientation=transform.localRotation;body=GetComponent<Rigidbody>();grab=GetComponent<XRGrabInteractable>();}
        public void ResetToTray()
        {
            if(!Application.isPlaying||grab==null||grab.isSelected)return;
            if(physical!=null){physical.ReturnToSupport();return;}
            transform.localPosition=home;transform.localRotation=orientation;
            if(body!=null&&!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
        }
        void OnEnable(){if(grab!=null){grab.selectEntered.AddListener(Pickup);grab.selectExited.AddListener(Release);}}
        void OnDisable(){if(grab!=null){grab.selectEntered.RemoveListener(Pickup);grab.selectExited.RemoveListener(Release);}}
        void Release(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs args){if(!grab.isSelected)JournalRack?.Released(this);}
        void Pickup(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args){if(args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)return;PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Pickup,transform,.7f);}
        void Update(){if(physical!=null)return;if(grab!=null&&game!=null&&!grab.isSelected&&transform.position.y<game.transform.position.y+.4f)ResetToTray();}
    }
}
