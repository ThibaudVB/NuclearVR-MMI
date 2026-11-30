using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public sealed class RepairPhoneReceiver : MonoBehaviour
    {
        public RepairMapSystems systems;
        Vector3 home;Quaternion orientation;XRGrabInteractable grab;float released=-1;AudioClip ring;PlantPhysicalProp physical;
        void Awake()
        {
            physical=GetComponent<PlantPhysicalProp>();home=transform.localPosition;orientation=transform.localRotation;grab=GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(Pickup);grab.selectExited.AddListener(Release);
            const int rate=22050;var samples=new float[rate*2];
            for(int i=0;i<samples.Length;i++){float t=(float)i/rate;float pulse=t%1;float envelope=pulse<.38f?Mathf.Sin(Mathf.PI*pulse/.38f):0;samples[i]=envelope*(Mathf.Sin(2*Mathf.PI*440*t)+Mathf.Sin(2*Mathf.PI*480*t))*.10f;}
            ring=AudioClip.Create("DirectionTelephoneRing",samples.Length,1,rate,false);ring.SetData(samples,0);systems.phoneRing.clip=ring;
        }
        void Pickup(SelectEnterEventArgs args){released=-1;bool answered=systems.phoneRing!=null&&systems.phoneRing.isPlaying;systems.AnswerPhone();if(answered)PlantVisualFeedback.Report(transform,PlantFeedbackResult.Accepted);PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Pickup,transform);}
        void Release(SelectExitEventArgs args){released=Time.time;}
        void Update(){if(physical!=null)return;if(released>=0&&Time.time-released>1&&!grab.isSelected){transform.localPosition=home;transform.localRotation=orientation;released=-1;PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Return,transform);}}
        void OnDestroy(){if(grab!=null){grab.selectEntered.RemoveListener(Pickup);grab.selectExited.RemoveListener(Release);}if(ring!=null)Destroy(ring);}
    }
}
