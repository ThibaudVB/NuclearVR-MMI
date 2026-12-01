using System.Collections.Generic;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Gyrophare posé à côté d'un outil. Vert fixe tant que l'outil est conforme ; quand il est en alerte,
    /// la lumière rouge pulse (une pulsation par <see cref="period"/>) et un bip part au début de chaque pulsation.
    /// Piloté par RepairGameController : alerte = l'outil est déréglé (RepairRound.HasFault).
    /// En test : cocher « Alerting » dans l'Inspector pendant le Play mode.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlantToolBeacon : MonoBehaviour
    {
        static readonly List<PlantToolBeacon> All = new List<PlantToolBeacon>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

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
        public Light glow;
        // Anciens réglages (trop forts, la lumière bavait sur le décor), remplacés par lightPeak / lightRange.
        [HideInInspector] public float glowIntensity = 1.6f;
        [HideInInspector] public float peakIntensity = 2f;
        [HideInInspector] public float glowRange = .7f;
        [Tooltip("Émission du dôme au pic (au-delà, le bloom rend la couleur floue).")]
        public float peakEmission = 4f;
        [Tooltip("Intensité de la lumière rouge projetée autour du gyrophare (faible : elle ne doit pas baver sur le décor).")]
        public float lightPeak = .6f;
        [Tooltip("Portée de la lumière rouge (m) : juste l'outil voisin.")]
        public float lightRange = .32f;
        [Tooltip("Lueur du dôme quand le gyrophare est éteint ou entre deux pulsations.")]
        public float idleEmission = .35f;
        public AudioSource beep;

        [Tooltip("Volume d'un bip quand un seul gyrophare est en alerte (il baisse quand plusieurs bipent ensemble).")]
        [Range(0, 1)] public float beepVolume = .8f;

        /// <summary>Baisse des bips pendant une salve d'alarme (1 = normal), réglée par PlantAlarmEscalation.</summary>
        public static float Duck = 1;

        MaterialPropertyBlock block;
        float phase, lastShared;
        bool wasAlerting;

        static int AlertingCount()
        {
            int n = 0;
            foreach (var b in All) if (b != null && b.alerting) n++;
            return n;
        }

        public static PlantToolBeacon For(RepairTask task)
        {
            foreach (var b in All) if (b != null && b.task == task) return b;
            return null;
        }

        /// <summary>Gyrophare de l'outil surveillé par une fiche de la tablette (null pour les clés).</summary>
        public static PlantToolBeacon For(JournalControl control) => control switch
        {
            JournalControl.Pumps => For(RepairTask.Procedure),
            JournalControl.Power => For(RepairTask.Lever),
            JournalControl.Fuses => For(RepairTask.Fuse),
            JournalControl.Sensors => For(RepairTask.Sensors),
            JournalControl.Pressure => For(RepairTask.Valve),
            _ => null
        };

        public static void SetAll(bool on)
        {
            foreach (var b in All) if (b != null) b.SetAlert(on);
        }

        public void SetAlert(bool on) => alerting = on;

        void OnEnable()
        {
            All.Add(this);
            block ??= new MaterialPropertyBlock();
            // Tout le dôme s'allume, pas seulement le capuchon.
            var dome = new List<Renderer>();
            if (lenses != null) foreach (var r in lenses) if (r != null && !dome.Contains(r)) dome.Add(r);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Gyrophare_Alarme_Lens") && !dome.Contains(r)) dome.Add(r);
            lenses = dome.ToArray();
            if (glow != null)
            {
                glow.range = lightRange;
                glow.shadows = LightShadows.None;
                // La lumière part du centre du dôme (et non du centre de tout le gyrophare, socle compris).
                if (lenses.Length > 0)
                {
                    var b = lenses[0].bounds;
                    for (int i = 1; i < lenses.Length; i++) b.Encapsulate(lenses[i].bounds);
                    glow.transform.position = b.center;
                }
            }
            Apply(0);
        }
        void OnDisable() { All.Remove(this); if (beep != null) beep.Stop(); Apply(0); }

        void Update()
        {
            if (!alerting)
            {
                if (wasAlerting) { wasAlerting = false; Apply(0); }
                return;
            }
            // Tous les gyrophares battent sur la même horloge : un seul bip commun au lieu de bips décalés
            // qui s'empilent quand plusieurs outils sont en panne.
            float shared = Mathf.Repeat(Time.time / Mathf.Max(.1f, period), 1);
            if (!wasAlerting) { wasAlerting = true; lastShared = shared; }
            else if (shared < lastShared) Beep();
            lastShared = shared;
            phase = shared;
            // Pulsation pleine et douce, au maximum pile sur le bip (cos² : 1 au bip, 0 à mi-période).
            float c = Mathf.Cos(phase * Mathf.PI);
            Apply(c * c);
        }

        void Beep()
        {
            // Le total reste à peu près constant : chaque bip est plus doux quand plusieurs sonnent ensemble.
            if (beep != null && beep.clip != null)
                beep.PlayOneShot(beep.clip, beepVolume * Duck / Mathf.Sqrt(Mathf.Max(1, AlertingCount())));
        }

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
            block ??= new MaterialPropertyBlock();
            foreach (var lens in lenses)
            {
                if (lens == null) continue;
                lens.GetPropertyBlock(block);
                if (alerting)
                {
                    // Alerte : rouge saturé qui pulse, sans virer au blanc.
                    block.SetColor(EmissionId, color * Mathf.Lerp(idleEmission, peakEmission, level));
                    block.SetColor(BaseColorId, Color.Lerp(new Color(.5f, .012f, .006f), color, level));
                }
                else
                {
                    // Outil conforme : vert fixe.
                    block.SetColor(EmissionId, okColor * okEmission);
                    block.SetColor(BaseColorId, okColor * .6f);
                }
                lens.SetPropertyBlock(block);
            }
        }
    }
}
