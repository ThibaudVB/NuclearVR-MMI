using System;using System.Linq;using NuclearShift;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering.Universal;
public static class MechanicalSceneQA
{
    static string Id(UnityEngine.Object o){var id=GlobalObjectId.GetGlobalObjectIdSlow(o);return id.targetObjectId+":"+id.targetPrefabId;}
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");var current=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToDictionary(t=>Id(t));
        var old=EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeMechanicalFeel.unity",OpenSceneMode.Additive);int preserved=0,knobParts=0;
        foreach(var t in old.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
        {
            if(!current.TryGetValue(Id(t),out var now))throw new Exception("Original object removed: "+t.name);
            bool knob=t.name.StartsWith("Radio_Knob_",StringComparison.Ordinal);
            if(!knob&&(Vector3.Distance(t.localPosition,now.localPosition)>.00001f||Quaternion.Angle(t.localRotation,now.localRotation)>.01f||Vector3.Distance(t.localScale,now.localScale)>.00001f))throw new Exception("Original transform changed: "+t.name);
            var mesh=t.GetComponent<MeshFilter>();if(mesh!=null&&mesh.sharedMesh!=now.GetComponent<MeshFilter>().sharedMesh)throw new Exception("Original mesh replaced: "+t.name);
            if(knob)knobParts++;else preserved++;
        }
        EditorSceneManager.CloseScene(old,true);
        if(current.Values.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))!=0)throw new Exception("Missing script");
        var game=UnityEngine.Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
        if(game.GetComponentsInChildren<PlantMechanicalFeel>().Length!=4||game.GetComponentsInChildren<PlantMechanicalSwitch>().Length!=5)throw new Exception("Setup count mismatch");
        var volume=game.GetComponentInChildren<PlantRadioVolumeKnob>();if(volume==null||volume.GetComponent<SphereCollider>().radius>.026f)throw new Exception("Volume collider mismatch");
        var radio=volume.radio;if(radio.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>().colliders.Contains(volume.GetComponent<SphereCollider>()))throw new Exception("Knob collider also registered as radio grip");
        if(game.GetComponentInChildren<PlantIndustrialAtmosphere>()==null||game.GetComponentsInChildren<PlantPhysicalProp>().Length!=8)throw new Exception("Earlier polish lost");
        Render();
        Debug.Log($"MECHANICAL_SCENE_PASS: {preserved} original transforms preserved; {knobParts} supplied radio knob parts regrouped; all original meshes preserved, no objects removed or missing scripts; 4 analog controls, 5 mounted switches/keys, previous ambience and 8 physical props retained.");
    }
    static void Render()
    {
        var volume=UnityEngine.Object.FindAnyObjectByType<PlantRadioVolumeKnob>();var target=volume.handle.position;
        var go=new GameObject("MechanicalQA preview");var camera=go.AddComponent<Camera>();camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.fieldOfView=45;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.018f,.025f,.035f);
        var radio=volume.radio.transform;camera.transform.position=radio.TransformPoint(new Vector3(.35f,.43f,.5f));camera.transform.LookAt(radio.TransformPoint(new Vector3(0,.14f,0)));
        var rt=new RenderTexture(1200,900,24);rt.antiAliasing=4;rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var texture=new Texture2D(1200,900,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1200,900),0,0);texture.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"NuclearMechanicalRadio.png"),texture.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);
    }
}
