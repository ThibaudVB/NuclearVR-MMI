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
    /// <summary>
    /// GARDER LE JEU FLUIDE SUR LE QUEST 3 (80 images par seconde).
    /// - Sur le casque : on applique un profil graphique allégé et on demande l'écran en 80 Hz.
    /// - Si le casque rame pendant 2 s : on baisse l'ambiance d'un cran (3 crans : 0, 1, 2).
    /// - S'il a de la marge pendant 12 s : on remonte d'un cran.
    /// Dans l'éditeur, sans casque, ce script ne fait presque rien.
    /// </summary>
    public sealed class PlantQuestFrameBudget : MonoBehaviour
    {
        [Tooltip("Profil graphique allégé pour le Quest.")]
        public UniversalRenderPipelineAsset questProfile;
        public PlantIndustrialAtmosphere atmosphere;
        public int targetRefreshRate = 80;
        [Tooltip("Baisser l'ambiance automatiquement quand le casque rame.")]
        public bool adaptiveAtmosphere = true;

        int tier;                 // 0 = tout, 1 = réduit, 2 = minimum
        float actualRefreshRate;  // Hz réels de l'écran du casque
        UniversalRenderPipelineAsset sessionProfile;
        RenderPipelineAsset previousProfile;
        int previousFrameRate;
        bool applied;

        readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        XRDisplaySubsystem display;
        float nextDisplaySearch;
#if UNITY_ANDROID && !UNITY_EDITOR
        float nextRefreshRequest; // demandes de 80 Hz (sur le casque seulement)
        int refreshRequests;
#endif

        float overloadTime, spareTime, waitBeforeChange; // pour décider de changer de cran
        float reportTime, reportElapsed;                 // petit rapport toutes les 10 s
        int reportFrames, reportSlowFrames;

        float FrameBudgetMs => 1000f / Mathf.Max(1, targetRefreshRate); // 12,5 ms à 80 Hz

        void OnEnable()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ApplyQuestProfile();
#endif
        }

        // On travaille sur une copie du profil : les réglages partagés avec d'autres scènes ne changent pas.
        void ApplyQuestProfile()
        {
            if (applied || questProfile == null) return;
            previousProfile = QualitySettings.renderPipeline;
            previousFrameRate = Application.targetFrameRate;
            sessionProfile = Instantiate(questProfile);
            sessionProfile.name = "NuclearShift_Quest80_Session";
            QualitySettings.renderPipeline = sessionProfile;
            Application.targetFrameRate = targetRefreshRate;
            applied = true;
            SetTier(0);
        }

        void OnDisable()
        {
            if (!applied) return;
            if (QualitySettings.renderPipeline == sessionProfile) QualitySettings.renderPipeline = previousProfile;
            Application.targetFrameRate = previousFrameRate;
            Destroy(sessionProfile);
            sessionProfile = null;
            applied = false;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) return;
            // Retour dans le jeu : on recommence les mesures à zéro.
#if UNITY_ANDROID && !UNITY_EDITOR
            refreshRequests = 0;
            nextRefreshRequest = 0;
#endif
            nextDisplaySearch = 0;
            overloadTime = 0;
            spareTime = 0;
        }

        void Update()
        {
            float now = Time.unscaledTime;

            // On cherche l'écran du casque toutes les 2 s tant qu'on ne l'a pas.
            if ((display == null || !display.running) && now >= nextDisplaySearch)
            {
                nextDisplaySearch = now + 2;
                SubsystemManager.GetSubsystems(displays);
                display = displays.Find(d => d.running);
            }
            if (display == null || !display.running) return;

            if (display.TryGetDisplayRefreshRate(out float hz)) actualRefreshRate = hz;
#if UNITY_ANDROID && !UNITY_EDITOR
            RequestRefreshRate(now);
#endif
            float gpuMs = display.TryGetAppGPUTimeLastFrame(out float seconds) ? seconds * 1000 : 0;
            if (gpuMs <= 0 || gpuMs >= 200) gpuMs = 0; // mesure absurde : ignorée

            if (Application.isFocused) ObserveFrame(Time.unscaledDeltaTime, gpuMs);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Demande l'écran en 80 Hz (5 essais max, un toutes les 2 s).
        void RequestRefreshRate(float now)
        {
            if (Mathf.Abs(actualRefreshRate - targetRefreshRate) <= .2f) return;
            if (refreshRequests >= 5 || now < nextRefreshRequest) return;
            nextRefreshRequest = now + 2;
            refreshRequests++;

            var settings = OpenXRSettings.Instance;
            var feature = settings != null ? settings.GetFeature<DisplayUtilitiesFeature>() : null;
            if (feature == null || !feature.enabled) return;
            if (!display.TryGetSupportedDisplayRefreshRates(Allocator.Temp, out var rates)) return;
            try
            {
                for (int i = 0; i < rates.Length; i++)
                {
                    if (Mathf.Abs(rates[i] - targetRefreshRate) >= .2f) continue;
                    display.TryRequestDisplayRefreshRate(rates[i]);
                    break;
                }
            }
            finally
            {
                if (rates.IsCreated) rates.Dispose();
            }
        }
#endif

        void ObserveFrame(float deltaSeconds, float gpuMs)
        {
            if (deltaSeconds <= 0) return;
            float frameMs = deltaSeconds * 1000;
            bool slowFrame = frameMs > FrameBudgetMs * 1.12f;

            reportElapsed += deltaSeconds;
            reportTime += deltaSeconds;
            reportFrames++;
            if (slowFrame) reportSlowFrames++;

            if (adaptiveAtmosphere) AdaptTier(deltaSeconds, frameMs, gpuMs, slowFrame);

            if (reportTime < 10) return;
            if (Debug.isDebugBuild)
            {
                float fps = reportFrames / reportElapsed;
                Debug.Log($"[NuclearShift Quest] demandé={targetRefreshRate}Hz réel={actualRefreshRate:0.0}Hz fps={fps:0.0} gpu={gpuMs:0.00}ms lentes={reportSlowFrames}/{reportFrames} cran={tier}", this);
            }
            reportTime = 0;
            reportElapsed = 0;
            reportFrames = 0;
            reportSlowFrames = 0;
        }

        void AdaptTier(float deltaSeconds, float frameMs, float gpuMs, bool slowFrame)
        {
            waitBeforeChange = Mathf.Max(0, waitBeforeChange - deltaSeconds);

            bool overloaded = slowFrame || gpuMs > FrameBudgetMs * .90f;
            bool hasSpare = gpuMs > 0 && gpuMs < FrameBudgetMs * .73f && frameMs < FrameBudgetMs * 1.05f;
            overloadTime = overloaded ? overloadTime + deltaSeconds : Mathf.Max(0, overloadTime - deltaSeconds * .5f);
            spareTime = hasSpare ? spareTime + deltaSeconds : 0;

            if (waitBeforeChange > 0) return;
            if (overloadTime > 2) SetTier(Mathf.Min(2, tier + 1));
            else if (spareTime > 12) SetTier(Mathf.Max(0, tier - 1));
            else return;

            // Après un changement, on attend 8 s avant d'en refaire un.
            overloadTime = 0;
            spareTime = 0;
            waitBeforeChange = 8;
        }

        void SetTier(int newTier)
        {
            tier = newTier;
            if (atmosphere != null)
            {
                if (tier == 0) atmosphere.SetBudget(1);
                else if (tier == 1) atmosphere.SetBudget(.65f);
                else atmosphere.SetBudget(.35f);
            }
            // Moins de lampes calculées en même temps quand le casque rame.
            if (sessionProfile != null) sessionProfile.maxAdditionalLightsCount = 4 - tier;
        }
    }
}
