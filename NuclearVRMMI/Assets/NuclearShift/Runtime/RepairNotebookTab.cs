using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairNotebookTab : MonoBehaviour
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
        public RepairNotebook book;
        public int direction;
        float last=-1;
        public void Press(){if(Time.unscaledTime-last<.25f)return;last=Time.unscaledTime;if(book!=null){int before=book.Page;book.Flip(direction);PlantVisualFeedback.Report(transform,book.Page!=before?PlantFeedbackResult.Accepted:PlantFeedbackResult.Unavailable);PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Page,transform,.8f);}}
    }
}
