using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    /// <summary>Authors the elevated observation room; no runtime generation or simulated readings.</summary>
    public static class NuclearPlantOverviewEditor
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        const string Folder = "Assets/NuclearShift/Overview";
        const string RootName = "Overview_CommandDeck";
        const float DeckHeight = 72f;
        static Transform root;
        static Material dark, floor, bronze, cyan, amber, screen, concrete;
        static int meshIndex;

        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Apply elevated overview and semicircular console")]
        public static void ApplyMenu()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) ApplyBatch();
        }

        public static void ApplyBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var previousDeck = GameObject.Find(RootName);
            var rig = Object.FindFirstObjectByType<XROrigin>();
            if (rig == null) throw new InvalidOperationException("The existing XR origin is required.");
            var exterior = GameObject.Find("NuclearPlant_Exterior");
            if (exterior == null) throw new InvalidOperationException("Generate the outdoor environment first.");
            string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeOverview.unity");
            if (!AssetDatabase.CopyAsset(ScenePath, backup)) throw new IOException("Cannot back up the outdoor scene.");
            if (previousDeck != null) Object.DestroyImmediate(previousDeck);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NuclearShift", "Overview");
            meshIndex = 0;
            dark = Material("PetrolEnamel", new Color(.035f, .083f, .095f), .42f);
            floor = Material("DeckGraphite", new Color(.15f, .19f, .21f), .3f);
            bronze = Material("BrushedBrass", new Color(.48f, .29f, .12f), .65f);
            concrete = Material("ObservationTowerConcrete", new Color(.42f, .46f, .46f), 0);
            cyan = Material("CyanInstruments", new Color(.08f, .8f, .87f), .15f, 1.35f);
            amber = Material("AmberIndicators", new Color(1, .51f, .12f), .1f, .9f);
            screen = Material("DarkInstrumentGlass", new Color(.012f, .032f, .04f), .25f);

            // Keep the previous interior available for inspection/reversal without putting two rooms in use.
            foreach (string name in new[] { "NuclearPlant_ImportedEnvironment", "Layout_FrontExterior_RightReactor" })
            {
                var legacy = GameObject.Find(name);
                if (legacy != null) legacy.SetActive(false);
            }
            var sites = exterior.transform.Cast<Transform>().Where(t => t.name.StartsWith("NuclearSite")).OrderBy(t => Mathf.Abs(t.position.x)).ToArray();
            if (sites.Length == 0) throw new InvalidOperationException("The full nuclear site model is missing.");
            sites[0].position = new Vector3(0, 0, 240);
            sites[0].rotation = Quaternion.identity;
            foreach (var duplicate in sites.Skip(1)) duplicate.gameObject.SetActive(false);
            // The old service doorway belonged to the ground-level interior.
            foreach (Transform child in exterior.transform)
            {
                if (child.name.StartsWith("wall")) child.gameObject.SetActive(false);
                if (child.name == "terrain") child.localScale = new Vector3(3, 1, 3);
                var groundCollider = child.GetComponent<BoxCollider>();
                if (groundCollider != null && groundCollider.size.x >= 600)
                    groundCollider.size = new Vector3(1800, groundCollider.size.y, 1800);
            }

            root = new GameObject(RootName).transform;
            root.position = Vector3.up * DeckHeight;
            BuildRoom();
            BuildConsole();
            rig.transform.SetPositionAndRotation(new Vector3(0, DeckHeight, -.18f), Quaternion.identity);
            // Set the untracked editor/device fallback height; the headset still supplies its tracked pose.
            rig.CameraYOffset = 1.65f;
            if (rig.CameraFloorOffsetObject != null && rig.CurrentTrackingOriginMode != UnityEngine.XR.TrackingOriginModeFlags.Floor)
            {
                var offset = rig.CameraFloorOffsetObject.transform.localPosition;
                offset.y = 1.65f;
                rig.CameraFloorOffsetObject.transform.localPosition = offset;
            }
            if (rig.Camera != null) rig.Camera.farClipPlane = Mathf.Max(rig.Camera.farClipPlane, 700);
            RenderSettings.fogStartDistance = 280;
            RenderSettings.fogEndDistance = 650;
            // The mobile URP profile renders only the main light. Let the existing sun light the deck too.
            if (RenderSettings.sun != null) RenderSettings.sun.cullingMask |= 1;
            // Lightmaps from the previous ground-level room do not belong to the observation deck.
            Lightmapping.Clear();
            AssetDatabase.SaveAssets();
            Validate();
            EditorSceneManager.SaveScene(scene);
            RenderPreviews();
            File.WriteAllText(Folder + "/OverviewReport.txt",
                "Elevated observation deck at 72 m. Existing full-site model centered 240 m ahead.\n" +
                "180 degree console, six sloped brass/enamel sectors, open rear access. Inner radius 0.78 m; outer radius 1.5 m; surface 0.71-0.88 m.\n" +
                "Panoramic front bay, physical window barriers, deck floor and closed room boundaries. Existing XR components and tracking configuration retained; origin moved to deck.\n" +
                "Instruments are visual mockups, without live data or new gameplay. No decorative text.\n" +
                "Previous scene backed up at: " + backup + "\n" +
                "Validation: spawn and rear circulation clear; floor present; window boundaries present; full-site bounds visible in the overview camera.\n" +
                "Previews rendered by Unity. Headset comfort, hand reach, and Quest performance still need device validation.\n");
            AssetDatabase.Refresh();
            Debug.Log("OVERVIEW_COMPLETE: saved " + ScenePath + "; backup " + backup);
        }

        static Material Material(string name, Color color, float metallic, float emission = 0)
        {
            string path = Folder + "/" + name + ".mat";
            var value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (value == null)
            {
                value = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(value, path);
            }
            value.SetColor("_BaseColor", color);
            value.SetFloat("_Metallic", metallic);
            value.SetFloat("_Smoothness", .36f);
            value.enableInstancing = true;
            if (emission > 0)
            {
                value.EnableKeyword("_EMISSION");
                value.SetColor("_EmissionColor", color * emission);
            }
            EditorUtility.SetDirty(value);
            return value;
        }

        static Transform Group(string name, Transform parent, Vector3 position = default, Quaternion rotation = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = rotation == default ? Quaternion.identity : rotation;
            return t;
        }

        static GameObject Shape(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, bool solid = false, Quaternion rotation = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (rotation != default) go.transform.localRotation = rotation;
            var collider = go.GetComponent<Collider>();
            if (!solid) Object.DestroyImmediate(collider);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return go;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool solid = false, Quaternion rotation = default)
            => Shape(name, parent, PrimitiveType.Cube, pos, size, mat, solid, rotation);

        static void Barrier(string name, Vector3 pos, Vector3 size)
        {
            var t = Group(name, root, pos);
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        static void BuildRoom()
        {
            Box("ObservationDeck_Floor", root, new Vector3(0, -.16f, -.5f), new Vector3(9.6f, .32f, 8), floor, true);
            Box("TowerShaft", root, new Vector3(0, -DeckHeight / 2 - .3f, -1), new Vector3(5, DeckHeight, 4), concrete, true);
            Box("Roof", root, new Vector3(0, 3.65f, -.5f), new Vector3(9.9f, .24f, 8.2f), dark, true);
            Box("RearWall", root, new Vector3(0, 1.7f, -4.45f), new Vector3(9.6f, 3.6f, .18f), dark, true);
            Box("RearAccessFrame", root, new Vector3(0, 1.4f, -4.30f), new Vector3(1.7f, 2.8f, .12f), bronze);
            Box("RearAccessRecess", root, new Vector3(0, 1.35f, -4.22f), new Vector3(1.45f, 2.6f, .10f), floor);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("SideWall", root, new Vector3(side * 4.7f, 1.7f, -2.6f), new Vector3(.18f, 3.6f, 3.7f), dark, true);
                Barrier("SideWindowBarrier", new Vector3(side * 4.7f, 1.8f, 1.3f), new Vector3(.12f, 3.6f, 4.2f));
                Box("PanoramaCornerPillar", root, new Vector3(side * 4.7f, 1.8f, 3.4f), new Vector3(.12f, 3.6f, .12f), bronze, true);
                Box("SideWindowSill", root, new Vector3(side * 4.7f, .17f, 1.3f), new Vector3(.16f, .34f, 4.2f), floor);
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 4; col++)
                    {
                        Vector3 pos = new Vector3(side * 4.58f, .8f + row * .78f, -3.8f + col * .8f);
                        Shape("Roundel_Brass", root, PrimitiveType.Cylinder, pos, new Vector3(.48f, .025f, .48f), bronze, false, Quaternion.Euler(0, 0, 90));
                        Shape("Roundel_Glow", root, PrimitiveType.Cylinder, pos + Vector3.left * side * .03f, new Vector3(.34f, .013f, .34f), amber, false, Quaternion.Euler(0, 0, 90));
                    }
            }
            Barrier("FrontWindowBarrier", new Vector3(0, 1.8f, 3.4f), new Vector3(9.4f, 3.6f, .12f));
            Box("LowPanoramaSill", root, new Vector3(0, .07f, 3.4f), new Vector3(9.5f, .14f, .16f), floor);
            Box("WindowHeader", root, new Vector3(0, 3.42f, 3.4f), new Vector3(9.5f, .13f, .16f), bronze);
            Box("HeaderLight", root, new Vector3(0, 3.32f, 3.35f), new Vector3(9.1f, .018f, .025f), cyan);
            foreach (float x in new[] { -3.7f, 3.7f })
                Box("CeilingLight", root, new Vector3(x, 3.5f, -.7f), new Vector3(.08f, .025f, 5.8f), cyan);
        }

        static Vector3 Radial(float angle, float radius, float y)
        {
            float radians = angle * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians) * radius, y, Mathf.Cos(radians) * radius);
        }

        // Annular sections have a real curved silhouette, closed sides, and a sloped top.
        static void Sector(string name, Transform parent, float start, float end, float inner, float outer, float bottom, float innerTop, float outerTop, Material mat)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            const int steps = 10;
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Lerp(start, end, i / (float)steps), b = Mathf.Lerp(start, end, (i + 1f) / steps);
                Vector3 itA = Radial(a, inner, innerTop), itB = Radial(b, inner, innerTop);
                Vector3 otA = Radial(a, outer, outerTop), otB = Radial(b, outer, outerTop);
                Vector3 ibA = Radial(a, inner, bottom), ibB = Radial(b, inner, bottom);
                Vector3 obA = Radial(a, outer, bottom), obB = Radial(b, outer, bottom);
                Quad(itA, otA, otB, itB);
                Quad(ibB, obB, obA, ibA);
                Quad(ibA, itA, itB, ibB);
                Quad(obB, otB, otA, obA);
                if (i == 0) Quad(ibA, obA, otA, itA);
                if (i == steps - 1) Quad(obB, ibB, itB, otB);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = Folder + "/Sector_" + meshIndex++ + ".asset";
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (savedMesh != null) { EditorUtility.CopySerialized(mesh, savedMesh); Object.DestroyImmediate(mesh); mesh = savedMesh; }
            else AssetDatabase.CreateAsset(mesh, path);
            var t = Group(name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static void BuildConsole()
        {
            var console = Group("SemicircularConsole_180deg", root);
            console.localScale = new Vector3(1, .86f, 1);
            for (int i = 0; i < 6; i++)
            {
                float a = -90 + i * 30, b = a + 30, mid = a + 15;
                Sector("SectorBase_" + i, console, a + .4f, b - .4f, .83f, 1.44f, .12f, .77f, .93f, dark);
                Sector("BrassPanelRim_" + i, console, a + .25f, b - .25f, .78f, 1.5f, .78f, .83f, 1.02f, bronze);
                Sector("SlopedInstrumentPanel_" + i, console, a + 1.2f, b - 1.2f, .81f, 1.46f, .8f, .845f, 1.017f, dark);
                Sector("InnerCyanEdge_" + i, console, a + .8f, b - .8f, .779f, .793f, .805f, .832f, .836f, cyan);
                Sector("PlinthLight_" + i, console, a + 1, b - 1, .83f, .85f, .15f, .17f, .17f, cyan);
                var collision = Group("ConsoleCollision_" + i, console, Radial(mid, 1.17f, .5f), Quaternion.Euler(0, mid, 0));
                collision.gameObject.AddComponent<BoxCollider>().size = new Vector3(.58f, .94f, .7f);
                var panel = Group("IndependentVisualControls_" + i, console, Radial(mid, 1.12f, .93f), Quaternion.Euler(-15, mid, 0));
                if (i % 2 == 0) InstrumentScreen(panel);
                else Gauge(panel);
                for (int k = 0; k < 4; k++)
                    Box("IndicatorButton", panel, new Vector3(-.17f + k * .113f, .015f, -.21f), new Vector3(.065f, .024f, .055f), k == 0 ? amber : cyan);
                var lever = Group("Lever_VisualOnly", panel, new Vector3(.19f, .015f, .11f));
                Shape("LeverSocket", lever, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.08f, .025f, .08f), bronze);
                Shape("LeverStem", lever, PrimitiveType.Cylinder, new Vector3(0, .075f, .026f), new Vector3(.018f, .075f, .018f), bronze, false, Quaternion.Euler(20, 0, 0));
                Shape("LeverGrip", lever, PrimitiveType.Sphere, new Vector3(0, .15f, .052f), Vector3.one * .065f, i % 2 == 0 ? amber : dark);
            }
            // A narrow luminous spindle recalls the TARDIS without hiding the site behind a large column.
            var spindle = Group("CentralLuminousSpindle", console, new Vector3(0, 0, 1.65f));
            Shape("SpindleFoot", spindle, PrimitiveType.Cylinder, new Vector3(0, .48f, 0), new Vector3(.31f, .48f, .31f), dark);
            Shape("SpindleLight", spindle, PrimitiveType.Cylinder, new Vector3(0, 1.2f, 0), new Vector3(.085f, .29f, .085f), cyan);
            foreach (float y in new[] { .94f, 1.5f })
                Shape("SpindleBrassCap", spindle, PrimitiveType.Cylinder, new Vector3(0, y, 0), new Vector3(.17f, .027f, .17f), bronze);
        }

        static void InstrumentScreen(Transform panel)
        {
            Box("ScreenFrame", panel, new Vector3(-.025f, .015f, .035f), new Vector3(.32f, .025f, .22f), bronze);
            Box("InstrumentGlass", panel, new Vector3(-.025f, .031f, .035f), new Vector3(.29f, .012f, .19f), screen);
            for (int k = 0; k < 5; k++)
                Box("DiagramBar", panel, new Vector3(-.13f + k * .05f, .039f, .025f), new Vector3(.016f, .004f, .055f + (k % 3) * .035f), cyan);
            Box("DiagramBaseline", panel, new Vector3(-.025f, .039f, -.037f), new Vector3(.24f, .004f, .006f), cyan);
        }

        static void Gauge(Transform panel)
        {
            Vector3 p = new Vector3(-.045f, .02f, .035f);
            Shape("AnalogGaugeRim", panel, PrimitiveType.Cylinder, p, new Vector3(.25f, .018f, .25f), bronze);
            Shape("AnalogGaugeFace", panel, PrimitiveType.Cylinder, p + Vector3.up * .019f, new Vector3(.216f, .006f, .216f), screen);
            for (int k = 0; k < 9; k++)
            {
                float angle = -120 + k * 30;
                Box("GaugeTick", panel, p + Radial(angle, .084f, .028f), new Vector3(.008f, .004f, .023f), amber, false, Quaternion.Euler(0, angle, 0));
            }
            Box("GaugeNeedle", panel, p + new Vector3(-.019f, .032f, .024f), new Vector3(.007f, .005f, .092f), cyan, false, Quaternion.Euler(0, -38, 0));
        }

        static Bounds SiteBounds()
        {
            var site = GameObject.Find("NuclearPlant_Exterior").transform.Cast<Transform>().First(t => t.name.StartsWith("NuclearSite") && t.gameObject.activeSelf);
            var renderers = site.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        [MenuItem("Nuclear Shift/Validate elevated overview")]
        public static void Validate()
        {
            var deck = GameObject.Find(RootName);
            if (deck == null) throw new InvalidOperationException("Observation deck missing.");
            Physics.SyncTransforms();
            var rig = Object.FindFirstObjectByType<XROrigin>();
            if (rig == null || Mathf.Abs(rig.transform.position.y - DeckHeight) > .01f)
                throw new InvalidOperationException("XR spawn must be on the elevated deck.");
            for (float z = -.18f; z >= -3.8f; z -= .15f)
                foreach (var c in Physics.OverlapCapsule(new Vector3(0, DeckHeight + .3f, z), new Vector3(0, DeckHeight + 1.6f, z), .23f))
                    if (c.transform.IsChildOf(deck.transform)) throw new InvalidOperationException("Obstructed spawn/rear access: " + c.name);
            if (!Physics.Raycast(new Vector3(0, DeckHeight + .2f, 0), Vector3.down, out var hit, .5f) || hit.collider.name != "ObservationDeck_Floor")
                throw new InvalidOperationException("Spawn has no supporting deck floor.");
            if (deck.GetComponentsInChildren<Collider>().Count(c => c.name.Contains("WindowBarrier")) != 3)
                throw new InvalidOperationException("Panorama window boundaries missing.");
            var preview = PreviewCamera();
            try
            {
                Bounds bounds = SiteBounds();
                foreach (float x in new[] { bounds.min.x, bounds.max.x })
                    foreach (float y in new[] { bounds.min.y, bounds.max.y })
                        foreach (float z in new[] { bounds.min.z, bounds.max.z })
                        {
                            Vector3 p = preview.WorldToViewportPoint(new Vector3(x, y, z));
                            if (p.z <= 0 || p.x < .02f || p.x > .98f || p.y < .02f || p.y > .98f)
                                throw new InvalidOperationException("Full site exceeds overview framing: " + p);
                        }
                // Framing alone is insufficient: the actual console must leave the site visible.
                foreach (float x in new[] { bounds.min.x, bounds.center.x, bounds.max.x })
                    foreach (float z in new[] { bounds.min.z, bounds.max.z })
                    {
                        Vector3 point = new Vector3(x, bounds.min.y + .5f, z);
                        Vector3 direction = point - preview.transform.position;
                        foreach (var obstruction in Physics.RaycastAll(preview.transform.position, direction.normalized, direction.magnitude))
                            if (obstruction.collider.transform.IsChildOf(deck.transform) && !obstruction.collider.name.Contains("WindowBarrier"))
                                throw new InvalidOperationException(obstruction.collider.name + " hides the site ground: " + point);
                    }
            }
            finally { Object.DestroyImmediate(preview.gameObject); }
            Debug.Log("OVERVIEW_VALIDATED: spawn, rear access, floor, window barriers and full-site framing passed.");
        }

        static Camera PreviewCamera()
        {
            var camera = new GameObject("TemporaryOverviewPreview").AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(0, DeckHeight + 1.65f, -.18f), Quaternion.Euler(12, 0, 0));
            camera.fieldOfView = 70;
            camera.aspect = 16f / 9;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 700;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.useOcclusionCulling = false;
            return camera;
        }

        public static void RenderPreviews()
        {
            Directory.CreateDirectory(Folder);
            var camera = PreviewCamera();
            var rig = Object.FindFirstObjectByType<XROrigin>();
            var rigRenderers = rig != null ? rig.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
            var renderingStates = rigRenderers.Select(r => r.forceRenderingOff).ToArray();
            foreach (var renderer in rigRenderers) renderer.forceRenderingOff = true;
            try
            {
                Render(camera, Folder + "/Overview_PlayerView.png");
                camera.transform.SetPositionAndRotation(new Vector3(0, DeckHeight + 2.7f, -2.65f), Quaternion.Euler(32, 0, 0));
                Render(camera, Folder + "/Overview_Console.png");
            }
            finally
            {
                for (int i = 0; i < rigRenderers.Length; i++) rigRenderers[i].forceRenderingOff = renderingStates[i];
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 900, 24);
            var previous = RenderTexture.active;
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                // Prime URP's first camera render after authoring new renderers/lights.
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(texture);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
