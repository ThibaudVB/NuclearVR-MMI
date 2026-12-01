using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace NuclearShift
{
    /// <summary>
    /// RAYONS LASER BIEN VISIBLES pour les mains et les manettes.
    /// Par défaut, le kit XR n'affiche qu'un petit trait de 25 cm, fin et transparent, qui disparaît
    /// quand on ne vise rien. Ici on affiche un trait blanc continu de 10 m.
    /// S'exécute tout seul au chargement de la scène.
    /// </summary>
    public static class PlantRayVisuals
    {
        const float Length = 10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            // On inclut les manettes / mains encore cachées : elles s'activent plus tard.
            var visuals = Object.FindObjectsByType<CurveVisualController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var visual in visuals)
            {
                if (!(visual.curveInteractionDataProvider is NearFarInteractor)) continue;

                visual.enabled = true;
                if (visual.lineRenderer != null) visual.lineRenderer.enabled = true;
                visual.lineDynamicsMode = LineDynamicsMode.Traditional;
                visual.maxVisualCurveDistance = Length;
                visual.restingVisualLineLength = Length;

                // Apparence du rayon quand il ne vise rien.
                var idle = visual.noValidHitProperties;
                if (idle == null) continue;
                idle.adjustWidth = true;
                idle.startWidth = .005f;
                idle.endWidth = .003f;
                idle.adjustGradient = true;
                idle.gradient = WhiteFading();
                idle.customizeExpandLineDrawPercent = false;
            }
        }

        // Blanc, opaque près de la main, de plus en plus transparent vers le bout.
        static Gradient WhiteFading()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.25f, 1) });
            return gradient;
        }
    }
}
