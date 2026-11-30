using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace NuclearShift
{
    /// <summary>
    /// Rayons laser bien visibles pour les mains et les manettes.
    /// Par défaut, le kit XR n'affiche qu'un bout de trait de 25 cm, très fin et transparent, qui se rétracte
    /// quand on ne vise rien : en jeu on ne voit plus que la petite boule au bout. On affiche ici un trait continu.
    /// </summary>
    public static class PlantRayVisuals
    {
        const float Length = 10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            // Inclut les manettes/mains encore inactives : le gestionnaire de modalité les active plus tard.
            foreach (var visual in Object.FindObjectsByType<CurveVisualController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(visual.curveInteractionDataProvider is NearFarInteractor)) continue;
                visual.enabled = true;
                if (visual.lineRenderer != null) visual.lineRenderer.enabled = true;
                visual.lineDynamicsMode = LineDynamicsMode.Traditional;
                visual.maxVisualCurveDistance = Length;
                visual.restingVisualLineLength = Length;
                var idle = visual.noValidHitProperties;
                if (idle == null) continue;
                idle.adjustWidth = true;
                idle.startWidth = .005f;
                idle.endWidth = .003f;
                idle.adjustGradient = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.25f, 1) });
                idle.gradient = gradient;
                idle.customizeExpandLineDrawPercent = false;
            }
        }
    }
}
