using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// GROS BOUTON DU PUPITRE : PRÊT (lance une partie) ou TUTORIEL.
    /// Le joueur appuie avec le doigt ou le rayon : Unity appelle Press() via le XRSimpleInteractable.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantPushButton : MonoBehaviour
    {
        public PlantGameController game;
        public PlantAction action;
        [Tooltip("Partie du bouton qui s'enfonce.")]
        public Transform cap;
        public AudioClip clickSound;
        [Tooltip("De combien le bouton s'enfonce (m).")]
        public float travel = .018f;

        XRSimpleInteractable interactable;
        PlantButtonStroke stroke;
        Vector3 capRestPosition;
        float releaseAt;
        float lastPress = -10;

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

        void Start()
        {
            stroke = GetComponent<PlantButtonStroke>();
            if (cap != null) capRestPosition = cap.localPosition;
        }

        public void Press()
        {
            if (game == null || Time.unscaledTime - lastPress < .3f) return;
            lastPress = Time.unscaledTime;

            bool accepted = game.Execute(action);
            PlantVisualFeedback.Report(transform, accepted ? PlantFeedbackResult.Accepted : PlantFeedbackResult.Unavailable);

            releaseAt = Time.unscaledTime + .18f;
            if (stroke != null) stroke.Pulse();
            else if (cap != null) cap.localPosition = capRestPosition - Vector3.up * travel;

            if (clickSound != null) PlantFeedbackAudio.Custom(clickSound, transform, .8f);
            else PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click, transform);
            if (!accepted) PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Reject, transform, .65f);
        }

        // Sans PlantButtonStroke : le capuchon reste enfoncé un instant puis remonte.
        void Update()
        {
            if (stroke != null || cap == null) return;
            bool pressed = isSelected || Time.unscaledTime < releaseAt;
            Vector3 target = pressed ? capRestPosition - Vector3.up * travel : capRestPosition;
            float speed = Mathf.Max(.04f, travel * 12);
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, target, Time.unscaledDeltaTime * speed);
        }
    }
}
