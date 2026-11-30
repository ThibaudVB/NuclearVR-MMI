using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    // Soft capture leaves continuous values between the stops; programmatic/game-driven changes remain untouched.
    public struct PlantDetentMotion
    {
        int captured;
        bool initialized;
        public void Reset() { captured = -1; initialized = true; }
        public float Filter(float raw,int divisions,float capture,float release)
        {
            if (!initialized) Reset();
            raw = Mathf.Clamp01(raw); divisions = Mathf.Max(1,divisions);
            if (captured >= 0)
            {
                float stop = captured/(float)divisions;
                if (Mathf.Abs(raw-stop) <= release) return stop;
                captured = -1;
            }
            int nearest = Mathf.RoundToInt(raw*divisions);
            if (Mathf.Abs(raw-nearest/(float)divisions) <= capture) { captured=nearest; return nearest/(float)divisions; }
            return raw;
        }
    }
    [RequireComponent(typeof(XRBaseInteractable))]
    public sealed class PlantMechanicalFeel : MonoBehaviour
    {
        [Range(4,50)] public int divisions = 20;
        [Range(0,.02f)] public float capture = .0075f;
        [Range(0,.025f)] public float release = .014f;
        [Range(0,1)] public float hapticGain = .7f;
        public bool audibleDetents = true;
        XRBaseInteractable interaction;
        PlantLever lever; RepairValve valve; RepairFlowSlider slider; PlantRadioVolumeKnob volume;
        PlantDetentMotion motion;
        float previous, nextCue;
        int lastStop;
        bool tracking;
        void Awake()
        {
            interaction=GetComponent<XRBaseInteractable>();lever=GetComponent<PlantLever>();valve=GetComponent<RepairValve>();
            slider=GetComponent<RepairFlowSlider>();volume=GetComponent<PlantRadioVolumeKnob>();
        }
        void OnEnable() { interaction.selectEntered.AddListener(Begin); interaction.selectExited.AddListener(End); }
        void OnDisable() { interaction.selectEntered.RemoveListener(Begin); interaction.selectExited.RemoveListener(End); tracking=false; }
        float Current => lever!=null?lever.Value:valve!=null?valve.Value:slider!=null?slider.Value:volume!=null?volume.Value:0;
        void Begin(SelectEnterEventArgs args) { motion.Reset(); previous=Current; lastStop=Mathf.RoundToInt(previous*divisions); tracking=true; nextCue=0; }
        void End(SelectExitEventArgs args) { tracking=false; motion.Reset(); }
        public float FilterInput(float raw)
        {
            if (float.IsNaN(raw)||float.IsInfinity(raw)) return Current;
            return tracking && interaction.isSelected ? motion.Filter(raw,divisions,capture,Mathf.Max(capture,release)) : Mathf.Clamp01(raw);
        }
        public void Observe(float value)
        {
            if (!tracking || !interaction.isSelected || float.IsNaN(value) || float.IsInfinity(value)) return;
            float delta=value-previous;
            if (Mathf.Abs(delta)<.00001f) return;
            if (lastStop>=0 && Mathf.Abs(value-lastStop/(float)divisions)>.55f/divisions) lastStop=-1;
            int before=delta>0?Mathf.FloorToInt(previous*divisions+.0001f):Mathf.CeilToInt(previous*divisions-.0001f);
            int after=delta>0?Mathf.FloorToInt(value*divisions+.0001f):Mathf.CeilToInt(value*divisions-.0001f);
            previous=value;
            if (before==after || after==lastStop) return;
            lastStop=after;
            if (Time.unscaledTime<nextCue) return;
            nextCue=Time.unscaledTime+.045f;
            bool endpoint=value<=.0001f||value>=.9999f;
            if(audibleDetents)PlantFeedbackAudio.Play(endpoint?PlantFeedbackAudio.Cue.Switch:PlantFeedbackAudio.Cue.Detent,transform,endpoint?.7f:.6f);
            if(interaction.interactorsSelecting.Count>0)PlantMechanicalHaptics.Pulse(interaction.interactorsSelecting[0],hapticGain*(endpoint?.42f:.19f),endpoint?.035f:.014f);
        }
    }
}
