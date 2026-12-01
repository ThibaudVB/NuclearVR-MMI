using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// BOUTON OU INTERRUPTEUR DU PUPITRE relié à un outil :
    /// - les 3 interrupteurs des pompes (task = Procedure, index = 0, 1, 2) ;
    /// - les 3 boutons des cadrans A, B, C (task = Sensors, index = 0, 1, 2).
    /// Le joueur l'actionne avec la main ou le rayon : Unity appelle Press() via le XRSimpleInteractable.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class RepairInputButton : MonoBehaviour
    {
        public RepairGameController game;
        [Tooltip("À quel poste ce bouton appartient (Procedure = pompes, Sensors = cadrans).")]
        public RepairTask task;
        [Tooltip("Numéro du bouton dans son poste : 0, 1 ou 2.")]
        public int index;
        [Tooltip("Partie du bouton qui s'enfonce quand on appuie (optionnel).")]
        public Transform cap;
        [Tooltip("Son du clic (optionnel, sinon un clic standard).")]
        public AudioClip click;

        XRSimpleInteractable interactable;
        PlantButtonStroke stroke;     // s'il existe, c'est lui qui anime l'enfoncement du bouton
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
            // Un interrupteur qu'on bascule vraiment avec la main gère lui-même le geste.
            var mechanical = GetComponent<PlantMechanicalSwitch>();
            if (mechanical != null && mechanical.UsesPhysicalInput(args.interactorObject)) return;
            Press();
        }

        public void Press()
        {
            // Pas plus d'un appui tous les 0,3 s.
            if (game == null || Time.unscaledTime - lastPress < .3f) return;
            // Le 4e interrupteur de pompe (secours) a été retiré du jeu.
            if (task == RepairTask.Procedure && index == 3) return;

            lastPress = Time.unscaledTime;
            releaseTime = lastPress + .18f;

            if (task == RepairTask.Procedure) game.Round.PressSwitch(index);
            if (task == RepairTask.Sensors) game.Round.SelectSensor(index);

            // Le bouton s'enfonce et fait clic.
            if (stroke != null) stroke.Pulse();
            else if (cap != null) cap.localPosition = capRestPosition - Vector3.up * .006f;

            if (click != null) PlantFeedbackAudio.Custom(click, transform, .8f);
            else PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click, transform);

            game.Refresh();
        }

        // Sans PlantButtonStroke : le capuchon reste enfoncé tant qu'on appuie, puis remonte doucement.
        void Update()
        {
            if (stroke != null || cap == null) return;

            bool pressed = isSelected || Time.unscaledTime <= releaseTime;
            Vector3 target = pressed ? capRestPosition - Vector3.up * .006f : capRestPosition;
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, target, Time.unscaledDeltaTime * .072f);
        }
    }
}
