using System;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// AMBIANCE D'USINE (purement décorative, aucune règle du jeu ici) :
    /// - les machines vibrent très légèrement ;
    /// - la vapeur ne sort que près du joueur (économie pour le Quest) ;
    /// - les voyants verts « respirent » doucement ;
    /// - une deuxième bouche de ventilation souffle à côté ;
    /// - un son caché derrière un mur est étouffé (filtre passe-bas).
    /// Pendant la séquence d'explosion (LightingOverride), tout s'arrête.
    /// PlantQuestFrameBudget peut réduire l'ambiance si le casque rame (SetBudget).
    /// </summary>
    public sealed class PlantIndustrialAtmosphere : MonoBehaviour
    {
        [Serializable]
        public sealed class Machine
        {
            public Transform target;
            [Tooltip("Direction de la vibration.")]
            public Vector3 axis = Vector3.right;
            public float amplitude = .00035f, frequency = 8.3f, phase;
            [NonSerialized] public Vector3 rest;
        }

        [Serializable]
        public sealed class Steam
        {
            public ParticleSystem particles;
            [Tooltip("Particules par seconde.")]
            public float rate = 2;
            [Tooltip("La vapeur n'est active qu'à moins de cette distance du joueur (m).")]
            public float distance = 12;
        }

        public RepairGameController game;
        public RepairMapSystems systems;
        public AudioSource ventilation;
        [Tooltip("La caméra du joueur.")]
        public Camera listener;
        [Tooltip("Deuxième bouche de ventilation (on y ajoute une copie du son).")]
        public Transform secondaryVent;
        public Machine[] machines = Array.Empty<Machine>();
        public Steam[] steam = Array.Empty<Steam>();
        public Renderer[] beaconLenses = Array.Empty<Renderer>();
        public Light[] beaconLights = Array.Empty<Light>();
        public Color beaconColor = new Color(.24f, .85f, .55f);

        const float OpenSound = 12000;   // son normal
        const float MuffledSound = 2300; // son derrière un mur
        const float SecondVentVolume = .035f;

        float budget = 1; // 1 = tout, .35 = ambiance réduite
        AudioSource secondVent;
        AudioSource[] sounds;
        AudioLowPassFilter[] filters;
        float[] filterTargets;
        MaterialPropertyBlock block;
        MaterialPropertyBlock[] originalLensLooks;
        readonly RaycastHit[] hits = new RaycastHit[8];
        float nextVisualUpdate, nextDistanceCheck;
        bool ready;

        void Start()
        {
            block = new MaterialPropertyBlock();
            originalLensLooks = new MaterialPropertyBlock[beaconLenses.Length];
            for (int i = 0; i < beaconLenses.Length; i++)
            {
                originalLensLooks[i] = new MaterialPropertyBlock();
                if (beaconLenses[i] != null) beaconLenses[i].GetPropertyBlock(originalLensLooks[i]);
            }

            foreach (var machine in machines)
                if (machine.target != null) machine.rest = machine.target.localPosition;

            CreateSecondVent();
            CreateMuffleFilters();
            ready = true;
        }

        void CreateSecondVent()
        {
            if (ventilation == null || ventilation.clip == null || secondaryVent == null) return;

            secondVent = secondaryVent.gameObject.AddComponent<AudioSource>();
            secondVent.clip = ventilation.clip;
            secondVent.loop = true;
            secondVent.playOnAwake = false;
            secondVent.spatialBlend = 1;
            secondVent.spread = 0;
            secondVent.dopplerLevel = 0;
            secondVent.minDistance = .3f;
            secondVent.maxDistance = 4;
            secondVent.priority = 230;
            secondVent.volume = SecondVentVolume;
            secondVent.rolloffMode = AudioRolloffMode.Logarithmic;
            if (PlantPlayerSettings.Current != null) PlantPlayerSettings.Current.Route(secondVent);
            secondVent.Play();
            // Décalé dans la boucle, pour ne pas sonner exactement comme la première ventilation.
            secondVent.time = Mathf.Min(.73f, secondVent.clip.length * .5f);
        }

        // Un filtre « étouffé » sur chaque son d'ambiance.
        void CreateMuffleFilters()
        {
            sounds = new[] { ventilation, game != null ? game.pump : null, secondVent };
            filters = new AudioLowPassFilter[sounds.Length];
            filterTargets = new float[sounds.Length];
            for (int i = 0; i < sounds.Length; i++)
            {
                if (sounds[i] == null) continue;
                filters[i] = sounds[i].gameObject.AddComponent<AudioLowPassFilter>();
                filters[i].cutoffFrequency = OpenSound;
                filters[i].lowpassResonanceQ = 1;
                filterTargets[i] = OpenSound;
            }
        }

        void OnEnable()
        {
            nextVisualUpdate = 0;
            nextDistanceCheck = 0;
            if (ready && secondVent != null) secondVent.Play();
        }

        /// <summary>Réduit l'ambiance si le casque manque de puissance (1 = tout, 0,35 = minimum).</summary>
        public void SetBudget(float scale) => budget = Mathf.Clamp(scale, .35f, 1);

        void LateUpdate()
        {
            if (!ready || listener == null) return;
            bool stopped = systems != null && systems.LightingOverride; // séquence d'explosion
            float now = Time.unscaledTime;

            SmoothFilters();
            if (secondVent != null)
                secondVent.volume = Mathf.MoveTowards(secondVent.volume, stopped ? 0 : SecondVentVolume, Time.unscaledDeltaTime * .12f);

            if (now >= nextVisualUpdate)
            {
                // Avec moins de budget, on met à jour les visuels moins souvent.
                if (budget > .9f) nextVisualUpdate = now;
                else if (budget > .5f) nextVisualUpdate = now + 1f / 45;
                else nextVisualUpdate = now + 1f / 30;
                ShakeMachines(stopped);
                PulseLights(stopped);
            }

            // Le reste (distances, murs) : 4 fois par seconde suffit.
            if (now < nextDistanceCheck) return;
            nextDistanceCheck = now + .25f;
            UpdateSteam(stopped);
            UpdateMuffling();
        }

        void SmoothFilters()
        {
            float blend = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8);
            for (int i = 0; i < filters.Length; i++)
                if (filters[i] != null)
                    filters[i].cutoffFrequency = Mathf.Lerp(filters[i].cutoffFrequency, filterTargets[i], blend);
        }

        void ShakeMachines(bool stopped)
        {
            float t = Time.time;
            foreach (var machine in machines)
            {
                if (machine.target == null) continue;
                // Deux vibrations mélangées : ça paraît moins mécanique qu'une seule.
                float angle = t * machine.frequency * Mathf.PI * 2;
                float wave = Mathf.Sin(angle + machine.phase) * .7f + Mathf.Sin(angle * 1.37f + machine.phase * 2) * .3f;
                if (stopped) wave = 0;
                machine.target.localPosition = machine.rest + machine.axis.normalized * machine.amplitude * wave;
            }
        }

        void PulseLights(bool stopped)
        {
            float pulse = stopped ? 0 : .85f + .15f * Mathf.Sin(Time.time * 1.35f);

            foreach (var lens in beaconLenses)
            {
                if (lens == null) continue;
                lens.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", beaconColor * (1.5f * pulse));
                lens.SetPropertyBlock(block);
                block.Clear();
            }

            foreach (var light in beaconLights)
            {
                if (light == null) continue;
                light.enabled = !stopped && budget > .5f;
                light.intensity = .45f * pulse;
            }
        }

        void UpdateSteam(bool stopped)
        {
            Vector3 player = listener.transform.position;
            foreach (var channel in steam)
            {
                var particles = channel.particles;
                if (particles == null) continue;

                bool near = !stopped && (particles.transform.position - player).sqrMagnitude < channel.distance * channel.distance;
                var emission = particles.emission;
                emission.rateOverTime = near ? channel.rate * budget : 0;

                if (near && !particles.isPlaying) particles.Play();
                else if (!near && !particles.isStopped) particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        // Un mur entre le joueur et la source ? Alors le son est étouffé.
        void UpdateMuffling()
        {
            Vector3 player = listener.transform.position;
            for (int i = 0; i < sounds.Length; i++)
            {
                if (sounds[i] == null || filters[i] == null) continue;
                Vector3 toSound = sounds[i].transform.position - player;
                float distance = Mathf.Max(0, toSound.magnitude - .15f);
                int wallCount = Physics.RaycastNonAlloc(player, toSound.normalized, hits, distance, ~0, QueryTriggerInteraction.Ignore);
                filterTargets[i] = wallCount > 0 ? MuffledSound : OpenSound;
            }
        }

        void OnDisable()
        {
            if (!ready) return;

            foreach (var machine in machines)
                if (machine.target != null) machine.target.localPosition = machine.rest;
            foreach (var channel in steam)
                if (channel.particles != null) channel.particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var light in beaconLights)
                if (light != null) light.enabled = false;
            for (int i = 0; i < beaconLenses.Length; i++)
                if (beaconLenses[i] != null) beaconLenses[i].SetPropertyBlock(originalLensLooks[i]);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] == null) continue;
                filters[i].cutoffFrequency = OpenSound;
                filterTargets[i] = OpenSound;
            }
            if (secondVent != null) secondVent.Stop();
        }

        void OnDestroy()
        {
            if (filters != null)
                foreach (var filter in filters)
                    if (filter != null) Destroy(filter);
            if (secondVent != null) Destroy(secondVent);
        }
    }
}
