using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        [Serializable] class GeometryDocument {public GeometryAccessor[] accessors;public GeometryView[] bufferViews;public GeometryMesh[] meshes;public GeometryNode[] nodes;}
        [Serializable] class GeometryAccessor {public int bufferView,byteOffset,componentType,count;public string type;}
        [Serializable] class GeometryView {public int byteOffset,byteLength,byteStride;}
        [Serializable] class GeometryMesh {public GeometryPrimitive[] primitives;}
        [Serializable] class GeometryPrimitive {public GeometryAttributes attributes;public int indices;}
        [Serializable] class GeometryAttributes {public int POSITION,NORMAL;}
        [Serializable] class GeometryNode {public string name;public int mesh;public float[] matrix,translation,rotation,scale;}
        // Blender's FBX triangulation damages the non-manifold curved cabinet and tower surfaces.
        // Keep the supplied geometry, using its GLB triangle indices for those affected meshes only.
        static void RepairCurvedGeometry()
        {
            EnsureFolder(Folder+"/Geometry");byte[] bytes=File.ReadAllBytes(Folder+"/Source/salle_demi_cercle.glb");int jsonLength=BitConverter.ToInt32(bytes,12),binaryStart=20+jsonLength+8;
            var doc=JsonUtility.FromJson<GeometryDocument>(Encoding.UTF8.GetString(bytes,20,jsonLength));
            int Offset(GeometryAccessor a,int i,int width,int size){var view=doc.bufferViews[a.bufferView];return binaryStart+view.byteOffset+a.byteOffset+i*(view.byteStride>0?view.byteStride:width*size);}
            Vector3 Vector(GeometryAccessor a,int i){int o=Offset(a,i,3,4);return new Vector3(BitConverter.ToSingle(bytes,o),BitConverter.ToSingle(bytes,o+4),BitConverter.ToSingle(bytes,o+8));}
            int repaired=0;
            foreach(var node in doc.nodes)
            {
                if(!node.name.StartsWith("Pupitre_Demi_Cercle_01/")&&!node.name.StartsWith("Tour_Refroidissement_"))continue;
                if(!parts.TryGetValue(node.name,out var renderer))throw new IOException("Missing paired FBX part: "+node.name);
                var primitive=doc.meshes[node.mesh].primitives[0];var positions=doc.accessors[primitive.attributes.POSITION];var normalData=doc.accessors[primitive.attributes.NORMAL];var ia=doc.accessors[primitive.indices];
                var pos=node.translation==null?Vector3.zero:new Vector3(node.translation[0],node.translation[1],node.translation[2]);var q=node.rotation==null?Quaternion.identity:new Quaternion(node.rotation[0],node.rotation[1],node.rotation[2],node.rotation[3]);var scale=node.scale==null?Vector3.one:new Vector3(node.scale[0],node.scale[1],node.scale[2]);
                var world=Matrix4x4.TRS(pos,q,scale);if(node.matrix!=null)for(int k=0;k<16;k++)world[k]=node.matrix[k];world=Matrix4x4.Scale(new Vector3(-1,1,1))*world;var normalMatrix=world.inverse.transpose;
                var vertices=new Vector3[positions.count];var normals=new Vector3[positions.count];for(int i=0;i<positions.count;i++){vertices[i]=world.MultiplyPoint3x4(Vector(positions,i));normals[i]=normalMatrix.MultiplyVector(Vector(normalData,i)).normalized;}
                int size=ia.componentType==5125?4:ia.componentType==5123?2:1;var indices=new int[ia.count];for(int i=0;i<indices.Length;i++){int o=Offset(ia,i,1,size);indices[i]=size==4?(int)BitConverter.ToUInt32(bytes,o):size==2?BitConverter.ToUInt16(bytes,o):bytes[o];}
                if(world.determinant<0)for(int i=0;i<indices.Length;i+=3){int t=indices[i];indices[i]=indices[i+2];indices[i+2]=t;}
                bool towerBody=node.name.StartsWith("Tour_")&&node.name.EndsWith("/0");
                if(node.name.StartsWith("Pupitre_"))
                {for(int i=0;i<normals.Length;i++)normals[i]=-normals[i];for(int i=0;i<indices.Length;i+=3){int t=indices[i];indices[i]=indices[i+2];indices[i+2]=t;}}
                if(towerBody)
                {
                    var unique=new List<Vector3>();var lookup=new Dictionary<Vector3Int,int>();var mapping=new int[vertices.Length];
                    for(int i=0;i<vertices.Length;i++){var v=vertices[i];var key=new Vector3Int(Mathf.RoundToInt(v.x*10000),Mathf.RoundToInt(v.y*10000),Mathf.RoundToInt(v.z*10000));if(!lookup.TryGetValue(key,out int id)){id=unique.Count;lookup[key]=id;unique.Add(v);}mapping[i]=id;}
                    var faces=new List<int>();var seen=new HashSet<string>();var center=world.MultiplyPoint3x4(Vector3.zero);
                    for(int i=0;i<indices.Length;i+=3){int a=mapping[indices[i]],b=mapping[indices[i+1]],c=mapping[indices[i+2]];if(a==b||b==c||a==c)continue;int[] sorted={a,b,c};Array.Sort(sorted);if(!seen.Add(sorted[0]+"_"+sorted[1]+"_"+sorted[2]))continue;var cross=Vector3.Cross(unique[b]-unique[a],unique[c]-unique[a]);if(cross.sqrMagnitude<1e-10f)continue;var radial=(unique[a]+unique[b]+unique[c])/3-center;radial.y=0;if(Vector3.Dot(cross,radial)<0){int t=b;b=c;c=t;}faces.Add(a);faces.Add(b);faces.Add(c);}
                    vertices=unique.ToArray();indices=faces.ToArray();normals=null;
                }
                string path=Folder+"/Geometry/"+node.name.Replace('/','_')+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool fresh=mesh==null;if(fresh)mesh=new Mesh();else mesh.Clear();mesh.name=node.name;mesh.indexFormat=vertices.Length>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.vertices=vertices;if(normals!=null)mesh.normals=normals;mesh.triangles=indices;if(normals==null)mesh.RecalculateNormals();mesh.RecalculateBounds();if(fresh)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
                renderer.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);renderer.transform.localScale=Vector3.one;renderer.GetComponent<MeshFilter>().sharedMesh=mesh;repaired++;
            }
            Debug.Log("CONTROLROOM_GEOMETRY_REPAIRED: "+repaired+" curved meshes sourced from original GLB triangles.");
        }
    }
}
