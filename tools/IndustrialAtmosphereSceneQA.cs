using System;using System.Linq;using System.Collections.Generic;using NuclearShift;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
public static class IndustrialAtmosphereSceneQA
{
    static string Id(UnityEngine.Object o){var id=GlobalObjectId.GetGlobalObjectIdSlow(o);return id.targetObjectId+":"+id.targetPrefabId;}
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");var current=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
        var previous=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeIndustrialAtmosphere.unity",OpenSceneMode.Additive);int preserved=0,anchors=0;
        foreach(var t in previous.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
        {
            if(!current.TryGetValue(Id(t),out var now))throw new Exception("Original object removed: "+t.name);
            bool relocated=t.name=="CoolingPump"||t.name=="RoomAmbience";
            if(!relocated&&(Vector3.Distance(t.localPosition,now.localPosition)>.00001f||Quaternion.Angle(t.localRotation,now.localRotation)>.01f||Vector3.Distance(t.localScale,now.localScale)>.00001f))throw new Exception("Original transform changed: "+t.name);
            if(relocated)anchors++;else preserved++;
        }
        EditorSceneManager.CloseScene(previous,true);
        if(current.Values.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))!=0)throw new Exception("Missing scripts");
        var atmosphere=UnityEngine.Object.FindAnyObjectByType<PlantIndustrialAtmosphere>();
        if(atmosphere==null||atmosphere.ventilation==null||atmosphere.ventilation.clip==null||atmosphere.listener==null)throw new Exception("Unwired environment");
        foreach(var motion in atmosphere.machines)if(motion.target.GetComponentsInChildren<Collider>(true).Length>0)throw new Exception("Physical machine moved");
        foreach(var lens in atmosphere.beaconLenses){var c=lens.sharedMaterial.GetColor("_BaseColor");if(c.g<=c.r||!lens.sharedMaterial.IsKeywordEnabled("_EMISSION"))throw new Exception("Safety lens missing green emission: "+lens.name+" material="+lens.sharedMaterial.name+" color="+c+" emission="+lens.sharedMaterial.IsKeywordEnabled("_EMISSION"));Debug.Log("BEACON_LENS "+lens.name+" "+lens.bounds.center);}
        Debug.Log($"ATMOSPHERE_SCENE_PASS: {preserved} original transforms preserved, {anchors} existing audio anchors localized, no removed objects or missing scripts, no colliders on vibrating geometry; source rig and interaction transforms preserved.");
    }
}
