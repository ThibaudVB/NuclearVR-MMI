using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    public enum RepairAuxAction { KeyOne = 1, KeyTwo = 2, Phone = 3 }

    /// <summary>
    /// COMMANDES ANNEXES DU PUPITRE : les deux clés (on les tourne) et le téléphone (on décroche).
    /// Le joueur les actionne avec la main ou le rayon : Unity appelle Press() via le XRSimpleInteractable.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairAuxButton : MonoBehaviour
    {
        public RepairMapSystems systems;
        public RepairAuxAction action;
        [Tooltip("Partie du bouton qui s'enfonce quand on appuie (optionnel).")]
        public Transform cap;

        XRSimpleInteractable interactable;
        PlantButtonStroke stroke;
        Vector3 capRestPosition;
        float lastPress = -10;
        float releaseTime;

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

        void Start()
        {
            stroke = GetComponent<PlantButtonStroke>();
            if (cap != null) capRestPosition = cap.localPosition;
        }

        void OnTouched(SelectEnterEventArgs args)
        {
            var mechanical = GetComponent<PlantMechanicalSwitch>();
            if (mechanical != null && mechanical.UsesPhysicalInput(args.interactorObject)) return;
            Press();
        }

        public void Press()
        {
            if (systems == null || Time.unscaledTime - lastPress < .4f) return;
            lastPress = Time.unscaledTime;
            releaseTime = lastPress + .18f;

            bool isKey = action == RepairAuxAction.KeyOne || action == RepairAuxAction.KeyTwo;
            int keyIndex = action == RepairAuxAction.KeyOne ? 0 : 1;
            bool keyBefore = isKey && IsKeyFlat(keyIndex);
            bool phoneWasRinging = systems.phoneRing != null && systems.phoneRing.isPlaying;

            PlantFeedbackAudio.Play(isKey ? PlantFeedbackAudio.Cue.Switch : PlantFeedbackAudio.Cue.Click, transform);
            if (stroke != null) stroke.Pulse();
            else if (cap != null) cap.localPosition = capRestPosition - Vector3.up * .006f;

            if (isKey) systems.TurnKey(keyIndex);
            else systems.AnswerPhone();

            // Petit retour visuel : vert si le geste a eu un effet, sinon neutre.
            bool somethingChanged = isKey ? IsKeyFlat(keyIndex) != keyBefore : phoneWasRinging;
            PlantVisualFeedback.Report(transform, somethingChanged ? PlantFeedbackResult.Accepted : PlantFeedbackResult.Unavailable);
        }

        bool IsKeyFlat(int key)
        {
            var round = systems.game != null ? systems.game.Round : null;
            return round != null && round.JournalMode && round.KeyFlat(key);
        }

        void Update()
        {
            if (stroke != null || cap == null) return;

            bool pressed = isSelected || Time.unscaledTime <= releaseTime;
            Vector3 target = pressed ? capRestPosition - Vector3.up * .006f : capRestPosition;
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, target, Time.unscaledDeltaTime * .072f);
        }
    }
}
