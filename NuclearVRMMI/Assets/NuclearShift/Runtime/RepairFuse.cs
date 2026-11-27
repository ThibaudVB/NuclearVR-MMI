using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public sealed class RepairFuse : MonoBehaviour
    {
        public int color;
        public RepairGameController game;
        Vector3 home;Quaternion orientation;
        Rigidbody body;XRGrabInteractable grab;
        void Awake(){home=transform.localPosition;orientation=transform.localRotation;body=GetComponent<Rigidbody>();grab=GetComponent<XRGrabInteractable>();}
        public void ResetToTray()
        {
            if(!Application.isPlaying||grab==null||grab.isSelected)return;
            transform.localPosition=home;transform.localRotation=orientation;
            if(body!=null&&!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
        }
        void Update(){if(grab!=null&&game!=null&&!grab.isSelected&&transform.position.y<game.transform.position.y+.4f)ResetToTray();}
    }
}
