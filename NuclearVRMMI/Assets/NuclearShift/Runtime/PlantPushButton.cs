using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantPushButton : MonoBehaviour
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
        public PlantGameController game;
        public PlantAction action;
        public Transform cap;
        public AudioClip clickSound;
        public float travel=.018f;
        Vector3 rest;
        float releaseAt, lastPress = -10;
        void Start() { if (cap != null) rest = cap.localPosition; }
        public void Press()
        {
            if (Time.unscaledTime - lastPress < .3f || game == null) return;
            lastPress = Time.unscaledTime;
            bool accepted = game.Execute(action);
            releaseAt = Time.unscaledTime + .18f;
            if (cap != null) cap.localPosition = rest - Vector3.up * travel;
            if (accepted && clickSound != null) AudioSource.PlayClipAtPoint(clickSound, transform.position, .4f);
        }
        void Update()
        {
            bool latched = action == PlantAction.Scram && game != null && game.Simulation.Scrammed;
            if (cap != null && Time.unscaledTime >= releaseAt && !isSelected)
                cap.localPosition = rest - (latched ? Vector3.up * travel : Vector3.zero);
        }
    }
}
