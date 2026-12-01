using TMPro;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// L'AMBIANCE ET LES ÉCRANS DE LA SALLE (posé sur « SalleDeControle »).
    /// - Écrans du pupitre : tension, température du cœur, débit, jauges lumineuses.
    /// - Voyants des pompes et position des deux clés.
    /// - Lumières : la salle passe au rouge quand le cœur devient critique (plus de 716 °C).
    /// - Le jour se lève dehors pendant la partie (soleil, ciel, ambiance).
    /// - Le téléphone (on peut le décrocher pour couper la sonnerie).
    /// </summary>
    public sealed class RepairMapSystems : MonoBehaviour
    {
        public RepairGameController game;

        [Header("Écrans")]
        public TMP_Text tension;
        public TMP_Text temperature;
        public TMP_Text flow;
        public TMP_Text systemStatus;
        public Renderer[] powerSegments;
        public Renderer[] pressureSegments;
        public Renderer[] screenSegments;

        [Header("Voyants et commandes")]
        public Renderer[] pumpLamps;
        public Transform[] keys;

        [Header("Lumières")]
        public Renderer[] towerLamps;
        public Light[] roomLights;
        public Light[] alarmLights;
        public Light dayNightSun;
        public Light[] towerFloodlights;
        public Renderer skyPanel;

        [Header("Téléphone")]
        public AudioSource phoneRing;
        public Renderer phoneLamp;

        /// <summary>Mis à vrai par la séquence de fusion (PlantDisaster) quand c'est elle qui pilote les lumières.</summary>
        public bool LightingOverride { get; set; }

        /// <summary>Position du curseur de débit (0..1).</summary>
        public float Cooling => game != null && game.Round.JournalMode ? RepairRound.NotchValue(game.Round.SliderNotch) : .65f;

        static readonly Color SegmentOn = new Color(.15f, .85f, .35f);
        static readonly Color SegmentOff = new Color(.035f, .07f, .055f);
        static readonly Color GaugeOn = new Color(.25f, .75f, .95f);
        static readonly Color GaugeOff = new Color(.035f, .045f, .05f);

        MaterialPropertyBlock colorBlock;
        float age;

        public void SetCooling(float value)
        {
            if (game != null && game.Round.JournalMode) game.Round.SetSlider(value);
        }

        public void TurnKey(int index)
        {
            if (game == null || !game.Round.JournalMode) return;
            game.Round.ToggleJournalKey(index);
            Refresh();
        }

        public void AnswerPhone()
        {
            if (phoneRing != null) phoneRing.Stop();
        }

        void Update()
        {
            if (game == null) return;
            if (game.Round.Phase == RepairPhase.Complete) AnswerPhone();
            age += Time.deltaTime;
            Refresh();
        }

        public void Refresh()
        {
            if (game == null) return;
            var round = game.Round;

            UpdateScreens(round);
            UpdateSegments(round);
            UpdateLampsAndKeys(round);
            UpdateLights(round);
            UpdateDawn(round);
        }

        void UpdateScreens(RepairRound round)
        {
            if (tension != null) tension.text = "400 kV";
            if (temperature != null) temperature.SetText("{0:0} °C", RepairTablet.CoreCelsius(round));
            if (flow != null) flow.SetText("CRAN {0}  •  {1:0.0} m³/s", round.SliderNotch, Cooling * 30);
            if (systemStatus != null) systemStatus.SetText("");
        }

        void UpdateSegments(RepairRound round)
        {
            // Jauges de puissance et de pression : on allume autant de segments que la valeur (pas de zone verte :
            // la bonne valeur est sur la tablette).
            FillGauge(powerSegments, round.LeverValue);
            FillGauge(pressureSegments, round.ValveValue);

            // Barres des 5 petits écrans : alimentation, pression, puissance, cœur, débit (10 segments chacune).
            float[] values = { 1, round.ValveValue, round.LeverValue, round.Core, Cooling };
            for (int screen = 0; screen < 5; screen++)
            {
                int lit = Mathf.CeilToInt(values[screen] * 10);
                for (int k = 0; k < 10; k++)
                {
                    int index = screen * 10 + k;
                    if (index < screenSegments.Length) Tint(screenSegments[index], k < lit ? SegmentOn : SegmentOff);
                }
            }
        }

        void FillGauge(Renderer[] segments, float value)
        {
            int last = Mathf.RoundToInt(value * (segments.Length - 1));
            for (int i = 0; i < segments.Length; i++)
                Tint(segments[i], i <= last ? GaugeOn : GaugeOff);
        }

        void UpdateLampsAndKeys(RepairRound round)
        {
            for (int i = 0; i < pumpLamps.Length; i++)
            {
                // Avant la première partie, les voyants restent verts.
                bool up = !round.JournalMode || round.IsPumpOn(i);
                Tint(pumpLamps[i], up ? new Color(.1f, .7f, .25f) : new Color(.025f, .11f, .05f));
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == null) continue;
                bool flat = round.JournalMode && round.KeyFlat(i);
                keys[i].localRotation = Quaternion.Euler(0, flat ? 90 : 0, 0);
            }

            // Le voyant du téléphone clignote en rouge pendant qu'il sonne.
            if (phoneLamp != null)
            {
                bool ringing = phoneRing != null && phoneRing.isPlaying && Mathf.Sin(age * 9) > 0;
                Tint(phoneLamp, ringing ? new Color(1, .08f, .03f) : new Color(.13f, .03f, .02f));
            }
        }

        // Au-delà de 72 % de chaleur (environ 716 °C), la salle passe en éclairage d'alarme rouge.
        void UpdateLights(RepairRound round)
        {
            bool critical = (round.Running && !round.Training && round.Core > .72f) || round.Meltdown;

            foreach (var lamp in towerLamps)
                Tint(lamp, critical ? new Color(1, .05f, .02f) : new Color(.65f, .75f, .95f));

            if (LightingOverride) return;

            float pulseSpeed = round.Core > .85f ? 9 : 5;
            foreach (var light in alarmLights)
            {
                if (light == null) continue;
                light.enabled = critical;
                light.intensity = 1.8f + Mathf.Sin(age * pulseSpeed) * .6f;
            }
            foreach (var light in roomLights)
                if (light != null) light.intensity = critical ? .45f : 2.5f;
        }

        // Dehors, l'aube arrive pendant la deuxième moitié de la partie.
        void UpdateDawn(RepairRound round)
        {
            float dawn;
            if (round.Training || round.Meltdown) dawn = 0;
            else if (round.Phase == RepairPhase.Complete && round.Won) dawn = 1;
            else dawn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 1, round.ShiftProgress));

            if (dayNightSun != null)
            {
                dayNightSun.intensity = Mathf.Lerp(.35f, 1.1f, dawn);
                dayNightSun.color = Color.Lerp(new Color(.5f, .65f, 1), new Color(1, .73f, .45f), dawn);
            }
            if (skyPanel != null) Tint(skyPanel, Color.Lerp(new Color(.008f, .014f, .035f), new Color(.55f, .25f, .12f), dawn));

            if (LightingOverride) return;
            RenderSettings.ambientLight = Color.Lerp(new Color(.16f, .20f, .27f), new Color(.40f, .34f, .30f), dawn);

            bool critical = (round.Running && !round.Training && round.Core > .72f) || round.Meltdown;
            foreach (var light in towerFloodlights)
            {
                if (light == null) continue;
                light.color = critical ? new Color(1, .045f, .02f) : new Color(.8f, .88f, 1);
                light.intensity = Mathf.Lerp(75, 5, dawn);
            }
        }

        // Change la couleur d'un objet sans créer de nouveau matériau (plus léger pour le casque).
        void Tint(Renderer target, Color color)
        {
            if (target == null) return;
            if (colorBlock == null) colorBlock = new MaterialPropertyBlock();
            target.GetPropertyBlock(colorBlock);
            colorBlock.SetColor("_BaseColor", color);
            colorBlock.SetColor("_EmissionColor", color * .7f);
            target.SetPropertyBlock(colorBlock);
        }
    }
}
