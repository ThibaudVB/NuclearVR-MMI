using Unity.VRTemplate;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// BOUTON DE VOLUME DE LA RADIO.
    /// On le tourne à la main (composant XRKnob, de -135° à +135°) et le volume suit.
    /// Quand on le lâche, il se recale sur le vrai volume de la radio.
    /// </summary>
    [RequireComponent(typeof(XRKnob))]
    public sealed class PlantRadioVolumeKnob : MonoBehaviour
    {
        public RadioPlayer radio;
        [Tooltip("La pièce qui tourne.")]
        public Transform handle;

        XRKnob knob;
        PlantMechanicalFeel mechanical;
        bool updatingKnob; // pour ne pas réagir à nos propres changements

        public float Value => radio != null ? radio.Volume : 0;

        void Awake()
        {
            knob = GetComponent<XRKnob>();
            mechanical = GetComponent<PlantMechanicalFeel>();
            knob.handle = handle;
            knob.minAngle = -135;
            knob.maxAngle = 135;
            knob.clampedMotion = true;
            knob.positionTrackedRadius = .012f;
            knob.value = Value;
        }

        void OnEnable()
        {
            if (knob != null) knob.onValueChange.AddListener(OnKnobTurned);
        }

        void OnDisable()
        {
            if (knob != null) knob.onValueChange.RemoveListener(OnKnobTurned);
        }

        void OnKnobTurned(float value)
        {
            if (updatingKnob || !knob.isSelected || radio == null) return;

            if (mechanical != null) value = mechanical.FilterInput(value);
            radio.SetVolume(value);
            if (mechanical != null) mechanical.Observe(Value);

            // Avec les crans, le bouton se cale sur le volume retenu.
            if (Mathf.Abs(knob.value - Value) > .00001f)
            {
                updatingKnob = true;
                knob.value = Value;
                updatingKnob = false;
            }
        }

        void Update()
        {
            if (!knob.isSelected && Mathf.Abs(knob.value - Value) > .00001f) knob.value = Value;
        }
    }
}
