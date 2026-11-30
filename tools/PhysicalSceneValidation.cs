using System;using System.Linq;using System.Collections.Generic;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.XR.Interaction.Toolkit.Interactables;using NuclearShift;
public static class PhysicalSceneValidation
{
    static string Id(UnityEngine.Object o){var id=GlobalObjectId.GetGlobalObjectIdSlow(o);return id.targetObjectId+":"+id.targetPrefabId;}
    public static void Run()
    {
        var s=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");
        var current=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
        var old=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant_BeforePhysicalInteractions.unity",OpenSceneMode.Additive);
        int preserved=0;
        foreach(var t in old.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
        {
            if(!current.TryGetValue(Id(t),out var n))throw new Exception("Original object removed: "+t.name);
            if(Vector3.Distance(t.localPosition,n.localPosition)>.00001f||Quaternion.Angle(t.localRotation,n.localRotation)>.01f||Vector3.Distance(t.localScale,n.localScale)>.00001f)throw new Exception("Original transform changed: "+t.name);
            preserved++;
        }
        EditorSceneManager.CloseScene(old,true);
        if(current.Values.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))!=0)throw new Exception("Missing scripts");
        var props=UnityEngine.Object.FindObjectsByType<PlantPhysicalProp>(FindObjectsSortMode.None);
        if(props.Length!=8)throw new Exception("Prop count");
        foreach(var p in props){var g=p.GetComponent<XRGrabInteractable>();if(g.startingSingleGrabTransformers.Count!=1||!(g.startingSingleGrabTransformers[0] is PlantGripPose))throw new Exception("Competing grab transformers: "+g.name);if(p.support==null||p.support.IsChildOf(p.transform))throw new Exception("Invalid support");}
        if(UnityEngine.Object.FindObjectsByType<PlantButtonStroke>(FindObjectsSortMode.None).Length!=7)throw new Exception("Button count");
        Debug.Log("PHYSICAL_SCENE_PASS: "+preserved+" original transforms preserved, no removed objects or missing scripts, 8 independent supports and single grab transformers, 7 physical buttons.");
    }
}
