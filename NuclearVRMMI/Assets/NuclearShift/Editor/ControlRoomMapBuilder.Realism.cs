using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static partial class ControlRoomMapBuilder
    {
        static void EnhanceEnvironment()
        {
            EnsureFolder(Folder+"/DetailMeshes");EnsureFolder(Folder+"/Textures");
            var grain=new Texture2D(256,256,TextureFormat.RGB24,false);
            for(int y=0;y<256;y++)for(int x=0;x<256;x++)
            {float v=.965f+Mathf.PerlinNoise(x*.045f,y*.045f)*.025f+Mathf.PerlinNoise(x*.73f,y*.73f)*.01f;grain.SetPixel(x,y,new Color(v,v,v));}
            grain.Apply();string texturePath=Folder+"/Textures/SurfaceGrain.png";File.WriteAllBytes(texturePath,grain.EncodeToPNG());Object.DestroyImmediate(grain);AssetDatabase.ImportAsset(texturePath);
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            string[] surfaces={"Bureau_Vert","Bureau_Vert_Fonce","Tour_Beton","Mur","Mur_Bas","Sol","Sol_Clair","Armoire","Gris_Sombre"};
            foreach(string name in surfaces)
            {var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Materials/"+name+".mat");if(mat==null)continue;mat.SetTexture("_BaseMap",texture);mat.SetFloat("_Smoothness",name.StartsWith("Bureau")?.38f:name=="Tour_Beton"?.07f:.18f);EditorUtility.SetDirty(mat);}
            foreach(var r in parts.Values.Where(r=>r.sharedMaterials.Any(m=>surfaces.Contains(m.name))))
            {
                var filter=r.GetComponent<MeshFilter>();var original=filter.sharedMesh;var vertices=original.vertices;var normals=original.normals;var uv=new Vector2[vertices.Length];
                for(int i=0;i<uv.Length;i++){var v=r.transform.TransformPoint(vertices[i]);var n=r.transform.TransformDirection(normals[i]);uv[i]=Mathf.Abs(n.y)>.6f?new Vector2(v.x,v.z):Mathf.Abs(n.x)>.6f?new Vector2(v.z,v.y):new Vector2(v.x,v.y);uv[i]*=2;}
                string path=Folder+"/DetailMeshes/"+r.name.Replace('/','_')+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);var copy=Object.Instantiate(original);copy.uv=uv;if(mesh==null){AssetDatabase.CreateAsset(copy,path);mesh=copy;}else{EditorUtility.CopySerialized(copy,mesh);Object.DestroyImmediate(copy);}filter.sharedMesh=mesh;
            }
            var steel=Material("DetailSteel",new Color(.22f,.25f,.25f),false,.75f,.55f);
            var rubber=Material("DetailRubber",new Color(.015f,.018f,.019f),false,0,.18f);
            var concrete=Material("DetailConcrete",new Color(.30f,.32f,.30f),false,0,.12f);
            var details=G("IndustrialDetails",root);
            // Cabinet access panels and ventilation on the operator side of the island.
            for(int i=-2;i<=2;i++)
            {
                float angle=i*27*Mathf.Deg2Rad;var panel=G("CabinetAccessPanel",details,new Vector3(Mathf.Sin(angle)*.55f,.34f,Mathf.Cos(angle)*.55f),Quaternion.Euler(0,i*27,0));
                Box("PaintedPanel",panel,Vector3.zero,new Vector3(.22f,.40f,.014f),parts["Pupitre_Demi_Cercle_01/0"].sharedMaterial);
                for(int k=0;k<6;k++)Box("VentSlot",panel,new Vector3(0,.10f-k*.017f,-.009f),new Vector3(.15f,.004f,.003f),rubber);
                Box("RecessedHandle",panel,new Vector3(0,-.12f,-.013f),new Vector3(.065f,.012f,.012f),steel);
                foreach(float x in new[]{-.095f,.095f})foreach(float y in new[]{-.18f,.18f})
                {var bolt=GameObject.CreatePrimitive(PrimitiveType.Cylinder);bolt.name="PanelFastener";bolt.transform.SetParent(panel,false);bolt.transform.localPosition=new Vector3(x,y,-.011f);bolt.transform.localRotation=Quaternion.Euler(90,0,0);bolt.transform.localScale=new Vector3(.008f,.002f,.008f);Object.DestroyImmediate(bolt.GetComponent<Collider>());bolt.GetComponent<Renderer>().sharedMaterial=steel;}
            }
            // A coiled receiver cable follows the telephone's local orientation.
            var phone=root.Find("Control_Telephone_Direction_01");var cable=new GameObject("TelephoneCoiledCable").AddComponent<LineRenderer>();cable.transform.SetParent(phone,false);cable.useWorldSpace=false;cable.sharedMaterial=rubber;cable.widthMultiplier=.004f;cable.positionCount=160;
            for(int i=0;i<160;i++){float t=i/159f;cable.SetPosition(i,new Vector3(-.11f+.018f*Mathf.Cos(t*32*Mathf.PI),.02f+.018f*Mathf.Sin(t*32*Mathf.PI),-.04f-t*.18f));}
            // Yard services establish scale beneath the cooling towers.
            for(int i=0;i<3;i++)
            {
                var tank=GameObject.CreatePrimitive(PrimitiveType.Cylinder);tank.name="ServiceWaterTank";tank.transform.SetParent(details,false);tank.transform.position=new Vector3(-7+i*4,2.2f,23);tank.transform.localScale=new Vector3(2.6f,2.2f,2.6f);Object.DestroyImmediate(tank.GetComponent<Collider>());tank.GetComponent<Renderer>().sharedMaterial=concrete;
                Box("TankConcretePlinth",details,new Vector3(-7+i*4,.15f,23),new Vector3(3.2f,.3f,3.2f),concrete);
                var pipe=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pipe.name="CoolingServicePipe";pipe.transform.SetParent(details,false);pipe.transform.SetPositionAndRotation(new Vector3(-7+i*4,.65f,17),Quaternion.Euler(90,0,0));pipe.transform.localScale=new Vector3(.20f,5,.20f);Object.DestroyImmediate(pipe.GetComponent<Collider>());pipe.GetComponent<Renderer>().sharedMaterial=steel;
            }
            for(int i=0;i<7;i++)
            {float x=-12+i*4;Box("YardBollard",details,new Vector3(x,.55f,13),new Vector3(.08f,1.1f,.08f),steel);var light=G("YardLamp",details,new Vector3(x,1.1f,13)).gameObject.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.72f,.38f);light.range=4;light.intensity=.65f;}
            // Formwork seams and radial supports make the tower shells read at a distance.
            for(int tower=1;tower<=2;tower++)
            {
                var b=P("Tour_Refroidissement_0"+tower).bounds;
                for(int ring=0;ring<7;ring++)
                {
                    float h=ring/6f;float radius=h<.46f?Mathf.Lerp(14.4f,10.4f,h/.46f):h<.73f?Mathf.Lerp(10.4f,9.6f,(h-.46f)/.27f):Mathf.Lerp(9.6f,11.2f,(h-.73f)/.27f);
                    var seam=new GameObject("ConcretePourJoint").AddComponent<LineRenderer>();seam.transform.SetParent(details,false);seam.sharedMaterial=concrete;seam.loop=true;seam.widthMultiplier=.035f;seam.positionCount=64;
                    for(int k=0;k<64;k++){float a=k*Mathf.PI*2/64;seam.SetPosition(k,new Vector3(b.center.x+Mathf.Cos(a)*(radius+.02f),b.min.y+h*b.size.y,b.center.z+Mathf.Sin(a)*(radius+.02f)));}
                }
                for(int k=0;k<16;k++){float a=k*Mathf.PI*2/16;Box("TowerBaseSupport",details,new Vector3(b.center.x+Mathf.Cos(a)*13.5f,.6f,b.center.z+Mathf.Sin(a)*13.5f),new Vector3(.6f,2.2f,.6f),concrete);}
            }
            var sun=systems.dayNightSun;sun.shadows=LightShadows.Soft;sun.shadowStrength=.7f;QualitySettings.shadowDistance=45;
            foreach(var light in systems.roomLights){light.shadows=LightShadows.Soft;light.shadowStrength=.6f;}
            // Soft, sparse vapour: two small particle systems instead of opaque geometry.
            var puff=new Texture2D(64,64,TextureFormat.RGBA32,false);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f))/31.5f;float a=Mathf.Pow(Mathf.Clamp01(1-d),2);puff.SetPixel(x,y,new Color(1,1,1,a));}
            puff.Apply();string puffPath=Folder+"/Textures/Vapour.png";File.WriteAllBytes(puffPath,puff.EncodeToPNG());Object.DestroyImmediate(puff);AssetDatabase.ImportAsset(puffPath);
            var vapour=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Materials/Vapour.mat");if(vapour==null){vapour=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));AssetDatabase.CreateAsset(vapour,Folder+"/Materials/Vapour.mat");}vapour.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(puffPath));vapour.SetColor("_BaseColor",new Color(.7f,.75f,.8f,.22f));vapour.SetFloat("_Surface",1);vapour.SetFloat("_Blend",0);vapour.SetFloat("_SrcBlend",5);vapour.SetFloat("_DstBlend",10);vapour.SetFloat("_ZWrite",0);vapour.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");vapour.renderQueue=3000;
            for(int i=1;i<=2;i++)
            {var bounds=P("Tour_Refroidissement_0"+i).bounds;var t=G("CoolingTowerVapour",details,new Vector3(bounds.center.x,bounds.max.y,bounds.center.z));var ps=t.gameObject.AddComponent<ParticleSystem>();var main=ps.main;main.startLifetime=12;main.startSpeed=1.5f;main.startSize=6;main.maxParticles=48;main.startColor=new Color(.7f,.76f,.82f,.3f);main.simulationSpace=ParticleSystemSimulationSpace.World;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Circle;shape.radius=3;shape.rotation=new Vector3(-90,0,0);var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=1.8f;velocity.x=.4f;var emission=ps.emission;emission.rateOverTime=2;var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,2));ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapour;ps.Simulate(6,true,true);ps.Play();}
        }
    }
}


