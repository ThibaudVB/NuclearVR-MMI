using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace NuclearShift.Editor
{
    // Deliberately scoped to the supplied embedded, uncompressed triangle GLBs. Unsupported data fails explicitly.
    public static class UserGlbImport
    {
        [Serializable] class Document { public Accessor[] accessors; public View[] bufferViews; public Model[] meshes; public Node[] nodes; public Surface[] materials; public object[] textures; }
        [Serializable] class Accessor { public int bufferView,byteOffset,componentType,count; public string type; public bool normalized; }
        [Serializable] class View { public int buffer,byteOffset,byteLength,byteStride; }
        [Serializable] class Model { public string name; public Primitive[] primitives; }
        [Serializable] class Primitive { public Attributes attributes; public int indices,material,mode; }
        [Serializable] class Attributes { public int POSITION; }
        [Serializable] class Node { public string name; public int mesh = -1; public float[] matrix,translation,rotation,scale; public int[] children; }
        [Serializable] class Surface { public string name; public Pbr pbrMetallicRoughness; public float[] emissiveFactor; public bool doubleSided; }
        [Serializable] class Pbr { public float[] baseColorFactor; public float metallicFactor,roughnessFactor; }
        public const string Output = "Assets/NuclearShift/UserAssets/Converted";
        public static void ImportAll()
        {
            if(!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/NuclearShift/UserAssets","Converted");
            foreach(string file in Directory.GetFiles("Assets/NuclearShift/UserAssets/Models","*.glb")) Import(file);
            AssetDatabase.SaveAssets();
        }
        static void Import(string file)
        {
            string name=Path.GetFileNameWithoutExtension(file),folder=Output+"/"+name;
            if(AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/"+name+".prefab")!=null)return;
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(Output,name);
            byte[] bytes=File.ReadAllBytes(file);
            if(BitConverter.ToUInt32(bytes,0)!=0x46546c67 || BitConverter.ToInt32(bytes,4)!=2)throw new IOException("Expected GLB 2: "+file);
            int jsonSize=BitConverter.ToInt32(bytes,12),bin=20+jsonSize+8;
            var doc=JsonUtility.FromJson<Document>(Encoding.UTF8.GetString(bytes,20,jsonSize));
            var mats=doc.materials.Select((s,i)=>
            {
                var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=s.name};
                var c=s.pbrMetallicRoughness.baseColorFactor;
                m.SetColor("_BaseColor",new Color(c[0],c[1],c[2],c[3]));m.SetFloat("_Metallic",s.pbrMetallicRoughness.metallicFactor);m.SetFloat("_Smoothness",1-s.pbrMetallicRoughness.roughnessFactor);
                if(s.doubleSided)m.SetFloat("_Cull",0);
                if(s.emissiveFactor!=null&&s.emissiveFactor.Any(v=>v>0)){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(s.emissiveFactor[0],s.emissiveFactor[1],s.emissiveFactor[2]));}
                m.enableInstancing=true;AssetDatabase.CreateAsset(m,folder+"/Material_"+i+".mat");return m;
            }).ToArray();
            int Offset(Accessor a,int element,int component,int width)
            { var v=doc.bufferViews[a.bufferView]; if(v.buffer!=0)throw new IOException("External buffer unsupported");return bin+v.byteOffset+a.byteOffset+element*(v.byteStride>0?v.byteStride:width*component); }
            var meshes=doc.meshes.Select((model,mi)=>model.primitives.Select((p,pi)=>
            {
                if(p.mode!=4)throw new IOException("Non-triangle GLB: "+file);
                var a=doc.accessors[p.attributes.POSITION]; if(a.componentType!=5126||a.type!="VEC3")throw new IOException("Position format unsupported");
                var vertices=new Vector3[a.count];for(int i=0;i<a.count;i++){int o=Offset(a,i,3,4);vertices[i]=new Vector3(BitConverter.ToSingle(bytes,o),BitConverter.ToSingle(bytes,o+4),-BitConverter.ToSingle(bytes,o+8));}
                var ia=doc.accessors[p.indices];int size=ia.componentType==5125?4:ia.componentType==5123?2:ia.componentType==5121?1:0;if(size==0)throw new IOException("Index format unsupported");
                int[] indices=new int[ia.count];for(int i=0;i<ia.count;i++){int o=Offset(ia,i,1,size);indices[i]=size==4?(int)BitConverter.ToUInt32(bytes,o):size==2?BitConverter.ToUInt16(bytes,o):bytes[o];}
                for(int i=0;i<indices.Length;i+=3){int t=indices[i];indices[i]=indices[i+2];indices[i+2]=t;}
                var mesh=new Mesh{name=model.name};mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,folder+"/Mesh_"+mi+"_"+pi+".asset");return mesh;
            }).ToArray()).ToArray();
            var root=new GameObject(name);var nodes=doc.nodes.Select(n=>new GameObject(n.name.Replace('/','_'))).ToArray();
            try
            {
                for(int i=0;i<nodes.Length;i++)
                {
                    var n=doc.nodes[i];var t=nodes[i].transform;t.SetParent(root.transform,false);
                    if(n.matrix!=null) { var matrix=new Matrix4x4();for(int k=0;k<16;k++)matrix[k]=n.matrix[k];var flip=Matrix4x4.Scale(new Vector3(1,1,-1));matrix=flip*matrix*flip;t.localPosition=matrix.GetColumn(3);t.localRotation=matrix.rotation;t.localScale=matrix.lossyScale; }
                    else { if(n.translation!=null)t.localPosition=new Vector3(n.translation[0],n.translation[1],-n.translation[2]);if(n.rotation!=null)t.localRotation=new Quaternion(-n.rotation[0],-n.rotation[1],n.rotation[2],n.rotation[3]);if(n.scale!=null)t.localScale=new Vector3(n.scale[0],n.scale[1],n.scale[2]); }
                    if(n.mesh<0)continue;
                    for(int p=0;p<meshes[n.mesh].Length;p++){var go=meshes[n.mesh].Length==1?nodes[i]:new GameObject("Primitive_"+p);if(go!=nodes[i])go.transform.SetParent(t,false);go.AddComponent<MeshFilter>().sharedMesh=meshes[n.mesh][p];var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mats[doc.meshes[n.mesh].primitives[p].material];r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
                }
                for(int i=0;i<nodes.Length;i++)if(doc.nodes[i].children!=null)foreach(int child in doc.nodes[i].children)nodes[child].transform.SetParent(nodes[i].transform,false);
                PrefabUtility.SaveAsPrefabAsset(root,folder+"/"+name+".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        public static GameObject Prefab(string name)=>AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/"+name+"/"+name+".prefab");
    }
}
