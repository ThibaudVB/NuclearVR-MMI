using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class NuclearPlantExteriorBuilder
    {
        const string Third="Assets/NuclearShift/ThirdParty/";
        static string output;
        static Transform root;
        static Material city;
        static readonly Dictionary<string,Material> converted=new Dictionary<string,Material>();
        static readonly HashSet<string> used=new HashSet<string>();
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Build blue-sky exterior")]
        public static void BuildMenu() { if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())BuildBatch(); }
        public static void BuildBatch()
        {
            used.Clear();converted.Clear();
            output=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor");
            AssetDatabase.CreateFolder("Assets/NuclearShift",Path.GetFileName(output));
            AssetDatabase.CreateFolder(output,"Materials");AssetDatabase.CreateFolder(output,"Prefabs");
            if(!AssetDatabase.CopyAsset("Assets/NuclearShift/Imported/NuclearPlant.unity",output+"/NuclearPlant.unity"))throw new IOException("Generate imported edition first.");
            var scene=EditorSceneManager.OpenScene(output+"/NuclearPlant.unity");
            root=new GameObject("NuclearPlant_Exterior").transform;
            city=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));city.name="IndustrialPaletteURP";
            city.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Third+"KenneyIndustrial/Models/Textures/colormap.png"));city.enableInstancing=true;
            AssetDatabase.CreateAsset(city,output+"/Materials/IndustrialPalette.mat");
            var ground=Place("KenneySpace/Models/terrain.fbx",new Vector3(0,-.08f,60),new Vector3(600,.18f,600));
            var grass=new Material(Shader.Find("Universal Render Pipeline/Unlit"));grass.name="ExteriorGrassTint";grass.SetColor("_BaseColor",new Color(.29f,.42f,.22f));grass.enableInstancing=true;
            AssetDatabase.CreateAsset(grass,output+"/Materials/GrassTint.mat");foreach(var r in ground.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>grass).ToArray();
            ColliderAt(root,new Vector3(0,-.24f,60),new Vector3(600,.32f,600));
            // Authored full nuclear power plant model: two complete sites, each with its original towers and switchyard.
            Place("Exterior/NuclearSite/NuclearSite.fbx",new Vector3(150,0,100),new Vector3(220,68,135));
            Place("Exterior/NuclearSite/NuclearSite.fbx",new Vector3(-150,0,180),new Vector3(180,56,110),new Vector3(0,-20,0));
            Place("KenneyIndustrial/Models/building-f.fbx",new Vector3(38,0,22),new Vector3(22,12,16),Vector3.zero,true,true);
            Place("KenneyIndustrial/Models/building-l.fbx",new Vector3(43,0,-25),new Vector3(25,10,18),Vector3.zero,true,true);
            Place("KenneyIndustrial/Models/building-c.fbx",new Vector3(-30,0,37),new Vector3(17,9,16),Vector3.zero,true,true);
            for(int i=0;i<4;i++)Place("KenneyIndustrial/Models/detail-tank-large.fbx",new Vector3(25+i*7,0,48),new Vector3(5,8,5),Vector3.zero,true,true);
            for(int i=0;i<3;i++)Place("KenneyIndustrial/Models/shipping-container-a.fbx",new Vector3(22+i*6,0,-15),new Vector3(5,2.7f,2.5f),new Vector3(0,90,0),true,true);
            for(int i=0;i<7;i++)Place("KenneySpace/Models/pipe_straight.fbx",new Vector3(25+i*5,.2f,36),new Vector3(.8f,.9f,5),new Vector3(0,90,0));
            var asphalt=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));asphalt.name="AsphaltTint";asphalt.SetColor("_BaseColor",new Color(.12f,.14f,.16f));
            AssetDatabase.CreateAsset(asphalt,output+"/Materials/Asphalt.mat");
            for(int i=0;i<10;i++)
            {
                var tile=Place("KenneySpaceStation/Models/floor.fbx",new Vector3(20+i*8,-.055f,-4),new Vector3(8,.08f,5));
                foreach(var r in tile.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>asphalt).ToArray();
            }
            for(int i=0;i<7;i++)
            {
                var tile=Place("KenneySpaceStation/Models/floor.fbx",new Vector3(16,-.055f,4+i*8),new Vector3(5,.08f,8));
                foreach(var r in tile.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>asphalt).ToArray();
            }
            OpenExitAndWindow();
            Sky();ValidateExit();
            // Do not bake or alter existing interior lightmaps. Outdoor sunlight is limited to the exterior render layer.
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(output+"/ExteriorReport.txt","Blue-sky exterior. Existing interior and XR setup copied unchanged, except one new service exit and one maintenance observation window.\nOutdoor meshes are imported models, no authored geometry.\nSunlight limited to exterior layer 2; simplified physical colliders remain on layer 0. No realtime shadows. Existing interior lightmaps reused.\nSources (CC0):\nhttps://kenney.nl/assets/city-kit-industrial\nhttps://www.innerscene.com/tools/library/3d-parts/nuclear-power-plant-site-with-two-cooling-towers-a866e863\n\nUsed models:\n"+string.Join("\n",used.OrderBy(x=>x))+"\nExterior triangles: "+root.GetComponentsInChildren<MeshFilter>().Sum(f=>f.sharedMesh==null?0:f.sharedMesh.triangles.Length/3)+"\nExit capsule check passed. Quest profiling pending.\n");
            AssetDatabase.Refresh();Debug.Log("Exterior generated: "+output);
            NuclearPlantLayoutEditor.ApplyScene(output+"/NuclearPlant.unity");
        }
        static GameObject Place(string path,Vector3 position,Vector3 size,Vector3 rotation=default,bool industrial=false,bool solid=false)
        {
            string assetPath=Third+path;used.Add(assetPath);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);if(asset==null)throw new FileNotFoundException(assetPath);
            var wrapper=new GameObject(Path.GetFileNameWithoutExtension(path));
            var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
            var rs=model.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
            model.transform.localScale=Vector3.Scale(model.transform.localScale,new Vector3(size.x/Mathf.Max(.001f,b.size.x),size.y/Mathf.Max(.001f,b.size.y),size.z/Mathf.Max(.001f,b.size.z)));
            b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);model.transform.localPosition-=new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in rs)
            {
                r.gameObject.layer=2; // Built-in layer; never edit project layers or XR collision masks.
                r.sharedMaterials=r.sharedMaterials.Select(m=>industrial?city:Convert(m)).ToArray();
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
            }
            if(solid)ColliderAt(wrapper.transform,Vector3.up*size.y/2,size);
            var prefab=PrefabUtility.SaveAsPrefabAsset(wrapper,AssetDatabase.GenerateUniqueAssetPath(output+"/Prefabs/"+wrapper.name+".prefab"));Object.DestroyImmediate(wrapper);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);instance.transform.localPosition=position;instance.transform.localEulerAngles=rotation;
            return instance;
        }
        static Material Convert(Material original)
        {
            string key=original==null?"Default":original.name;
            if(converted.TryGetValue(key,out var existing))return existing;
            var m=new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));m.name="Exterior_"+key;
            m.SetColor("_BaseColor",original!=null?original.color:Color.gray);m.enableInstancing=true;
            if(original!=null && original.mainTexture!=null)m.SetTexture("_BaseMap",original.mainTexture);
            AssetDatabase.CreateAsset(m,AssetDatabase.GenerateUniqueAssetPath(output+"/Materials/"+m.name.Replace('/','_')+".mat"));converted[key]=m;return m;
        }
        static void ColliderAt(Transform parent,Vector3 pos,Vector3 size)
        {var t=new GameObject("CollisionOnly").transform;t.SetParent(parent,false);t.localPosition=pos;t.gameObject.AddComponent<BoxCollider>().size=size;}
        static void OpenExitAndWindow()
        {
            var spine=GameObject.Find("04_Corridors").transform;
            foreach(Transform child in spine.Cast<Transform>().ToArray())
                if(Mathf.Abs(child.localPosition.x-16)<.05f && Mathf.Abs(child.localPosition.z+4)<.05f)Object.DestroyImmediate(child.gameObject);
            var frame=Place("KenneySpaceStation/Models/wall-door.fbx",new Vector3(16,0,-4),new Vector3(2,2.8f,.3f),new Vector3(0,90,0));
            // The imported doorway has an open mesh; no collider across its opening.
            var room=GameObject.Find("03_Maintenance").transform;
            foreach(Transform child in room.Cast<Transform>().ToArray())
                if(Mathf.Abs(child.localPosition.x-14)<.05f)Object.DestroyImmediate(child.gameObject);
            Place("KenneySpaceStation/Models/wall-window-frame.fbx",new Vector3(14,.9f,0),new Vector3(6,1.8f,.18f),new Vector3(0,90,0));
            Place("KenneySpaceStation/Models/wall.fbx",new Vector3(14,0,0),new Vector3(6,.9f,.2f),new Vector3(0,90,0));
            Place("KenneySpaceStation/Models/wall.fbx",new Vector3(14,2.7f,0),new Vector3(6,.7f,.2f),new Vector3(0,90,0));
            ColliderAt(root,new Vector3(14,1.7f,0),new Vector3(.2f,3.4f,6));
        }
        static void Sky()
        {
            var sky=new Material(Shader.Find("Skybox/Procedural"));sky.name="ClearBlueSky";
            sky.SetColor("_SkyTint",new Color(.5f,.5f,.5f));sky.SetColor("_GroundColor",new Color(.5f,.62f,.7f));sky.SetFloat("_AtmosphereThickness",.8f);sky.SetFloat("_Exposure",1.25f);
            AssetDatabase.CreateAsset(sky,output+"/Materials/BlueSky.mat");RenderSettings.skybox=sky;
            var go=new GameObject("ExteriorSun_NoRealtimeShadows");go.transform.SetParent(root,false);go.transform.rotation=Quaternion.Euler(45,-35,0);
            var light=go.AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(1,.97f,.9f);light.intensity=1.15f;light.shadows=LightShadows.None;light.cullingMask=1<<2;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.55f,.66f,.78f);RenderSettings.ambientEquatorColor=new Color(.38f,.43f,.46f);RenderSettings.ambientGroundColor=new Color(.2f,.24f,.2f);
            RenderSettings.sun=light;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.65f,.79f,.9f);RenderSettings.fogStartDistance=160;RenderSettings.fogEndDistance=550;
        }
        static void ValidateExit()
        {
            Physics.SyncTransforms();
            for(float x=14.5f;x<=23;x+=.2f)
            {
                foreach(var col in Physics.OverlapCapsule(new Vector3(x,.3f,-4),new Vector3(x,1.5f,-4),.22f))
                    if(col.transform.IsChildOf(root)||col.transform.IsChildOf(GameObject.Find("NuclearPlant_ImportedEnvironment").transform))throw new InvalidOperationException("Blocked exit at "+x+": "+col.name);
            }
            Debug.Log("Exterior exit capsule check passed.");
        }
    }
}
