using System;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Alarmes de danger qui montent avec la chaleur du cœur (niveau de destruction de la centrale).
    /// Chaque palier a son propre son (fichiers dans Assets/Audio/Alarmes) ; seul le palier le plus haut atteint joue,
    /// en boucle, avec un fondu quand on change de palier. À la fusion du cœur, le dernier palier joue à fond.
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

        AudioSource[] sources;
        int current = -1;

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
            bool meltdown = r.Meltdown;
            bool active = meltdown || (r.Running && !r.Training);
            float level = meltdown ? 1 : r.Core;

            current = active ? PickTier(level) : -1;

            for (int i = 0; i < sources.Length; i++)
            {
                float target = 0;
                if (i == current)
                {
                    float next = i + 1 < tiers.Length ? tiers[i + 1].fromCore : 1;
                    float k = Mathf.InverseLerp(tiers[i].fromCore, next, level);
                    target = masterVolume * (meltdown ? 1 : Mathf.Lerp(tiers[i].startVolume, tiers[i].endVolume, k));
                }
                var s = sources[i];
                s.volume = Mathf.MoveTowards(s.volume, target, Time.deltaTime * fadeSpeed);
                if (s.volume > 0 && !s.isPlaying && s.clip != null) s.Play();
                else if (s.volume <= 0 && s.isPlaying) s.Stop();
            }
        }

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
