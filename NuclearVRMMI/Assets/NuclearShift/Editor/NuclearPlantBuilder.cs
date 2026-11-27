using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public sealed class NuclearPlantBuilder : EditorWindow
    {
        const string SourceScene = "Assets/Scenes/BasicScene.unity";
        const string Demo = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/DemoAssets/Models/";
        const string InterFont = "Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset";
        NuclearPlantAssets catalog;
        SceneAsset source;

        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Build NuclearPlant")]
        static void ShowWindow() => GetWindow<NuclearPlantBuilder>("NuclearPlant");

        void OnEnable() => source = AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene);

        void OnGUI()
        {
            EditorGUILayout.HelpBox("Creates a new NuclearPlant scene and a new Generated folder on every run. Copies the source scene's XR setup; source assets and project settings are preserved. No gameplay is added.", MessageType.Info);
            source = (SceneAsset)EditorGUILayout.ObjectField("VR source scene", source, typeof(SceneAsset), false);
            catalog = (NuclearPlantAssets)EditorGUILayout.ObjectField("Optional asset catalog", catalog, typeof(NuclearPlantAssets), false);
            EditorGUILayout.HelpBox("The default BasicScene contains the existing rig. For another source scene, its environment is retained: only roots named Plane and Directional Light are removed from the generated copy.", MessageType.None);
            using (new EditorGUI.DisabledScope(source == null || EditorApplication.isPlaying))
                if (GUILayout.Button("Generate new map"))
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    Generate(AssetDatabase.GetAssetPath(source), catalog);
                }
        }

        // Also usable with Unity -batchmode -executeMethod NuclearShift.Editor.NuclearPlantBuilder.BuildBatch.
        public static void BuildBatch() => Generate(SourceScene, null);

        static void Generate(string sourcePath, NuclearPlantAssets assets)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(sourcePath) == null)
                throw new FileNotFoundException("VR source scene not found", sourcePath);
            if (!Directory.Exists("Assets/NuclearShift")) AssetDatabase.CreateFolder("Assets", "NuclearShift");
            string folder = AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Generated");
            AssetDatabase.CreateFolder("Assets/NuclearShift", Path.GetFileName(folder));
            foreach (string sub in new[] { "Materials", "Meshes", "Prefabs" }) AssetDatabase.CreateFolder(folder, sub);
            string scenePath = folder + "/NuclearPlant.unity";
            if (!AssetDatabase.CopyAsset(sourcePath, scenePath)) throw new IOException("Cannot copy source scene.");
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Plane" || root.name == "Directional Light") Object.DestroyImmediate(root);
            var build = new Assembly(folder, assets, sourcePath);
            build.Build();
            ValidateEnvironment(build.Root);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            build.Report(scenePath);
            AssetDatabase.Refresh();
            Selection.activeGameObject = build.Root.gameObject;
            Debug.Log("NuclearPlant created: " + scenePath + ". See GenerationReport.txt. Bake lighting before device testing.");
        }

        [MenuItem("Nuclear Shift/Validate open NuclearPlant")]
        public static void ValidateOpenScene()
        {
            var root = GameObject.Find("NuclearPlant_Environment");
            if (root == null) throw new InvalidOperationException("Open a generated NuclearPlant scene first.");
            ValidateEnvironment(root.transform);
        }

        static void ValidateEnvironment(Transform root)
        {
            Physics.SyncTransforms();
            // Standing capsule, 44cm diameter: source rig is deliberately excluded from these environment checks.
            var routes = new[]
            {
                new[]{Vector3.zero,new Vector3(0,0,-4.2f),new Vector3(10,0,-4.2f),new Vector3(10,0,0)},
                new[]{Vector3.zero,new Vector3(0,0,-4.2f),new Vector3(-5,0,-4.2f),new Vector3(-5,0,4.2f),new Vector3(-3.7f,0,4.2f),new Vector3(-3.7f,0,12)}
            };
            foreach (var route in routes)
                for (int s=1;s<route.Length;s++)
                {
                    int steps=Mathf.CeilToInt(Vector3.Distance(route[s-1],route[s])/.15f);
                    for(int i=0;i<=steps;i++)
                    {
                        Vector3 p=Vector3.Lerp(route[s-1],route[s],i/(float)steps);
                        foreach(var hit in Physics.OverlapCapsule(p+Vector3.up*.3f,p+Vector3.up*1.5f,.22f,~0,QueryTriggerInteraction.Ignore))
                            if(hit.transform.IsChildOf(root)) throw new InvalidOperationException("Blocked circulation at "+p+": "+hit.name);
                        if(!Physics.Raycast(p+Vector3.up*.2f,Vector3.down,out var floor,.5f) || !floor.transform.IsChildOf(root))
                            throw new InvalidOperationException("Missing walkable floor at "+p);
                    }
                }
            if (root.GetComponentsInChildren<MonoBehaviour>(true).Any(c=>c==null || !(c is TMP_Text)))
                throw new InvalidOperationException("Unexpected script in environment hierarchy.");
            if (root.GetComponentsInChildren<Camera>(true).Length!=0)
                throw new InvalidOperationException("Environment must not contain an additional camera.");
            Debug.Log("NuclearPlant validation passed: circulation to maintenance and reactor, continuous floors, no gameplay scripts or extra cameras.");
        }

        sealed class Assembly
        {
            readonly string folder;
            readonly string sourcePath;
            readonly NuclearPlantAssets assets;
            readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
            readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
            readonly HashSet<string> missing = new HashSet<string>();
            readonly HashSet<string> used = new HashSet<string>();
            readonly TMP_FontAsset font;
            Mesh drum;
            public Transform Root { get; private set; }
            Transform control, reactor, maintenance, corridor;
            const StaticEditorFlags StaticFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic;

            public Assembly(string folder, NuclearPlantAssets assets, string sourcePath)
            {
                this.folder = folder;
                this.assets = assets;
                this.sourcePath = sourcePath;
                used.Add(sourcePath);
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(InterFont);
                if (font == null) throw new FileNotFoundException("Inter TMP font missing", InterFont);
                used.Add(InterFont);
            }

            public void Build()
            {
                Materials();
                drum = CylinderMesh(12);
                AssetDatabase.CreateAsset(drum, folder + "/Meshes/FacetedCylinder.asset");
                Root = Group("NuclearPlant_Environment", null);
                control = Group("01_ControlRoom_8x6", Root);
                reactor = Group("02_ReactorHall_12x12", Root);
                maintenance = Group("03_Maintenance_8x6", Root);
                corridor = Group("04_ServiceCorridor_22x2_4", Root);
                // Rig in BasicScene is already at (0,0,0), facing +Z. Architecture is built around it.
                Group("OperatorAnchor_ExistingRigOrigin", Root).position = Vector3.zero;
                Shell(control, new Vector3(0, 0, 0), 8, 6, 3.4f, true);
                Shell(reactor, new Vector3(0, 0, 9), 12, 12, 6, false);
                Shell(maintenance, new Vector3(10, 0, 0), 8, 6, 3.4f, false);
                Corridor();
                ControlRoom();
                ReactorHall();
                Maintenance();
                Lighting();
            }

            void Materials()
            {
                Mat("Anthracite", new Color(.085f,.11f,.13f));
                Mat("Steel", new Color(.27f,.33f,.35f));
                Mat("Wall", new Color(.38f,.43f,.42f));
                Mat("Orange", new Color(.94f,.29f,.055f));
                Mat("Yellow", new Color(.98f,.68f,.09f));
                Mat("Green", new Color(.1f,.46f,.29f));
                Mat("Black", new Color(.018f,.027f,.033f));
                Mat("Screen", new Color(.045f,.25f,.19f), true);
                Mat("Glow", new Color(.38f,.92f,.7f), true);
                Mat("WarmGlow", new Color(1,.65f,.26f), true);
                Mat("White", new Color(.8f,.88f,.83f));
                // Reuse a compatible existing floor material, without modifying its settings.
                string path = "Assets/VRTemplateAssets/Materials/Environment/Concrete Grey.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null && existing.shader != null && existing.shader.name.StartsWith("Universal Render Pipeline/"))
                { palette["Floor"] = existing; used.Add(path); }
                else Mat("Floor", new Color(.2f,.24f,.25f));
                // Opaque/open observation bay deliberately avoids a large transparent overdraw surface.
            }

            void Mat(string name, Color color, bool emissive = false)
            {
                var shader = Shader.Find(emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Simple Lit");
                if (shader == null) throw new InvalidOperationException("URP shaders are unavailable.");
                var material = new Material(shader) { name = "NS_" + name, enableInstancing = true };
                material.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(material, folder + "/Materials/" + material.name + ".mat");
                palette[name] = material;
            }

            static Transform Group(string name, Transform parent)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                return t;
            }

            GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string mat, bool solid = true, bool isStatic = true)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name; go.transform.SetParent(parent, false);
                go.transform.localPosition = pos; go.transform.localScale = size;
                if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
                Finish(go, mat, isStatic);
                return go;
            }

            void Finish(GameObject go, string mat, bool isStatic)
            {
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = palette[mat];
                r.shadowCastingMode = isStatic ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = isStatic ? LightProbeUsage.Off : LightProbeUsage.BlendProbes;
                if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticFlags);
            }

            GameObject Drum(string name, Transform parent, Vector3 pos, Vector3 size, string mat, bool solid = false, bool isStatic = true)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = size;
                go.GetComponent<MeshFilter>().sharedMesh = drum;
                if (solid) { var col = go.AddComponent<CapsuleCollider>(); col.radius = .5f; col.height = 1; }
                Finish(go, mat, isStatic);
                return go;
            }

            void Pipe(Transform parent, Vector3 a, Vector3 b, float diameter, string mat = "Steel")
            {
                Vector3 delta = b-a;
                var pipe = Drum("Pipe", parent, (a+b)*.5f, new Vector3(diameter,delta.magnitude,diameter), mat);
                pipe.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
                foreach (float t in new[] { .12f, .88f })
                {
                    var collar = Drum("Flange", parent, Vector3.Lerp(a,b,t), new Vector3(diameter*1.4f,.065f,diameter*1.4f), "Anthracite");
                    collar.transform.localRotation = pipe.transform.localRotation;
                }
            }

            void Text(string message, Transform parent, Vector3 pos, float size = .12f, float yaw = 0, string color = "White")
            {
                var t = Group("Label_" + message.Replace('\n','_'), parent);
                t.localPosition = pos; t.localRotation = Quaternion.Euler(0,yaw,0);
                var tmp = t.gameObject.AddComponent<TextMeshPro>();
                tmp.font = font; tmp.text = message; tmp.fontSize = size*10;
                tmp.alignment = TextAlignmentOptions.Center; tmp.color = palette[color].GetColor("_BaseColor");
                tmp.rectTransform.sizeDelta = new Vector2(5,1);
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            void Shell(Transform p, Vector3 c, float width, float depth, float height, bool window)
            {
                Box("Foundation", p, c+new Vector3(0,-.15f,0), new Vector3(width,.3f,depth), "Floor");
                Box("Ceiling", p, c+new Vector3(0,height+.1f,0), new Vector3(width,.2f,depth), "Anthracite");
                float south = c.z-depth/2, north = c.z+depth/2;
                // South doorway 1.4m wide, 2.4m tall, connecting to service spine.
                float side = (width-1.4f)/2;
                foreach (int s in new[] {-1,1})
                {
                    if (p != reactor) Wall(p, c+new Vector3(s*(.7f+side/2),height/2,-depth/2), new Vector3(side,height,.18f));
                    Wall(p, c+new Vector3(s*width/2,height/2,0), new Vector3(.18f,height,depth));
                }
                if (p != reactor)
                {
                    Wall(p, new Vector3(c.x,(height+2.4f)/2,south), new Vector3(1.4f,height-2.4f,.18f));
                    Door(p, new Vector3(c.x,0,south));
                }
                if (window)
                {
                    Wall(p, new Vector3(c.x,.48f,north), new Vector3(width,.96f,.18f));
                    Wall(p, new Vector3(c.x,3.1f,north), new Vector3(width,.6f,.18f));
                    foreach (int s in new[] {-1,1}) Wall(p, new Vector3(c.x+s*3.5f,1.88f,north), new Vector3(1,1.84f,.18f));
                    for (int x=-3; x<=3; x+=3) Box("ObservationBay_Mullion", p, new Vector3(x,1.9f,north), new Vector3(.07f,1.9f,.22f), "Orange");
                    Box("ObservationBay_Sill", p, new Vector3(0,.99f,north), new Vector3(6.2f,.09f,.36f), "Steel");
                    // Collision-only glazing; no transparency cost or reflection camera in VR.
                    var glass = Group("ObservationGlass_CollisionOnly_PLACEHOLDER",p);
                    glass.localPosition = new Vector3(0,1.9f,north);
                    glass.gameObject.AddComponent<BoxCollider>().size = new Vector3(6,1.8f,.08f);
                    missing.Add("Observation glazing: low-cost URP glass, optional; currently invisible collider + mullions.");
                }
                else if (p == reactor)
                {
                    // Shares control room's north wall over x=-4..4. Never close its observation opening.
                    foreach (int s in new[] {-1,1}) Wall(p,new Vector3(s*5,height/2,south),new Vector3(2,height,.18f));
                    Wall(p,new Vector3(0,4.7f,south),new Vector3(8,2.6f,.18f));
                    Wall(p,new Vector3(0,height/2,north),new Vector3(width,height,.18f));
                }
                else Wall(p, c+new Vector3(0,height/2,depth/2), new Vector3(width,height,.18f));
                for (float x=-width/2+.3f; x<width/2; x+=2)
                    Box("Ceiling_Rib", p, c+new Vector3(x,height-.09f,0), new Vector3(.1f,.18f,depth),"Steel",false);
                // Room edge stripes avoid depth fighting with floor.
                foreach (int s in new[] {-1,1}) Box("Floor_SafetyLane",p,c+new Vector3(s*(width/2-.32f),.007f,0),new Vector3(.065f,.012f,depth-.5f),"Yellow",false);
            }

            void Wall(Transform p, Vector3 pos, Vector3 size)
            {
                Box("Wall_Panel",p,pos,size,"Wall");
                if (pos.y-size.y/2 < .1f)
                {
                    Box("Wall_Skirting",p,new Vector3(pos.x,.18f,pos.z),new Vector3(size.x+.025f,.36f,size.z+.025f),"Anthracite");
                    if (size.y > 1.2f) Box("Wall_OrangeBand",p,new Vector3(pos.x,1.15f,pos.z),new Vector3(size.x+.03f,.055f,size.z+.03f),"Orange",false);
                }
            }

            void Door(Transform p, Vector3 pos, float yaw = 0)
            {
                Transform t = Group("Doorway_Passable_1_4m",p); t.localPosition=pos; t.localRotation=Quaternion.Euler(0,yaw,0);
                Place("IndustrialDoor", assets == null ? null : assets.industrialDoor, t, Vector3.zero, new Vector3(2.05f,2.6f,.3f), DoorFrame);
            }

            void DoorFrame(Transform t)
            {
                foreach(int s in new[]{-1,1})
                {
                    Box("Jamb",t,new Vector3(s*.8f,1.25f,0),new Vector3(.18f,2.5f,.3f),"Anthracite");
                    Box("ParkedDoorLeaf",t,new Vector3(s*1.05f,1.15f,0),new Vector3(.3f,2.3f,.13f),"Steel");
                    Box("EdgeWarning",t,new Vector3(s*.71f,1.2f,-.17f),new Vector3(.035f,2.4f,.02f),"Yellow",false);
                }
                Box("Header",t,new Vector3(0,2.5f,0),new Vector3(1.95f,.2f,.3f),"Anthracite");
                Box("ExitLamp",t,new Vector3(0,2.52f,-.17f),new Vector3(.4f,.055f,.03f),"Glow",false);
            }

            void Corridor()
            {
                // Spine: x=-6..16, z=-5.4..-3; room doors at x=0,10.
                Box("SpineFloor",corridor,new Vector3(5,-.15f,-4.2f),new Vector3(22,.3f,2.4f),"Floor");
                Box("SpineCeiling",corridor,new Vector3(5,2.9f,-4.2f),new Vector3(22,.2f,2.4f),"Anthracite");
                Wall(corridor,new Vector3(5,1.4f,-5.4f),new Vector3(22,2.8f,.18f));
                // North segments leave both room doors unobstructed.
                foreach(var segment in new[]{new Vector2(-4,-.7f),new Vector2(.7f,9.3f),new Vector2(10.7f,16)})
                    Wall(corridor,new Vector3((segment.x+segment.y)/2,1.4f,-3),new Vector3(segment.y-segment.x,2.8f,.18f));
                Wall(corridor,new Vector3(16,1.4f,-4.2f),new Vector3(.18f,2.8f,2.4f));
                // West branch follows reactor west wall, entering via west doorway.
                Box("WestBranchFloor",corridor,new Vector3(-5,-.15f,0),new Vector3(2,.3f,6),"Floor");
                Box("WestBranchCeiling",corridor,new Vector3(-5,2.9f,0),new Vector3(2,.2f,6),"Anthracite");
                Wall(corridor,new Vector3(-6,1.4f,-1.2f),new Vector3(.18f,2.8f,8.4f));
                // Entry to reactor at (-5,3): cut the hall's south-west panel after assembly below.
                var hallWalls = reactor.GetComponentsInChildren<BoxCollider>();
                foreach(var col in hallWalls)
                    if (col.name == "Wall_Panel" && Mathf.Abs(col.transform.localPosition.x+5)<.01f && Mathf.Abs(col.transform.localPosition.z-3)<.01f)
                    {
                        // Remove this generated wall assembly only, replacing with doorway side stubs.
                        Object.DestroyImmediate(col.gameObject);
                    }
                // Remove matching skirting/band at this opening (generated children only).
                foreach(Transform child in reactor.Cast<Transform>().ToArray())
                    if ((child.name=="Wall_Skirting" || child.name=="Wall_OrangeBand") && Mathf.Abs(child.localPosition.x+5)<.01f && Mathf.Abs(child.localPosition.z-3)<.01f)
                        Object.DestroyImmediate(child.gameObject);
                foreach(int s in new[]{-1,1}) Wall(corridor,new Vector3(-5+s*.85f,1.4f,3),new Vector3(.3f,2.8f,.18f));
                Wall(corridor,new Vector3(-5,2.6f,3),new Vector3(1.4f,.4f,.18f));
                Door(corridor,new Vector3(-5,0,3));
                // Close short exposed east edge of branch between control and reactor widths.
                Wall(corridor,new Vector3(-4,1.4f,-1.5f),new Vector3(.18f,2.8f,3));
                for(int i=0;i<7;i++)
                {
                    float x=-4+i*3;
                    Fixture(corridor,new Vector3(x,2.7f,-4.2f));
                    Box("Guidance",corridor,new Vector3(x,.009f,-4.2f),new Vector3(1.2f,.012f,.06f),"Green",false);
                }
                for(int i=0;i<3;i++) Pipe(corridor,new Vector3(-5,2.55f,-4.7f+i*.25f),new Vector3(15.5f,2.55f,-4.7f+i*.25f),.11f,i==0?"Orange":"Steel");
                Pipe(corridor,new Vector3(-5.5f,2.55f,-4.7f),new Vector3(-5.5f,2.55f,2.7f),.14f,"Orange");
                Text("<  REACTEUR 01     /     CONTROLE  ^     /     MAINTENANCE  >",corridor,new Vector3(4,2.05f,-5.29f),.1f,180);
                Text("01 / REACTEUR",corridor,new Vector3(-5,2.55f,2.8f),.09f);
            }

            void ControlRoom()
            {
                Transform station=Group("OperatorStation_U",control);
                // Three independent console modules; front controls are 0.45-0.75m from origin.
                Console(station,new Vector3(0,0,.85f),0);
                Console(station,new Vector3(-.88f,0,-.08f),-90);
                Console(station,new Vector3(.88f,0,-.08f),90);
                // Side racks preserve a clear view of the vessel through the centre of the bay.
                for(int i=0;i<4;i++)
                {
                    float x=i<2?-2.3f:2.3f;
                    Monitor(control,new Vector3(x,1.55f+(i%2)*.64f,2.65f),0,"0"+(i+1)+" / SURVEILLANCE",.9f);
                    if(i%2==0) Box("MonitorRack",control,new Vector3(x,1.75f,2.76f),new Vector3(.07f,1.5f,.08f),"Steel",false);
                }
                Text("NUCLEAR SHIFT   /   BLOC 01",control,new Vector3(0,2.72f,2.84f),.17f);
                for(int i=0;i<2;i++) Place("ElectricalCabinet", assets==null?null:assets.electricalCabinet,control,new Vector3(-3.45f,0,1-i*1.25f),new Vector3(.8f,2.2f,1),Cabinet,-90);
                Place("Workbench",assets==null?null:assets.workbench,control,new Vector3(2.7f,0,-1.95f),new Vector3(1.7f,.85f,.7f),Workbench);
                Monitor(control,new Vector3(2.7f,1.1f,-1.75f),180,"JOURNAL / POSTE B");
                Place("WallClock",assets==null?null:assets.wallClock,control,new Vector3(-2.8f,2.5f,2.8f),new Vector3(.42f,.42f,.07f),Clock);
                for(int i=0;i<2;i++) Fixture(control,new Vector3((i==0?-2:2),3.2f,0));
                Hazard(control,new Vector3(0,.012f,-1.1f),1.7f);
                Text("02 / CONTROLE",control,new Vector3(0,2.65f,-2.86f),.11f,180);
            }

            void Console(Transform parent, Vector3 pos, float yaw)
            {
                Transform t=Group("ConsoleModule",parent);t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);
                Place("Console",assets==null?null:assets.console,t,Vector3.zero,new Vector3(1.25f,.93f,.65f),ConsoleBody);
                Transform commands=Group("Commands_Independent_NoLogic",t);
                for(int i=0;i<3;i++)
                {
                    var button=Place("Button",assets==null?null:assets.button,commands,new Vector3(-.4f+i*.16f,.965f,-.12f),new Vector3(.09f,.055f,.09f),Button,0,true);
                    button.name="Button_"+(i+1);
                }
                Place("Potentiometer",assets==null?null:assets.potentiometer,commands,new Vector3(.18f,.965f,-.12f),new Vector3(.09f,.07f,.09f),Knob,0,true);
                Place("Lever",assets==null?null:assets.lever,commands,new Vector3(.43f,.965f,-.02f),new Vector3(.12f,.18f,.2f),Lever,0,true);
                Place("Toggle",assets==null?null:assets.toggle,commands,new Vector3(-.3f,.965f,.12f),new Vector3(.08f,.07f,.08f),Toggle,0,true);
                Monitor(t,new Vector3(0,1.22f,.22f),0,"SYSTEME / EN ATTENTE",.65f);
            }

            void ConsoleBody(Transform t)
            {
                Box("Plinth",t,new Vector3(0,.08f,0),new Vector3(1.19f,.16f,.55f),"Black");
                Box("Cabinet",t,new Vector3(0,.46f,.05f),new Vector3(1.15f,.72f,.46f),"Anthracite");
                Box("ControlDeck",t,new Vector3(0,.9f,0),new Vector3(1.25f,.1f,.65f),"Steel");
                Box("NoseTrim",t,new Vector3(0,.9f,-.335f),new Vector3(1.25f,.09f,.035f),"Orange",false);
                for(int i=0;i<6;i++) Box("Vent",t,new Vector3(-.4f+i*.16f,.48f,-.19f),new Vector3(.08f,.25f,.015f),"Black",false);
            }

            void Button(Transform t)
            {
                // Use model mesh, not the example's interactive prefab or its scripts.
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(Demo+"PushButton.fbx");
                if(model!=null) { Fit(model,t,new Vector3(.085f,.05f,.085f),true);used.Add(Demo+"PushButton.fbx"); }
                else Drum("ButtonCap",t,new Vector3(0,.025f,0),new Vector3(.075f,.05f,.075f),"Orange",false,false);
            }
            void Knob(Transform t)
            {
                Drum("Knob",t,new Vector3(0,.035f,0),new Vector3(.075f,.07f,.075f),"Black",false,false);
                Box("Index",t,new Vector3(0,.072f,.018f),new Vector3(.012f,.006f,.03f),"White",false,false);
            }
            void Lever(Transform t)
            {
                Box("Gate",t,new Vector3(0,.012f,0),new Vector3(.1f,.024f,.18f),"Black",false,false);
                Drum("Stem",t,new Vector3(0,.08f,0),new Vector3(.018f,.14f,.018f),"Steel",false,false);
                Box("Grip",t,new Vector3(0,.16f,0),new Vector3(.11f,.04f,.04f),"Orange",false,false);
            }
            void Toggle(Transform t)
            {
                Box("Plate",t,Vector3.zero,new Vector3(.065f,.012f,.065f),"Black",false,false);
                Drum("Switch",t,new Vector3(0,.033f,0),new Vector3(.015f,.055f,.015f),"Steel",false,false);
            }

            void Monitor(Transform parent, Vector3 pos, float yaw, string label, float scale=1)
            {
                var t=Place("Monitor",assets==null?null:assets.monitor,parent,pos,new Vector3(.9f,.52f,.1f),Screen,yaw,true);
                t.transform.localScale*=scale;
                Text(label,t.transform,new Vector3(0,.17f,-.061f),.045f);
            }
            void Screen(Transform t)
            {
                Box("Bezel",t,Vector3.zero,new Vector3(.9f,.52f,.1f),"Black",false,false);
                Box("Display_Independent",t,new Vector3(0,0,-.056f),new Vector3(.81f,.43f,.008f),"Screen",false,false);
                for(int i=0;i<5;i++)
                    Box("StaticTelemetryBar",t,new Vector3(-.29f+i*.14f,-.08f,-.064f),new Vector3(.05f,.08f+i*.025f,.005f),"Glow",false,false);
            }

            void ReactorHall()
            {
                Place("Reactor",assets==null?null:assets.reactor,reactor,new Vector3(0,0,9),new Vector3(3.6f,4.7f,3.6f),Reactor);
                // Ground-level metal maintenance walkways are continuously reachable, with no stairs or jump requirement.
                foreach(int s in new[]{-1,1})
                {
                    Box("MetalWalkway",reactor,new Vector3(s*3.7f,.035f,9),new Vector3(1.5f,.07f,9),"Steel");
                    Rail(reactor,new Vector3(s*2.95f,0,5),new Vector3(s*2.95f,0,13));
                    for(int i=0;i<3;i++)
                    {
                        float x=s*(1.4f+i*.6f);
                        Pipe(reactor,new Vector3(x,.4f,9),new Vector3(x,4.9f,9),.22f,i==0?"Orange":"Steel");
                        Pipe(reactor,new Vector3(x,4.9f,9),new Vector3(s*5.5f,4.9f,10+i*.5f),.22f);
                    }
                    Place("Generator",assets==null?null:assets.generator,reactor,new Vector3(s*4.6f,0,13.3f),new Vector3(1.8f,1.4f,1.5f),Generator,180);
                    Fixture(reactor,new Vector3(s*3.5f,5.65f,8));
                }
                Hazard(reactor,new Vector3(0,.012f,5.3f),3.6f);
                Text("R-01   /   COEUR CONFINE",reactor,new Vector3(0,3.2f,14.82f),.24f);
            }

            void Reactor(Transform t)
            {
                Drum("Foundation",t,new Vector3(0,.18f,0),new Vector3(3.6f,.36f,3.6f),"Anthracite",true);
                Drum("PressureVessel",t,new Vector3(0,2.15f,0),new Vector3(2.4f,3.6f,2.4f),"Steel",true);
                foreach(float y in new[]{.65f,1f,3.45f,3.8f}) Drum("ContainmentRing",t,new Vector3(0,y,0),new Vector3(2.65f,.18f,2.65f),"Orange");
                Drum("Crown",t,new Vector3(0,4.05f,0),new Vector3(2.1f,.45f,2.1f),"Anthracite");
                Drum("CoreCap",t,new Vector3(0,4.4f,0),new Vector3(1.2f,.25f,1.2f),"Glow");
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI/4;
                    Box("VerticalRib",t,new Vector3(Mathf.Sin(angle)*1.26f,2.2f,Mathf.Cos(angle)*1.26f),new Vector3(.13f,2.3f,.13f),"Anthracite",false);
                    Box("StatusStrip",t,new Vector3(Mathf.Sin(angle)*1.33f,2.2f,Mathf.Cos(angle)*1.33f),new Vector3(.06f,1.2f,.06f),"Glow",false);
                }
                Text("R / 01",t,new Vector3(0,2.7f,-1.34f),.16f);
            }

            void Rail(Transform p, Vector3 a, Vector3 b)
            {
                for(int i=0;i<=4;i++)
                    Box("RailPost",p,Vector3.Lerp(a,b,i/4f)+Vector3.up*.55f,new Vector3(.06f,1.1f,.06f),"Orange",false);
                for(int i=0;i<2;i++)
                {
                    var beam=Box("GuardRail",p,(a+b)*.5f+Vector3.up*(.55f+i*.5f),new Vector3(.06f,.06f,Vector3.Distance(a,b)),"Yellow",false);
                    beam.transform.localRotation=Quaternion.LookRotation(b-a);
                }
                var barrier=Group("SafetyBarrier_Collider",p);
                barrier.localPosition=(a+b)*.5f+Vector3.up*.55f;
                barrier.localRotation=Quaternion.LookRotation(b-a);
                barrier.gameObject.AddComponent<BoxCollider>().size=new Vector3(.1f,1.1f,Vector3.Distance(a,b));
            }

            void Maintenance()
            {
                for(int i=0;i<3;i++) Place("ElectricalCabinet",assets==null?null:assets.electricalCabinet,maintenance,new Vector3(7+i*1.05f,0,2.35f),new Vector3(.9f,2.2f,.7f),Cabinet);
                Place("Generator",assets==null?null:assets.generator,maintenance,new Vector3(12.4f,0,1.8f),new Vector3(1.8f,1.4f,1.5f),Generator);
                Place("Shelf",assets==null?null:assets.shelf,maintenance,new Vector3(6.6f,0,-.6f),new Vector3(1.2f,2,.5f),Shelf,-90);
                Place("Workbench",assets==null?null:assets.workbench,maintenance,new Vector3(12.7f,0,-1.9f),new Vector3(1.8f,.85f,.7f),Workbench);
                Place("ToolRack",assets==null?null:assets.toolRack,maintenance,new Vector3(13.83f,1.4f,-.5f),new Vector3(1.2f,.8f,.1f),Tools,90);
                Hazard(maintenance,new Vector3(10,.012f,.8f),2);
                Group("FutureIntervention_ClearArea_2x2m",maintenance).localPosition=new Vector3(10,0,0);
                Text("03 / MAINTENANCE",maintenance,new Vector3(10,2.65f,2.85f),.15f);
                Fixture(maintenance,new Vector3(9,3.15f,0));
                Fixture(maintenance,new Vector3(12,3.15f,0));
            }

            void Cabinet(Transform t)
            {
                Box("Cabinet",t,new Vector3(0,1.1f,0),new Vector3(.85f,2.2f,.65f),"Anthracite");
                Box("Door",t,new Vector3(0,1.15f,-.34f),new Vector3(.76f,1.92f,.025f),"Steel",false);
                Box("WarningPlate",t,new Vector3(0,1.7f,-.36f),new Vector3(.24f,.18f,.015f),"Yellow",false);
                Box("Handle",t,new Vector3(.28f,1,-.39f),new Vector3(.035f,.2f,.04f),"Black",false);
                for(int i=0;i<6;i++) Box("Louvre",t,new Vector3(0,.4f+i*.07f,-.36f),new Vector3(.5f,.025f,.015f),"Black",false);
            }
            void Generator(Transform t)
            {
                Box("Skid",t,new Vector3(0,.12f,0),new Vector3(1.8f,.24f,1.3f),"Anthracite");
                var motor=Drum("Motor",t,new Vector3(0,.78f,0),new Vector3(1,1.4f,1),"Green",true);
                motor.transform.localRotation=Quaternion.Euler(0,0,90);
                for(int i=0;i<5;i++)
                {
                    var fin=Drum("CoolingFin",t,new Vector3(-.4f+i*.2f,.78f,0),new Vector3(1.1f,.05f,1.1f),"Anthracite");
                    fin.transform.localRotation=Quaternion.Euler(0,0,90);
                }
                Box("TerminalBox",t,new Vector3(0,1.32f,0),new Vector3(.55f,.2f,.5f),"Orange");
            }
            void Workbench(Transform t)
            {
                Box("Worktop",t,new Vector3(0,.82f,0),new Vector3(1.8f,.08f,.7f),"Steel");
                foreach(int s in new[]{-1,1}) Box("Support",t,new Vector3(s*.7f,.4f,0),new Vector3(.12f,.8f,.55f),"Anthracite");
                Box("DocumentFolder",t,new Vector3(-.5f,.88f,0),new Vector3(.25f,.035f,.32f),"Orange",false);
                Drum("Mug",t,new Vector3(.55f,.92f,0),new Vector3(.09f,.13f,.09f),"White");
            }
            void Shelf(Transform t)
            {
                foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1}) Box("Upright",t,new Vector3(x*.56f,1,z*.22f),new Vector3(.05f,2,.05f),"Orange");
                for(int i=0;i<4;i++)
                {
                    Box("Shelf",t,new Vector3(0,.15f+i*.55f,0),new Vector3(1.2f,.045f,.5f),"Steel");
                    Box("PartsBin",t,new Vector3((i%2==0?-.25f:.25f),.28f+i*.55f,0),new Vector3(.42f,.2f,.36f),"Green",false);
                }
            }
            void Tools(Transform t)
            {
                Box("Board",t,Vector3.zero,new Vector3(1.2f,.8f,.06f),"Anthracite",false);
                for(int i=0;i<5;i++)
                {
                    Box("ToolHandle_PLACEHOLDER",t,new Vector3(-.44f+i*.22f,-.07f,-.08f),new Vector3(.035f,.27f,.035f),"Orange",false);
                    Box("ToolHead_PLACEHOLDER",t,new Vector3(-.44f+i*.22f,.1f,-.08f),new Vector3(.12f,.06f,.045f),"Steel",false);
                }
            }
            void Clock(Transform t)
            {
                var face=Drum("Face",t,Vector3.zero,new Vector3(.42f,.045f,.42f),"White");
                face.transform.localRotation=Quaternion.Euler(90,0,0);
                Box("HourHand_Static",t,new Vector3(.04f,.02f,-.03f),new Vector3(.12f,.018f,.012f),"Black",false);
                Box("MinuteHand_Static",t,new Vector3(0,.07f,-.032f),new Vector3(.018f,.15f,.012f),"Black",false);
            }
            void Fixture(Transform p, Vector3 pos)
            {
                Place("LightFixture",assets==null?null:assets.lightFixture,p,pos,new Vector3(1.1f,.12f,.26f), t=>
                {
                    Box("Housing",t,Vector3.zero,new Vector3(1.1f,.12f,.26f),"Black",false);
                    Box("Diffuser",t,new Vector3(0,-.065f,0),new Vector3(.96f,.015f,.2f),"WarmGlow",false);
                });
            }
            void Hazard(Transform p, Vector3 pos, float width)
            {
                for(float x=-width/2;x<width/2;x+=.2f)
                {
                    var stripe=Box("HazardChevron",p,pos+Vector3.right*x,new Vector3(.09f,.012f,.26f),"Yellow",false);
                    stripe.transform.localRotation=Quaternion.Euler(0,-35,0);
                }
            }

            GameObject Place(string role, GameObject asset, Transform parent, Vector3 pos, Vector3 size, Action<Transform> placeholder, float yaw=0, bool independent=false)
            {
                string key=role+(asset==null?"_Placeholder":"_Asset");
                if(!prefabs.TryGetValue(key,out var prefab))
                {
                    var temp=Group((asset==null?"PLACEHOLDER_":"")+role,null);
                    if(asset!=null)
                    {
                        used.Add(AssetDatabase.GetAssetPath(asset));
                        Fit(asset,temp,size,independent);
                    }
                    else
                    {
                        placeholder(temp);
                        if(role!="Button") missing.Add(role+": import a stylized low-poly model; reserved bounds "+size+" metres.");
                    }
                    if(independent)
                    {
                        // Deliberately no rigidbody, XR interactable, event, animation or gameplay script.
                        var col=temp.gameObject.AddComponent<BoxCollider>();
                        col.center=role=="Monitor"?Vector3.zero:Vector3.up*size.y/2;
                        col.size=size;
                        foreach(var r in temp.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);
                    }
                    prefab=PrefabUtility.SaveAsPrefabAsset(temp.gameObject,folder+"/Prefabs/"+key+".prefab");
                    Object.DestroyImmediate(temp.gameObject);
                    prefabs.Add(key,prefab);
                }
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
                instance.transform.localPosition=pos;instance.transform.localRotation=Quaternion.Euler(0,yaw,0);
                return instance;
            }

            void Fit(GameObject asset, Transform parent, Vector3 size, bool independent)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent);
                // Catalog imports are visual only. Reject scripted prefabs rather than silently bringing gameplay into the map.
                if(go.GetComponentsInChildren<MonoBehaviour>(true).Length>0 || go.GetComponentsInChildren<Rigidbody>(true).Length>0)
                    throw new InvalidOperationException("Use a visual-only prefab/model in the catalog: "+AssetDatabase.GetAssetPath(asset));
                go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
                var renderers=go.GetComponentsInChildren<Renderer>(true);
                if(renderers.Length==0) throw new InvalidOperationException("Asset has no renderers: "+asset.name);
                Bounds b=renderers[0].bounds;foreach(var r in renderers) b.Encapsulate(r.bounds);
                float scale=Mathf.Min(size.x/Mathf.Max(.001f,b.size.x),size.y/Mathf.Max(.001f,b.size.y),size.z/Mathf.Max(.001f,b.size.z));
                go.transform.localScale=Vector3.one*scale;
                // Monitor centers on its anchor, furniture rests on y=0.
                Vector3 center=b.center;center.y=independent && size.y>.3f?b.center.y:b.min.y;
                go.transform.localPosition=-center*scale;
                foreach(var r in renderers)
                {
                    r.sharedMaterials=r.sharedMaterials.Select(m=>
                        m!=null && m.shader!=null && m.shader.name.StartsWith("Universal Render Pipeline/")?m:palette["Steel"]).ToArray();
                    r.shadowCastingMode=independent?ShadowCastingMode.Off:ShadowCastingMode.On;r.receiveShadows=false;
                    if(!independent) GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticFlags);
                }
                if(!independent && go.GetComponentsInChildren<Collider>().Length==0)
                {
                    var col=parent.gameObject.AddComponent<BoxCollider>();
                    col.center=new Vector3(0,b.size.y*scale/2,0);col.size=b.size*scale;
                }
            }

            void Lighting()
            {
                RenderSettings.skybox=null;
                RenderSettings.ambientMode=AmbientMode.Trilight;
                RenderSettings.ambientSkyColor=new Color(.28f,.34f,.35f);
                RenderSettings.ambientEquatorColor=new Color(.18f,.23f,.23f);
                RenderSettings.ambientGroundColor=new Color(.08f,.09f,.11f);
                RenderSettings.reflectionIntensity=.2f;
                RenderSettings.fog=false;
                var settings=new LightingSettings { name="NS_BakedVR", bakedGI=true, realtimeGI=false, lightmapResolution=16, lightmapMaxSize=1024, directionalityMode=LightmapsMode.NonDirectional };
                AssetDatabase.CreateAsset(settings,folder+"/NuclearPlantLighting.lighting");
                Lightmapping.lightingSettings=settings;
                LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
                var lights=Group("05_BakedLighting_NoRealtimeShadows",Root);
                foreach(var pos in new[]{new Vector3(-2,2.8f,0),new Vector3(2,2.8f,0),new Vector3(-3,4.7f,7),new Vector3(3,4.7f,11),new Vector3(9,2.8f,0),new Vector3(12,2.8f,0),new Vector3(-4,2.4f,-4.2f),new Vector3(3,2.4f,-4.2f),new Vector3(11,2.4f,-4.2f)})
                {
                    var t=Group("Baked_AreaFill",lights);t.position=pos;
                    var l=t.gameObject.AddComponent<Light>();l.type=LightType.Point;l.lightmapBakeType=LightmapBakeType.Baked;
                    l.color=pos.z>3?new Color(.45f,1,.7f):new Color(1,.83f,.64f);
                    l.intensity=pos.z>3?6:5;l.range=pos.z>3?9:5;l.shadows=LightShadows.Soft;
                }
                var probes=Group("LightProbes_ForPlayerAndFutureCommands",lights).gameObject.AddComponent<LightProbeGroup>();
                var points=new List<Vector3>();
                foreach(var area in new[]{new Vector4(-3,3,-2,2),new Vector4(-5,5,4,14),new Vector4(7,13,-2,2),new Vector4(-5,15,-5,-3.4f)})
                    for(float x=area.x;x<=area.y;x+=2) for(float z=area.z;z<=area.w;z+=2) foreach(float y in new[]{.4f,1.6f,2.6f}) points.Add(new Vector3(x,y,z));
                probes.probePositions=points.ToArray();
            }

            public void Report(string scenePath)
            {
                var renderers=Root.GetComponentsInChildren<MeshRenderer>(true);
                int triangles=Root.GetComponentsInChildren<MeshFilter>(true).Sum(f=>f.sharedMesh==null?0:f.sharedMesh.triangles.Length/3);
                string report="NUCLEAR SHIFT / ENVIRONMENT GENERATION\nScene: "+scenePath+"\nSource XR setup: "+sourcePath+" (copied, not edited)\n"+
                    "No gameplay or interaction scripts added. Build settings and XR settings unchanged.\n"+
                    "Operator origin: (0,0,0), looking +Z. Control 8x6m; reactor 12x12m; maintenance 8x6m.\n"+
                    "Connections: control south (0,-3); maintenance south (10,-3); reactor southwest (-5,3).\n"+
                    "Ground-level walkways; observation bay is collision-only glazing.\n"+
                    "Mesh renderers: "+renderers.Length+"; mesh triangles (instances included): "+triangles+"; distinct materials: "+renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count()+"\n"+
                    "These are content counts, NOT measured draw calls or Quest performance. Static batching enabled on architecture.\n"+
                    "Baked lights require Generate Lighting. Unlit displays remain readable before bake; ambient fill is a preview.\n\nUSED ASSETS\n"+string.Join("\n",used.OrderBy(s=>s))+"\n\nMISSING / PLACEHOLDERS\n"+string.Join("\n",missing.OrderBy(s=>s))+"\n\nNEXT\nBake lighting, inspect colliders and door clearances, profile Quest 3 (CPU/GPU, batches, memory), verify reach seated/standing.\n";
                File.WriteAllText(folder+"/GenerationReport.txt",report);
            }

            static Mesh CylinderMesh(int segments)
            {
                var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
                for(int i=0;i<segments;i++)
                {
                    float a=i*2*Mathf.PI/segments,b=(i+1)*2*Mathf.PI/segments;
                    Vector3 p=new Vector3(Mathf.Cos(a)*.5f,0,Mathf.Sin(a)*.5f),q=new Vector3(Mathf.Cos(b)*.5f,0,Mathf.Sin(b)*.5f);
                    int n=vertices.Count;
                    vertices.AddRange(new[]{p+Vector3.down*.5f,p+Vector3.up*.5f,q+Vector3.up*.5f,q+Vector3.down*.5f});
                    Vector3 normal=(p+q).normalized;for(int k=0;k<4;k++) normals.Add(normal);
                    indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                    foreach(int s in new[]{-1,1})
                    {
                        n=vertices.Count;vertices.AddRange(new[]{Vector3.up*s*.5f,p+Vector3.up*s*.5f,q+Vector3.up*s*.5f});
                        for(int k=0;k<3;k++)normals.Add(Vector3.up*s);
                        if(s>0) indices.AddRange(new[]{n,n+2,n+1});else indices.AddRange(new[]{n,n+1,n+2});
                    }
                }
                var mesh=new Mesh {name="NS_Cylinder12_Flat"};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
                // Secondary UVs are generated by Unity for baked lighting on this shared mesh.
                Unwrapping.GenerateSecondaryUVSet(mesh);
                return mesh;
            }
        }
    }
}
