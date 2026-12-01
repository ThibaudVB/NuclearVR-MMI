using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// « Aimant » vers les crans : quand la valeur passe tout près d'un cran, elle s'y colle,
    /// et elle s'en décolle seulement si on pousse un peu plus loin. Entre deux crans,
    /// la valeur reste libre.
    /// </summary>
    public struct PlantDetentMotion
    {
        int stuckOnNotch; // numéro du cran sur lequel on est collé (-1 = aucun)
        bool initialized;

        public void Reset()
        {
            stuckOnNotch = -1;
            initialized = true;
        }

        /// <param name="raw">Valeur demandée par la main (0..1).</param>
        /// <param name="divisions">Nombre d'intervalles (4 = 5 crans).</param>
        /// <param name="capture">Distance à laquelle un cran attire la valeur.</param>
        /// <param name="release">Distance à dépasser pour se décoller d'un cran.</param>
        public float Filter(float raw, int divisions, float capture, float release)
        {
            if (!initialized) Reset();
            raw = Mathf.Clamp01(raw);
            divisions = Mathf.Max(1, divisions);

            if (stuckOnNotch >= 0)
            {
                float notch = stuckOnNotch / (float)divisions;
                if (Mathf.Abs(raw - notch) <= release) return notch;
                stuckOnNotch = -1;
            }

            int nearest = Mathf.RoundToInt(raw * divisions);
            float nearestValue = nearest / (float)divisions;
            if (Mathf.Abs(raw - nearestValue) <= capture)
            {
                stuckOnNotch = nearest;
                return nearestValue;
            }
            return raw;
        }
    }

    /// <summary>
    /// SENSATION MÉCANIQUE D'UNE COMMANDE (levier, vanne, curseur, bouton de volume) :
    /// à chaque cran franchi, un petit clic sonore et une petite vibration dans la manette.
    /// La commande appelle FilterInput (aimant vers les crans) puis Observe (clic + vibration).
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public sealed class PlantMechanicalFeel : MonoBehaviour
    {
        [Tooltip("Nombre d'intervalles sur toute la course (4 = 5 crans).")]
        [Range(4, 50)] public int divisions = 20;
        [Range(0, .02f)] public float capture = .0075f;
        [Range(0, .025f)] public float release = .014f;
        [Tooltip("Force des vibrations.")]
        [Range(0, 1)] public float hapticGain = .7f;
        [Tooltip("Clic sonore à chaque cran.")]
        public bool audibleDetents = true;

        XRBaseInteractable interaction;
        PlantLever lever;
        RepairValve valve;
        RepairFlowSlider slider;
        PlantRadioVolumeKnob volumeKnob;
        PlantDetentMotion detents;
        float previousValue, nextCueTime;
        int lastNotch;
        bool held;

        void Awake()
        {
            interaction = GetComponent<XRBaseInteractable>();
            lever = GetComponent<PlantLever>();
            valve = GetComponent<RepairValve>();
            slider = GetComponent<RepairFlowSlider>();
            volumeKnob = GetComponent<PlantRadioVolumeKnob>();
        }

        void OnEnable()
        {
            interaction.selectEntered.AddListener(OnGrab);
            interaction.selectExited.AddListener(OnRelease);
        }

        void OnDisable()
        {
            interaction.selectEntered.RemoveListener(OnGrab);
            interaction.selectExited.RemoveListener(OnRelease);
            held = false;
        }

        // Valeur actuelle de la commande sur laquelle ce script est posé.
        float CurrentValue
        {
            get
            {
                if (lever != null) return lever.Value;
                if (valve != null) return valve.Value;
                if (slider != null) return slider.Value;
                if (volumeKnob != null) return volumeKnob.Value;
                return 0;
            }
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            detents.Reset();
            previousValue = CurrentValue;
            lastNotch = Mathf.RoundToInt(previousValue * divisions);
            held = true;
            nextCueTime = 0;
        }

        void OnRelease(SelectExitEventArgs args)
        {
            held = false;
            detents.Reset();
        }

        /// <summary>Applique l'aimant des crans à la valeur demandée par la main.</summary>
        public float FilterInput(float raw)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw)) return CurrentValue;
            if (!held || !interaction.isSelected) return Mathf.Clamp01(raw);
            return detents.Filter(raw, divisions, capture, Mathf.Max(capture, release));
        }

        /// <summary>À appeler après chaque changement de valeur : clic + vibration si un cran a été franchi.</summary>
        public void Observe(float value)
        {
            if (!held || !interaction.isSelected || float.IsNaN(value) || float.IsInfinity(value)) return;

            float change = value - previousValue;
            if (Mathf.Abs(change) < .00001f) return;

            // On s'est éloigné du dernier cran : on pourra re-cliquer dessus en revenant.
            if (lastNotch >= 0 && Mathf.Abs(value - lastNotch / (float)divisions) > .55f / divisions) lastNotch = -1;

            int notchBefore = NotchCrossed(previousValue, change > 0);
            int notchAfter = NotchCrossed(value, change > 0);
            previousValue = value;
            if (notchBefore == notchAfter || notchAfter == lastNotch) return;
            lastNotch = notchAfter;

            // Pas plus d'un clic toutes les 45 ms.
            if (Time.unscaledTime < nextCueTime) return;
            nextCueTime = Time.unscaledTime + .045f;

            bool atEnd = value <= .0001f || value >= .9999f; // butée : clic plus fort
            if (audibleDetents)
                PlantFeedbackAudio.Play(atEnd ? PlantFeedbackAudio.Cue.Switch : PlantFeedbackAudio.Cue.Detent, transform, atEnd ? .7f : .6f);
            if (interaction.interactorsSelecting.Count > 0)
                PlantMechanicalHaptics.Pulse(interaction.interactorsSelecting[0], hapticGain * (atEnd ? .42f : .19f), atEnd ? .035f : .014f);
        }

        int NotchCrossed(float value, bool goingUp)
        {
            return goingUp
                ? Mathf.FloorToInt(value * divisions + .0001f)
                : Mathf.CeilToInt(value * divisions - .0001f);
        }
    }
}
