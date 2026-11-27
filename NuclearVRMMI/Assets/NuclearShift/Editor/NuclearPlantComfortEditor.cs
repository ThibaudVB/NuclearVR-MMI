using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class NuclearPlantComfortEditor
    {
        const string ScenePath="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Apply human scale and remove decorative text")]
        public static void ApplyMenu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())ApplyBatch();}
        public static void ApplyBatch()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            string backup=AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(ScenePath).Replace('\\','/')+"/NuclearPlant_BeforeComfort.unity");
            if(!AssetDatabase.CopyAsset(ScenePath,backup))throw new IOException("Cannot back up scene");
            var group=GameObject.Find("Environment_HumanScale");
            if(group==null)
            {
                group=new GameObject("Environment_HumanScale");
                foreach(string name in new[]{"NuclearPlant_ImportedEnvironment","NuclearPlant_Exterior","Layout_FrontExterior_RightReactor"})
                {
                    var go=GameObject.Find(name);if(go==null)throw new InvalidOperationException("Missing environment root: "+name);
                    go.transform.SetParent(group.transform,true);
                }
                group.transform.localScale=Vector3.one*.9f;
            }
            int count=0;
            foreach(var text in group.GetComponentsInChildren<TMP_Text>(true).ToArray())
            {Object.DestroyImmediate(text.gameObject);count++;}
            var rig=scene.GetRootGameObjects().FirstOrDefault(g=>g.GetComponentsInChildren<Camera>(true).Length>0);
            if(rig==null || rig.transform.IsChildOf(group.transform))throw new InvalidOperationException("XR rig must remain outside environment scaling group");
            foreach(var r in group.GetComponentsInChildren<Renderer>())
                if(!float.IsFinite(r.bounds.size.x)||!float.IsFinite(r.bounds.size.y))throw new InvalidOperationException("Invalid environment bounds");
            if(group.GetComponentsInChildren<TMP_Text>(true).Length!=0)throw new InvalidOperationException("Decorative text remains");
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("Comfort update: environment scale 0.9, console height about 0.846m; removed "+count+" decorative texts. XR rig unchanged. Re-bake lighting after scale adjustment.");
        }
    }
}
