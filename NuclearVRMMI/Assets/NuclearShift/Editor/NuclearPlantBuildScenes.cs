using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Menu « Nuclear Shift/Use NuclearPlant for builds » : met la scène du jeu en première position
    /// dans la liste des scènes du build, et désactive toutes les autres.
    /// </summary>
    public static class NuclearPlantBuildScenes
    {
        const string GameScene = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";

        [MenuItem("Nuclear Shift/Use NuclearPlant for builds")]
        public static void Configure()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScene) == null)
                throw new System.IO.FileNotFoundException(GameScene);

            var scenes = new List<EditorBuildSettingsScene>();
            scenes.Add(new EditorBuildSettingsScene(GameScene, true));
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.path == GameScene) continue;
                scenes.Add(new EditorBuildSettingsScene(scene.path, false)); // gardée, mais désactivée
            }
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log("NuclearPlant est maintenant la seule scène active du build (en position 0). Si un Build Profile a sa propre liste, choisis NuclearPlant là aussi.");
        }
    }
}
