using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    /// <summary>Bouton tactile du classeur ou de la tablette : page précédente / suivante, ou onglet d'une fiche.</summary>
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
        public RepairTablet tablet;
        public int direction;
        [Tooltip("Tablette : fiche ouverte directement par cet onglet (-1 = flèche, utilise direction).")]
        public int page=-1;
        float last=-1;
        public void Press()
        {
            if(Time.unscaledTime-last<.25f)return;last=Time.unscaledTime;
            if(tablet!=null)
            {
                int before=tablet.Page;
                if(page>=0)tablet.ShowPage(page);else tablet.Flip(direction);
                PlantVisualFeedback.Report(transform,tablet.Page!=before?PlantFeedbackResult.Accepted:PlantFeedbackResult.Unavailable);
                PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Page,transform,.6f);
                return;
            }
            if(book!=null){int before=book.Page;book.Flip(direction);PlantVisualFeedback.Report(transform,book.Page!=before?PlantFeedbackResult.Accepted:PlantFeedbackResult.Unavailable);PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Page,transform,.8f);}
        }
    }
}
