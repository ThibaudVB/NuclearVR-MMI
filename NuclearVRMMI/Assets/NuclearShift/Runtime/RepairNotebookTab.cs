using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// ZONE TACTILE DE LA TABLETTE : une flèche (fiche précédente / suivante) ou un onglet (ouvre une fiche).
    /// Le joueur la touche avec la main ou le rayon : Unity appelle Press() via le XRSimpleInteractable.
    /// (Le nom « Notebook » vient de l'ancien classeur ; on le garde car la scène y est liée.)
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairNotebookTab : MonoBehaviour
    {
        public RepairTablet tablet;
        [Tooltip("Flèche : -1 = fiche précédente, +1 = fiche suivante.")]
        public int direction;
        [Tooltip("Onglet : numéro de la fiche à ouvrir (0 à 4). -1 = c'est une flèche.")]
        public int page = -1;

        XRSimpleInteractable interactable;
        float lastPress = -1;

        public XRSimpleInteractable Interactable
        {
            get
            {
                if (interactable == null) interactable = GetComponent<XRSimpleInteractable>();
                return interactable;
            }
        }

        public List<Collider> colliders => Interactable.colliders;
        public bool isSelected => Interactable != null && Interactable.isSelected;
        public bool isHovered => Interactable != null && Interactable.isHovered;

        void OnEnable()
        {
            if (Interactable != null) Interactable.selectEntered.AddListener(OnTouched);
        }

        void OnDisable()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnTouched);
        }

        void OnTouched(SelectEnterEventArgs args) => Press();

        public void Press()
        {
            // Un seul appui tous les quarts de seconde (un doigt qui reste posé ne tourne pas 10 pages).
            if (Time.unscaledTime - lastPress < .25f) return;
            lastPress = Time.unscaledTime;
            if (tablet == null) return;

            int pageBefore = tablet.Page;
            if (page >= 0) tablet.ShowPage(page);
            else tablet.Flip(direction);

            bool changed = tablet.Page != pageBefore;
            PlantVisualFeedback.Report(transform, changed ? PlantFeedbackResult.Accepted : PlantFeedbackResult.Unavailable);
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Page, transform, .6f);
        }
    }
}
