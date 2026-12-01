using System.Collections.Generic;
using Unity.VRTemplate;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// LA ROUE DE LA VANNE (pression).
    /// La rotation à la main est gérée par le composant XRKnob de Unity (VR Template).
    /// Ce script relie la position de la roue à la pression dans le jeu.
    /// Attention : le XRKnob va de 1 (roue fermée, 0°) à 0 (roue ouverte, -240°),
    /// donc pression = 1 - valeur du knob.
    /// </summary>
    [RequireComponent(typeof(XRKnob))]
    public sealed class RepairValve : MonoBehaviour
    {
        public RepairGameController game;
        [Tooltip("La roue qui tourne.")]
        public Transform wheel;
        public Vector3 gripCenter;
        [Tooltip("Angle de rotation pour aller de 0 à 20 bar.")]
        public float degreesPerRange = 240f;

        XRKnob knob;
        PlantMechanicalFeel mechanical;
        PlantControlDetents audioDetents;
        bool updatingKnob; // pour ne pas réagir à nos propres changements

        public XRKnob Knob
        {
            get
            {
                if (knob == null) knob = GetComponent<XRKnob>();
                return knob;
            }
        }

        public List<Collider> colliders => Knob.colliders;

        /// <summary>Pression actuelle (0..1 = 0..20 bar), lue dans le jeu.</summary>
        public float Value => game == null ? .15f : game.Round.ValveValue;

        /// <summary>Règle le XRKnob : quelle pièce tourne, et de combien.</summary>
        public void Configure()
        {
            if (Knob == null) return;
            Knob.handle = wheel;
            Knob.clampedMotion = true;
            Knob.maxAngle = 0;
            Knob.minAngle = -degreesPerRange;
            Knob.positionTrackedRadius = .05f;
        }

        void Awake()
        {
            mechanical = GetComponent<PlantMechanicalFeel>();
            Configure();
        }

        void OnEnable()
        {
            if (Knob != null) Knob.onValueChange.AddListener(OnKnobTurned);
        }

        void OnDisable()
        {
            if (knob != null) knob.onValueChange.RemoveListener(OnKnobTurned);
        }

        // Seule la main fait tourner la vanne. Quand on la lâche, c'est le jeu qui décide de sa position.
        void OnKnobTurned(float knobValue)
        {
            if (updatingKnob || !Knob.isSelected) return;
            SetValue(1 - knobValue);

            // Avec les crans, la roue se cale sur la valeur retenue par le jeu.
            if (mechanical != null && Mathf.Abs(Knob.value - (1 - Value)) > .00001f)
                SetKnobQuietly(1 - Value);
        }

        public void SetValue(float value)
        {
            float before = Value;
            if (mechanical != null) value = mechanical.FilterInput(value);
            if (game != null) game.Round.SetValve(value);
            if (mechanical != null) mechanical.Observe(Value);
            else audioDetents.Tick(transform, before, Value);
        }

        // Quand personne ne tient la roue, elle suit la pression du jeu (par exemple après une panne).
        void Update()
        {
            if (!Knob.isSelected && !Mathf.Approximately(Knob.value, 1 - Value))
                Knob.value = 1 - Value;
        }

        void SetKnobQuietly(float value)
        {
            updatingKnob = true;
            Knob.value = value;
            updatingKnob = false;
        }
    }
}
