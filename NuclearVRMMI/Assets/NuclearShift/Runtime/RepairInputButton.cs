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
            bool relevant=game.Round.Playable&&game.Round.Task==task;
            int step=game.Round.Step,score=game.Round.Score;
            if(task==RepairTask.Procedure)game.Round.PressSwitch(index);
            if(task==RepairTask.Sensors)game.Round.SelectSensor(index);
            if(task==RepairTask.Fuse)game.InsertDesktopFuse();
            if(stroke!=null)stroke.Pulse();else if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;
            if(click!=null)PlantFeedbackAudio.Custom(click,transform,.8f);
            else PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click,transform);
            if(!game.Round.JournalMode && relevant&&game.Round.Score==score)
                PlantFeedbackAudio.Play(game.Round.Step>step?PlantFeedbackAudio.Cue.Confirm:PlantFeedbackAudio.Cue.Reject,transform,.7f);
            if(!game.Round.JournalMode) PlantVisualFeedback.Report(transform,!relevant?PlantFeedbackResult.Unavailable:game.Round.Score>score||game.Round.Step>step?PlantFeedbackResult.Accepted:PlantFeedbackResult.Rejected);
            game.Refresh();
        }
        void Update(){if(stroke!=null)return;if(cap!=null){var target=rest-((isSelected||Time.unscaledTime<=release)?Vector3.up*.006f:Vector3.zero);cap.localPosition=Vector3.MoveTowards(cap.localPosition,target,Time.unscaledDeltaTime*.072f);}}
    }
}
