using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// LE LEVIER DE PUISSANCE.
    /// Le joueur l'attrape et le fait basculer d'avant en arrière, entre -40° et +40°.
    /// On suit le mouvement de la main autour de l'axe du levier, puis on transforme l'angle
    /// en valeur 0..1 (envoyée au jeu, qui l'arrondit à un des 5 crans).
    /// </summary>
    public sealed class PlantLever : XRBaseInteractable
    {
        public PlantGameController game;
        public PlantControl control;
        [Tooltip("La pièce qui tourne (le manche du levier).")]
        public Transform handle;
        [Tooltip("Texte de la valeur (optionnel).")]
        public TMP_Text readout;

        const float MinAngle = -40, MaxAngle = 40;

        IXRSelectInteractor hand;     // la main (ou le rayon) qui tient le levier
        float previousHandAngle;
        float leverAngle;
        PlantMechanicalFeel mechanical; // crans et vibrations, s'il existe
        PlantControlDetents audioDetents;

        /// <summary>Position du levier, de 0 (cran 1) à 1 (cran 5), lue dans la partie.</summary>
        public float Value
        {
            get
            {
                if (game == null || game.repairs == null) return 0;
                return game.repairs.Round.LeverValue;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            mechanical = GetComponent<PlantMechanicalFeel>();
            if (game != null) game.StateChanged += Refresh;
            Refresh();
        }

        protected override void OnDisable()
        {
            if (game != null) game.StateChanged -= Refresh;
            hand = null;
            base.OnDisable();
        }

        void Start() => Refresh();

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject;
            previousHandAngle = HandAngle();
            leverAngle = Mathf.Lerp(MinAngle, MaxAngle, Value);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            hand = null;
            base.OnSelectExited(args);
        }

        // Angle de la main autour de l'axe du levier (vu de côté).
        float HandAngle()
        {
            Vector3 local = transform.InverseTransformPoint(hand.GetAttachTransform(this).position);
            return Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg;
        }

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || hand == null) return;

            // Main trop près de l'axe : l'angle n'a pas de sens, on ignore.
            Vector3 local = transform.InverseTransformPoint(hand.GetAttachTransform(this).position);
            if (new Vector2(local.y, local.z).sqrMagnitude < .0025f) return;

            // Le levier tourne d'autant que la main a tourné depuis l'image précédente.
            float angle = HandAngle();
            leverAngle = Mathf.Clamp(leverAngle + Mathf.DeltaAngle(previousHandAngle, angle), MinAngle, MaxAngle);
            previousHandAngle = angle;
            SetValue(Mathf.InverseLerp(MinAngle, MaxAngle, leverAngle));
        }

        public void SetValue(float value)
        {
            float before = Value;
            if (mechanical != null) value = mechanical.FilterInput(value);
            if (game != null) game.SetControl(control, Mathf.Clamp01(value));

            // Clic et vibration à chaque cran franchi.
            if (mechanical != null) mechanical.Observe(Value);
            else audioDetents.Tick(transform, before, Value);
            Refresh();
        }

        /// <summary>Appelé par le jeu quand la valeur change sans que le joueur touche le levier.</summary>
        internal void RefreshJournalPose() => Refresh();

        void Refresh()
        {
            if (handle != null) handle.localRotation = Quaternion.Euler(Mathf.Lerp(MinAngle, MaxAngle, Value), 0, 0);
            if (readout != null) readout.SetText("{0} %", Mathf.RoundToInt(Value * 100));
        }
    }
}
