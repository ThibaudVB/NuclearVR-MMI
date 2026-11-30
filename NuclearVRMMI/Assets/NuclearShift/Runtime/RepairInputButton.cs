using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairInputButton : MonoBehaviour
    {
        // Interaction VR gérée par le composant Unity XRSimpleInteractable du même objet.
        XRSimpleInteractable m_Interactable;
        public XRSimpleInteractable Interactable=>m_Interactable!=null?m_Interactable:m_Interactable=GetComponent<XRSimpleInteractable>();
        public List<Collider> colliders=>Interactable.colliders;
        public bool isSelected=>Interactable!=null&&Interactable.isSelected;
        public bool isHovered=>Interactable!=null&&Interactable.isHovered;
        void OnEnable(){if(Interactable!=null)Interactable.selectEntered.AddListener(OnSelectEntered);}
        void OnDisable(){if(m_Interactable!=null)m_Interactable.selectEntered.RemoveListener(OnSelectEntered);}
        void OnSelectEntered(SelectEnterEventArgs args)
        {
            var mechanical=GetComponent<PlantMechanicalSwitch>();
            if(mechanical!=null&&mechanical.UsesPhysicalInput(args.interactorObject))return;
            Press();
        }
        public RepairGameController game;
        public RepairTask task;
        public int index;
        public Transform cap;
        public AudioClip click;
        float last=-10,release;
        PlantButtonStroke stroke;
        Vector3 rest;
        void Start(){stroke=GetComponent<PlantButtonStroke>();if(cap!=null)rest=cap.localPosition;}
        public void Press()
        {
            if(game==null||Time.unscaledTime-last<.3f)return;
            if(task==RepairTask.Procedure && index==3)return;
            last=Time.unscaledTime;release=last+.18f;
            // No validation: the instrument simply takes the new state; the round decides if it matches the tablet.
            if(task==RepairTask.Procedure)game.Round.TogglePump(index);
            if(task==RepairTask.Sensors)game.Round.SelectSensor(index);
            if(task==RepairTask.Fuse)game.InsertDesktopFuse();
            if(stroke!=null)stroke.Pulse();else if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;
            if(click!=null)PlantFeedbackAudio.Custom(click,transform,.8f);
            else PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click,transform);
            PlantVisualFeedback.Report(transform,game.Round.Running?PlantFeedbackResult.Accepted:PlantFeedbackResult.Unavailable);
            game.Refresh();
        }
        // Sensor buttons are an exclusive choice: the lit one is the current reference.
        Renderer litCap;MaterialPropertyBlock block;
        void LateUpdate()
        {
            if(task!=RepairTask.Sensors||game==null||cap==null)return;
            if(litCap==null)litCap=cap.GetComponent<Renderer>();if(litCap==null)return;
            if(block==null)block=new MaterialPropertyBlock();
            bool lit=game.Round.SensorRef==index;var c=lit?new Color(1,.78f,.25f):new Color(.12f,.1f,.06f);
            litCap.GetPropertyBlock(block);block.SetColor("_BaseColor",c);block.SetColor("_EmissionColor",lit?c*1.6f:Color.black);litCap.SetPropertyBlock(block);
        }
        void Update(){if(stroke!=null)return;if(cap!=null){var target=rest-((isSelected||Time.unscaledTime<=release)?Vector3.up*.006f:Vector3.zero);cap.localPosition=Vector3.MoveTowards(cap.localPosition,target,Time.unscaledDeltaTime*.072f);}}
    }
}
