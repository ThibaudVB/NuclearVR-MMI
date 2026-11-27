using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    // Assembly only: every visible mesh is from the credited Kenney packs.
    public static class NuclearPlantImportedBuilder
    {
        const string Third = "Assets/NuclearShift/ThirdParty/";
        static string output;
        static Transform root;
        static Material station, space;
        static readonly Dictionary<string,Material> importedMaterials=new Dictionary<string,Material>();
        static readonly HashSet<string> used = new HashSet<string>();
        static readonly Dictionary<string, GameObject> modules = new Dictionary<string, GameObject>();
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Build imported edition (Kenney)")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildBatch();
        }
        public static void BuildBatch()
        {
            used.Clear(); modules.Clear(); importedMaterials.Clear();
            foreach(string guid in AssetDatabase.FindAssets("t:Model",new[]{Third.TrimEnd('/')}))
            {
                var importer=AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if(importer!=null && !importer.generateSecondaryUV) { importer.generateSecondaryUV=true;importer.SaveAndReimport(); }
            }
            output=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Imported");
            AssetDatabase.CreateFolder("Assets/NuclearShift",Path.GetFileName(output));
            AssetDatabase.CreateFolder(output,"Prefabs");
            AssetDatabase.CreateFolder(output,"Materials");
            AssetDatabase.CopyAsset("Assets/Scenes/BasicScene.unity",output+"/NuclearPlant.unity");
            var scene=EditorSceneManager.OpenScene(output+"/NuclearPlant.unity");
            foreach(var go in scene.GetRootGameObjects()) if(go.name=="Plane" || go.name=="Directional Light") Object.DestroyImmediate(go);
            root=new GameObject("NuclearPlant_ImportedEnvironment").transform;
            station=Atlas("KenneySpaceStation"); space=Atlas("KenneySpace");
            Room("01_ControlRoom",0,0,8,6,3.4f,true);
            Room("02_ReactorHall",0,9,12,12,6,false);
            Room("03_Maintenance",10,0,8,6,3.4f,false);
            var hall=Group("04_Corridors");
            Floors(hall,5,-4,22,2);
            Floors(hall,-5,0,2,6);
            WallRun(hall,new Vector3(-6,0,-5),new Vector3(16,0,-5),2.8f);
            WallRun(hall,new Vector3(-6,0,-5),new Vector3(-6,0,3),2.8f);
            WallRun(hall,new Vector3(16,0,-5),new Vector3(16,0,-3),2.8f);
            WallRun(hall,new Vector3(-4,0,-3),new Vector3(-.8f,0,-3),2.8f);
            WallRun(hall,new Vector3(.8f,0,-3),new Vector3(9.2f,0,-3),2.8f);
            WallRun(hall,new Vector3(10.8f,0,-3),new Vector3(16,0,-3),2.8f);
            for(float x=-5;x<16;x+=2) Model("floor",hall,new Vector3(x,2.8f,-4),new Vector3(2,.13f,2));
            for(float z=-2;z<3;z+=2) Model("floor",hall,new Vector3(-5,2.8f,z),new Vector3(2,.13f,2));
            for(float x=-4;x<16;x+=2) Model("pipe",hall,new Vector3(x,2.45f,-4.65f),new Vector3(.18f,2,.18f),new Vector3(0,0,90));
            var control=Group("05_OperatorStation");
            // Imported angled consoles arranged as a horseshoe; exit remains behind operator.
            foreach(var p in new[]{new Vector3(0,0,.92f),new Vector3(-.94f,0,.25f),new Vector3(.94f,0,.25f)})
            {
                float yaw=p.x<-.5f?115:p.x>.5f?245:180;
                var desk=Model("desk_computer",control,p,new Vector3(1.34f,.94f,.63f),new Vector3(0,yaw,0),true,true);
                Model("computer-wide",control,p+Vector3.up*.85f,new Vector3(.9f,.48f,.32f),new Vector3(0,yaw,0),false,false);
                var labelPos=p+Quaternion.Euler(0,yaw,0)*new Vector3(0,1.13f,.18f);
                ScreenLabel("R-01 / LOCAL\nSURVEILLANCE\n-- / --",control,labelPos,.055f,yaw-180);
                var commands=new GameObject("Independent_Commands_NoGameplay").transform;
                commands.SetParent(desk.transform,false);
                // Visual switches are imported models; all remain independent non-static objects.
                for(int k=0;k<4;k++) Model("wall-switch",commands,new Vector3(-.38f+k*.24f,.83f,-.18f),new Vector3(.09f,.045f,.09f),new Vector3(-90,0,0),false,false);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Model("display-wall-wide",control,new Vector3(s*2.2f,1.5f,2.65f),new Vector3(1.25f,.65f,.12f),new Vector3(0,180,0),false,false);
                Model("display-wall",control,new Vector3(s*2.2f,2.22f,2.65f),new Vector3(.85f,.5f,.12f),new Vector3(0,180,0),false,false);
                ScreenLabel(s<0?"COOLANT / A\n-- -- --":"POWER / B\n-- -- --",control,new Vector3(s*2.2f,1.83f,2.56f),.065f);
                ScreenLabel("SECTOR 01\nMONITOR",control,new Vector3(s*2.2f,2.48f,2.56f),.055f);
            }
            Model("table",control,new Vector3(2.8f,0,-1.9f),new Vector3(1.6f,.78f,.65f));
            Model("computer-screen",control,new Vector3(2.8f,.78f,-1.85f),new Vector3(.55f,.45f,.3f),new Vector3(0,180,0),false,false);
            Model("chair-armrest",control,new Vector3(2.8f,0,-.95f),new Vector3(.6f,1,.6f),new Vector3(0,180,0),false,true);
            for(int i=0;i<3;i++) Model("computer-system",control,new Vector3(-3.5f,0,1.7f-i*1.2f),new Vector3(.7f,1.85f,.7f),new Vector3(0,90,0));
            Sign("NUCLEAR SHIFT   /   CONTROL 01",control,new Vector3(0,2.93f,2.78f),.18f);
            var reactor=Group("06_ReactorEquipment");
            // Existing authored vessel model, enlarged as a fictional containment vessel, no new mesh.
            Model("machine_barrelLarge",reactor,new Vector3(0,0,9),new Vector3(3.2f,4.4f,3.2f),Vector3.zero,true,true);
            for(int s=-1;s<=1;s+=2)
            {
                Model("machine_generatorLarge",reactor,new Vector3(s*4,0,12.5f),new Vector3(2,1.6f,2.5f),Vector3.zero,true,true);
                for(int i=0;i<4;i++)
                {
                    Model("balcony-floor",reactor,new Vector3(s*3.4f,-.08f,5+i*2),new Vector3(1.4f,.1f,2));
                    Model("balcony-rail",reactor,new Vector3(s*2.65f,.02f,5+i*2),new Vector3(2,1.05f,.12f),new Vector3(0,90,0),false,true);
                }
                for(int i=0;i<3;i++)
                {
                    Model("pipe",reactor,new Vector3(s*(1.9f+i*.5f),0,9.5f),new Vector3(.3f,4.9f,.3f));
                    Model("pipe-bend",reactor,new Vector3(s*(1.9f+i*.5f),4.7f,9.5f),new Vector3(.6f,.6f,.6f));
                }
            }
            Sign("R-01 / CONTAINMENT",reactor,new Vector3(0,3,14.8f),.24f);
            var maintenance=Group("07_MaintenanceEquipment");
            for(int i=0;i<3;i++) Model("computer-system",maintenance,new Vector3(7+i*1.1f,0,2.5f),new Vector3(.8f,2.1f,.65f),new Vector3(0,180,0));
            Model("machine_generatorLarge",maintenance,new Vector3(12.3f,0,1.5f),new Vector3(2,1.45f,2),Vector3.zero,true,true);
            Model("table-large",maintenance,new Vector3(12.5f,0,-1.8f),new Vector3(2,.85f,.8f));
            Model("computer-wide",maintenance,new Vector3(12.5f,.85f,-1.8f),new Vector3(.9f,.55f,.4f));
            for(int i=0;i<3;i++) Model("container-wide",maintenance,new Vector3(6.6f,0,-1+i),new Vector3(.8f,.65f,.75f));
            Sign("03 / MAINTENANCE",maintenance,new Vector3(10,2.7f,2.8f),.18f);
            Lighting();
            Validate();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            var filters=root.GetComponentsInChildren<MeshFilter>();
            File.WriteAllText(output+"/AssetsAndLicense.txt","Imported edition — every visible mesh is an existing Kenney model. No custom geometry.\nCC0 licenses retained in ThirdParty.\nhttps://kenney.nl/assets/space-station-kit\nhttps://kenney.nl/assets/space-kit\n"+string.Join("\n",used.OrderBy(x=>x))+"\nTriangles: "+filters.Sum(f=>f.sharedMesh.triangles.Length/3)+"\nBake lighting before use. Quest profiling pending. Containment vessel repurposes machine_barrelLarge; not a dedicated reactor model.\n");
            AssetDatabase.Refresh();
            Debug.Log("Imported edition generated: "+output);
        }
        static void Validate()
        {
            Physics.SyncTransforms();
            var routes=new[]{new[]{Vector3.zero,new Vector3(0,0,-4),new Vector3(10,0,-4),new Vector3(10,0,0)},new[]{Vector3.zero,new Vector3(0,0,-4),new Vector3(-5,0,-4),new Vector3(-5,0,4),new Vector3(-4,0,5)}};
            foreach(var route in routes)for(int i=1;i<route.Length;i++)
                for(float t=0;t<=1;t+=.02f)
                {
                    Vector3 p=Vector3.Lerp(route[i-1],route[i],t);
                    foreach(var c in Physics.OverlapCapsule(p+Vector3.up*.3f,p+Vector3.up*1.5f,.22f))
                        if(c.transform.IsChildOf(root))throw new InvalidOperationException("Obstructed route: "+p+" "+c.name);
                }
            Debug.Log("Imported edition: circulation capsule checks passed.");
        }
        static Transform Group(string name) { var g=new GameObject(name).transform;g.SetParent(root,false);return g; }
        static Material Atlas(string pack)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            m.name=pack+"_URP";m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Third+pack+"/Models/Textures/colormap.png"));
            m.SetColor("_BaseColor",Color.white);m.enableInstancing=true;
            AssetDatabase.CreateAsset(m,output+"/Materials/"+m.name+".mat");return m;
        }
        static GameObject Model(string name,Transform parent,Vector3 pos,Vector3 size,Vector3 rotation=default,bool fromSpace=false,bool solid=false)
        {
            string pack=fromSpace?"KenneySpace":"KenneySpaceStation";
            string path=Third+pack+"/Models/"+name+".fbx";used.Add(path);
            bool movable=parent.name.Contains("Commands") || name.StartsWith("display") || name.StartsWith("desk_");
            string key=pack+name+size.ToString("F3")+movable+solid;
            if(!modules.TryGetValue(key,out var prefab))
            {
                var wrapper=new GameObject(name);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(asset==null) throw new FileNotFoundException(path);
                var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
                var rs=model.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                model.transform.localScale=Vector3.Scale(model.transform.localScale,new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z));
                b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                model.transform.localPosition-=new Vector3(b.center.x,b.min.y,b.center.z);
                foreach(var r in rs)
                {
                    r.sharedMaterials=r.sharedMaterials.Select(m=>fromSpace?Compatible(m):station).ToArray();
                    r.shadowCastingMode=movable?ShadowCastingMode.Off:ShadowCastingMode.On;
                    if(!movable) GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI|StaticEditorFlags.OccludeeStatic);
                }
                if(solid || movable) Collision(wrapper.transform,Vector3.up*size.y/2,size);
                prefab=PrefabUtility.SaveAsPrefabAsset(wrapper,output+"/Prefabs/Module_"+modules.Count+"_"+name+".prefab");
                Object.DestroyImmediate(wrapper);modules[key]=prefab;
            }
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);go.transform.localPosition=pos;go.transform.localEulerAngles=rotation;return go;
        }
        static Material Compatible(Material source)
        {
            string key=source==null?"Default":source.name;
            if(importedMaterials.TryGetValue(key,out var result))return result;
            result=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            result.name="Kenney_"+key;result.SetColor("_BaseColor",source!=null?source.color:Color.gray);result.enableInstancing=true;
            AssetDatabase.CreateAsset(result,output+"/Materials/"+result.name+".mat");importedMaterials[key]=result;return result;
        }
        static void Collision(Transform parent,Vector3 pos,Vector3 size)
        {var go=new GameObject("CollisionOnly");go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.AddComponent<BoxCollider>().size=size;}
        static void Floors(Transform p,float x,float z,int w,int d)
        {
            for(int i=0;i<w;i+=2)for(int k=0;k<d;k+=2) Model((i+k)%4==0?"floor-panel":"floor-detail",p,new Vector3(x-w/2f+i+1,-.15f,z-d/2f+k+1),new Vector3(2,.15f,2));
            Collision(p,new Vector3(x,-.15f,z),new Vector3(w,.3f,d));
        }
        static void WallRun(Transform p,Vector3 a,Vector3 b,float height)
        {
            float distance=Vector3.Distance(a,b);int n=Mathf.CeilToInt(distance/2);float yaw=Mathf.Abs(a.x-b.x)<.01f?90:0;
            for(int i=0;i<n;i++) Model(i%3==1?"wall-banner":"wall",p,Vector3.Lerp(a,b,(i+.5f)/n),new Vector3(distance/n,height,.3f),new Vector3(0,yaw,0));
            var t=new GameObject("WallCollider").transform;t.SetParent(p,false);t.localPosition=(a+b)/2+Vector3.up*height/2;t.localEulerAngles=new Vector3(0,yaw,0);Collision(t,Vector3.zero,new Vector3(distance,height,.28f));
        }
        static void Room(string name,float x,float z,int w,int d,float h,bool window)
        {
            var p=Group(name);Floors(p,x,z,w,d);
            for(int i=0;i<w;i+=2)for(int k=0;k<d;k+=2)Model("floor",p,new Vector3(x-w/2f+i+1,h,z-d/2f+k+1),new Vector3(2,.12f,2));
            WallRun(p,new Vector3(x-w/2,0,z-d/2),new Vector3(x-w/2,0,z+d/2),h);
            WallRun(p,new Vector3(x+w/2,0,z-d/2),new Vector3(x+w/2,0,z+d/2),h);
            if(window)
            {
                Model("wall-window-frame",p,new Vector3(0,.95f,3),new Vector3(6,1.85f,.18f));
                WallRun(p,new Vector3(-4,0,3),new Vector3(-3,0,3),h);WallRun(p,new Vector3(3,0,3),new Vector3(4,0,3),h);
                Model("wall",p,new Vector3(0,0,3),new Vector3(6,.95f,.18f));
                Model("wall",p,new Vector3(0,2.8f,3),new Vector3(6,.6f,.18f));
                Collision(p,new Vector3(0,1.85f,3),new Vector3(6,3.7f,.12f));
            }
            else WallRun(p,new Vector3(x-w/2,0,z+d/2),new Vector3(x+w/2,0,z+d/2),h);
            if(name.Contains("Reactor"))
            {
                WallRun(p,new Vector3(4,0,3),new Vector3(6,0,3),h);
                Model("wall",p,new Vector3(0,3.4f,3),new Vector3(8,2.6f,.18f));
                Door(p,-5,3);
            }
            else
            {
                WallRun(p,new Vector3(x-w/2,0,z-d/2),new Vector3(x-1,0,z-d/2),h);
                WallRun(p,new Vector3(x+1,0,z-d/2),new Vector3(x+w/2,0,z-d/2),h);
                Door(p,x,z-d/2);
            }
        }
        static void Door(Transform p,float x,float z)
        {
            Model("wall-door",p,new Vector3(x,0,z),new Vector3(2,2.8f,.3f));
            // Opening in the imported doorway mesh; collider jambs leave 1.4m clear.
            Collision(p,new Vector3(x-.85f,1.2f,z),new Vector3(.3f,2.4f,.25f));
            Collision(p,new Vector3(x+.85f,1.2f,z),new Vector3(.3f,2.4f,.25f));
        }
        static void Sign(string text,Transform p,Vector3 pos,float size)
        {
            var go=new GameObject(text);go.transform.SetParent(p,false);go.transform.localPosition=pos;
            var tmp=go.AddComponent<TextMeshPro>();tmp.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");tmp.text=text;tmp.fontSize=size*10;tmp.alignment=TextAlignmentOptions.Center;tmp.rectTransform.sizeDelta=new Vector2(7,1);
        }
        static void ScreenLabel(string text,Transform p,Vector3 pos,float size,float yaw=0)
        {
            Sign(text,p,pos,size);
            var t=p.GetChild(p.childCount-1);t.localEulerAngles=new Vector3(0,yaw,0);
            var tmp=t.GetComponent<TextMeshPro>();tmp.color=new Color(.035f,.065f,.08f);
        }
        static void Lighting()
        {
            RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.35f,.4f,.45f);RenderSettings.ambientEquatorColor=new Color(.2f,.24f,.26f);RenderSettings.ambientGroundColor=new Color(.12f,.13f,.15f);
            var settings=new LightingSettings { bakedGI=true,realtimeGI=false,lightmapResolution=16,lightmapMaxSize=1024,directionalityMode=LightmapsMode.NonDirectional,indirectSampleCount=128,environmentSampleCount=64 };
            AssetDatabase.CreateAsset(settings,output+"/Lighting.lighting");Lightmapping.lightingSettings=settings;
            var p=Group("08_BakedLighting");
            foreach(var pos in new[]{new Vector3(-2,2.8f,0),new Vector3(2,2.8f,0),new Vector3(-3,4.5f,7),new Vector3(3,4.5f,11),new Vector3(8,2.8f,0),new Vector3(12,2.8f,0),new Vector3(-4,2.3f,-4),new Vector3(3,2.3f,-4),new Vector3(11,2.3f,-4)})
            {
                var go=new GameObject("BakedLight");go.transform.SetParent(p,false);go.transform.position=pos;
                var l=go.AddComponent<Light>();l.type=LightType.Point;l.lightmapBakeType=LightmapBakeType.Baked;l.intensity=5;l.range=pos.z>3?10:6;l.color=pos.z>3?new Color(.65f,.9f,1):new Color(1,.92f,.8f);l.shadows=LightShadows.Soft;
            }
            var probe=p.gameObject.AddComponent<LightProbeGroup>();var points=new List<Vector3>();
            for(int x=-4;x<=14;x+=2)for(int z=-4;z<=14;z+=2)foreach(float y in new[]{.5f,1.6f,2.5f}) if(z<3 || x<6)points.Add(new Vector3(x,y,z));
            probe.probePositions=points.ToArray();
        }
    }
}
