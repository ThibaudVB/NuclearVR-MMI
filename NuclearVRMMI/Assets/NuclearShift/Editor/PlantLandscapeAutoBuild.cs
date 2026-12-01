using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Rng = System.Random;

namespace NuclearShift.Editor
{
    /// <summary>Génère (ou régénère) le paysage dès que la scène de jeu est ouverte avec une version périmée.</summary>
    [InitializeOnLoad]
    static class PlantLandscapeAutoBuild
    {
        static PlantLandscapeAutoBuild()
        {
            EditorApplication.delayCall += Check;
            EditorSceneManager.sceneOpened += (_, __) => EditorApplication.delayCall += Check;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!EditorApplication.isPlaying) EditorApplication.delayCall += Check;
                return;
            }
            var systems = Object.FindAnyObjectByType<RepairMapSystems>(FindObjectsInactive.Include);
            if (systems == null) return;
            var existing = Object.FindAnyObjectByType<PlantLandscape>(FindObjectsInactive.Include);
            if (existing != null && existing.version >= PlantLandscape.CurrentVersion) return;
            var scene = systems.gameObject.scene;
            bool wasDirty = scene.isDirty;
            try
            {
                var land = PlantLandscapeBuilder.Build(systems);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasDirty) EditorSceneManager.SaveScene(scene);
                PlantLandscapeBuilder.Capture();
                Debug.Log($"LANDSCAPE_BUILT: paysage v{land.version}, {land.triangles} triangles dans « {scene.name} »." + (wasDirty ? " Pense à enregistrer la scène." : ""));
            }
            catch (Exception error)
            {
                Debug.LogError("Landscape build failed: " + error);
            }
        }
    }
}
