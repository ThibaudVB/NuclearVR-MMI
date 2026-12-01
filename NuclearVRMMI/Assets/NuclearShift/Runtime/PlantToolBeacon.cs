using System.Collections.Generic;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// GYROPHARE posé à côté d'un outil.
    /// - Outil bien réglé : dôme vert fixe.
    /// - Outil en panne (alerting) : le dôme rouge pulse une fois par seconde et bipe.
    /// Tous les gyrophares battent ensemble (un seul « bip » commun), et chaque bip est plus doux
    /// quand plusieurs gyrophares sonnent à la fois.
    /// RepairGameController allume / éteint l'alerte. Pour tester : cocher « alerting » en Play.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlantToolBeacon : MonoBehaviour
    {
        static readonly List<PlantToolBeacon> All = new List<PlantToolBeacon>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("L'outil surveillé par ce gyrophare.")]
        public RepairTask task;
        [Tooltip("Coché = gyrophare en alerte (pulsation + bip).")]
        public bool alerting;
        [Tooltip("Durée d'une pulsation en secondes (1 = rythme classique).")]
        [Range(.5f, 2f)] public float period = 1f;
        public Color color = new Color(1f, .05f, .02f);
        [Tooltip("Couleur fixe du gyrophare quand l'outil est conforme.")]
        public Color okColor = new Color(.08f, 1f, .25f);
        [Tooltip("Émission du dôme vert (outil conforme).")]
        public float okEmission = 1.2f;
        [Tooltip("Parties du dôme qui s'illuminent.")]
        public Renderer[] lenses;
        [Tooltip("Petite lumière rouge projetée sur l'outil voisin.")]
        public Light glow;
        [Tooltip("Émission du dôme au pic (au-delà, le bloom rend la couleur floue).")]
        public float peakEmission = 4f;
        [Tooltip("Intensité de la lumière rouge projetée autour du gyrophare (faible : elle ne doit pas baver sur le décor).")]
        public float lightPeak = .6f;
        [Tooltip("Portée de la lumière rouge (m) : juste l'outil voisin.")]
        public float lightRange = .32f;
        [Tooltip("Lueur du dôme entre deux pulsations.")]
        public float idleEmission = .35f;
        public AudioSource beep;
        [Tooltip("Volume d'un bip quand un seul gyrophare est en alerte (il baisse quand plusieurs bipent ensemble).")]
        [Range(0, 1)] public float beepVolume = .8f;

        /// <summary>Baisse des bips pendant une salve d'alarme (1 = normal), réglée par PlantAlarmEscalation.</summary>
        public static float Duck = 1;

        /// <summary>Vrai pendant la pause (menu ouvert) : les gyrophares se figent et ne bipent plus.</summary>
        public static bool Paused;

        MaterialPropertyBlock block;
        float lastBeat;
        bool wasAlerting;

        /// <summary>Le gyrophare de l'outil surveillé par une fiche de la tablette (null pour les clés).</summary>
        public static PlantToolBeacon For(JournalControl control)
        {
            switch (control)
            {
                case JournalControl.Pumps: return Find(RepairTask.Procedure);
                case JournalControl.Power: return Find(RepairTask.Lever);
                case JournalControl.Fuses: return Find(RepairTask.Fuse);
                case JournalControl.Sensors: return Find(RepairTask.Sensors);
                case JournalControl.Pressure: return Find(RepairTask.Valve);
                default: return null;
            }
        }

        static PlantToolBeacon Find(RepairTask task)
        {
            foreach (var beacon in All)
                if (beacon != null && beacon.task == task) return beacon;
            return null;
        }

        static int CountAlerting()
        {
            int count = 0;
            foreach (var beacon in All)
                if (beacon != null && beacon.alerting) count++;
            return count;
        }

        public void SetAlert(bool on) => alerting = on;

        void OnEnable()
        {
            All.Add(this);
            if (block == null) block = new MaterialPropertyBlock();
            FindDomeParts();
            PlaceGlowInDome();
            Apply(0);
        }

        void OnDisable()
        {
            All.Remove(this);
            if (beep != null) beep.Stop();
            Apply(0);
        }

        // Tout le dôme s'allume, pas seulement le capuchon : on ajoute les pièces au matériau « lentille ».
        void FindDomeParts()
        {
            var dome = new List<Renderer>();
            if (lenses != null)
                foreach (var part in lenses)
                    if (part != null && !dome.Contains(part)) dome.Add(part);

            foreach (var part in GetComponentsInChildren<Renderer>(true))
            {
                bool isLens = part.sharedMaterial != null && part.sharedMaterial.name.StartsWith("Gyrophare_Alarme_Lens");
                if (isLens && !dome.Contains(part)) dome.Add(part);
            }
            lenses = dome.ToArray();
        }

        // La lumière part du centre du dôme (pas du centre de tout le gyrophare, socle compris).
        void PlaceGlowInDome()
        {
            if (glow == null) return;
            glow.range = lightRange;
            glow.shadows = LightShadows.None;
            if (lenses.Length == 0) return;

            var bounds = lenses[0].bounds;
            for (int i = 1; i < lenses.Length; i++) bounds.Encapsulate(lenses[i].bounds);
            glow.transform.position = bounds.center;
        }

        void Update()
        {
            if (!alerting)
            {
                if (wasAlerting)
                {
                    wasAlerting = false;
                    Apply(0);
                }
                return;
            }

            // Pause : on garde l'image telle quelle, sans bip. À la reprise, pas de bip « en retard ».
            if (Paused)
            {
                wasAlerting = false;
                return;
            }

            // Position dans la pulsation (0 → 1), sur une horloge commune à tous les gyrophares.
            float beat = Mathf.Repeat(Time.time / Mathf.Max(.1f, period), 1);
            if (!wasAlerting) wasAlerting = true;
            else if (beat < lastBeat) Beep(); // on vient de repasser par 0 : nouvelle pulsation
            lastBeat = beat;

            // Pulsation douce : maximum pile sur le bip, minimum à mi-chemin.
            float wave = Mathf.Cos(beat * Mathf.PI);
            Apply(wave * wave);
        }

        void Beep()
        {
            if (beep == null || beep.clip == null) return;
            float volume = beepVolume * Duck / Mathf.Sqrt(Mathf.Max(1, CountAlerting()));
            beep.PlayOneShot(beep.clip, volume);
        }

        // level : 0 = éteint, 1 = pic de la pulsation.
        void Apply(float level)
        {
            if (glow != null)
            {
                glow.color = color;
                glow.range = lightRange;
                glow.intensity = lightPeak * level;
                glow.enabled = alerting && level > .01f;
            }

            if (lenses == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var lens in lenses)
            {
                if (lens == null) continue;
                lens.GetPropertyBlock(block);
                if (alerting)
                {
                    // Rouge saturé qui pulse, sans virer au blanc.
                    block.SetColor(EmissionId, color * Mathf.Lerp(idleEmission, peakEmission, level));
                    block.SetColor(BaseColorId, Color.Lerp(new Color(.5f, .012f, .006f), color, level));
                }
                else
                {
                    block.SetColor(EmissionId, okColor * okEmission);
                    block.SetColor(BaseColorId, okColor * .6f);
                }
                lens.SetPropertyBlock(block);
            }
        }
    }
}
