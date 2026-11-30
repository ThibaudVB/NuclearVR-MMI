using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        static readonly List<MeshCollider> surface=new List<MeshCollider>();
        // The three sensor bases follow the slope of the desktop in front of the operator.
        static readonly Pose[] sensorPoses =
        {
            new Pose(new Vector3(.414f, .773f, .618f), new Quaternion(-.1071196f, .17877159f, .021309467f, .9778098f)),
            new Pose(new Vector3(.5239999f, .7808827f, .47499996f), new Quaternion(-.10702938f, .17860775f, .019679299f, .97788376f)),
            new Pose(new Vector3(.62399995f, .7927038f, .32799995f), new Quaternion(-.10752111f, .17851548f, .018966647f, .97786087f))
        };
        static void PrepareSurface()
        {
            surface.Clear();
            foreach(var r in parts.Values.Where(r=>r.name.StartsWith("Pupitre_Demi_Cercle_01/")))
            {var c=r.gameObject.AddComponent<MeshCollider>();c.sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;surface.Add(c);}
            Physics.SyncTransforms();
        }
        static void LiftControl(Transform frame,string key)
        {
            if(key=="Vanne_01"){frame.position+=new Vector3(0,.06f,-.08f);return;}
            if(key.StartsWith("Ecran_")||key=="Bac_Rechanges_01")return;
            if(key.StartsWith("Cadran_"))return;
            var bounds=P(key).bounds;
            var ray=new Ray(new Vector3(bounds.center.x,3,bounds.center.z),Vector3.down);
            float top=float.NegativeInfinity;
            foreach(var c in surface)if(c.Raycast(ray,out var hit,4))top=Mathf.Max(top,hit.point.y);
            if(!float.IsNegativeInfinity(top))frame.position+=Vector3.up*Mathf.Max(0,top+.009f-bounds.min.y);
        }
        static void FinishSurface()
        {foreach(var c in surface)Object.DestroyImmediate(c);surface.Clear();}
    }
}

