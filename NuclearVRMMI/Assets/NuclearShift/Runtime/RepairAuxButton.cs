using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public enum RepairAuxAction { KeyOne = 1, KeyTwo = 2, Phone = 3 }
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairAuxButton : MonoBehaviour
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
        public RepairMapSystems systems;
        public RepairAuxAction action;
        [Tooltip("Partie du bouton qui s'enfonce quand on appuie (optionnel).")]
        public Transform cap;
        float last=-10,release;
        PlantButtonStroke stroke;
        Vector3 rest;
        void Start(){stroke=GetComponent<PlantButtonStroke>();if(cap!=null)rest=cap.localPosition;}
        void Update(){if(stroke!=null)return;if(cap!=null){var target=rest-((isSelected||Time.unscaledTime<=release)?Vector3.up*.006f:Vector3.zero);cap.localPosition=Vector3.MoveTowards(cap.localPosition,target,Time.unscaledDeltaTime*.072f);}}
        bool ReadKey(int key)
        {
            var round = systems.game?.Round;
            return round != null && round.JournalMode ? round.KeyFlat(key) : systems.KeyTurned[key];
        }

        public void Press()
        {
            if(systems==null||Time.unscaledTime-last<.4f)return;
            bool scramBefore=systems.game!=null&&systems.game.Round.ScramUsed;
            bool keyBefore=ReadKey(action==RepairAuxAction.KeyOne?0:1);
            bool phoneBefore=systems.phoneRing!=null&&systems.phoneRing.isPlaying;
            last=Time.unscaledTime;release=last+.18f;
            PlantFeedbackAudio.Play(action==RepairAuxAction.KeyOne||action==RepairAuxAction.KeyTwo?PlantFeedbackAudio.Cue.Switch:PlantFeedbackAudio.Cue.Click,transform);
            if(stroke!=null)stroke.Pulse();else if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;
            switch(action)
            {
                case RepairAuxAction.KeyOne:systems.TurnKey(0);break;
                case RepairAuxAction.KeyTwo:systems.TurnKey(1);break;
                case RepairAuxAction.Phone:systems.AnswerPhone();break;
            }
            bool changed=action switch
            {
                RepairAuxAction.Phone => phoneBefore,
                RepairAuxAction.KeyOne => ReadKey(0) != keyBefore,
                RepairAuxAction.KeyTwo => ReadKey(1) != keyBefore,
                _ => false
            };
            changed |= systems.game != null && systems.game.Round.ScramUsed != scramBefore;
            PlantVisualFeedback.Report(transform,changed?PlantFeedbackResult.Accepted:PlantFeedbackResult.Unavailable);
        }
    }
}
