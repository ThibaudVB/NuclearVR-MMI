using UnityEngine;

namespace NuclearShift
{
    public sealed class PlantDamageView : MonoBehaviour
    {
        public PlantGameController game;
        public Renderer normalSupplyLamp, backupSupplyLamp, pumpLamp;
        public GameObject damagedBus, damagedDiesel, leak;
        public Transform generatorRotor;
        public ParticleSystem failureSmoke;
        public Transform failureFlash;
        MaterialPropertyBlock block;
        float failureTime;
        bool failed;
        void OnEnable() { if (game != null) game.StateChanged += Refresh; }
        void OnDisable() { if (game != null) game.StateChanged -= Refresh; }
        void Start() { Refresh(); }
        public void Refresh()
        {
            if (game == null) return;
            var s = game.Simulation;
            Lamp(normalSupplyLamp, s.NormalSupply ? Color.green : Color.red);
            Lamp(backupSupplyLamp, s.BackupSupply ? Color.green : s.DieselFault ? Color.red : Color.gray);
            Lamp(pumpLamp, s.CoolingFlow > .4 ? Color.green : Color.red);
            SetFault(damagedBus, s.BusFault);
            SetFault(damagedDiesel, s.DieselFault);
            if (leak != null) leak.SetActive(s.CoolantLeak);
            bool failure = s.Result == ShiftResult.ContainmentFailure;
            if (failure && !failed)
            {
                failed = true; failureTime = Time.time;
                if (failureSmoke != null) failureSmoke.Play();
            }
            if (!failure && failed)
            {
                failed = false;
                if (failureSmoke != null) failureSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        static void SetFault(GameObject visual, bool active)
        {
            if (visual == null || visual.activeSelf == active) return;
            visual.SetActive(active);
            foreach (var particle in visual.GetComponentsInChildren<ParticleSystem>(true))
                if (active) particle.Play();
                else particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void Lamp(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_EmissionColor", color * .8f);
            renderer.SetPropertyBlock(block);
        }
        void Update()
        {
            if (generatorRotor != null && game != null && game.Simulation.BackupSupply)
                generatorRotor.Rotate(0, Time.deltaTime * 220, 0, Space.Self);
            if (failureFlash != null)
            {
                float t = Time.time - failureTime;
                failureFlash.gameObject.SetActive(failed && t < 1.2f);
                if (failed) failureFlash.localScale = Vector3.one * Mathf.Lerp(1, 30, Mathf.Clamp01(t / 1.2f));
            }
        }
    }
}
