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
                var source = go.AddComponent<AudioSource>();
                source.clip = tiers[i].clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0; // s'entend pareil partout
                source.volume = 0;
                source.priority = 40;
                sources[i] = source;
            }
        }

        void Update()
        {
            if (game == null || sources.Length == 0) return;
            var round = game.Round;
            // Pendant la fusion, la séquence finale (PlantDisaster) a ses propres sons : les alarmes se taisent.
            // Menu ouvert (pause) : les alarmes se taisent aussi.
            bool active = !round.Meltdown && round.Running && !round.Training && !round.Paused;
            float heat = round.Core;

            current = active ? PickTier(heat) : -1;

            bool continuous = heat >= continuousFrom;
            bool sounding = false;
            if (current >= 0)
            {
                sounding = UpdateBursts(heat, continuous);
            }
            else
            {
                // Pas d'alarme : la prochaine salve repartira de zéro.
                burstClock = 0;
                wasOn = false;
            }

            // Pendant une salve, les bips des gyrophares baissent.
            float duckTarget = sounding ? beaconDuck : 1;
            PlantToolBeacon.Duck = Mathf.MoveTowards(PlantToolBeacon.Duck, duckTarget, Time.deltaTime * 3);

            for (int i = 0; i < sources.Length; i++)
            {
                float target = 0;
                if (i == current && sounding) target = TierVolume(i, heat, continuous);

                var source = sources[i];
                // Coupure plus rapide en fin de salve qu'à l'attaque, pour bien marquer le silence.
                float speed = target < source.volume && i == current ? 2.5f : fadeSpeed;
                source.volume = Mathf.MoveTowards(source.volume, target, Time.deltaTime * speed);

                if (source.volume > 0 && !source.isPlaying && source.clip != null) source.Play();
                else if (source.volume <= 0 && source.isPlaying && (i != current || !sounding)) source.Stop();
            }
        }

        // Salves : l'alarme joue quelques secondes puis se tait ; les silences raccourcissent avec la chaleur.
        // Près de 800 °C (continuous) elle ne s'arrête plus. Renvoie vrai si l'alarme sonne en ce moment.
        bool UpdateBursts(float heat, bool continuous)
        {
            float progress = Mathf.InverseLerp(tiers[0].fromCore, continuousFrom, heat);
            float gap = Mathf.Lerp(gapAtStart, gapAtEnd, progress);
            float cycle = burstLength + gap;
            burstClock += Time.deltaTime;
            if (burstClock >= cycle) burstClock -= cycle;

            bool on = continuous || burstClock < burstLength;
            // Nouvelle salve : le son repart du début (attaque nette, pas un milieu de boucle).
            var source = sources[current];
            if (on && !wasOn && source.clip != null)
            {
                source.time = 0;
                if (!source.isPlaying) source.Play();
            }
            wasOn = on;
            return on;
        }

        // Volume du palier : monte doucement jusqu'au palier suivant, et au-delà de « continuous » jusqu'au plein volume.
        float TierVolume(int i, float heat, bool continuous)
        {
            float nextTier = i + 1 < tiers.Length ? tiers[i + 1].fromCore : 1;
            float progress = Mathf.InverseLerp(tiers[i].fromCore, nextTier, heat);
            float volume = Mathf.Lerp(tiers[i].startVolume, tiers[i].endVolume, progress);
            float scale = loudness;
            if (continuous) scale = Mathf.Lerp(loudness, 1, Mathf.InverseLerp(continuousFrom, 1, heat));
            return masterVolume * volume * scale;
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
