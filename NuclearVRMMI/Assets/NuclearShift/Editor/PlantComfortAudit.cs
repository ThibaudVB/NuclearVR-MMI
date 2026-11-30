using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift.Editor
{
    public static class PlantComfortAudit
    {
        [Serializable]public class Control {public string name,type;public Vector3 position,colliderSize;public float horizontalDistance;public bool active;}
        [Serializable]public class Report {public Vector3 rigPosition,rigScale,cameraPosition;public Control[] controls;}
        [MenuItem("Nuclear Shift/Audit VR comfort")]
        public static void Audit()
        {
            var rig=UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if(rig==null)throw new InvalidOperationException("No XR Origin in open scene");
            var data=new Report{rigPosition=rig.transform.position,rigScale=rig.transform.lossyScale,cameraPosition=rig.Camera.transform.position};
            data.controls=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(c=>c is PlantPushButton||c is PlantLever||c is RepairInputButton||c is RepairAuxButton||c is RepairValve||c is RepairFlowSlider||c is RepairFuse||c is RadioPlayer||c is RepairNotebookTab||c is RepairPhoneReceiver)
                .Select(c=>{
                    var interaction=c.GetComponent<XRBaseInteractable>();
                    var colliders=interaction!=null?interaction.colliders.ToArray():c.GetComponents<Collider>();
                    var center=colliders.Length>0&&colliders[0]!=null?colliders[0].bounds.center:c.transform.position;
                    return new Control{name=c.name,type=c.GetType().Name,position=center,colliderSize=colliders.Length>0&&colliders[0]!=null?colliders[0].bounds.size:Vector3.zero,horizontalDistance=Vector2.Distance(new Vector2(center.x,center.z),new Vector2(rig.transform.position.x,rig.transform.position.z)),active=c.isActiveAndEnabled};
                }).ToArray();
            File.WriteAllText(Path.Combine(Path.GetTempPath(),"NuclearPlantComfortAudit.json"),JsonUtility.ToJson(data,true));
            Debug.Log("VR comfort audit written to "+Path.Combine(Path.GetTempPath(),"NuclearPlantComfortAudit.json")+". Active controls: "+data.controls.Count(c=>c.active));
        }
        public static void AuditBatch(){EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");Audit();}
    }
}
