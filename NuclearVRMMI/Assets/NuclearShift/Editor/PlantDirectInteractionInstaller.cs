using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantDirectInteractionInstaller
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";

        [MenuItem("Nuclear Shift/Interactions/Use direct hands and stable monitor")]
        public static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Apply();
        }

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var menu = Object.FindAnyObjectByType<PlantMenuController>();
            if (menu == null || menu.xrRoot == null) throw new InvalidOperationException("Playable rig not found");
            var rig = menu.xrRoot;
            var transforms = rig.GetComponentsInChildren<Transform>(true)
                .Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToArray();
            int hands = 0, displays = 0;
            // Include temporarily inactive hands/controllers: the existing input switcher activates them later.
            foreach (var hand in rig.GetComponentsInChildren<NearFarInteractor>(true))
            {
                hand.enableNearCasting = true;
                hand.enableFarCasting = true; // Rayons gardés pour les mains et les manettes.
                if (hand.nearInteractionCaster is SphereInteractionCaster caster)
                {
                    caster.castRadius = .04f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(caster);
                }
                EditorUtility.SetDirty(hand);
                PrefabUtility.RecordPrefabInstancePropertyModifications(hand);
                hands++;
            }
            foreach (var visual in rig.GetComponentsInChildren<CurveVisualController>(true))
            {
                if (!(visual.curveInteractionDataProvider is NearFarInteractor)) continue;
                visual.enabled = true;
                if (visual.lineRenderer != null)
                {
                    visual.lineRenderer.enabled = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(visual.lineRenderer);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            }
            foreach (var monitor in menu.game.GetComponentsInChildren<RepairMovableMonitor>(true))
            {
                var body = monitor.GetComponent<Rigidbody>();
                var grab = monitor.GetComponent<XRGrabInteractable>();
                if (body == null || grab == null) throw new InvalidOperationException("Monitor physics missing");
                body.useGravity = false;
                body.isKinematic = true;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                grab.throwOnDetach = false;
                grab.forceGravityOnDetach = false;
                displays++;
            }
            // The menus must be within finger reach when distance UI pointing is disabled.
            menu.window.localScale = Vector3.one * .00075f;
            menu.accessDock.transform.position = new Vector3(-.32f, 1.20f, .38f);
            if (transforms.Any(p => p.t.localPosition != p.localPosition || p.t.localRotation != p.localRotation || p.t.localScale != p.localScale))
                throw new InvalidOperationException("Tracking or locomotion transforms changed");
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"DIRECT_INSTALL_PASS: {hands} near-only interactors, {displays} gravity-free displays; rig transforms preserved.");
        }
    }
}
