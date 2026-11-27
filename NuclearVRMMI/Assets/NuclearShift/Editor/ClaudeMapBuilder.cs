using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static partial class ClaudeMapBuilder
    {
        public const string Folder="Assets/NuclearShift/ClaudeMap";
        public const string Source=Folder+"/Source/salle_demi_cercle.fbx";
        [MenuItem("Nuclear Shift/Inspect supplied Claude map")]
        public static void Inspect()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play first.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Source);if(prefab==null)throw new IOException("FBX not imported.");
            var obj=Object.Instantiate(prefab);obj.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            try
            {
                var rs=obj.GetComponentsInChildren<MeshRenderer>(true);
                var lines=rs.Select(r=>r.name+" | pos="+r.transform.position.ToString("F4")+" rot="+r.transform.eulerAngles.ToString("F1")+" scale="+r.transform.lossyScale.ToString("F3")+" | bounds="+r.bounds.center.ToString("F4")+" size="+r.bounds.size.ToString("F4")+" | mat="+string.Join(",",r.sharedMaterials.Select(m=>m.name))).ToArray();
                File.WriteAllLines(Folder+"/ImportedMapAudit.txt",lines);
                Debug.Log("CLAUDE_MAP_INSPECTED: "+rs.Length+" renderers, report saved.");
            }
            finally{Object.DestroyImmediate(obj);}
        }
    }
}
