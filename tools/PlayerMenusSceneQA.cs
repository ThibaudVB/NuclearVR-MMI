using System;using System.Linq;using NuclearShift;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.EventSystems;using UnityEngine.XR.Interaction.Toolkit.UI;using UnityEngine.XR.Interaction.Toolkit.Interactables;
public static class PlayerMenusSceneQA
{
    static string Id(UnityEngine.Object value){var id=GlobalObjectId.GetGlobalObjectIdSlow(value);return id.targetObjectId+":"+id.targetPrefabId;}
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");var current=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
        var old=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeMenus.unity",OpenSceneMode.Additive);int preserved=0;
        foreach(var t in old.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
        {
            if(!current.TryGetValue(Id(t),out var n))throw new Exception("Object removed: "+t.name);
            if(Vector3.Distance(t.localPosition,n.localPosition)>.00001f||Quaternion.Angle(t.localRotation,n.localRotation)>.01f||Vector3.Distance(t.localScale,n.localScale)>.00001f)throw new Exception("Original transform changed: "+t.name);
            preserved++;
        }
        EditorSceneManager.CloseScene(old,true);
        if(current.Values.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))>0)throw new Exception("Missing script");
        var menu=UnityEngine.Object.FindAnyObjectByType<PlantMenuController>();if(menu==null||menu.settings.mixer==null||menu.settings.radio==null||menu.playerCamera==null)throw new Exception("Menu references missing");
        if(menu.GetComponentsInChildren<TrackedDeviceGraphicRaycaster>(true).Length!=2)throw new Exception("XR canvas raycasters missing");
        if(menu.settings.mixer.FindMatchingGroups("").Length!=4)throw new Exception("Audio buses missing");
        var controls=menu.GetComponentsInChildren<PlantMenuControl>(true);if(controls.Length!=23)throw new Exception("Control count: "+controls.Length);
        foreach(var c in controls)if(!c.GetComponent<Collider>().isTrigger||c.GetComponent<XRSimpleInteractable>().colliders.Count!=1)throw new Exception("Invalid UI contact: "+c.name);
        if(UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length!=1)throw new Exception("EventSystem changed");
        if(menu.game.GetComponentsInChildren<PlantPhysicalProp>().Length!=8||menu.game.GetComponentsInChildren<PlantMechanicalFeel>().Length!=4||menu.game.GetComponentInChildren<PlantIndustrialAtmosphere>()==null)throw new Exception("Earlier stages lost");
        Debug.Log($"MENU_SCENE_PASS: {preserved} original transforms preserved, no removed objects or missing scripts, 23 trigger-only menu controls, 4 mixer groups, one existing EventSystem, original rig and earlier physical/mechanical/ambient stages preserved.");
    }
}
