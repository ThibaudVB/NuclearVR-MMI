using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace NuclearShift.Editor
{
    public static class NuclearPlantBuildScenes
    {
        [MenuItem("Nuclear Shift/Use NuclearPlant for builds")]
        public static void Configure()
        {
            const string path="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)==null)throw new System.IO.FileNotFoundException(path);
            var scenes=new List<EditorBuildSettingsScene>{new EditorBuildSettingsScene(path,true)};
            foreach(var scene in EditorBuildSettings.scenes)
                if(scene.path!=path)scenes.Add(new EditorBuildSettingsScene(scene.path,false));
            EditorBuildSettings.scenes=scenes.ToArray();
            Debug.Log("NuclearPlant is the only enabled global build scene, at index 0. If the active Build Profile overrides the global scene list, select NuclearPlant there too.");
        }
    }
}
