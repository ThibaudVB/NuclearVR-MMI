using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class PlantRestoreSpacing
    {
        const string Current="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        const string Previous="Assets/NuclearShift/Outdoor/NuclearPlant_BeforeStandingComfort.unity";
        sealed class Pose { public string id,parent;public Vector3 position,scale;public Quaternion rotation; }
        static string Id(Object obj){if(obj==null)return "";var id=GlobalObjectId.GetGlobalObjectIdSlow(obj);return id.targetObjectId+":"+id.targetPrefabId;}
        [MenuItem("Nuclear Shift/Comfort/Restore previous workstation spacing")]
        public static void Menu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())Apply();}
        public static void Apply()
        {
            var scene=EditorSceneManager.OpenScene(Current);
            var marker=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t=>t.name=="CompactStandingWorkstation");
            if(marker==null){Debug.Log("Previous workstation spacing is already in use.");return;}
            var affected=marker.GetComponentsInChildren<Transform>(true).Where(t=>t!=marker&&t.name!="ConsoleCarcass_Compact").ToArray();
            var current=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
            var backup=EditorSceneManager.OpenScene(Previous,OpenSceneMode.Additive);
            var old=backup.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
            var poses=new List<Pose>();
            foreach(var t in affected)
            {
                string id=Id(t);
                if(!old.TryGetValue(id,out var p))throw new InvalidOperationException("Original transform not found: "+t.name);
                poses.Add(new Pose{id=id,parent=Id(p.parent),position=p.localPosition,rotation=p.localRotation,scale=p.localScale});
            }
            EditorSceneManager.CloseScene(backup,true);
            AssetDatabase.CopyAsset(Current,AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeSpacingRestore.unity"));
            foreach(var p in poses)current[p.id].SetParent(p.parent==""?null:current[p.parent],false);
            foreach(var p in poses){var t=current[p.id];t.localPosition=p.position;t.localRotation=p.rotation;t.localScale=p.scale;}
            if(marker.GetComponentsInChildren<Transform>(true).Length>2)throw new InvalidOperationException("Unrestored objects remain under compact workstation");
            Object.DestroyImmediate(marker.gameObject);
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("Previous spacing restored for "+poses.Count+" transforms. Audio, visual feedback, parked chair and XR settings preserved.");
        }
    }
}
