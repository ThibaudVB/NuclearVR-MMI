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
        void OnSelectEntered(SelectEnterEventArgs args)=>Press();
        public RepairGameController game;
        public RepairTask task;
        public int index;
        public Transform cap;
        public AudioClip click;
        float last=-10,release;
        Vector3 rest;
        void Start(){if(cap!=null)rest=cap.localPosition;}
        public void Press()
        {
            if(game==null||Time.unscaledTime-last<.3f)return;
            last=Time.unscaledTime;release=last+.18f;
            if(task==RepairTask.Procedure)game.Round.PressSwitch(index);
            if(task==RepairTask.Sensors)game.Round.SelectSensor(index);
            if(task==RepairTask.Fuse)game.InsertDesktopFuse();
            if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;
            if(click!=null)AudioSource.PlayClipAtPoint(click,transform.position,.25f);
            game.Refresh();
        }
        void Update(){if(cap!=null&&Time.unscaledTime>release)cap.localPosition=rest;}
    }
}
