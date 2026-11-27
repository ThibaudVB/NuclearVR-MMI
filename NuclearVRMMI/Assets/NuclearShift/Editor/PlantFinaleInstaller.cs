using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Random=System.Random;

namespace NuclearShift.Editor
{
    /// <summary>
    /// One menu: removes the dead legacy rooms, builds a realistic nuclear site outside the window
    /// (two reactor units with containment domes, turbine halls, vent stacks, switchyard, high-voltage line,
    /// fenced and lit perimeter), installs the meltdown sequence and the procedural soundscape, then renders previews.
    /// Re-running it rebuilds the exterior from scratch.
    /// </summary>
    public static class PlantFinaleInstaller
    {
        const string Folder="Assets/NuclearShift/RealPlant";
        const string ExteriorName="RealPlantExterior";
        const string ReportPath="Logs/NuclearShiftFinaleReport.txt";
        static readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
        static readonly List<(Vector2 c,float r)> occupied=new List<(Vector2,float)>();
        static Random rng;
        sealed class Unit{public Transform root,reactor;public GameObject intact,ruin;}

        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Install meltdown, sound and real plant exterior")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Quitter le mode Play d'abord.");
            var scene=EditorSceneManager.GetActiveScene();
            if(!scene.path.EndsWith("Outdoor/NuclearPlant.unity"))throw new InvalidOperationException("Ouvrir d'abord Assets/NuclearShift/Outdoor/NuclearPlant.unity.");
            EditorSceneManager.SaveScene(scene);
            var log=new StringBuilder();
            log.AppendLine("Backup: "+Backup(scene.path));
            NuclearShiftCleanup.RemoveLegacyRooms(scene,log);
            var room=GameObject.Find("SalleDeControle");if(room==null)throw new InvalidOperationException("SalleDeControle introuvable.");
            var game=room.GetComponent<RepairGameController>();var systems=room.GetComponent<RepairMapSystems>();
            if(game==null||systems==null)throw new InvalidOperationException("Contrôleurs du jeu introuvables sur SalleDeControle.");
            EnsureFolder(Folder+"/Materials");
            CreateMaterials();
            var unit=BuildExterior(room.transform,log);
            BoostVapour(room.transform,log);
            WireGame(room,game,systems,unit,log);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            try{Render(room.transform,unit,log);}catch(Exception e){log.AppendLine("Preview failed: "+e.Message);}
            string checks;try{checks=RepairRoundChecks.Run();}catch(Exception e){checks="RULE CHECK FAILED: "+e.Message;}
            log.AppendLine(checks);
            File.WriteAllText(ReportPath,log.ToString());
            Debug.Log("NUCLEAR_FINALE_INSTALLED\n"+log);
            EditorUtility.DisplayDialog("Nuclear Shift","Installation terminée.\nRapport : "+ReportPath,"OK");
        }

        static string Backup(string scenePath)
        {
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","..","NuclearVR-MMI_Archive_2026-11-26","Outdoor"));
            Directory.CreateDirectory(dir);
            string target=Path.Combine(dir,"NuclearPlant_BeforeFinale_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity");
            File.Copy(Path.GetFullPath(scenePath),target);return target;
        }
        static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;var parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}

        // ---------------- Materials ----------------
        static Material Asset(string name,string shader)
        {
            string path=Folder+"/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(m,path);}else if(m.shader.name!=shader)m.shader=Shader.Find(shader);
            mats[name]=m;return m;
        }
        static Material Lit(string name,Color color,float metal=0,float smooth=.2f,Color? emission=null)
        {
            var m=Asset(name,"Universal Render Pipeline/Lit");m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);m.enableInstancing=true;
            if(emission.HasValue){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission.Value);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}else{m.DisableKeyword("_EMISSION");m.SetColor("_EmissionColor",Color.black);}
            EditorUtility.SetDirty(m);return m;
        }
        static Material Particle(string name,bool additive,Color color)
        {
            var m=Asset(name,"Universal Render Pipeline/Particles/Unlit");
            var puff=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NuclearShift/ControlRoomMap/Textures/Vapour.png");if(puff!=null)m.SetTexture("_BaseMap",puff);
            m.SetColor("_BaseColor",color);m.SetFloat("_Surface",1);m.SetFloat("_Blend",additive?2:0);
            m.SetFloat("_SrcBlend",additive?(float)BlendMode.SrcAlpha:(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",additive?(float)BlendMode.One:(float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;
            EditorUtility.SetDirty(m);return m;
        }
        static void CreateMaterials()
        {
            Lit("Concrete",new Color(.64f,.64f,.61f),0,.12f);
            Lit("ConcreteDark",new Color(.38f,.38f,.36f),0,.1f);
            Lit("Cladding",new Color(.30f,.39f,.47f),.35f,.35f);
            Lit("CladdingLight",new Color(.70f,.72f,.72f),.2f,.3f);
            Lit("Roof",new Color(.15f,.16f,.17f),0,.15f);
            Lit("Steel",new Color(.55f,.57f,.60f),.75f,.45f);
            Lit("Transformer",new Color(.26f,.29f,.27f),.4f,.3f);
            Lit("Asphalt",new Color(.07f,.075f,.08f),0,.25f);
            Lit("Grass",new Color(.08f,.13f,.07f),0,.05f);
            Lit("Forest",new Color(.03f,.06f,.035f),0,.02f);
            Lit("StackRed",new Color(.62f,.07f,.05f),0,.3f);
            Lit("StackWhite",new Color(.86f,.86f,.83f),0,.3f);
            Lit("Ruin",new Color(.08f,.065f,.055f),0,.05f);
            Lit("RuinGlow",new Color(.2f,.05f,.02f),0,.1f,new Color(2.2f,.55f,.1f));
            Lit("AviationRed",new Color(.6f,.02f,.02f),0,.3f,new Color(4,.15f,.08f));
            Lit("SodiumLamp",new Color(.9f,.6f,.25f),0,.3f,new Color(3.5f,1.9f,.6f));
            Lit("WindowWarm",new Color(.55f,.45f,.3f),0,.6f,new Color(1.6f,1.15f,.55f));
            Lit("WindowCool",new Color(.35f,.45f,.5f),0,.6f,new Color(.55f,.8f,1.1f));
            var line=Asset("PowerLine","Universal Render Pipeline/Unlit");line.SetColor("_BaseColor",new Color(.30f,.31f,.33f));EditorUtility.SetDirty(line);
            Particle("ExplosionFire",true,new Color(1,.8f,.55f,1));
            Particle("ExplosionSmoke",false,new Color(.5f,.5f,.5f,1));
        }
        static Material M(string name)=>mats[name];

        // ---------------- Geometry helpers ----------------
        static GameObject Prim(PrimitiveType type,string name,Transform parent,Vector3 pos,Vector3 scale,string mat,Quaternion? rot=null,bool isStatic=true)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localRotation=rot??Quaternion.identity;go.transform.localScale=scale;
            var r=go.GetComponent<Renderer>();r.sharedMaterial=M(mat);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(isStatic)GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.BatchingStatic);
            return go;
        }
        static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 size,string mat,bool isStatic=true,Quaternion? rot=null)=>Prim(PrimitiveType.Cube,name,parent,pos,size,mat,rot,isStatic);
        /// <summary>Cylinder standing on its base: radius and height in metres.</summary>
        static GameObject Cyl(string name,Transform parent,Vector3 basePos,float radius,float height,string mat,bool isStatic=true)=>Prim(PrimitiveType.Cylinder,name,parent,basePos+Vector3.up*height/2,new Vector3(radius*2,height/2,radius*2),mat,null,isStatic);
        static GameObject Beam(string name,Transform parent,Vector3 a,Vector3 b,float thickness,string mat){var d=b-a;return Box(name,parent,(a+b)/2,new Vector3(thickness,thickness,d.magnitude),mat,true,Quaternion.LookRotation(d));}
        static Transform Group(string name,Transform parent,Vector3 pos,float yaw=0){var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);return t;}
        static void Lamp(Transform parent,Vector3 pos,float size,string mat,bool isStatic=true)=>Prim(PrimitiveType.Sphere,"Lamp",parent,pos,Vector3.one*size,mat,null,isStatic);
        static void Wire(Transform parent,Vector3 a,Vector3 b,float sag,float width=.22f)
        {
            var lr=new GameObject("Conductor").AddComponent<LineRenderer>();lr.transform.SetParent(parent,false);lr.useWorldSpace=true;lr.sharedMaterial=M("PowerLine");lr.widthMultiplier=width;lr.positionCount=14;lr.shadowCastingMode=ShadowCastingMode.Off;lr.receiveShadows=false;
            for(int i=0;i<14;i++){float s=i/13f;lr.SetPosition(i,Vector3.Lerp(a,b,s)-Vector3.up*sag*4*s*(1-s));}
        }
        static void PointLight(Transform parent,string name,Vector3 worldPos,float range,float intensity,Color color)
        {var l=new GameObject(name).AddComponent<Light>();l.transform.SetParent(parent,true);l.transform.position=worldPos;l.type=LightType.Point;l.range=range;l.intensity=intensity;l.color=color;l.shadows=LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;}

        // ---------------- Site layout ----------------
        /// <summary>Finds a free spot for a footprint near the preferred bearing/distance, outside the yard and away from the towers.</summary>
        static Vector2 Place(float radius,float bearing,float distance)
        {
            Vector2 best=Vector2.zero;float bestCost=float.MaxValue;
            for(float d=Mathf.Max(40,distance-70);d<=Mathf.Min(170,distance+70);d+=3)
            for(float a=bearing-45;a<=bearing+45;a+=2)
            {
                var p=new Vector2(Mathf.Sin(a*Mathf.Deg2Rad),Mathf.Cos(a*Mathf.Deg2Rad))*d;
                if(p.y-radius<36||d+radius>178)continue;
                if(occupied.Any(o=>Vector2.Distance(o.c,p)<o.r+radius+5))continue;
                float cost=Mathf.Abs(d-distance)+1.6f*Mathf.Abs(a-bearing);
                if(cost<bestCost){bestCost=cost;best=p;}
            }
            if(bestCost==float.MaxValue)best=new Vector2(Mathf.Sin(bearing*Mathf.Deg2Rad),Mathf.Cos(bearing*Mathf.Deg2Rad))*distance;
            occupied.Add((best,radius));return best;
        }
        static float Yaw(Vector2 p)=>Mathf.Atan2(p.x,p.y)*Mathf.Rad2Deg;

        static Unit BuildExterior(Transform room,StringBuilder log)
        {
            var old=room.Find(ExteriorName);if(old!=null)Object.DestroyImmediate(old.gameObject);
            var oldRoot=GameObject.Find(ExteriorName);if(oldRoot!=null)Object.DestroyImmediate(oldRoot);
            var site=new GameObject(ExteriorName).transform;
            occupied.Clear();rng=new Random(42);
            // Existing cooling towers from the supplied model.
            foreach(var group in room.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Tour_Refroidissement")).GroupBy(r=>r.name.Split('/')[0]))
            {
                var b=group.First().bounds;foreach(var r in group)b.Encapsulate(r.bounds);
                occupied.Add((new Vector2(b.center.x,b.center.z),Mathf.Max(b.extents.x,b.extents.z)+4));
                log.AppendLine($"Tower {group.Key}: centre {b.center} size {b.size}");
            }
            // Ground, tree line.
            Box("SiteGround",site,new Vector3(0,-.13f,205),new Vector3(700,.1f,400),"Grass");
            for(int i=0;i<40;i++){float a=Mathf.Lerp(-75,75,i/39f)*Mathf.Deg2Rad;float d=172+(float)rng.NextDouble()*6;Prim(PrimitiveType.Sphere,"TreeLine",site,new Vector3(Mathf.Sin(a)*d,2,Mathf.Cos(a)*d),new Vector3(26+(float)rng.NextDouble()*14,10+(float)rng.NextDouble()*8,14),"Forest");}

            var unitA=BuildUnit(site,"Unit1",Place(44,-17,100),true);
            var unitB=BuildUnit(site,"Unit2",Place(44,19,104),false);
            var yardPos=Place(30,46,78);var yardOut=Switchyard(site,yardPos);
            var adminPos=Place(16,-46,60);Admin(site,adminPos);
            PowerLine(site,yardPos,yardOut);
            // Lines from each turbine hall transformer to the switchyard.
            foreach(var u in new[]{unitA,unitB}){var tr=u.root.Find("MainTransformer");if(tr!=null)Wire(site,tr.position+Vector3.up*9,yardOut-Vector3.up*1,6,.18f);}
            Roads(site,new[]{unitA.root.position,unitB.root.position,new Vector3(yardPos.x,0,yardPos.y),new Vector3(adminPos.x,0,adminPos.y)});
            Fence(site);
            log.AppendLine($"Unit1 {unitA.root.position}  Unit2 {unitB.root.position}  Switchyard {yardPos}  Admin {adminPos}");
            int renderers=site.GetComponentsInChildren<Renderer>().Length;log.AppendLine("Exterior renderers: "+renderers+", lights: "+site.GetComponentsInChildren<Light>().Length);
            return unitA;
        }

        static Unit BuildUnit(Transform site,string name,Vector2 p,bool explodes)
        {
            var u=new Unit();u.root=Group(name,site,new Vector3(p.x,0,p.y),Yaw(p));var t=u.root;
            // Containment building: concrete cylinder, ring beam, buttresses, dome, aviation lights.
            u.reactor=Group("ReactorBuilding",t,Vector3.zero);
            u.intact=new GameObject("Intact");u.intact.transform.SetParent(u.reactor,false);var c=u.intact.transform;bool st=!explodes;
            Cyl("Containment",c,Vector3.zero,14,40,"Concrete",st);
            Prim(PrimitiveType.Sphere,"Dome",c,new Vector3(0,40,0),new Vector3(28,20,28),"Concrete",null,st);
            Cyl("RingBeam",c,new Vector3(0,37.5f,0),14.25f,2.2f,"ConcreteDark",st);
            for(int k=0;k<3;k++){float a=(k*120+60)*Mathf.Deg2Rad;Box("Buttress",c,new Vector3(Mathf.Sin(a)*14.1f,20,Mathf.Cos(a)*14.1f),new Vector3(2.4f,40,2.4f),"ConcreteDark",st,Quaternion.Euler(0,k*120+60,0));}
            Box("EquipmentHatch",c,new Vector3(0,8,-13.6f),new Vector3(7,9,1.6f),"ConcreteDark",st);
            Lamp(c,new Vector3(0,50.2f,0),.9f,"AviationRed",st);
            for(int k=0;k<4;k++){float a=k*90*Mathf.Deg2Rad;Lamp(c,new Vector3(Mathf.Sin(a)*14.5f,38.8f,Mathf.Cos(a)*14.5f),.7f,"AviationRed",st);}
            if(explodes)
            {
                u.ruin=new GameObject("Ruin");u.ruin.transform.SetParent(u.reactor,false);var r=u.ruin.transform;
                Cyl("BrokenShell",r,Vector3.zero,14,15,"Ruin",false);Cyl("BurningCore",r,new Vector3(0,15,0),11,.4f,"RuinGlow",false);
                for(int k=0;k<9;k++){float a=k*40*Mathf.Deg2Rad;Box("ShatteredWall",r,new Vector3(Mathf.Sin(a)*13.5f,15+(float)rng.NextDouble()*6,Mathf.Cos(a)*13.5f),new Vector3(5+(float)rng.NextDouble()*5,6+(float)rng.NextDouble()*8,1.4f),"Ruin",false,Quaternion.Euler((float)rng.NextDouble()*40-20,k*40,(float)rng.NextDouble()*50-25));}
                for(int k=0;k<6;k++){float a=(float)rng.NextDouble()*Mathf.PI*2,d=18+(float)rng.NextDouble()*14;Box("Rubble",r,new Vector3(Mathf.Sin(a)*d,1,Mathf.Cos(a)*d),new Vector3(4+(float)rng.NextDouble()*6,2+(float)rng.NextDouble()*3,3+(float)rng.NextDouble()*5),"Ruin",false,Quaternion.Euler(0,(float)rng.NextDouble()*360,(float)rng.NextDouble()*20));}
                u.ruin.SetActive(false);
            }
            // Turbine hall with roof, lit window strips and steam vents.
            var hall=Group("TurbineHall",t,new Vector3(27,0,6));
            Box("Hall",hall,new Vector3(0,12,0),new Vector3(18,24,48),"Cladding");Box("HallRoof",hall,new Vector3(0,24.4f,0),new Vector3(19,.8f,49),"Roof");
            Box("HallBase",hall,new Vector3(0,1.5f,0),new Vector3(18.4f,3,48.4f),"ConcreteDark");
            for(int k=0;k<2;k++)foreach(float side in new[]{-1f,1f})Box("WindowStrip",hall,new Vector3(side*9.06f,7+k*9,0),new Vector3(.12f,1.2f,42),k==0?"WindowWarm":"WindowCool");
            Box("GableWindows",hall,new Vector3(0,16,-24.06f),new Vector3(12,1.4f,.12f),"WindowWarm");
            // Main transformer between hall and switchyard.
            var trf=Group("MainTransformer",t,new Vector3(42,0,-10));Box("Tank",trf,new Vector3(0,3.5f,0),new Vector3(5,7,8),"Transformer");for(int k=0;k<5;k++)Box("Radiator",trf,new Vector3(3,3,-3+k*1.5f),new Vector3(1.2f,5,.3f),"Transformer");
            for(int k=0;k<3;k++)Cyl("Bushing",trf,new Vector3(-1.2f+k*1.2f,7,0),.25f,2.4f,"Steel");
            // Fuel building, electrical building, vent stack.
            Box("FuelBuilding",t,new Vector3(-22,10,2),new Vector3(13,20,22),"CladdingLight");Box("FuelWindows",t,new Vector3(-22,14,-9.06f),new Vector3(9,1,.12f),"WindowCool");
            Box("ElectricalBuilding",t,new Vector3(0,6,-24),new Vector3(26,12,9),"CladdingLight");
            for(int k=0;k<2;k++)Box("OfficeWindows",t,new Vector3(0,3.5f+k*4,-28.56f),new Vector3(22,1.1f,.12f),"WindowWarm");
            var stack=Group("VentStack",t,new Vector3(-15,0,17));Cyl("Stack",stack,Vector3.zero,1.7f,52,"StackWhite");
            for(int k=0;k<4;k++)Cyl("Band",stack,new Vector3(0,52+k*5,0),1.6f,5,k%2==0?"StackRed":"StackWhite");
            Lamp(stack,new Vector3(0,72.6f,0),.8f,"AviationRed");Lamp(stack,new Vector3(0,40,1.8f),.6f,"AviationRed");
            // Night lighting.
            Vector3 towardPlayer=-t.forward;
            PointLight(t,"ReactorFloodlight",t.position+towardPlayer*24+Vector3.up*10,58,34,new Color(1,.72f,.42f));
            PointLight(t,"HallFloodlight",t.TransformPoint(new Vector3(27,8,-26)),36,14,new Color(.85f,.9f,1));
            return u;
        }

        static Vector3 Switchyard(Transform site,Vector2 p)
        {
            var t=Group("Switchyard",site,new Vector3(p.x,0,p.y),Yaw(p));
            Box("GravelPad",t,new Vector3(0,.05f,0),new Vector3(54,.2f,36),"ConcreteDark");
            for(int x=-1;x<=1;x++)for(int z=-1;z<=0;z++){var tr=Group("Transformer",t,new Vector3(x*14,0,z*12-2));Box("Tank",tr,new Vector3(0,2.5f,0),new Vector3(4,5,6),"Transformer");for(int k=0;k<3;k++)Cyl("Bushing",tr,new Vector3(-1+k,5,0),.2f,2,"Steel");}
            for(int g=0;g<4;g++)
            {
                float z=-16+g*10.6f;
                foreach(float x in new[]{-24f,24f})Box("GantryPost",t,new Vector3(x,8,z),new Vector3(.7f,16,.7f),"Steel");
                Box("GantryBeam",t,new Vector3(0,16,z),new Vector3(49,.7f,.7f),"Steel");
            }
            for(int k=-1;k<=1;k++)Wire(t,t.TransformPoint(new Vector3(k*10,15.6f,-16)),t.TransformPoint(new Vector3(k*10,15.6f,15.8f)),.8f,.16f);
            Box("ControlKiosk",t,new Vector3(-20,2.5f,-14),new Vector3(8,5,5),"CladdingLight");Box("KioskWindow",t,new Vector3(-20,3,-16.56f),new Vector3(5,1,.12f),"WindowWarm");
            PointLight(t,"SwitchyardLight",t.TransformPoint(new Vector3(0,12,-22)),40,10,new Color(.8f,.88f,1));
            return t.TransformPoint(new Vector3(0,15.6f,15.8f));
        }

        static void PowerLine(Transform site,Vector2 yard,Vector3 start)
        {
            var dir=new Vector3(yard.x,0,yard.y).normalized;dir=Quaternion.Euler(0,22,0)*dir;
            Vector3 previous=start;Vector3[] previousArms=null;
            for(int i=1;i<=4;i++)
            {
                var pos=new Vector3(start.x,0,start.z)+dir*(38*i);if(new Vector2(pos.x,pos.z).magnitude>176)break;
                var arms=Pylon(site,pos,dir,i);
                for(int k=0;k<arms.Length;k++)Wire(site,previousArms!=null?previousArms[k]:start+Vector3.right*(k-1.5f)*3,arms[k],previousArms!=null?4.5f:2);
                previousArms=arms;previous=pos;
            }
        }
        /// <summary>Lattice transmission tower: four tapered legs, bracing, three cross-arms; returns the conductor attach points.</summary>
        static Vector3[] Pylon(Transform site,Vector3 pos,Vector3 dir,int index)
        {
            var t=Group("Pylon_"+index,site,pos);t.rotation=Quaternion.LookRotation(dir);
            const float h=46;
            for(int k=0;k<4;k++){float sx=k%2==0?-1:1,sz=k<2?-1:1;Beam("Leg",t,new Vector3(sx*4.5f,0,sz*4.5f),new Vector3(sx*1.1f,h,sz*1.1f),.45f,"Steel");}
            for(int level=0;level<6;level++)
            {
                float y0=level*7,y1=(level+1)*7,w0=Mathf.Lerp(4.5f,1.1f,y0/h),w1=Mathf.Lerp(4.5f,1.1f,y1/h);
                foreach(float s in new[]{-1f,1f}){Beam("Brace",t,new Vector3(-w0,y0,s*w0),new Vector3(w1,y1,s*w1),.18f,"Steel");Beam("Brace",t,new Vector3(w0,y0,s*w0),new Vector3(-w1,y1,s*w1),.18f,"Steel");}
            }
            Box("ArmLow",t,new Vector3(0,30,0),new Vector3(22,.6f,.8f),"Steel");Box("ArmMid",t,new Vector3(0,37,0),new Vector3(17,.6f,.8f),"Steel");Box("ArmTop",t,new Vector3(0,h,0),new Vector3(8,.5f,.6f),"Steel");
            Lamp(t,new Vector3(0,h+.8f,0),.6f,"AviationRed");
            return new[]{t.TransformPoint(new Vector3(-10.5f,29,0)),t.TransformPoint(new Vector3(-8,36,0)),t.TransformPoint(new Vector3(8,36,0)),t.TransformPoint(new Vector3(10.5f,29,0))};
        }

        static void Admin(Transform site,Vector2 p)
        {
            var t=Group("AdministrationBuilding",site,new Vector3(p.x,0,p.y),Yaw(p));
            Box("Offices",t,new Vector3(0,7,0),new Vector3(28,14,13),"CladdingLight");Box("Roof",t,new Vector3(0,14.25f,0),new Vector3(28.6f,.5f,13.6f),"Roof");
            for(int k=0;k<3;k++)Box("OfficeWindows",t,new Vector3(0,2.6f+k*4.2f,-6.56f),new Vector3(25,1.3f,.12f),k==1?"WindowCool":"WindowWarm");
            Box("Entrance",t,new Vector3(0,2,-7.5f),new Vector3(6,4,2),"Steel");
        }

        static void Roads(Transform site,IEnumerable<Vector3> targets)
        {
            var gate=new Vector3(0,0,37);
            Box("SiteAccessRoad",site,new Vector3(0,-.04f,32),new Vector3(9,.08f,12),"Asphalt");
            foreach(var target in targets)
            {
                var flat=new Vector3(target.x,0,target.z);var d=flat-gate;float len=Mathf.Max(1,d.magnitude-20);var end=gate+d.normalized*len;
                Box("ServiceRoad",site,(gate+end)/2+Vector3.up*-.04f,new Vector3(8,.08f,len),"Asphalt",true,Quaternion.LookRotation(d));
            }
        }

        static void Fence(Transform site)
        {
            float minX=occupied.Min(o=>o.c.x-o.r)-12,maxX=occupied.Max(o=>o.c.x+o.r)+12,maxZ=Mathf.Min(176,occupied.Max(o=>o.c.y+o.r)+12);const float minZ=34;
            minX=Mathf.Max(minX,-170);maxX=Mathf.Min(maxX,170);
            var t=Group("PerimeterFence",site,Vector3.zero);
            var corners=new[]{new Vector3(minX,0,minZ),new Vector3(maxX,0,minZ),new Vector3(maxX,0,maxZ),new Vector3(minX,0,maxZ)};
            for(int side=0;side<4;side++)
            {
                Vector3 a=corners[side],b=corners[(side+1)%4];float len=Vector3.Distance(a,b);int posts=Mathf.CeilToInt(len/7);
                for(int i=0;i<=posts;i++){var p=Vector3.Lerp(a,b,i/(float)posts);if(side==0&&Mathf.Abs(p.x)<6)continue;Box("FencePost",t,p+Vector3.up*1.4f,new Vector3(.12f,2.8f,.12f),"Steel");}
                foreach(float y in new[]{1.1f,2.7f}){Wire(t,a+Vector3.up*y,b+Vector3.up*y,.05f,.05f);}
                int masts=Mathf.Max(1,Mathf.FloorToInt(len/32));
                for(int i=0;i<masts;i++){var p=Vector3.Lerp(a,b,(i+.5f)/masts)+(side==0?Vector3.forward*2:Vector3.zero);Box("LightMast",t,p+Vector3.up*6,new Vector3(.22f,12,.22f),"Steel");Box("SodiumHead",t,p+Vector3.up*12.1f,new Vector3(1.2f,.3f,.6f),"SodiumLamp");}
            }
            foreach(float x in new[]{-40f,0f,40f})if(x>minX&&x<maxX)PointLight(t,"PerimeterLight",new Vector3(x,11,minZ+2),26,5,new Color(1,.68f,.32f));
            Box("GateHouse",t,new Vector3(-9,2,minZ-3),new Vector3(5,4,4),"CladdingLight");Box("GateWindow",t,new Vector3(-9,2.4f,minZ-5.06f),new Vector3(3.5f,1,.12f),"WindowWarm");
            Box("GateBarrier",t,new Vector3(-2,1.1f,minZ),new Vector3(7,.15f,.15f),"StackRed");
        }

        static void BoostVapour(Transform room,StringBuilder log)
        {
            int n=0;
            foreach(var ps in room.GetComponentsInChildren<ParticleSystem>(true).Where(p=>p.name=="CoolingTowerVapour"))
            {
                var main=ps.main;main.startLifetime=18;main.startSize=new ParticleSystem.MinMaxCurve(8,14);main.maxParticles=110;main.startSpeed=2;main.prewarm=true;main.startColor=new Color(.72f,.76f,.82f,.32f);
                var e=ps.emission;e.rateOverTime=4.5f;var v=ps.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;v.x=new ParticleSystem.MinMaxCurve(.9f);v.y=new ParticleSystem.MinMaxCurve(2.4f);v.z=new ParticleSystem.MinMaxCurve(.2f);
                var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,2.6f));
                EditorUtility.SetDirty(ps);n++;
            }
            log.AppendLine("Cooling tower plumes enlarged: "+n);
        }

        static void WireGame(GameObject room,RepairGameController game,RepairMapSystems systems,Unit unit,StringBuilder log)
        {
            var sound=room.GetComponent<PlantSoundscape>();if(sound==null)sound=room.AddComponent<PlantSoundscape>();sound.game=game;sound.systems=systems;
            var melt=room.GetComponent<PlantMeltdown>();if(melt==null)melt=room.AddComponent<PlantMeltdown>();melt.game=game;melt.systems=systems;melt.sound=sound;
            var rig=Object.FindAnyObjectByType<XROrigin>();
            if(rig!=null){melt.playerCamera=rig.Camera;melt.shakeRoot=rig.CameraFloorOffsetObject!=null?rig.CameraFloorOffsetObject.transform:null;if(rig.Camera!=null)rig.Camera.farClipPlane=Mathf.Max(rig.Camera.farClipPlane,260);}
            melt.reactor=unit.reactor;melt.reactorIntact=unit.intact;melt.reactorRuin=unit.ruin;
            melt.windowGlass=room.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.sharedMaterials.Any(m=>m!=null&&m.name.StartsWith("Vitre"))).Cast<Renderer>().ToArray();
            melt.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            melt.fireMaterial=M("ExplosionFire");melt.smokeMaterial=M("ExplosionSmoke");melt.debrisMaterial=M("Ruin");
            EditorUtility.SetDirty(melt);EditorUtility.SetDirty(sound);
            log.AppendLine($"Meltdown wired: camera={(melt.playerCamera!=null)} shake={(melt.shakeRoot!=null)} glass panes={melt.windowGlass.Length} font={(melt.font!=null)}");
        }

        // ---------------- Previews ----------------
        static void Render(Transform room,Unit unit,StringBuilder log)
        {
            var rig=Object.FindAnyObjectByType<XROrigin>();var rs=rig!=null?rig.GetComponentsInChildren<Renderer>(true):new Renderer[0];var old=rs.Select(r=>r.forceRenderingOff).ToArray();foreach(var r in rs)r.forceRenderingOff=true;
            var cam=new GameObject("FinalePreviewCamera").AddComponent<Camera>();cam.nearClipPlane=.03f;cam.farClipPlane=400;cam.fieldOfView=70;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.008f,.015f,.04f);
            try
            {
                Capture(cam,new Vector3(0,1.65f,-.12f),new Vector3(-4,0,0),"Finale_PlayerView.png");
                Capture(cam,new Vector3(0,1.9f,1.9f),new Vector3(-3,0,0),"Finale_WindowView.png");
                Capture(cam,new Vector3(0,70,-60),new Vector3(28,0,0),"Finale_SiteOverview.png");
                if(unit.ruin!=null){unit.intact.SetActive(false);unit.ruin.SetActive(true);Capture(cam,new Vector3(0,1.9f,1.9f),new Vector3(-3,0,0),"Finale_AfterExplosion.png");unit.intact.SetActive(true);unit.ruin.SetActive(false);}
                log.AppendLine("Previews: Logs/Finale_*.png");
            }
            finally{for(int i=0;i<rs.Length;i++)rs[i].forceRenderingOff=old[i];Object.DestroyImmediate(cam.gameObject);}
        }
        static void Capture(Camera cam,Vector3 pos,Vector3 angles,string name)
        {
            cam.transform.SetPositionAndRotation(pos,Quaternion.Euler(angles));var rt=new RenderTexture(1600,900,24);var prior=RenderTexture.active;var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try{cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();File.WriteAllBytes("Logs/"+name,tex.EncodeToPNG());}
            finally{cam.targetTexture=null;RenderTexture.active=prior;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}
        }
    }
}
