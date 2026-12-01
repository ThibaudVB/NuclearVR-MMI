using System.Collections.Generic;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// UN VRAI BOUTON QU'ON ENFONCE DU DOIGT.
    /// Le capuchon (cap) descend en suivant le doigt sur quelques millimètres (travel).
    /// Le bouton ne compte comme « appuyé » que :
    ///   - si le doigt est arrivé par le dessus (pas en traversant le bouton par le côté),
    ///   - et s'il est enfoncé à 80 %. Il se relâche en dessous de 35 % (évite les doubles clics
    ///     quand la main tremble un peu).
    /// Avec une manette, la gâchette suffit (de près ou au rayon).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlantButtonStroke : MonoBehaviour, IXRPokeFilter, IPokeStateDataProvider
    {
        [Tooltip("La partie qui s'enfonce.")]
        public Transform cap;
        [Tooltip("Sens d'enfoncement, dans le repère du parent du capuchon.")]
        public Vector3 localDirection = Vector3.down;
        [Tooltip("Course du bouton en mètres.")]
        public float travel = .006f;
        [Tooltip("Point de la surface du bouton (repère local).")]
        public Vector3 surfacePoint;

        const float PressAt = .8f;    // enfoncé à 80 % = appui
        const float ReleaseAt = .35f; // remonté sous 35 % = relâché

        XRBaseInteractable interactable;
        Vector3 capRestPosition;
        float pulseUntil;
        readonly HashSet<IXRInteractor> fingersFromAbove = new HashSet<IXRInteractor>();
        BindableVariable<PokeStateData> state;

        // Demandés par le kit XR (interfaces IXRPokeFilter / IPokeStateDataProvider).
        public IReadOnlyBindableVariable<PokeStateData> pokeStateData => state;
        public bool canProcess => isActiveAndEnabled;

        /// <summary>De combien le capuchon est enfoncé (0 = repos, 1 = au fond).</summary>
        public float Depression { get; private set; }

        void Awake()
        {
            interactable = GetComponent<XRBaseInteractable>();
            state = new BindableVariable<PokeStateData>();
            if (cap != null) capRestPosition = cap.localPosition;
        }

        void OnEnable()
        {
            if (interactable == null) return;
            interactable.selectFilters.Add(this);
            interactable.interactionStrengthFilters.Add(this);
            interactable.hoverEntered.AddListener(OnHoverStart);
            interactable.hoverExited.AddListener(OnHoverEnd);
        }

        void OnDisable()
        {
            if (interactable != null)
            {
                interactable.selectFilters.Remove(this);
                interactable.interactionStrengthFilters.Remove(this);
                interactable.hoverEntered.RemoveListener(OnHoverStart);
                interactable.hoverExited.RemoveListener(OnHoverEnd);
            }
            fingersFromAbove.Clear();
            if (cap != null) cap.localPosition = capRestPosition;
            Depression = 0;
        }

        // Course complète du bouton, dans le monde (direction + longueur).
        Vector3 WorldTravel => cap.parent.TransformVector(localDirection.normalized * travel);

        Vector3 Surface => transform.TransformPoint(surfacePoint);

        bool IsAboveSurface(Vector3 point) => Vector3.Dot(point - Surface, WorldTravel) <= 0;

        void OnHoverStart(HoverEnterEventArgs args)
        {
            var finger = args.interactorObject.GetAttachTransform(interactable).position;
            if (IsAboveSurface(finger)) fingersFromAbove.Add(args.interactorObject);
        }

        void OnHoverEnd(HoverExitEventArgs args) => fingersFromAbove.Remove(args.interactorObject);

        /// <summary>De combien un point (le bout du doigt) enfonce le bouton (0..1).</summary>
        public float DepressionAt(Vector3 worldPoint)
        {
            Vector3 course = WorldTravel;
            float depth = Vector3.Dot(worldPoint - Surface, course.normalized);
            return Mathf.Clamp01(depth / Mathf.Max(.0001f, course.magnitude));
        }

        // Le kit XR demande : « cette main a-t-elle le droit d'appuyer ? »
        public bool Process(IXRSelectInteractor hand, IXRSelectInteractable target)
        {
            // Manette : la gâchette appuie. Une main suivie doit toujours appuyer du doigt.
            if (!(hand is XRPokeInteractor)) return cap != null && PlantControllerInput.IsController(hand);
            if (cap == null) return false;

            Vector3 finger = hand.GetAttachTransform(target).position;
            float amount = DepressionAt(finger);
            if (IsAboveSurface(finger)) fingersFromAbove.Add(hand);

            float needed = interactable.IsSelected(hand) ? ReleaseAt : PressAt;
            bool pressed = fingersFromAbove.Contains(hand) && amount >= needed;

            state.Value = new PokeStateData
            {
                meetsRequirements = pressed,
                interactionStrength = amount,
                pokeInteractionPoint = finger,
                axisAlignedPokeInteractionPoint = Surface + WorldTravel * amount,
                axisNormal = -WorldTravel.normalized,
                target = transform,
            };
            return pressed;
        }

        // Le kit XR demande : « avec quelle force cette main agit-elle ? » (sert aux effets visuels).
        public float Process(IXRInteractor hand, IXRInteractable target, float strength)
        {
            if (hand is XRPokeInteractor && cap != null)
                return Mathf.Max(strength, DepressionAt(hand.GetAttachTransform(target).position));
            return strength;
        }

        /// <summary>Fait descendre le bouton un court instant (clic souris, manette...).</summary>
        public void Pulse() => pulseUntil = Time.unscaledTime + .15f;

        void LateUpdate()
        {
            if (cap == null || interactable == null) return;

            float target = Time.unscaledTime < pulseUntil ? 1 : 0;
            foreach (var hand in interactable.interactorsHovering)
                if (hand is XRPokeInteractor)
                    target = Mathf.Max(target, DepressionAt(hand.GetAttachTransform(interactable).position));
            foreach (var hand in interactable.interactorsSelecting)
                if (!(hand is XRPokeInteractor))
                    target = 1;

            Depression = Mathf.MoveTowards(Depression, target, Time.unscaledDeltaTime * 18);
            cap.localPosition = capRestPosition + localDirection.normalized * travel * Depression;
        }
    }
}
