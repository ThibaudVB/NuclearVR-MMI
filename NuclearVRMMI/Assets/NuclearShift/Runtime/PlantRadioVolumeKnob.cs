using Unity.VRTemplate;
using UnityEngine;

namespace NuclearShift
{
    [RequireComponent(typeof(XRKnob))]
    public sealed class PlantRadioVolumeKnob : MonoBehaviour
    {
        public RadioPlayer radio;
        public Transform handle;
        XRKnob knob;
        PlantMechanicalFeel mechanical;
        bool applying;
        public float Value => radio!=null?radio.Volume:0;
        void Awake()
        {
            knob=GetComponent<XRKnob>();mechanical=GetComponent<PlantMechanicalFeel>();
            knob.handle=handle;knob.minAngle=-135;knob.maxAngle=135;knob.clampedMotion=true;knob.positionTrackedRadius=.012f;
            knob.value=Value;
        }
        void OnEnable(){if(knob!=null)knob.onValueChange.AddListener(Change);}
        void OnDisable(){if(knob!=null)knob.onValueChange.RemoveListener(Change);}
        void Change(float value)
        {
            if(applying||!knob.isSelected||radio==null)return;
            float target=mechanical!=null?mechanical.FilterInput(value):value;radio.SetVolume(target);
            if(mechanical!=null)mechanical.Observe(Value);
            if(Mathf.Abs(knob.value-Value)>.00001f){applying=true;knob.value=Value;applying=false;}
        }
        void Update(){if(!knob.isSelected&&Mathf.Abs(knob.value-Value)>.00001f)knob.value=Value;}
    }
}
