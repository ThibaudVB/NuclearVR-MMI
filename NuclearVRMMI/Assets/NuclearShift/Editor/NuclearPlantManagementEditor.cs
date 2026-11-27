using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NuclearShift;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class NuclearPlantManagementEditor
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        const string Folder = "Assets/NuclearShift/Management";
        const float Height = 72;
        static Transform root;
        static Material paint, steel, charcoal, wall, yellow, red, green, glass, black, water;
        static TMP_FontAsset font;
        static PlantGameController game;
        static PlantDashboard dashboard;
        static readonly List<PlantMetricView> metrics = new List<PlantMetricView>();
        static int meshIndex;

        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Apply industrial management game")]
        public static void ApplyMenu()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) ApplyBatch();
        }

        public static void ApplyBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var rig = Object.FindFirstObjectByType<XROrigin>();
            if (rig == null) throw new InvalidOperationException("Existing XR rig missing.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NuclearShift", "Management");
            File.WriteAllText(Folder + "/SimulationChecks.txt", PlantSimulationChecks.Run());
            string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeManagement.unity");
            if (!AssetDatabase.CopyAsset(ScenePath, backup)) throw new IOException("Cannot back up scene.");
            var previous = GameObject.Find("Overview_CommandDeck");
            if (previous != null) Object.DestroyImmediate(previous);
            meshIndex = 0; metrics.Clear();
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            paint = Mat("Console_GreyGreen", new Color(.38f, .44f, .41f), .12f);
            steel = Mat("BrushedSteel", new Color(.5f, .55f, .56f), .55f);
            charcoal = Mat("Cabinet_Charcoal", new Color(.1f, .14f, .16f), .2f);
            wall = Mat("Wall_OffWhite", new Color(.67f, .7f, .66f), 0);
            yellow = Mat("Safety_Yellow", new Color(.95f, .67f, .08f), .05f);
            red = Mat("Safety_Red", new Color(.7f, .07f, .04f), .05f, .1f);
            green = Mat("StatusLamp", new Color(.12f, .7f, .28f), 0, .4f);
            black = Mat("Screen_Black", new Color(.008f, .015f, .02f), 0);
            water = Mat("LeakingCoolant", new Color(.08f, .35f, .48f), .2f);
            glass = Mat("TechnicalPartitionGlass", new Color(.48f, .7f, .75f, .07f), 0);
            glass.SetFloat("_Surface", 1); glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); glass.SetFloat("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.SetOverrideTag("RenderType", "Transparent"); glass.renderQueue = 3000;

            root = Group("Overview_CommandDeck", null, new Vector3(0, Height, 0));
            game = root.gameObject.AddComponent<PlantGameController>();
            dashboard = root.gameObject.AddComponent<PlantDashboard>(); dashboard.game = game;
            BuildRoom();
            BuildConsole();
            BuildSideMonitors();
            BuildTechnicalBay();
            BuildInstructions();
            dashboard.metrics = metrics.ToArray(); dashboard.Refresh();
            rig.transform.SetPositionAndRotation(new Vector3(0, Height, -.1f), Quaternion.identity);
            rig.CameraYOffset = 1.65f;
            if (rig.CameraFloorOffsetObject != null && rig.CurrentTrackingOriginMode != UnityEngine.XR.TrackingOriginModeFlags.Floor)
            {
                var offset = rig.CameraFloorOffsetObject.transform.localPosition; offset.y = 1.65f;
                rig.CameraFloorOffsetObject.transform.localPosition = offset;
            }
            if (rig.Camera != null)
            {
                rig.Camera.farClipPlane = Mathf.Max(700, rig.Camera.farClipPlane);
                var pointer = root.gameObject.AddComponent<PlantDesktopPointer>(); pointer.playerCamera = rig.Camera;
            }
            if (RenderSettings.sun != null) RenderSettings.sun.cullingMask |= 1;
            PlantHandsAccessEditor.ConfigureGeneratedScene();
            Lightmapping.Clear();
            Validate();
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            RenderPreviews();
            File.WriteAllText(Folder + "/ManagementGuide.txt", Guide + "\nBackup: " + backup + "\n");
            AssetDatabase.Refresh();
            Debug.Log("MANAGEMENT_COMPLETE: industrial room, live dashboards, technical bay, 3 XR levers and 5 XR buttons saved. " + ScenePath);
        }

        const string Guide = "NUCLEAR SHIFT - FICTIONAL MANAGEMENT PROTOTYPE\n" +
            "Start with the white QUART button (Enter). Survive 300 s and deliver at least 75% of requested energy.\n" +
            "Levers: reactor power, pump cooling, turbine load. Higher reactor power raises heat; pumps remove heat if water and electricity are available; turbine load determines generation and relieves pressure. Overproduction beyond 125% of demand damages integrity.\n" +
            "Buttons: diesel backup (8 s startup), repair (18 s, 3 spare parts), emergency water injection (12 points, 30 total), SCRAM (latched until next shift). SCRAM stops generation gradually and retains residual heat.\n" +
            "Incidents: switchboard fault at 55 s; coolant leak at 125 s; grid outage and diesel fault at 205 s, grid returns at 245 s. Repair targets switchboard, then leak, then diesel. A repaired diesel still needs a start command. Battery lasts about 33 s and supports only 35% pump flow.\n" +
            "Loss: integrity 0%, or temperature >=1050 C / pressure >=175 bar for 8 cumulative seconds (exposure recovers at twice real time below both thresholds). Warning at 780 C / 145 bar, critical at 900 C / 160 bar.\n" +
            "Safe shutdown: survive with SCRAM or insufficient delivery. Production victory: survive without SCRAM, delivery >=75%. White button allows replay only after a result.\n" +
            "Visuals: numeric values and units, bars/needles, green OK / amber WARNING / red CRITICAL, plus text instructions. Right technical bay shows actual fault states and is sealed from the player. Only the front looks outdoors; the right glass is an internal partition.\n" +
            "Desktop fallback: Enter start/replay; 1/2 power; 3/4 cooling; 5/6 turbine; G diesel; R repair; I inject; E SCRAM. Mouse click button / vertical drag lever when no HMD is active.\n" +
            "VR: select and move a lever with controller or hand grab; press buttons with ray selection or finger poke. Existing XR rig is reused. Device reach/comfort still needs headset testing.\n" +
            "This is a simplified fictional game model, not an engineering or safety training simulator.\n";

        static Material Mat(string name, Color color, float metallic, float emission = 0)
        {
            string path = Folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", .28f); mat.enableInstancing = true;
            if (emission > 0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", color * emission); }
            EditorUtility.SetDirty(mat); return mat;
        }
        static Transform Group(string name, Transform parent, Vector3 pos = default, Quaternion rotation = default)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos;
            t.localRotation = rotation == default ? Quaternion.identity : rotation; return t;
        }
        static GameObject Shape(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, bool solid = false, Quaternion rotation = default)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = size;
            if (rotation != default) go.transform.localRotation = rotation;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = mat; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return go;
        }
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool solid = false, Quaternion rotation = default)
            => Shape(name, parent, PrimitiveType.Cube, pos, size, mat, solid, rotation);
        static void Boundary(string name, Vector3 pos, Vector3 size)
        {
            Group(name, root, pos).gameObject.AddComponent<BoxCollider>().size = size;
        }
        static Vector3 Radial(float degrees, float radius, float y) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * radius, y, Mathf.Cos(degrees * Mathf.Deg2Rad) * radius);

        static void BuildRoom()
        {
            Box("ObservationDeck_Floor", root, new Vector3(-.875f, -.16f, -.5f), new Vector3(7.65f, .32f, 8), charcoal, true);
            Box("TowerShaft", root, new Vector3(0, -Height / 2 - .3f, -1), new Vector3(5, Height, 4), wall, true);
            Box("ControlRoomRoof", root, new Vector3(-.875f, 3.6f, -.5f), new Vector3(7.8f, .2f, 8.1f), wall, true);
            Box("RearWall", root, new Vector3(-.875f, 1.75f, -4.45f), new Vector3(7.65f, 3.5f, .18f), wall, true);
            Box("LeftSolidWall", root, new Vector3(-4.7f, 1.75f, -.5f), new Vector3(.18f, 3.5f, 8), wall, true);
            Box("LeftWallSkirting", root, new Vector3(-4.57f, .4f, -.5f), new Vector3(.08f, .8f, 8), paint);
            Box("RearSkirting", root, new Vector3(-.875f, .4f, -4.31f), new Vector3(7.5f, .8f, .08f), paint);
            Boundary("FrontExteriorWindow", new Vector3(-.875f, 1.75f, 3.4f), new Vector3(7.65f, 3.5f, .12f));
            Box("FrontLowSill", root, new Vector3(-.875f, .06f, 3.4f), new Vector3(7.65f, .12f, .2f), steel);
            Box("FrontWindowHeader", root, new Vector3(-.875f, 3.42f, 3.4f), new Vector3(7.65f, .16f, .2f), steel);
            foreach (float x in new[] { -4.7f, 2.95f }) Box("FrontWindowFrame", root, new Vector3(x, 1.75f, 3.4f), new Vector3(.14f, 3.5f, .18f), steel, true);
            // Only the front is an exterior window. The right bay is behind an interior safety partition.
            Boundary("TechnicalBaySealedPartition", new Vector3(2.95f, 1.75f, -.5f), new Vector3(.14f, 3.5f, 8));
            Box("RightRearPartition", root, new Vector3(2.95f, 1.75f, -3.05f), new Vector3(.18f, 3.5f, 2.9f), wall);
            Box("TechnicalBaySill", root, new Vector3(2.95f, .16f, .9f), new Vector3(.18f, .32f, 5.1f), paint);
            Box("TechnicalBayHeader", root, new Vector3(2.95f, 3.08f, .9f), new Vector3(.18f, 1, 5.1f), wall);
            Box("InternalSafetyGlass", root, new Vector3(2.95f, 1.45f, .9f), new Vector3(.025f, 2.26f, 5.1f), glass);
            foreach (float z in new[] { -1.65f, 3.4f }) Box("InternalWindowFrame", root, new Vector3(2.95f, 1.45f, z), new Vector3(.19f, 2.3f, .08f), steel);
            foreach (float x in new[] { -3.5f, 1.8f })
            {
                Box("CeilingStripHousing", root, new Vector3(x, 3.43f, -.6f), new Vector3(.24f, .08f, 5.6f), charcoal);
                Box("CeilingDiffuser", root, new Vector3(x, 3.38f, -.6f), new Vector3(.17f, .015f, 5.4f), wall);
            }
            Box("ClosedServiceDoor", root, new Vector3(0, 1.3f, -4.32f), new Vector3(1.35f, 2.6f, .12f), paint);
            Box("DoorHandle", root, new Vector3(.48f, 1.15f, -4.22f), new Vector3(.035f, .25f, .04f), steel);
            for (int i = 0; i < 8; i++) Box("FloorAccessPanel", root, new Vector3(-3.8f + i % 4 * 1.7f, .003f, -2.2f - i / 4 * 1.5f), new Vector3(1.55f, .004f, 1.35f), paint);
        }

        static void Sector(string name, Transform parent, float start, float end, float inner, float outer, float bottom, float innerTop, float outerTop, Material material)
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = vertices.Count; vertices.AddRange(new[] { a, b, c, d }); triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.Lerp(start, end, i / 8f), b = Mathf.Lerp(start, end, (i + 1) / 8f);
                Vector3 ia = Radial(a, inner, innerTop), ib = Radial(b, inner, innerTop), oa = Radial(a, outer, outerTop), ob = Radial(b, outer, outerTop);
                Vector3 ba = Radial(a, inner, bottom), bb = Radial(b, inner, bottom), ca = Radial(a, outer, bottom), cb = Radial(b, outer, bottom);
                Quad(ia, oa, ob, ib); Quad(bb, cb, ca, ba); Quad(ba, ia, ib, bb); Quad(cb, ob, oa, ca);
                if (i == 0) Quad(ba, ca, oa, ia); if (i == 7) Quad(cb, bb, ib, ob);
            }
            var mesh = new Mesh { name = name }; mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = Folder + "/ConsoleSector_" + meshIndex++ + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); mesh = saved; }
            var t = Group(name, parent); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildConsole()
        {
            var console = Group("IndustrialSemicircularConsole", root);
            for (int i = 0; i < 6; i++)
            {
                float a = -90 + 30 * i, b = a + 30, mid = a + 15;
                Sector("CabinetBase_" + i, console, a + .3f, b - .3f, .76f, 1.5f, .05f, .74f, .86f, charcoal);
                Sector("SteelPanel_" + i, console, a + .25f, b - .25f, .7f, 1.55f, .72f, .78f, .93f, steel);
                Sector("InstrumentSurface_" + i, console, a + 1, b - 1, .73f, 1.51f, .75f, .797f, .935f, paint);
                var collider = Group("ConsoleCollision_" + i, console, Radial(mid, 1.15f, .42f), Quaternion.Euler(0, mid, 0));
                collider.gameObject.AddComponent<BoxCollider>().size = new Vector3(.57f, .8f, .71f);
                var panel = Group("ControlPanel_" + i, console, Radial(mid, 1.1f, .89f), Quaternion.Euler(-10, mid, 0));
                if (i == 0) Lever(panel, PlantControl.Power, "PUISSANCE", .55f, PlantMetric.Generation);
                if (i == 2) Lever(panel, PlantControl.Cooling, "REFROIDISSEMENT", .65f, PlantMetric.Temperature);
                if (i == 4) Lever(panel, PlantControl.Turbine, "CHARGE TURBINE", .85f, PlantMetric.Pressure);
                if (i == 1)
                {
                    Button(panel, PlantAction.BeginShift, "QUART / REJOUER", new Vector3(-.13f, .025f, -.13f), wall);
                    Button(panel, PlantAction.StartDiesel, "SECOURS", new Vector3(.13f, .025f, -.13f), green);
                    SurfaceLabel(panel, "ALIMENTATION", new Vector3(0, .012f, .25f), .42f, .1f, 24);
                }
                if (i == 3)
                {
                    Button(panel, PlantAction.Repair, "INTERVENTION", new Vector3(-.13f, .025f, -.13f), yellow);
                    Button(panel, PlantAction.InjectWater, "RÉSERVE EAU", new Vector3(.13f, .025f, -.13f), steel);
                    SurfaceLabel(panel, "CIRCUITS AUXILIAIRES", new Vector3(0, .012f, .25f), .43f, .1f, 20);
                }
                if (i == 5)
                {
                    Button(panel, PlantAction.Scram, "ARRÊT D'URGENCE", new Vector3(0, .025f, -.13f), red, true);
                    SurfaceLabel(panel, "MAINTENIR LE\nREFROIDISSEMENT", new Vector3(0, .012f, .22f), .43f, .16f, 21);
                }
            }
            var annunciator = Screen("CentralAnnunciator", root, new Vector3(0, .85f, 1.66f), new Vector2(1.28f, .17f), Quaternion.Euler(50, 0, 0), 1000, 145);
            dashboard.alarm = UiText(annunciator, "PriorityAlarm", "STABLE", 0, 0, 950, 125, 30, new Color(.3f, .9f, .5f));
        }

        static void Lever(Transform panel, PlantControl control, string title, float initial, PlantMetric metric)
        {
            var pivot = Group("Lever_" + control, panel, new Vector3(-.17f, .03f, -.12f));
            var lever = pivot.gameObject.AddComponent<PlantLever>(); lever.game = game; lever.control = control;
            Box("LeverSlot", panel, new Vector3(-.17f, .013f, -.12f), new Vector3(.09f, .018f, .3f), black);
            var handle = Group("ConstrainedLeverHandle", pivot);
            Shape("LeverStem", handle, PrimitiveType.Cylinder, new Vector3(0, .11f, 0), new Vector3(.022f, .11f, .022f), steel);
            var grip = Box("GrabbableLeverGrip", handle, new Vector3(0, .23f, 0), new Vector3(.15f, .055f, .065f), charcoal, true);
            lever.handle = handle; lever.colliders.Clear(); lever.colliders.Add(grip.GetComponent<Collider>());
            handle.localRotation = Quaternion.Euler(Mathf.Lerp(-40, 40, initial), 0, 0);
            SurfaceLabel(panel, title, new Vector3(0, .012f, -.34f), .43f, .08f, 22);
            var readout = Screen("LeverReadout", panel, new Vector3(.1f, .11f, .22f), new Vector2(.28f, .18f), Quaternion.Euler(60, 0, 0), 420, 180);
            lever.readout = UiText(readout, "Setpoint", (initial * 100).ToString("F0") + " %", 0, 35, 400, 55, 42, Color.white);
            var value = UiText(readout, "Actual", "--", 0, -35, 400, 48, 30, Color.green);
            metrics.Add(new PlantMetricView { metric = metric, value = value });
        }

        static void Button(Transform panel, PlantAction action, string label, Vector3 position, Material color, bool mushroom = false)
        {
            var t = Group("Button_" + action, panel, position);
            Shape("ButtonBezel", t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(mushroom ? .17f : .115f, .018f, mushroom ? .17f : .115f), mushroom ? yellow : steel);
            var cap = Shape("PressableCap", t, PrimitiveType.Cylinder, new Vector3(0, .034f, 0), new Vector3(mushroom ? .13f : .085f, .025f, mushroom ? .13f : .085f), color, true);
            var button = t.gameObject.AddComponent<PlantPushButton>(); button.game = game; button.action = action; button.cap = cap.transform;
            button.clickSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VRTemplateAssets/Audio/Button_22_click.wav");
            button.colliders.Clear(); button.colliders.Add(cap.GetComponent<Collider>());
            var poke = t.gameObject.AddComponent<XRPokeFilter>(); poke.pokeCollider = cap.GetComponent<Collider>(); poke.pokeInteractable = button.Interactable;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.NegativeY, interactionDepthOffset = .006f, pokeAngleThreshold = 70 });
            SurfaceLabel(t, label, new Vector3(0, .006f, -.13f), mushroom ? .42f : .235f, .085f, mushroom ? 21 : 17);
        }

        static void BuildSideMonitors()
        {
            var reactor = Screen("Left_ReactorMonitor", root, new Vector3(-4.54f, 2.02f, .65f), new Vector2(2.45f, 1.4f), Quaternion.Euler(0, -90, 0));
            UiText(reactor, "Title", "RÉACTEUR / CIRCUIT PRIMAIRE", 0, 240, 930, 65, 37, Color.white);
            Metric(reactor, PlantMetric.Temperature, "TEMPÉRATURE CŒUR", -235, 75);
            Metric(reactor, PlantMetric.Pressure, "PRESSION CIRCUIT", 235, 75);
            Metric(reactor, PlantMetric.Coolant, "NIVEAU D'EAU", -235, -155);
            Metric(reactor, PlantMetric.Integrity, "INTÉGRITÉ CONFINEMENT", 235, -155);
            var dispatch = Screen("Left_DispatchMonitor", root, new Vector3(-4.54f, 2.02f, -2.15f), new Vector2(2.45f, 1.4f), Quaternion.Euler(0, -90, 0));
            dashboard.shift = UiText(dispatch, "Shift", "PRÊT / 05:00", 0, 240, 940, 60, 37, Color.white);
            Metric(dispatch, PlantMetric.Generation, "PRODUCTION / DEMANDE", -235, 70);
            Metric(dispatch, PlantMetric.Delivery, "ÉNERGIE LIVRÉE", 235, 70);
            dashboard.secondaryAlarm = UiText(dispatch, "ActionRequired", "Démarrer un quart.", 0, -130, 900, 130, 29, Color.white);
            dashboard.eventLog = UiText(dispatch, "LastEvent", "Démarrer un quart.", 0, -252, 900, 65, 21, new Color(.8f, .86f, .9f));
            var electrical = Screen("Right_ElectricalMonitor", root, new Vector3(2.79f, 2.01f, -3.0f), new Vector2(2.35f, 1.4f), Quaternion.Euler(0, 90, 0));
            UiText(electrical, "Title", "ALIMENTATION / AUXILIAIRES", 0, 240, 930, 60, 36, Color.white);
            dashboard.electricalDiagram = UiText(electrical, "ElectricalDiagram", "", -205, -20, 485, 425, 29, Color.white, TextAlignmentOptions.TopLeft);
            Metric(electrical, PlantMetric.Electrical, "ÉTAT ÉLECTRIQUE", 270, 80, 370);
            Metric(electrical, PlantMetric.Battery, "BATTERIE SECOURS", 270, -155, 370);
            var resources = Screen("AuxiliaryResources", root, new Vector3(2.78f, .73f, -3.0f), new Vector2(1.6f, .65f), Quaternion.Euler(0, 90, 0), 1000, 440);
            UiText(resources, "Title", "RÉSERVES", 0, 160, 900, 50, 32, Color.white);
            Metric(resources, PlantMetric.Fuel, "CARBURANT DIESEL", -240, 20, 430);
            Metric(resources, PlantMetric.Reserve, "EAU D'URGENCE", 240, 20, 430);
        }

        static RectTransform Screen(string name, Transform parent, Vector3 pos, Vector2 metres, Quaternion rotation, float width = 1000, float height = 600)
        {
            var t = Group(name, parent, pos, rotation);
            Box("MonitorHousing", t, new Vector3(0, 0, .045f), new Vector3(metres.x + .08f, metres.y + .08f, .11f), charcoal);
            Box("ScreenSurface", t, new Vector3(0, 0, -.014f), new Vector3(metres.x, metres.y, .012f), black);
            var go = new GameObject("LiveCanvas", typeof(RectTransform), typeof(Canvas));
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(t, false); rect.sizeDelta = new Vector2(width, height);
            rect.localScale = new Vector3(metres.x / width, metres.y / height, .001f); rect.localPosition = new Vector3(0, 0, -.025f);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            return rect;
        }
        static TMP_Text UiText(RectTransform parent, string name, string text, float x, float y, float width, float height, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var t = go.GetComponent<RectTransform>(); t.SetParent(parent, false); t.anchoredPosition = new Vector2(x, y); t.sizeDelta = new Vector2(width, height);
            var tmp = go.GetComponent<TextMeshProUGUI>(); tmp.font = font; tmp.text = text; tmp.fontSize = size; tmp.color = color; tmp.alignment = align;
            tmp.raycastTarget = false; tmp.textWrappingMode = TextWrappingModes.Normal; return tmp;
        }
        static Image UiImage(RectTransform parent, string name, float x, float y, float width, float height, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); var t = go.GetComponent<RectTransform>(); t.SetParent(parent, false);
            t.anchoredPosition = new Vector2(x, y); t.sizeDelta = new Vector2(width, height);
            var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        static void Metric(RectTransform screen, PlantMetric metric, string title, float x, float y, float width = 430)
        {
            UiText(screen, title, title, x, y + 57, width, 48, 26, new Color(.72f, .79f, .81f));
            var value = UiText(screen, title + "Value", "--", x, y, width, 74, 56, Color.white);
            UiImage(screen, title + "Track", x, y - 58, width - 24, 14, new Color(.16f, .22f, .25f));
            var fill = UiImage(screen, title + "Fill", x, y - 58, width - 24, 14, Color.green);
            fill.rectTransform.pivot = new Vector2(0, .5f);
            fill.rectTransform.anchoredPosition = new Vector2(x - (width - 24) / 2, y - 58);
            var state = UiText(screen, title + "State", "NORMAL", x, y - 95, width, 44, 23, Color.green);
            metrics.Add(new PlantMetricView { metric = metric, value = value, state = state, fill = fill });
        }
        static void SurfaceLabel(Transform parent, string text, Vector3 position, float width, float height, float size)
        {
            var go = new GameObject("Label_" + text, typeof(RectTransform), typeof(Canvas));
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.localPosition = position; rect.localRotation = Quaternion.Euler(90, 0, 0);
            rect.sizeDelta = new Vector2(width * 1000, height * 1000); rect.localScale = Vector3.one * .001f;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            UiText(rect, "PrintedLabel", text, 0, 0, width * 1000, height * 1000, size, new Color(.04f, .065f, .06f));
        }

        static void BuildTechnicalBay()
        {
            var bay = Group("RightTechnicalBay_NoAccess", root);
            Box("TechnicalFloor", bay, new Vector3(4.9f, -.16f, -.5f), new Vector3(3.9f, .32f, 8), charcoal, true);
            Box("TechnicalRoof", bay, new Vector3(4.9f, 3.6f, -.5f), new Vector3(3.9f, .2f, 8), wall, true);
            Box("TechnicalRightWall", bay, new Vector3(6.8f, 1.75f, -.5f), new Vector3(.18f, 3.5f, 8), wall, true);
            foreach (float z in new[] { -4.45f, 3.4f }) Box("TechnicalEndWall", bay, new Vector3(4.9f, 1.75f, z), new Vector3(3.9f, 3.5f, .18f), wall, true);
            for (int i = 0; i < 13; i++) Box("HazardFloorMarking", bay, new Vector3(3.3f, .006f, -3.9f + i * .55f), new Vector3(.22f, .008f, .26f), yellow);
            for (int i = 0; i < 2; i++)
            {
                Box("ElectricalCabinet", bay, new Vector3(6.12f, 1.06f, -1.2f + i * 1.1f), new Vector3(.8f, 2.12f, .94f), paint, true);
                Box("CabinetDoor", bay, new Vector3(5.705f, 1.08f, -1.2f + i * 1.1f), new Vector3(.025f, 1.9f, .83f), steel);
                Box("CabinetHandle", bay, new Vector3(5.67f, 1.1f, -.91f + i * 1.1f), new Vector3(.04f, .25f, .025f), charcoal);
                var plate = Screen("CabinetIdentification", bay, new Vector3(5.66f, 1.5f, -1.2f + i * 1.1f), new Vector2(.65f, .15f), Quaternion.Euler(0, 90, 0), 600, 130);
                UiText(plate, "Name", i == 0 ? "TABLEAU A" : "SECOURS DIESEL", 0, 0, 580, 120, 34, Color.white);
            }
            var damage = root.gameObject.AddComponent<PlantDamageView>(); damage.game = game;
            damage.normalSupplyLamp = Shape("TableauA_Status", bay, PrimitiveType.Sphere, new Vector3(5.65f, 1.8f, -1.3f), Vector3.one * .11f, green).GetComponent<Renderer>();
            damage.backupSupplyLamp = Shape("Diesel_Status", bay, PrimitiveType.Sphere, new Vector3(5.65f, 1.8f, -.2f), Vector3.one * .11f, green).GetComponent<Renderer>();
            var diesel = ImportedMachine("machine_generatorLarge", bay, new Vector3(4.8f, 0, 1.6f), new Vector3(1.4f, 1.25f, 1.8f), 90);
            Box("DieselBase", bay, new Vector3(4.8f, .09f, 1.6f), new Vector3(1.75f, .18f, 2.05f), steel, true);
            var rotor = Shape("GeneratorRotor", bay, PrimitiveType.Cylinder, new Vector3(4.02f, .68f, 1.6f), new Vector3(.46f, .055f, .46f), charcoal, false, Quaternion.Euler(0, 0, 90)).transform;
            Box("RotorSpoke", rotor, Vector3.zero, new Vector3(.075f, .03f, .86f), steel);
            damage.generatorRotor = rotor;
            ImportedMachine("machine_barrelLarge", bay, new Vector3(4.4f, 0, -2.65f), new Vector3(.9f, 1.4f, .9f));
            for (int i = 0; i < 2; i++) Shape("CoolantPipe", bay, PrimitiveType.Cylinder, new Vector3(4.3f + i * .3f, .18f, -.6f), new Vector3(.14f, 1.85f, .14f), steel, false, Quaternion.Euler(90, 0, 0));
            damage.pumpLamp = Shape("PumpStatus", bay, PrimitiveType.Sphere, new Vector3(4.1f, 1.25f, -2.6f), Vector3.one * .12f, green).GetComponent<Renderer>();
            damage.damagedBus = DamageGroup("TableauA_Damage", bay, new Vector3(5.65f, 1.05f, -1.2f));
            damage.damagedDiesel = DamageGroup("Diesel_Damage", bay, new Vector3(4.15f, .8f, 1.6f));
            var leak = Group("VisibleCoolantLeak", bay);
            Shape("CoolantPuddle", leak, PrimitiveType.Cylinder, new Vector3(4.12f, .016f, -1.4f), new Vector3(1.05f, .01f, .7f), water);
            for (int i = 0; i < 4; i++) Shape("WaterDrip", leak, PrimitiveType.Cylinder, new Vector3(4.2f, .07f + i * .07f, -1.45f), new Vector3(.02f, .019f, .02f), water);
            damage.leak = leak.gameObject; leak.gameObject.SetActive(false);
            var plaque = Screen("TechnicalBayPlaque", root, new Vector3(2.83f, 2.91f, .8f), new Vector2(2.6f, .26f), Quaternion.Euler(0, 90, 0), 1000, 100);
            UiText(plaque, "Label", "LOCAL ALIMENTATION  /  ACCÈS INTERDIT", 0, 0, 970, 90, 30, Color.white);
            damage.failureSmoke = Smoke("DistantContainmentSmoke", root, new Vector3(0, -Height + 18, 240), 4, 15);
            damage.failureSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var flash = Shape("DistantIndustrialRuptureFlash", root, PrimitiveType.Sphere, new Vector3(0, -Height + 15, 240), Vector3.one, yellow);
            damage.failureFlash = flash.transform; flash.SetActive(false);
            damage.Refresh();
        }
        static Transform ImportedMachine(string name, Transform parent, Vector3 pos, Vector3 size, float yaw = 0)
        {
            string path = "Assets/NuclearShift/ThirdParty/KenneySpace/Models/" + name + ".fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (source == null) throw new FileNotFoundException(path);
            var wrapper = Group(name, parent);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, wrapper);
            var renderers = model.GetComponentsInChildren<Renderer>(); Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z));
            bounds = renderers[0].bounds; foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            model.transform.position -= new Vector3(bounds.center.x - wrapper.position.x, bounds.min.y - wrapper.position.y, bounds.center.z - wrapper.position.z);
            foreach (var renderer in renderers) { renderer.sharedMaterials = renderer.sharedMaterials.Select((m, i) => i % 2 == 0 ? paint : steel).ToArray(); renderer.shadowCastingMode = ShadowCastingMode.Off; }
            wrapper.localPosition = pos; wrapper.localRotation = Quaternion.Euler(0, yaw, 0); return wrapper;
        }
        static GameObject DamageGroup(string name, Transform parent, Vector3 position)
        {
            var t = Group(name, parent, position);
            Box("ScorchedPanel", t, Vector3.zero, new Vector3(.025f, .5f, .48f), black);
            Box("ExposedFault", t, new Vector3(-.025f, .05f, 0), new Vector3(.026f, .2f, .08f), red, false, Quaternion.Euler(25, 0, 0));
            var smoke = Smoke("ElectricalSmoke", t, Vector3.up * .18f, .045f, .25f);
            smoke.Play(); t.gameObject.SetActive(false); return t.gameObject;
        }
        static ParticleSystem Smoke(string name, Transform parent, Vector3 pos, float radius, float speed)
        {
            var t = Group(name, parent, pos, Quaternion.Euler(-90, 0, 0)); var particle = t.gameObject.AddComponent<ParticleSystem>();
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particle.main; main.loop = true; main.startLifetime = 4; main.startSpeed = speed; main.startSize = radius * 2; main.startColor = new Color(.12f, .14f, .15f, .48f); main.maxParticles = 120; main.playOnAwake = false;
            var emission = particle.emission; emission.rateOverTime = 14;
            var shape = particle.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.radius = radius; shape.angle = 12;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Smoke.mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); mat.SetFloat("_Surface", 1); mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0); mat.SetColor("_BaseColor", Color.white); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000;
                AssetDatabase.CreateAsset(mat, Folder + "/Smoke.mat");
            }
            particle.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat; return particle;
        }

        static void BuildInstructions()
        {
            var board = Screen("Rear_OperationsGuide", root, new Vector3(-2.45f, 1.9f, -4.28f), new Vector2(2.4f, 1.65f), Quaternion.Euler(0, 180, 0), 1000, 720);
            UiText(board, "Title", "CONSIGNES DE QUART", 0, 300, 940, 65, 42, Color.white);
            dashboard.objective = UiText(board, "Objective", "", 0, 30, 900, 470, 31, Color.white, TextAlignmentOptions.TopLeft);
            UiText(board, "Disclaimer", "SIMULATION DE JEU SIMPLIFIÉE\nLes seuils ne sont pas des références techniques.", 0, -270, 900, 100, 27, new Color(1, .75f, .25f));
            var shortcuts = Screen("Rear_ControlsGuide", root, new Vector3(1.65f, 1.8f, -4.28f), new Vector2(1.8f, 1.5f), Quaternion.Euler(0, 180, 0), 800, 700);
            UiText(shortcuts, "Help", "COMMANDES\n\nVR : saisir les leviers.\nBoutons : appui doigt / sélection rayon.\n\nPC : Entrée = quart / rejouer\n1 / 2 : puissance - / +\n3 / 4 : refroidissement - / +\n5 / 6 : turbine - / +\nG : diesel    R : intervention\nI : eau       E : arrêt d'urgence\n\nRejouer après la fin du quart.", 0, 0, 740, 650, 30, Color.white, TextAlignmentOptions.TopLeft);
        }

        [MenuItem("Nuclear Shift/Validate management game")]
        public static void Validate()
        {
            var controller = Object.FindFirstObjectByType<PlantGameController>();
            if (controller == null) throw new InvalidOperationException("Management controller missing.");
            var deck = controller.transform; Physics.SyncTransforms();
            if (deck.GetComponentsInChildren<PlantLever>().Length != 3 || deck.GetComponentsInChildren<PlantPushButton>().Length != 5)
                throw new InvalidOperationException("Expected 3 functional levers and 5 buttons.");
            foreach (var lever in deck.GetComponentsInChildren<PlantLever>())
                if (lever.game != controller || lever.handle == null || lever.colliders.Count == 0 || lever.readout == null) throw new InvalidOperationException("Unwired lever: " + lever.name);
            foreach (var button in deck.GetComponentsInChildren<PlantPushButton>())
                if (button.game != controller || button.cap == null || button.colliders.Count == 0 || button.GetComponent<XRPokeFilter>() == null) throw new InvalidOperationException("Unwired pressable button: " + button.name);
            var hud = deck.GetComponent<PlantDashboard>();
            if (hud == null || hud.metrics.Length < 10 || hud.metrics.Any(v => v.value == null)) throw new InvalidOperationException("Live dashboard bindings missing.");
            if (GameObject.Find("LeftSolidWall") == null || GameObject.Find("TechnicalBaySealedPartition") == null || GameObject.Find("FrontExteriorWindow") == null)
                throw new InvalidOperationException("Room/window boundaries missing.");
            for (float z = -.1f; z >= -3.8f; z -= .1f)
                foreach (var collider in Physics.OverlapCapsule(new Vector3(0, Height + .3f, z), new Vector3(0, Height + 1.6f, z), .23f))
                    if (collider.transform.IsChildOf(deck)) throw new InvalidOperationException("Blocked player circulation: " + collider.name);
            if (!Physics.Raycast(new Vector3(0, Height + .2f, 0), Vector3.down, out var floorHit, .5f) || floorHit.collider.name != "ObservationDeck_Floor")
                throw new InvalidOperationException("Spawn floor missing.");
            if (!Physics.Raycast(new Vector3(0, Height + 1.5f, 0), Vector3.right, out var bayHit, 5) || bayHit.collider.name != "TechnicalBaySealedPartition")
                throw new InvalidOperationException("Technical bay must remain physically inaccessible.");
            File.WriteAllText(Folder + "/SimulationChecks.txt", PlantSimulationChecks.Run());
            Debug.Log("MANAGEMENT_VALIDATED: simulation scenarios, live bindings, XR colliders, sealed bay and circulation passed.");
        }

        [MenuItem("Nuclear Shift/Render management previews")]
        public static void RenderPreviews()
        {
            var deck = GameObject.Find("Overview_CommandDeck"); if (deck == null) return;
            var controller = deck.GetComponent<PlantGameController>(); if (controller != null) deck.GetComponent<PlantDashboard>().Refresh();
            var camera = new GameObject("ManagementPreviewCamera").AddComponent<Camera>();
            camera.fieldOfView = 75; camera.aspect = 16f / 9; camera.nearClipPlane = .04f; camera.farClipPlane = 700; camera.useOcclusionCulling = false; camera.clearFlags = CameraClearFlags.Skybox;
            var rig = Object.FindFirstObjectByType<XROrigin>(); var rigRenderers = rig == null ? Array.Empty<Renderer>() : rig.GetComponentsInChildren<Renderer>(true);
            var states = rigRenderers.Select(r => r.forceRenderingOff).ToArray(); foreach (var r in rigRenderers) r.forceRenderingOff = true;
            try
            {
                camera.transform.SetPositionAndRotation(new Vector3(0, Height + 1.65f, -.1f), Quaternion.Euler(12, 0, 0)); Render(camera, "Management_PlayerView.png");
                camera.transform.SetPositionAndRotation(new Vector3(-.55f, Height + 2.45f, -2.5f), Quaternion.Euler(27, 8, 0)); Render(camera, "Management_Overview.png");
                camera.transform.SetPositionAndRotation(new Vector3(.1f, Height + 1.65f, -.3f), Quaternion.Euler(0, 90, 0)); Render(camera, "Management_TechnicalBay.png");
                camera.transform.SetPositionAndRotation(new Vector3(-1.8f, Height + 1.9f, -.7f), Quaternion.Euler(0, -90, 0)); Render(camera, "Management_Metrics.png");
                camera.transform.SetPositionAndRotation(new Vector3(0, Height + 1.65f, -.1f), Quaternion.Euler(12, 0, 0)); Render(camera, "Management_PlayerView.png");
            }
            finally { for (int i = 0; i < rigRenderers.Length; i++) rigRenderers[i].forceRenderingOff = states[i]; Object.DestroyImmediate(camera.gameObject); }
            AssetDatabase.Refresh();
        }

        public static void RenderFaultPreview()
        {
            var camera = new GameObject("FaultStatePreview").AddComponent<Camera>();
            try
            {
                camera.fieldOfView = 82; camera.aspect = 16f / 9; camera.nearClipPlane = .04f; camera.farClipPlane = 700; camera.useOcclusionCulling = false;
                camera.transform.SetPositionAndRotation(new Vector3(.3f, Height + 1.65f, -.8f), Quaternion.Euler(4, 90, 0));
                foreach (var particle in GameObject.Find("Overview_CommandDeck").GetComponentsInChildren<ParticleSystem>())
                    if (particle.name == "ElectricalSmoke" && particle.gameObject.activeInHierarchy) particle.Simulate(1, true, false);
                Render(camera, "Management_FaultState.png");
            }
            finally { Object.DestroyImmediate(camera.gameObject); }
        }
        static void Render(Camera camera, string name)
        {
            var target = new RenderTexture(1600, 900, 24); var previous = RenderTexture.active; var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; Canvas.ForceUpdateCanvases(); camera.Render(); camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); texture.Apply(); File.WriteAllBytes(Folder + "/" + name, texture.EncodeToPNG());
            }
            finally { camera.targetTexture = null; RenderTexture.active = previous; Object.DestroyImmediate(texture); target.Release(); Object.DestroyImmediate(target); }
        }
    }
}
