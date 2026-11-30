using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Collections;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Meta;
#endif

namespace NuclearShift
{
    public sealed class PlantQuestFrameBudget : MonoBehaviour
    {
        public UniversalRenderPipelineAsset questProfile;
        public PlantIndustrialAtmosphere atmosphere;
        public int targetRefreshRate = 80;
        public bool adaptiveAtmosphere = true;
        public int BudgetTier { get; private set; }
        public float GpuMilliseconds { get; private set; }
        public float ActualRefreshRate { get; private set; }
        public bool RefreshRequested { get; private set; }
        public float AverageFps { get; private set; }
        public float FrameBudgetMilliseconds => 1000f / Mathf.Max(1,targetRefreshRate);
        UniversalRenderPipelineAsset sessionProfile;
        RenderPipelineAsset previousProfile;
        readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        XRDisplaySubsystem display;
        float nextDisplayScan, nextRefreshAttempt, pressure, headroom, cooldown, sampleAge, elapsed;
        int attempts, frames, missed, previousTarget;
        bool applied;

        void OnEnable()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ApplyProfileForSession();
#endif
        }
        // Clone the asset: quality assets shared with other scenes are never mutated.
        public void ApplyProfileForSession()
        {
            if (applied || questProfile == null) return;
            previousProfile = QualitySettings.renderPipeline; previousTarget = Application.targetFrameRate;
            sessionProfile = Instantiate(questProfile); sessionProfile.name = "NuclearShift_Quest80_Session";
            QualitySettings.renderPipeline = sessionProfile;
            Application.targetFrameRate = targetRefreshRate;
            applied = true; SetTier(0);
        }
        void Update()
        {
            float now = Time.unscaledTime;
            if (display == null || !display.running)
            {
                if (now >= nextDisplayScan)
                {
                    nextDisplayScan = now + 2;
                    SubsystemManager.GetSubsystems(displays);
                    display = displays.Find(d => d.running);
                }
            }
            if (display != null && display.running)
            {
                if (display.TryGetDisplayRefreshRate(out float hz)) ActualRefreshRate = hz;
#if UNITY_ANDROID && !UNITY_EDITOR
                if (Mathf.Abs(ActualRefreshRate-targetRefreshRate) > .2f && attempts < 5 && now >= nextRefreshAttempt)
                {
                    nextRefreshAttempt = now + 2; attempts++;
                    var settings = OpenXRSettings.Instance;
                    var feature = settings != null ? settings.GetFeature<DisplayUtilitiesFeature>() : null;
                    if (feature != null && feature.enabled && display.TryGetSupportedDisplayRefreshRates(Allocator.Temp, out var rates))
                    {
                        try
                        {
                            for (int i=0;i<rates.Length;i++) if (Mathf.Abs(rates[i]-targetRefreshRate)<.2f)
                            { RefreshRequested = display.TryRequestDisplayRefreshRate(rates[i]); break; }
                        }
                        finally { if (rates.IsCreated) rates.Dispose(); }
                    }
                }
#endif
                float gpu = display.TryGetAppGPUTimeLastFrame(out float seconds) ? seconds * 1000 : 0;
                if (gpu > 0 && gpu < 200) GpuMilliseconds = gpu;
                else GpuMilliseconds = 0;
                if (Application.isFocused) ObserveFrame(Time.unscaledDeltaTime,GpuMilliseconds);
            }
        }
        public void ObserveFrame(float deltaSeconds, float gpuMilliseconds)
        {
            if (deltaSeconds <= 0) return; // Long foreground frames remain in the report; hiding stalls would inflate FPS.
            float ms = deltaSeconds * 1000;
            elapsed += deltaSeconds; frames++; if (ms > FrameBudgetMilliseconds * 1.12f) missed++;
            sampleAge += deltaSeconds; cooldown = Mathf.Max(0,cooldown-deltaSeconds);
            if (adaptiveAtmosphere)
            {
                bool overloaded = ms > FrameBudgetMilliseconds * 1.12f || gpuMilliseconds > FrameBudgetMilliseconds * .90f;
                bool spare = gpuMilliseconds > 0 && gpuMilliseconds < FrameBudgetMilliseconds * .73f && ms < FrameBudgetMilliseconds * 1.05f;
                pressure = overloaded ? pressure + deltaSeconds : Mathf.Max(0, pressure-deltaSeconds*.5f);
                headroom = spare ? headroom + deltaSeconds : 0;
                if (cooldown <= 0 && pressure > 2) { SetTier(Mathf.Min(2,BudgetTier+1)); pressure = headroom = 0; cooldown = 8; }
                else if (cooldown <= 0 && headroom > 12) { SetTier(Mathf.Max(0,BudgetTier-1)); pressure = headroom = 0; cooldown = 8; }
            }
            if (sampleAge < 10) return;
            AverageFps = frames / elapsed;
            if (Debug.isDebugBuild)
                Debug.Log($"[NuclearShift Quest] request={targetRefreshRate}Hz actual={ActualRefreshRate:0.0}Hz fps={AverageFps:0.0} gpu={gpuMilliseconds:0.00}ms slow={missed}/{frames} ambienceTier={BudgetTier}; on-device measurement required.",this);
            sampleAge = elapsed = 0; frames = missed = 0;
        }
        void SetTier(int tier)
        {
            BudgetTier = tier;
            if (atmosphere != null) atmosphere.SetBudget(tier==0 ? 1 : tier==1 ? .65f : .35f);
            if (sessionProfile != null) sessionProfile.maxAdditionalLightsCount = tier==0 ? 4 : tier==1 ? 3 : 2;
        }
        void OnApplicationPause(bool paused) { if (!paused) { attempts = 0; nextRefreshAttempt = nextDisplayScan = 0; pressure = headroom = 0; } }
        void OnDisable()
        {
            if (!applied) return;
            if (QualitySettings.renderPipeline == sessionProfile) QualitySettings.renderPipeline = previousProfile;
            Application.targetFrameRate = previousTarget;
            Destroy(sessionProfile); sessionProfile = null; applied = false;
        }
    }
}
