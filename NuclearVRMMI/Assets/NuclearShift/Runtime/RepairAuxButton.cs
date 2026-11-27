using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public enum RepairAuxAction { Acknowledge, KeyOne, KeyTwo, Phone }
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
        void OnSelectEntered(SelectEnterEventArgs args)=>Press();
        public RepairMapSystems systems;
        public RepairAuxAction action;
        [Tooltip("Partie du bouton qui s'enfonce quand on appuie (optionnel).")]
        public Transform cap;
        float last=-10,release;
        Vector3 rest;
        void Start(){if(cap!=null)rest=cap.localPosition;}
        void Update(){if(cap!=null&&Time.unscaledTime>release)cap.localPosition=rest;}
        public void Press(){if(systems==null||Time.unscaledTime-last<.4f)return;last=Time.unscaledTime;release=last+.18f;if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;switch(action){case RepairAuxAction.Acknowledge:systems.Acknowledge();break;case RepairAuxAction.KeyOne:systems.TurnKey(0);break;case RepairAuxAction.KeyTwo:systems.TurnKey(1);break;case RepairAuxAction.Phone:systems.AnswerPhone();break;}}
    }
}
