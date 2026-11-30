using System.Collections.Generic;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    // One XRI select event at the end of a geometric stroke, with a separate release threshold.
    [DefaultExecutionOrder(100)]
    public sealed class PlantButtonStroke : MonoBehaviour, IXRPokeFilter, IPokeStateDataProvider
    {
        public Transform cap;
        public Vector3 localDirection = Vector3.down;
        public float travel = .006f;
        public Vector3 surfacePoint;
        XRBaseInteractable interactable;
        Vector3 rest;
        float pulseUntil;
        bool latched;
        readonly HashSet<IXRInteractor> approachedFromFront = new HashSet<IXRInteractor>();
        BindableVariable<PokeStateData> state;
        public IReadOnlyBindableVariable<PokeStateData> pokeStateData => state;
        public float Depression { get; private set; }
        public bool canProcess => isActiveAndEnabled;
        void Awake()
        {
            interactable = GetComponent<XRBaseInteractable>();
            state = new BindableVariable<PokeStateData>();
            if (cap != null) rest = cap.localPosition;
        }
        void OnEnable()
        {
            if (interactable == null) return;
            interactable.selectFilters.Add(this); interactable.interactionStrengthFilters.Add(this);
            interactable.hoverEntered.AddListener(Hover); interactable.hoverExited.AddListener(Exit);
        }
        void Hover(HoverEnterEventArgs args)
        {
            var point = args.interactorObject.GetAttachTransform(interactable).position;
            if (Vector3.Dot(point - transform.TransformPoint(surfacePoint), WorldTravel) <= 0)
                approachedFromFront.Add(args.interactorObject);
        }
        void Exit(HoverExitEventArgs args) { approachedFromFront.Remove(args.interactorObject); }
        Vector3 WorldTravel => cap.parent.TransformVector(localDirection.normalized * travel);
        public float DepressionAt(Vector3 worldPoint)
        {
            Vector3 worldTravel = WorldTravel;
            return Mathf.Clamp01(Vector3.Dot(worldPoint - transform.TransformPoint(surfacePoint), worldTravel.normalized) / Mathf.Max(.0001f, worldTravel.magnitude));
        }
        public bool Process(IXRSelectInteractor hand, IXRSelectInteractable target)
        {
            // Manette : un appui gâchette (de près ou au rayon) presse le bouton. Les mains doivent toujours appuyer du doigt.
            if (!(hand is XRPokeInteractor)) return cap != null && PlantControllerInput.IsController(hand);
            if (cap == null) return false;
            var point = hand.GetAttachTransform(target).position;
            float amount = DepressionAt(point);
            if (Vector3.Dot(point - transform.TransformPoint(surfacePoint), WorldTravel) <= 0)
                approachedFromFront.Add(hand);
            // Separate engage/release points prevent small tracking jitter from clicking twice.
            bool accepted = approachedFromFront.Contains(hand) && amount >= (interactable.IsSelected(hand) ? .35f : .8f);
            state.Value = new PokeStateData { meetsRequirements = accepted, interactionStrength = amount,
                pokeInteractionPoint = point, axisAlignedPokeInteractionPoint = transform.TransformPoint(surfacePoint) + WorldTravel * amount,
                axisNormal = -WorldTravel.normalized, target = transform };
            return accepted;
        }
        public float Process(IXRInteractor hand, IXRInteractable target, float strength) =>
            hand is XRPokeInteractor && cap != null ? Mathf.Max(strength, DepressionAt(hand.GetAttachTransform(target).position)) : strength;
        public void Pulse() { pulseUntil = Time.unscaledTime + .15f; }
        public void SetLatched(bool value) { latched = value; }
        public void CaptureRest() { if (cap != null) rest = cap.localPosition; }
        public void ApplyDepression(float amount)
        {
            Depression = Mathf.Clamp01(amount);
            if (cap != null) cap.localPosition = rest + localDirection.normalized * travel * Depression;
        }
        void LateUpdate()
        {
            if (cap == null || interactable == null) return;
            float amount = latched || Time.unscaledTime < pulseUntil ? 1 : 0;
            foreach (var hand in interactable.interactorsHovering)
                if (hand is XRPokeInteractor)
                    amount = Mathf.Max(amount, DepressionAt(hand.GetAttachTransform(interactable).position));
            foreach (var hand in interactable.interactorsSelecting)
                if (!(hand is XRPokeInteractor)) amount = 1;
            ApplyDepression(Mathf.MoveTowards(Depression, amount, Time.unscaledDeltaTime * 18));
        }
        void OnDisable()
        {
            if (interactable != null)
            {
                interactable.selectFilters.Remove(this); interactable.interactionStrengthFilters.Remove(this);
                interactable.hoverEntered.RemoveListener(Hover); interactable.hoverExited.RemoveListener(Exit);
            }
            approachedFromFront.Clear(); if (cap != null) cap.localPosition = rest; Depression = 0;
        }
    }
}
