using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class NuclearPlantLayoutEditor
    {
        const string ScenePath="Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        static string folder;
        static Transform additions;
        static Material station;
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Apply front exterior window and right reactor")]
        public static void ApplyMenu(){if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())ApplyBatch();}
        public static void ApplyBatch()=>ApplyScene(ScenePath);
        public static void ApplyScene(string scenePath)
        {
            var scene=EditorSceneManager.OpenScene(scenePath);
            if(GameObject.Find("Layout_FrontExterior_RightReactor")!=null){Debug.Log("Requested layout is already applied.");return;}
            string backup=AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(scenePath).Replace('\\','/')+"/NuclearPlant_BeforeLayout.unity");
            if(!AssetDatabase.CopyAsset(scenePath,backup))throw new IOException("Could not back up current scene.");
            folder=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/FrontWindowLayout");
            AssetDatabase.CreateFolder("Assets/NuclearShift",Path.GetFileName(folder));
            additions=new GameObject("Layout_FrontExterior_RightReactor").transform;
            station=AssetDatabase.LoadAssetAtPath<Material>("Assets/NuclearShift/Imported/Materials/KenneySpaceStation_URP.mat");
            Move("02_ReactorHall",new Vector3(12,0,-5));
            Move("06_ReactorEquipment",new Vector3(12,0,-7));
            Move("03_Maintenance",new Vector3(-20,0,0));Move("07_MaintenanceEquipment",new Vector3(-20,0,0));
            var exterior=GameObject.Find("NuclearPlant_Exterior").transform;
            foreach(Transform t in exterior)
            {
                if(Mathf.Abs(t.position.x-14)<.05f && Mathf.Abs(t.position.z)<.05f)t.position+=Vector3.left*20;
                if(t.name.StartsWith("NuclearSite") && Mathf.Abs(t.position.x-150)<.1f)t.position=new Vector3(0,0,120);
            }
            // Close the former shared control-room observation opening on the relocated reactor hall.
            WallLine(new Vector3(8,0,-2),new Vector3(16,0,-2),3.4f);
            Asset("wall",new Vector3(7,2.8f,-2),new Vector3(2,3.2f,.2f));
            Collision(new Vector3(7,4.4f,-2),new Vector3(2,3.2f,.2f));
            // Wide side observation gallery: the reactor stays enclosed on both sides of a sealed bay.
            Cut(GameObject.Find("01_ControlRoom").transform,t=>Mathf.Abs(t.position.x-4)<.05f);
            var hall=GameObject.Find("02_ReactorHall").transform;
            Cut(hall,t=>Mathf.Abs(t.position.x-6)<.05f);
            WallLine(new Vector3(6,0,2),new Vector3(6,0,10),6);
            for(int s=-1;s<=1;s+=2)WallLine(new Vector3(4,0,s*2),new Vector3(4,0,s*3),3.4f);
            Window(4,0,4,3.4f);Window(6,0,4,6);
            Asset("floor",new Vector3(5,-.12f,0),new Vector3(2,.12f,4));
            Asset("floor",new Vector3(5,3.4f,0),new Vector3(2,.12f,4));
            WallLine(new Vector3(4,0,-2),new Vector3(6,0,-2),3.4f);
            WallLine(new Vector3(4,0,2),new Vector3(6,0,2),3.4f);
            // Reconnect the relocated hall's existing south door to the service corridor.
            var spine=GameObject.Find("04_Corridors").transform;
            Cut(spine,t=>Mathf.Abs(t.position.z+3)<.05f && t.position.x>.79f && t.position.x<9.21f);
            WallLine(new Vector3(.8f,0,-3),new Vector3(6,0,-3),2.8f);
            WallLine(new Vector3(8,0,-3),new Vector3(9.2f,0,-3),2.8f);
            Floor(new Vector3(7,0,-2.5f),new Vector3(2,.15f,1));
            Asset("floor",new Vector3(7,2.8f,-2.5f),new Vector3(2,.12f,1));
            WallLine(new Vector3(6,0,-3),new Vector3(6,0,-2),2.8f);
            WallLine(new Vector3(8,0,-3),new Vector3(8,0,-2),2.8f);
            // Maintenance now occupies the left wing; extend the service spine to its existing door.
            Floor(new Vector3(-10,0,-4),new Vector3(8,.15f,2));
            Asset("floor",new Vector3(-10,2.8f,-4),new Vector3(8,.12f,2));
            Cut(spine,t=>Mathf.Abs(t.position.x+6)<.05f);
            WallLine(new Vector3(-14,0,-5),new Vector3(-6,0,-5),2.8f);
            WallLine(new Vector3(-14,0,-5),new Vector3(-14,0,-3),2.8f);
            WallLine(new Vector3(-14,0,-3),new Vector3(-10.8f,0,-3),2.8f);
            WallLine(new Vector3(-9.2f,0,-3),new Vector3(-6,0,-3),2.8f);
            // The old branch to the previous reactor position is now a closed service recess.
            WallLine(new Vector3(-6,0,-3),new Vector3(-6,0,3),2.8f);
            WallLine(new Vector3(-6,0,3),new Vector3(-4,0,3),2.8f);
            Label("REACTEUR / R-01",new Vector3(3.8f,2.95f,0),90);
            var vessel=GameObject.Find("06_ReactorEquipment").transform.Cast<Transform>().First(t=>t.name.EndsWith("machine_barrelLarge"));
            var glow=new Material(Shader.Find("Universal Render Pipeline/Lit"));glow.name="ReactorIncandescent";
            glow.SetColor("_BaseColor",new Color(1,.18f,.015f));glow.SetColor("_EmissionColor",new Color(1,.13f,.008f)*6);glow.EnableKeyword("_EMISSION");glow.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
            AssetDatabase.CreateAsset(glow,folder+"/ReactorIncandescent.mat");
            foreach(var r in vessel.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(m=>m!=null && (m.name.Contains("metalRed")||m.name=="Kenney_metal")?glow:m).ToArray();
            var label=GameObject.Find("06_ReactorEquipment").GetComponentsInChildren<TMP_Text>().FirstOrDefault();if(label!=null)label.transform.position+=Vector3.forward*2;
            Lighting();Validate();
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(folder+"/LayoutReport.txt","Front (+Z): exterior through original main observation bay; right (+X): enclosed reactor hall, core at (12,0,2). Left (-X): maintenance.\nIncandescent reactor is a static emissive visual only: no simulation, animation or interaction logic.\nOriginal Outdoor scene backed up before changes. Rig, XR scripts and project settings preserved. Imported meshes reused.\n");
            Debug.Log("Layout corrected and saved: "+scenePath+"; assets: "+folder);
        }
        static void Move(string name,Vector3 delta){var go=GameObject.Find(name);if(go==null)throw new InvalidOperationException(name);go.transform.position+=delta;}
        static void Cut(Transform parent,Func<Transform,bool> predicate)
        {
            foreach(var t in parent.Cast<Transform>().ToArray())if(predicate(t))Object.DestroyImmediate(t.gameObject);
        }
        static void Asset(string name,Vector3 pos,Vector3 size,float yaw=0)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NuclearShift/ThirdParty/KenneySpaceStation/Models/"+name+".fbx");
            var wrapper=new GameObject(name+"_Layout");var model=(GameObject)PrefabUtility.InstantiatePrefab(source,wrapper.transform);
            var rs=model.GetComponentsInChildren<Renderer>();Bounds b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
            model.transform.localScale=Vector3.Scale(model.transform.localScale,new Vector3(size.x/Mathf.Max(.001f,b.size.x),size.y/Mathf.Max(.001f,b.size.y),size.z/Mathf.Max(.001f,b.size.z)));
            b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);model.transform.localPosition-=new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in rs){r.sharedMaterials=r.sharedMaterials.Select(_=>station).ToArray();r.shadowCastingMode=ShadowCastingMode.On;GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);}
            wrapper.transform.SetParent(additions,false);wrapper.transform.localPosition=pos;wrapper.transform.localEulerAngles=new Vector3(0,yaw,0);
        }
        static void Collision(Vector3 p,Vector3 size,float yaw=0)
        {var t=new GameObject("CollisionOnly_Layout").transform;t.SetParent(additions,false);t.position=p;t.localEulerAngles=new Vector3(0,yaw,0);t.gameObject.AddComponent<BoxCollider>().size=size;}
        static void Floor(Vector3 p,Vector3 size){Asset("floor",p-Vector3.up*size.y,size);Collision(p-Vector3.up*size.y/2,size);}
        static void WallLine(Vector3 a,Vector3 b,float height)
        {
            int n=Mathf.CeilToInt(Vector3.Distance(a,b)/2);float length=Vector3.Distance(a,b);float yaw=Mathf.Abs(a.x-b.x)<.01f?90:0;
            for(int i=0;i<n;i++)Asset("wall",Vector3.Lerp(a,b,(i+.5f)/n),new Vector3(length/n,height,.2f),yaw);
            Collision((a+b)*.5f+Vector3.up*height/2,new Vector3(length,height,.2f),yaw);
        }
        static void Window(float x,float z,float width,float height)
        {
            Asset("wall-window-frame",new Vector3(x,.9f,z),new Vector3(width,1.8f,.18f),90);
            Asset("wall",new Vector3(x,0,z),new Vector3(width,.9f,.2f),90);
            Asset("wall",new Vector3(x,2.7f,z),new Vector3(width,height-2.7f,.2f),90);
            Collision(new Vector3(x,height/2,z),new Vector3(.15f,height,width));
        }
        static void Label(string text,Vector3 pos,float yaw)
        {
            var t=new GameObject(text).transform;t.SetParent(additions,false);t.position=pos;t.localEulerAngles=new Vector3(0,yaw,0);
            var tmp=t.gameObject.AddComponent<TextMeshPro>();tmp.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");tmp.text=text;tmp.fontSize=1.3f;tmp.alignment=TextAlignmentOptions.Center;tmp.rectTransform.sizeDelta=new Vector2(4,.5f);
        }
        static void Lighting()
        {
            foreach(var l in GameObject.Find("08_BakedLighting").GetComponentsInChildren<Light>())
            {
                if(l.transform.position.z>3){l.transform.position+=new Vector3(12,0,-7);l.color=new Color(1,.32f,.08f);l.intensity=6;}
                else if(l.transform.position.z>-3 && l.transform.position.x>6)l.transform.position+=Vector3.left*20;
            }
            var probe=GameObject.Find("08_BakedLighting").GetComponent<LightProbeGroup>();
            probe.probePositions=probe.probePositions.Select(p=>p.z>3?p+new Vector3(12,0,-5):p.x>6&&p.z>-3?p+Vector3.left*20:p).ToArray();
            var settings=Object.Instantiate(Lightmapping.lightingSettings);settings.name="FrontWindowLayoutLighting";AssetDatabase.CreateAsset(settings,folder+"/Lighting.lighting");Lightmapping.lightingSettings=settings;
        }
        static void Validate()
        {
            Physics.SyncTransforms();
            var paths=new[]{new[]{Vector3.zero,new Vector3(0,0,-4),new Vector3(7,0,-4),new Vector3(7,0,0)},new[]{Vector3.zero,new Vector3(0,0,-4),new Vector3(-10,0,-4),new Vector3(-10,0,0)}};
            foreach(var path in paths)for(int i=1;i<path.Length;i++)for(float t=0;t<=1;t+=.02f)
            {
                var p=Vector3.Lerp(path[i-1],path[i],t);
                foreach(var c in Physics.OverlapCapsule(p+Vector3.up*.3f,p+Vector3.up*1.5f,.22f))if(c.transform.IsChildOf(additions)||c.transform.IsChildOf(GameObject.Find("NuclearPlant_ImportedEnvironment").transform))throw new InvalidOperationException("Blocked relocated route: "+p+" "+c.name);
            }
            // Beyond the main bay there must be no indoor reactor-hall collider.
            foreach(var c in Physics.OverlapBox(new Vector3(0,1.8f,8),new Vector3(2,.5f,3)))if(c.transform.IsChildOf(GameObject.Find("02_ReactorHall").transform))throw new InvalidOperationException("Reactor remains in front of window.");
            Debug.Log("Corrected layout: front bay clear; right reactor and left maintenance circulation checks passed.");
        }
    }
}
