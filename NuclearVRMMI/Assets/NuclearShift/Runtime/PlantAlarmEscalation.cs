using System;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Alarmes de danger qui montent avec la chaleur du cœur (niveau de destruction de la centrale).
    /// Chaque palier a son propre son (fichiers dans Assets/Audio/Alarmes) ; seul le palier le plus haut atteint joue,
    /// par salves séparées de silences qui raccourcissent avec la chaleur, avec un fondu quand on change de palier.
    /// Près de 800 °C l'alarme devient continue. Pendant les salves, les bips des gyrophares baissent.
    /// À la fusion du cœur, les alarmes se taisent : la séquence finale prend le relais.
    /// Pas d'alarme pendant le tutoriel ni sur l'écran PRÊT.
    /// </summary>
    public sealed class PlantAlarmEscalation : MonoBehaviour
    {
        [Serializable]
        public struct Tier
        {
            [Tooltip("Son joué en boucle à ce palier.")]
            public AudioClip clip;
            [Tooltip("Chaleur du cœur (0 à 1) à partir de laquelle ce palier se déclenche.")]
            [Range(0, 1)] public float fromCore;
            [Tooltip("Volume au début du palier.")]
            [Range(0, 1)] public float startVolume;
            [Tooltip("Volume juste avant le palier suivant.")]
            [Range(0, 1)] public float endVolume;
        }

        public RepairGameController game;
        [Tooltip("Paliers du moins grave au plus grave.")]
        public Tier[] tiers;
        [Range(0, 1)] public float masterVolume = 1;
        [Tooltip("Vitesse des fondus (volume par seconde).")]
        public float fadeSpeed = .6f;
        [Tooltip("Marge pour redescendre d'un palier quand le cœur refroidit (évite que ça clignote).")]
        public float coolDownMargin = .04f;

        [Header("Mixage (anti-saturation)")]
        [Tooltip("Multiplie les volumes des paliers : 0,55 ramène le maximum de 0,8 à environ 0,45.")]
        [Range(0, 1)] public float loudness = .55f;
        [Tooltip("Durée d'une salve d'alarme (s).")]
        public float burstLength = 3.5f;
        [Tooltip("Silence entre deux salves au premier palier (s).")]
        public float gapAtStart = 8f;
        [Tooltip("Silence entre deux salves juste avant 800 °C (s).")]
        public float gapAtEnd = 1.2f;
        [Tooltip("Au-delà de cette chaleur (0 à 1), l'alarme ne s'arrête plus et passe à plein volume.")]
        [Range(0, 1)] public float continuousFrom = .95f;
        [Tooltip("Volume des bips des gyrophares pendant une salve (1 = pas de baisse).")]
        [Range(0, 1)] public float beaconDuck = .5f;

        AudioSource[] sources;
        int current = -1;
        float burstClock;
        bool wasOn;

        void Awake()
        {
            sources = new AudioSource[tiers != null ? tiers.Length : 0];
            for (int i = 0; i < sources.Length; i++)
            {
                var go = new GameObject("DangerAlarm_" + (i + 1));
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.clip = tiers[i].clip; a.loop = true; a.playOnAwake = false;
                a.spatialBlend = 0; a.volume = 0; a.priority = 40;
                sources[i] = a;
            }
        }

        void Update()
        {
            if (game == null || sources.Length == 0) return;
            var r = game.Round;
            // Pendant la fusion, la séquence finale (PlantDisaster) a ses propres sons : les alarmes se taisent.
            bool active = !r.Meltdown && r.Running && !r.Training;
            float level = r.Core;

            current = active ? PickTier(level) : -1;

            // Salves : l'alarme joue quelques secondes puis se tait ; les silences raccourcissent avec la chaleur.
            // Près de 800 °C elle devient continue et monte à plein volume.
            bool continuous = level >= continuousFrom;
            float envelope = 0;
            if (current >= 0)
            {
                float heat = Mathf.InverseLerp(tiers[0].fromCore, continuousFrom, level);
                float gap = Mathf.Lerp(gapAtStart, gapAtEnd, heat);
                burstClock += Time.deltaTime;
                float cycle = burstLength + gap;
                if (burstClock >= cycle) burstClock -= cycle;
                bool on = continuous || burstClock < burstLength;
                // Nouvelle salve : le son repart du début (attaque nette, pas un milieu de boucle).
                if (on && !wasOn && sources[current].clip != null) { sources[current].time = 0; if (!sources[current].isPlaying) sources[current].Play(); }
                wasOn = on;
                envelope = on ? 1 : 0;
            }
            else { burstClock = 0; wasOn = false; }
            PlantToolBeacon.Duck = Mathf.MoveTowards(PlantToolBeacon.Duck, envelope > 0 ? beaconDuck : 1, Time.deltaTime * 3);

            for (int i = 0; i < sources.Length; i++)
            {
                float target = 0;
                if (i == current)
                {
                    float next = i + 1 < tiers.Length ? tiers[i + 1].fromCore : 1;
                    float k = Mathf.InverseLerp(tiers[i].fromCore, next, level);
                    float volume = Mathf.Lerp(tiers[i].startVolume, tiers[i].endVolume, k);
                    float scale = continuous ? Mathf.Lerp(loudness, 1, Mathf.InverseLerp(continuousFrom, 1, level)) : loudness;
                    target = masterVolume * volume * scale * envelope;
                }
                var s = sources[i];
                // Coupure plus rapide en fin de salve qu'à l'attaque, pour bien marquer le silence.
                float speed = target < s.volume && i == current ? 2.5f : fadeSpeed;
                s.volume = Mathf.MoveTowards(s.volume, target, Time.deltaTime * speed);
                if (s.volume > 0 && !s.isPlaying && s.clip != null) s.Play();
                else if (s.volume <= 0 && s.isPlaying && (i != current || envelope == 0)) s.Stop();
            }
        }

        void OnDisable() => PlantToolBeacon.Duck = 1;

        int PickTier(float level)
        {
            int pick = -1;
            for (int i = 0; i < tiers.Length; i++)
            {
                // Le palier en cours reste tant que le cœur n'est pas redescendu nettement sous son seuil.
                float threshold = i == current ? tiers[i].fromCore - coolDownMargin : tiers[i].fromCore;
                if (level >= threshold) pick = i;
            }
            return pick;
        }
    }
}
