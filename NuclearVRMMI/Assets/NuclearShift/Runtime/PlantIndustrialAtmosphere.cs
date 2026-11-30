using System;
using Unity.Profiling;
using UnityEngine;

namespace NuclearShift
{
    // Cosmetic only. No camera motion, control transforms or incident rules are driven here.
    public sealed class PlantIndustrialAtmosphere : MonoBehaviour
    {
        [Serializable] public sealed class Machine
        {
            public Transform target;
            public Vector3 axis = Vector3.right;
            public float amplitude = .00035f, frequency = 8.3f, phase;
            [NonSerialized] public Vector3 rest;
        }
        [Serializable] public sealed class Steam
        {
            public ParticleSystem particles;
            public float rate = 2, distance = 12;
        }
        public RepairGameController game;
        public RepairMapSystems systems;
        public AudioSource ventilation;
        public Camera listener;
        public Transform secondaryVent;
        public Machine[] machines = Array.Empty<Machine>();
        public Steam[] steam = Array.Empty<Steam>();
        public Renderer[] beaconLenses = Array.Empty<Renderer>();
        public Light[] beaconLights = Array.Empty<Light>();
        public Color beaconColor = new Color(.24f,.85f,.55f);
        public float BudgetScale { get; private set; } = 1;
        public int ActiveParticleCount { get; private set; }
        static readonly ProfilerMarker Marker = new ProfilerMarker("NuclearShift.IndustrialAtmosphere");
        readonly RaycastHit[] hits = new RaycastHit[8];
        AudioSource secondarySource;
        AudioSource[] sources;
        AudioLowPassFilter[] filters;
        float[] cutoffTargets;
        MaterialPropertyBlock block;
        MaterialPropertyBlock[] originalBlocks;
        float nextVisual, nextSpatial;
        bool initialized;

        void Start()
        {
            block = new MaterialPropertyBlock();
            originalBlocks = new MaterialPropertyBlock[beaconLenses.Length];
            for(int i=0;i<beaconLenses.Length;i++) { originalBlocks[i]=new MaterialPropertyBlock(); if(beaconLenses[i]!=null)beaconLenses[i].GetPropertyBlock(originalBlocks[i]); }
            foreach (var machine in machines) if (machine.target != null) machine.rest = machine.target.localPosition;
            if (ventilation != null && ventilation.clip != null && secondaryVent != null)
            {
                secondarySource = secondaryVent.gameObject.AddComponent<AudioSource>();
                secondarySource.clip = ventilation.clip; secondarySource.loop = true; secondarySource.playOnAwake = false;
                secondarySource.spatialBlend = 1; secondarySource.spread = 0; secondarySource.dopplerLevel = 0;
                secondarySource.minDistance = .3f; secondarySource.maxDistance = 4; secondarySource.priority = 230;
                secondarySource.volume = .035f; secondarySource.rolloffMode = AudioRolloffMode.Logarithmic;
                if(PlantPlayerSettings.Current!=null)PlantPlayerSettings.Current.Route(secondarySource);
                secondarySource.Play(); secondarySource.time = Mathf.Min(.73f, secondarySource.clip.length * .5f);
            }
            sources = new[] { ventilation, game != null ? game.pump : null, secondarySource };
            filters = new AudioLowPassFilter[sources.Length];
            cutoffTargets = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) { filters[i] = sources[i].gameObject.AddComponent<AudioLowPassFilter>(); filters[i].cutoffFrequency = cutoffTargets[i] = 12000; filters[i].lowpassResonanceQ = 1; }
            initialized = true;
        }
        void OnEnable()
        {
            nextVisual = nextSpatial = 0;
            if(initialized && secondarySource!=null) secondarySource.Play();
        }
        public void SetBudget(float scale) { BudgetScale = Mathf.Clamp(scale, .35f, 1); }
        void LateUpdate()
        {
            if (!initialized || listener == null) return;
            using (Marker.Auto())
            {
                bool suspended = systems != null && systems.LightingOverride;
                float now = Time.unscaledTime;
                float audioBlend=1-Mathf.Exp(-Time.unscaledDeltaTime*8);
                for(int i=0;i<filters.Length;i++) if(filters[i]!=null)
                    filters[i].cutoffFrequency=Mathf.Lerp(filters[i].cutoffFrequency,cutoffTargets[i],audioBlend);
                if(secondarySource!=null)secondarySource.volume=Mathf.MoveTowards(secondarySource.volume,suspended?0:.035f,Time.unscaledDeltaTime*.12f);
                if (now >= nextVisual)
                {
                    nextVisual = now + (BudgetScale > .9f ? 0 : BudgetScale > .5f ? 1f/45 : 1f/30);
                    float t = Time.time;
                    foreach (var machine in machines)
                        if (machine.target != null)
                        {
                            float wave = Mathf.Sin(t * machine.frequency * Mathf.PI * 2 + machine.phase) * .7f +
                                Mathf.Sin(t * machine.frequency * 1.37f * Mathf.PI * 2 + machine.phase * 2) * .3f;
                            machine.target.localPosition = machine.rest + machine.axis.normalized * machine.amplitude * (suspended ? 0 : wave);
                        }
                    float pulse = suspended ? 0 : .85f + .15f * Mathf.Sin(t * 1.35f);
                    for (int i = 0; i < beaconLenses.Length; i++)
                    {
                        var lens = beaconLenses[i]; if (lens == null) continue;
                        lens.GetPropertyBlock(block); block.SetColor("_EmissionColor", beaconColor * (1.5f * pulse));
                        lens.SetPropertyBlock(block); block.Clear();
                    }
                    for (int i = 0; i < beaconLights.Length; i++)
                        if (beaconLights[i] != null) { beaconLights[i].enabled = !suspended && BudgetScale > .5f; beaconLights[i].intensity = .45f * pulse; }
                }
                if (now < nextSpatial) return;
                nextSpatial = now + .25f;
                ActiveParticleCount = 0;
                foreach (var channel in steam)
                {
                    var p = channel.particles; if (p == null) continue;
                    bool near = !suspended && (p.transform.position - listener.transform.position).sqrMagnitude < channel.distance * channel.distance;
                    var emission = p.emission; emission.rateOverTime = near ? channel.rate * BudgetScale : 0;
                    if (near && !p.isPlaying) p.Play();
                    else if (!near && !p.isStopped) p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ActiveParticleCount += p.particleCount;
                }
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i] == null || filters[i] == null) continue;
                    Vector3 ray = sources[i].transform.position - listener.transform.position;
                    int count = Physics.RaycastNonAlloc(listener.transform.position, ray.normalized, hits, Mathf.Max(0,ray.magnitude-.15f), ~0, QueryTriggerInteraction.Ignore);
                    cutoffTargets[i] = count > 0 ? 2300 : 12000;
                }
            }
        }
        void OnDisable()
        {
            if (!initialized) return;
            foreach (var machine in machines) if (machine.target != null) machine.target.localPosition = machine.rest;
            foreach (var channel in steam) if (channel.particles != null) channel.particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var light in beaconLights) if (light != null) light.enabled = false;
            for(int i=0;i<beaconLenses.Length;i++) if(beaconLenses[i]!=null)beaconLenses[i].SetPropertyBlock(originalBlocks[i]);
            for(int i=0;i<filters.Length;i++) if(filters[i]!=null)filters[i].cutoffFrequency=cutoffTargets[i]=12000;
            if (secondarySource != null) secondarySource.Stop();
        }
        void OnDestroy()
        {
            if (filters != null) foreach (var filter in filters) if (filter != null) Destroy(filter);
            if (secondarySource != null) Destroy(secondarySource);
        }
    }
}
