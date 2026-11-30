using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    /// <summary>Compact workstation, preserving floor, tracking, physical object scale and gameplay references.</summary>
    public static class PlantStandingComfort
    {
        const string ScenePath="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        [MenuItem("Nuclear Shift/Comfort/Apply compact standing workstation")]
        public static void ApplyMenu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())ApplyBatch();}
        public static void ApplyBatch()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find("CompactStandingWorkstation")!=null){Debug.Log("Standing comfort already applied.");return;}
            var rig=Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var game=Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
            var room=game.transform;
            string backup=AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(ScenePath).Replace('\\','/')+"/NuclearPlant_BeforeStandingComfort.unity");
            if(!AssetDatabase.CopyAsset(ScenePath,backup))throw new IOException("Backup failed");
            string rigBefore=EditorJsonUtility.ToJson(rig);Vector3 rigPosition=rig.transform.position,rigScale=rig.transform.lossyScale,cameraPosition=rig.Camera.transform.position;
            var marker=new GameObject("CompactStandingWorkstation").transform;marker.SetParent(room,true);marker.position=Vector3.zero;
            Vector3 pivot=rigPosition;pivot.y=0;
            var roots=room.Cast<Transform>().Where(t=>t.name.StartsWith("Control_")||t.name.StartsWith("GrabbableFuse_")||t.name=="ColorCodedFuseSocket"||t.name=="DirectionPhoneReceiver"||t.name=="Radio_Urgence"||t.name.StartsWith("Integrated")).ToArray();
            // Keep close-packed controls in rigid groups; narrowing must not overlap adjacent switches/gauges.
            var switches=roots.Where(t=>t.name.StartsWith("Control_Interrupteur_")).ToArray();
            var gauges=roots.Where(t=>t.name.StartsWith("Control_Cadran_")).ToArray();
            var fuses=roots.Where(t=>t.name=="Control_Bac_Rechanges_01"||t.name.StartsWith("GrabbableFuse_")).ToArray();
            var socket=roots.Where(t=>t.name=="Control_Boite_Fusibles_01"||t.name=="ColorCodedFuseSocket").ToArray();
            var clusters=new[]{switches,gauges,fuses,socket};
            foreach(var cluster in clusters)
            {
                if(cluster.Length==0)continue;
                Vector3 center=cluster.Aggregate(Vector3.zero,(sum,t)=>sum+t.position)/cluster.Length;
                Vector3 delta=(pivot-center)*.3f;delta.y=0;
                foreach(var t in cluster){t.position+=delta;t.SetParent(marker,true);}
            }
            foreach(var t in roots.Except(clusters.SelectMany(c=>c)))
            {
                Vector3 delta=(pivot-t.position)*.3f;delta.y=0;t.position+=delta;t.SetParent(marker,true);
            }
            // Only the authored console carcass is narrowed; held objects, grips and button caps retain their dimensions.
            var shell=new GameObject("ConsoleCarcass_Compact").transform;shell.SetParent(marker,true);shell.position=pivot;
            var renderers=room.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Pupitre_Demi_Cercle_01/")).ToArray();
            if(renderers.Length==0)throw new InvalidOperationException("Console mesh not found");
            foreach(var r in renderers)r.transform.SetParent(shell,true);
            shell.localScale=new Vector3(.7f,1,.7f);
            // The imported chair originally occupied the operator's standing space.
            var chair=new GameObject("Chair_ParkedForStanding").transform;chair.SetParent(room,true);
            foreach(var r in room.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Chaise_01/")).ToArray())
            {r.transform.position+=new Vector3(1.65f,0,-1.25f);r.transform.SetParent(chair,true);}
            Physics.SyncTransforms();
            var bodyHits=Physics.OverlapCapsule(rigPosition+Vector3.up*.3f,rigPosition+Vector3.up*1.45f,.22f)
                .Where(c=>!c.isTrigger&&c.transform.IsChildOf(marker)).ToArray();
            if(bodyHits.Length>0)throw new InvalidOperationException("Workstation blocks standing space: "+string.Join(",",bodyHits.Select(c=>c.name)));
            if(EditorJsonUtility.ToJson(rig)!=rigBefore||rig.transform.position!=rigPosition||rig.transform.lossyScale!=rigScale||rig.Camera.transform.position!=cameraPosition)throw new InvalidOperationException("Tracking rig changed");
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();PlantComfortAudit.Audit();
            Debug.Log("Standing comfort applied: rigid control groups closer, console footprint reduced, heights and held-object dimensions preserved, standing capsule clear; XR origin unchanged.");
        }
    }
}
