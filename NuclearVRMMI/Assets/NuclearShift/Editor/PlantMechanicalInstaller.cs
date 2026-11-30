using System;
using System.Linq;
using Unity.VRTemplate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object=UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantMechanicalInstaller
    {
        const string ScenePath="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        [MenuItem("Nuclear Shift/Interactions/Install mechanical detents and controller haptics")]
        public static void Menu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())Apply();}
        public static void Apply()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var game=Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
            var rig=Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            string rigBefore=EditorJsonUtility.ToJson(rig);
            var rigPoses=rig.GetComponentsInChildren<Transform>(true).Select(t=>(t,t.localPosition,t.localRotation,t.localScale)).ToArray();
            if(!game.GetComponentsInChildren<PlantRadioVolumeKnob>(true).Any())
                if(!AssetDatabase.CopyAsset(ScenePath,AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeMechanicalFeel.unity")))throw new InvalidOperationException("Scene backup failed");
            foreach(var lever in game.GetComponentsInChildren<PlantLever>())Feel(lever.gameObject);
            foreach(var valve in game.GetComponentsInChildren<RepairValve>())Feel(valve.gameObject);
            foreach(var slider in game.GetComponentsInChildren<RepairFlowSlider>())Feel(slider.gameObject);
            foreach(var input in game.GetComponentsInChildren<RepairInputButton>().Where(b=>b.task==RepairTask.Procedure&&b.index>=0&&b.index<3&&b.cap==null))
            {
                var toggle=Get<PlantMechanicalSwitch>(input.gameObject);toggle.handle=game.switchHandles[input.index];
                toggle.offAngle=35;toggle.onAngle=-35;toggle.rotationAxis=Vector3.right;
            }
            foreach(var key in game.GetComponentsInChildren<RepairAuxButton>().Where(b=>b.action==RepairAuxAction.KeyOne||b.action==RepairAuxAction.KeyTwo))
            {
                var toggle=Get<PlantMechanicalSwitch>(key.gameObject);toggle.handle=key.systems.keys[key.action==RepairAuxAction.KeyOne?0:1];
                toggle.offAngle=0;toggle.onAngle=90;toggle.rotationAxis=Vector3.up;toggle.useWristRotation=true;
            }
            RadioVolume(game);
            foreach(var button in game.GetComponentsInChildren<XRSimpleInteractable>())Get<PlantMechanicalPressFeedback>(button.gameObject);
            if(EditorJsonUtility.ToJson(rig)!=rigBefore||rigPoses.Any(p=>p.t.localPosition!=p.localPosition||p.t.localRotation!=p.localRotation||p.t.localScale!=p.localScale))
                throw new InvalidOperationException("XR rig changed");
            Physics.SyncTransforms();EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log($"MECHANICAL_INSTALL_PASS analog={game.GetComponentsInChildren<PlantMechanicalFeel>().Length} switches={game.GetComponentsInChildren<PlantMechanicalSwitch>().Length} pressFeedback={game.GetComponentsInChildren<PlantMechanicalPressFeedback>().Length}; existing models reused, XR rig and workstation placement preserved.");
        }
        static T Get<T>(GameObject go)where T:Component{var component=go.GetComponent<T>();return component!=null?component:go.AddComponent<T>();}
        static void Feel(GameObject go){var feel=Get<PlantMechanicalFeel>(go);feel.divisions=20;feel.capture=.0075f;feel.release=.014f;}
        static void RadioVolume(RepairGameController game)
        {
            var radio=game.GetComponentsInChildren<RadioPlayer>().Single();
            var existing=radio.GetComponentInChildren<PlantRadioVolumeKnob>(true);
            if(existing!=null){Feel(existing.gameObject);return;}
            var meshes=radio.GetComponentsInChildren<MeshRenderer>();
            var body=meshes.Single(r=>r.name=="Radio_Knob_Volume");
            var control=new GameObject("RadioVolumeControl").transform;control.SetParent(radio.transform,false);control.position=body.bounds.center;
            var handle=new GameObject("VolumeKnobHandle").transform;handle.SetParent(control,false);
            body.transform.SetParent(handle,true);
            // Reassemble the supplied ribs/marker around the supplied cylinder; no mesh or material is generated.
            var ribs=meshes.Where(r=>r.name.StartsWith("Radio_Knob_Grip_",StringComparison.Ordinal)).OrderBy(r=>r.name).ToArray();
            for(int i=0;i<ribs.Length;i++)
            {
                float a=i*Mathf.PI*2/Mathf.Max(1,ribs.Length);
                PlacePart(ribs[i],handle,new Vector3(Mathf.Cos(a)*.019f,0,Mathf.Sin(a)*.019f),Quaternion.Euler(0,-a*Mathf.Rad2Deg,0),new Vector3(.0025f,.012f,.003f));
            }
            var marker=meshes.SingleOrDefault(r=>r.name=="Radio_Knob_Mark");
            if(marker!=null)
            {
                PlacePart(marker,handle,new Vector3(0,.009f,.006f),Quaternion.identity,new Vector3(.002f,.0015f,.011f));
                marker.sharedMaterial=meshes.Single(r=>r.name=="Radio_Body").sharedMaterial;
            }
            // Clear the existing aerial base, keeping the control inside the radio's top footprint.
            control.localPosition=new Vector3(-.11f,.202f,.025f);
            var collider=control.gameObject.AddComponent<SphereCollider>();collider.radius=.025f;
            var knob=control.gameObject.AddComponent<XRKnob>();knob.handle=handle;knob.minAngle=-135;knob.maxAngle=135;knob.positionTrackedRadius=.012f;
            knob.colliders.Clear();knob.colliders.Add(collider);knob.interactionLayers=radio.GetComponent<XRGrabInteractable>().interactionLayers;
            var volume=control.gameObject.AddComponent<PlantRadioVolumeKnob>();volume.radio=radio;volume.handle=handle;
            Feel(control.gameObject);
            foreach(var t in handle.GetComponentsInChildren<Transform>(true))t.gameObject.isStatic=false;
        }
        static void PlacePart(MeshRenderer renderer,Transform parent,Vector3 center,Quaternion rotation,Vector3 size)
        {
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            var t=renderer.transform;t.SetParent(parent,false);t.localRotation=rotation;
            t.localScale=new Vector3(size.x/Mathf.Max(.00001f,mesh.size.x),size.y/Mathf.Max(.00001f,mesh.size.y),size.z/Mathf.Max(.00001f,mesh.size.z));
            t.localPosition=center-rotation*Vector3.Scale(mesh.center,t.localScale);
        }
    }
}
