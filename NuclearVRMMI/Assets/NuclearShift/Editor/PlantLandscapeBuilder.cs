using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Rng = System.Random;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Paysage extérieur de la centrale, généré pour le Quest 3 : deux réacteurs, salles des machines,
    /// cheminées, 4 tours de refroidissement, poste électrique et lignes THT, grue, château d'eau, parking,
    /// clôture, fleuve, collines boisées, villages éclairés et ciel étoilé.
    /// Tout est fusionné en 5 maillages à couleurs de sommets, un seul matériau (NuclearShift/Landscape,
    /// éclairage par sommet, sans texture ni ombre) + le ciel : quelques draw calls au total.
    /// </summary>
    public static class PlantLandscapeBuilder
    {
        const string Folder = "Assets/NuclearShift/Landscape";
        public const string PreviewFolder = "Temp/LandscapePreview";
        const string RootName = "PaysageCentrale";
        const float G = -.5f;                 // niveau du sol extérieur (Sol_Exterieur_01)
        const float RiverHalf = 9;
        const float WaterY = G - .55f;
        static readonly Vector3 Eye = new Vector3(0, 1.6f, 0);

        // Palette (sRGB, convertie en linéaire dans Kit).
        static readonly Color Concrete = new Color(.62f, .62f, .60f), ConcreteDark = new Color(.42f, .43f, .43f),
            TowerC = new Color(.52f, .54f, .55f), TowerStain = new Color(.38f, .39f, .40f), Interior = new Color(.08f, .08f, .09f),
            Cladding = new Color(.36f, .46f, .58f), CladdingRoof = new Color(.25f, .28f, .32f), Beige = new Color(.66f, .61f, .52f),
            Roof = new Color(.22f, .23f, .25f), Steel = new Color(.55f, .58f, .60f), SteelDark = new Color(.26f, .28f, .30f),
            Asphalt = new Color(.12f, .125f, .13f), Paint = new Color(.82f, .82f, .76f), Gravel = new Color(.36f, .36f, .35f),
            Yard = new Color(.30f, .30f, .29f), Grass = new Color(.15f, .23f, .13f), GrassFar = new Color(.14f, .19f, .16f),
            Mud = new Color(.22f, .20f, .16f), Water = new Color(.035f, .06f, .09f), Yellow = new Color(.88f, .66f, .10f),
            Red = new Color(.78f, .10f, .08f), White = new Color(.90f, .90f, .88f), Sodium = new Color(1f, .62f, .28f),
            Window = new Color(1f, .84f, .58f), WindowCool = new Color(.80f, .90f, 1f), Glass = new Color(.06f, .08f, .10f),
            RedLight = new Color(1f, .10f, .05f), Olive = new Color(.27f, .31f, .26f), Insulator = new Color(.36f, .24f, .18f),
            Trunk = new Color(.20f, .15f, .10f), Pine = new Color(.08f, .15f, .10f), Leaf = new Color(.12f, .20f, .10f);

        static readonly List<(Vector2 a, Vector2 b, float w)> roads = new List<(Vector2, Vector2, float)>();
        static readonly List<Rect> pads = new List<Rect>();

        [MenuItem("Nuclear Shift/Build plant landscape (Quest)")]
        static void Menu()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Quitte le mode Play avant de générer le paysage."); return; }
            var systems = Object.FindAnyObjectByType<RepairMapSystems>(FindObjectsInactive.Include);
            if (systems == null) { Debug.LogError("Ouvre la scène NuclearPlant (RepairMapSystems introuvable)."); return; }
            var land = Build(systems);
            EditorSceneManager.MarkSceneDirty(systems.gameObject.scene);
            Capture();
            Debug.Log($"LANDSCAPE_BUILT: {land.triangles} triangles. Aperçus : {Path.GetFullPath(PreviewFolder)}");
        }

        [MenuItem("Nuclear Shift/Export landscape previews")]
        public static void Capture()
        {
            Directory.CreateDirectory(PreviewFolder);
            var systems = Object.FindAnyObjectByType<RepairMapSystems>(FindObjectsInactive.Include);
            if (systems != null) systems.Refresh();
            Shot("outside.png", new Vector3(0, 2.2f, 3), new Vector3(4, 0, 0), 90);
            Shot("aerial.png", new Vector3(0, 70, -60), new Vector3(28, 0, 0), 75);
            Shot("cars.png", new Vector3(4, 2.4f, 23), new Vector3(14, 25, 0), 55);
            Shot("parking.png", new Vector3(15, 4.5f, 9.8f), new Vector3(28, 0, 0), 60);
            Shot("plane.png", new Vector3(-14, 101, 262), new Vector3(12, 30, 0), 60);
            // Plans de la salle utilisés par le fond du menu (PlantMenuBackdrop).
            RoomShot("menu-salle.png", new Vector3(-.85f, 1.95f, -1.4f), new Vector3(0, 1f, .7f), 52);
            RoomShot("menu-baie.png", new Vector3(0, 2.2f, -1.5f), new Vector3(0, 1.1f, 1.2f), 58);
        }

        static void RoomShot(string file, Vector3 position, Vector3 look, float fov) =>
            Shot(file, position, Quaternion.LookRotation(look - position).eulerAngles, fov);

        static void Shot(string file, Vector3 position, Vector3 euler, float fov)
        {
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var go = new GameObject("LandscapePreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
                cam.fieldOfView = fov;
                cam.nearClipPlane = .03f;
                cam.farClipPlane = 420;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.008f, .015f, .04f);
                cam.targetTexture = target;
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(PreviewFolder, file), image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(target);
            }
        }

        public static PlantLandscape Build(RepairMapSystems systems)
        {
            var scene = systems.gameObject.scene;
            foreach (var old in scene.GetRootGameObjects()) if (old.name == RootName) Object.DestroyImmediate(old);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NuclearShift", "Landscape");
            roads.Clear();
            pads.Clear();

            var landMat = MaterialAsset("Landscape", "NuclearShift/Landscape", m => m.SetFloat("_Brightness", 1.6f));
            var skyMat = MaterialAsset("Sky", "NuclearShift/Sky", m => m.SetColor("_BaseColor", new Color(.008f, .014f, .035f)));

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var marker = root.AddComponent<PlantLandscape>();
            var rng = new Rng(20261130);

            var terrain = new Kit();
            var near = new Kit();
            var plant = new Kit();
            var far = new Kit();
            var sky = new Kit { Linear = false };

            // Les routes et aires sont déclarées d'abord : le sol, les arbres et les halos de lampadaires en tiennent compte.
            Roads(near, plant, far);
            Terrain(terrain);
            Foreground(near, rng);
            Units(plant, rng);
            var towers = new List<(Vector3 top, float scale)>
            {
                (CoolingTower(plant, rng, 62, 126, 1.15f), 1.15f),
                (CoolingTower(plant, rng, -60, 124, 1.2f), 1.2f),
            };
            Switchyard(plant, rng);
            PowerLines(plant, far);
            Crane(plant, 6, 117, 52, 40, 12, 18);
            WaterTower(plant, -42, 86);
            Warehouses(plant, rng);
            Riverside(far, rng);
            Trees(far, rng);
            Villages(far, rng);
            Sky(sky, rng);

            int tris = 0;
            Emit(root.transform, "Landscape_Terrain", terrain, landMat, ref tris);
            Emit(root.transform, "Landscape_Near", near, landMat, ref tris);
            Emit(root.transform, "Landscape_Plant", plant, landMat, ref tris);
            Emit(root.transform, "Landscape_Far", far, landMat, ref tris);
            var skyRenderer = Emit(root.transform, "Landscape_Sky", sky, skyMat, ref tris);

            foreach (var (top, scale) in towers) Vapour(root.transform, top, scale);
            Plane(root.transform, landMat, ref tris);
            BrightenSuppliedTowers(systems);

            HideOldExterior(systems);
            MoveSuppliedTower(systems, "Tour_Refroidissement_01", new Vector3(26, 0, 128));
            MoveSuppliedTower(systems, "Tour_Refroidissement_02", new Vector3(-24, 0, 130));
            systems.skyPanel = skyRenderer;
            EditorUtility.SetDirty(systems);
            Atmosphere();

            marker.version = PlantLandscape.CurrentVersion;
            marker.triangles = tris;
            EditorUtility.SetDirty(marker);
            AssetDatabase.SaveAssets();
            return marker;
        }

        // ───────────────────────── Scène ─────────────────────────

        static Material MaterialAsset(string name, string shaderName, Action<Material> setup)
        {
            string path = Folder + "/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Shader introuvable : " + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.enableInstancing = false;
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static MeshRenderer Emit(Transform parent, string name, Kit kit, Material mat, ref int tris)
        {
            string path = Folder + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var mesh = kit.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            tris += kit.Triangles;
            return r;
        }

        static void HideOldExterior(RepairMapSystems systems)
        {
            string[] prefixes = { "Sol_Exterieur_01", "Ciel_01", "Batiments_01", "Lumieres_Site_01" };
            foreach (var r in systems.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var p in prefixes)
                    if (r.name.StartsWith(p) || r.transform.parent != null && r.transform.parent.name.StartsWith(p))
                    {
                        r.enabled = false;
                        EditorUtility.SetDirty(r);
                    }
        }

        /// <summary>
        /// Recule une tour de refroidissement d'origine (et tout ce qui l'accompagne : voyants, projecteur,
        /// vapeur, joints de coffrage, appuis) pour dégager l'axe de la baie vitrée. Idempotent.
        /// </summary>
        static void MoveSuppliedTower(RepairMapSystems systems, string name, Vector3 target)
        {
            MeshRenderer shell = null;
            foreach (var r in systems.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith(name) && (shell == null || r.bounds.size.y > shell.bounds.size.y)) shell = r;
            if (shell == null) return;
            var center = shell.bounds.center;
            var delta = new Vector3(target.x - center.x, 0, target.z - center.z);
            if (delta.sqrMagnitude < .01f) return;
            bool Near(Vector3 p) => new Vector2(p.x - center.x, p.z - center.z).magnitude < 16.5f;
            var moved = new HashSet<Transform>();
            foreach (var t in systems.GetComponentsInChildren<Transform>(true))
            {
                if (t == systems.transform || moved.Contains(t.parent)) { if (t != systems.transform) moved.Add(t); continue; }
                bool tower = t.name.StartsWith(name);
                bool detail = t.GetComponent<Light>() != null || t.GetComponent<ParticleSystem>() != null || t.name == "TowerBaseSupport";
                if (tower || detail && Near(t.position))
                {
                    t.position += delta;
                    moved.Add(t);
                    EditorUtility.SetDirty(t);
                }
            }
            foreach (var line in systems.GetComponentsInChildren<LineRenderer>(true))
            {
                if (!line.useWorldSpace || line.positionCount == 0 || !Near(line.GetPosition(0))) continue;
                var points = new Vector3[line.positionCount];
                line.GetPositions(points);
                for (int i = 0; i < points.Length; i++) points[i] += delta;
                line.SetPositions(points);
                EditorUtility.SetDirty(line);
            }
        }

        /// <summary>Avion de ligne qui passe au loin : feux de navigation rouge / vert, flash blanc, balise rouge.</summary>
        static void Plane(Transform parent, Material mat, ref int tris)
        {
            var k = new Kit();
            AirlinerModel(k);
            var renderer = Emit(parent, "Landscape_Plane", k, mat, ref tris);
            renderer.gameObject.AddComponent<PlantSkyTraffic>();
            renderer.transform.SetPositionAndRotation(new Vector3(0, 95, 285), Quaternion.LookRotation(Vector3.right));
            // Circulation sur la route du site : deux voitures phares allumés, une par voie.
            var paints = new[] { new Color(.75f, .77f, .8f), new Color(.6f, .1f, .08f) };
            for (int i = 0; i < 2; i++)
            {
                var car = new Kit();
                CarModel(car, Vector3.zero, Quaternion.identity, paints[i], i, true);
                var r = Emit(parent, "Landscape_Car_" + i, car, mat, ref tris);
                var road = r.gameObject.AddComponent<PlantRoadTraffic>();
                road.lane = i == 0 ? 31.1f : 33.9f;
                road.direction = i == 0 ? 1 : -1;
                road.speed = i == 0 ? 11 : 9;
                road.offset = i * 9;
                road.ground = G + .05f;
                r.transform.SetPositionAndRotation(new Vector3(i == 0 ? -6 : 10, road.ground, road.lane), Quaternion.LookRotation(new Vector3(road.direction, 0, 0)));
            }
        }

        /// <summary>Tours d'origine : béton plus clair et projecteurs qui éclairent toute la coque.</summary>
        static void BrightenSuppliedTowers(RepairMapSystems systems)
        {
            var beton = AssetDatabase.LoadAssetAtPath<Material>("Assets/NuclearShift/ControlRoomMap/Materials/Tour_Beton.mat");
            if (beton != null)
            {
                beton.SetColor("_BaseColor", new Color(.66f, .68f, .70f));
                EditorUtility.SetDirty(beton);
            }
            foreach (var light in systems.GetComponentsInChildren<Light>(true))
                if (light.name.StartsWith("TowerFloodlight"))
                {
                    light.range = 62;
                    var p = light.transform.position;
                    light.transform.position = new Vector3(p.x, 4, p.z);
                    EditorUtility.SetDirty(light);
                }
        }

        static void Atmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.07f, .095f, .17f);
            RenderSettings.fogStartDistance = 60;
            RenderSettings.fogEndDistance = 340;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cam.CompareTag("MainCamera") || cam.stereoTargetEye != StereoTargetEyeMask.None && cam.targetTexture == null)
                {
                    cam.farClipPlane = 400;
                    EditorUtility.SetDirty(cam);
                }
        }

        static void Vapour(Transform parent, Vector3 top, float scale)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/NuclearShift/ControlRoomMap/Materials/Vapour.mat");
            if (mat == null) return;
            var go = new GameObject("CoolingTowerVapour");
            go.transform.SetParent(parent, false);
            go.transform.position = top;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 13;
            main.startSpeed = 1.5f;
            main.startSize = 7 * scale;
            main.maxParticles = 36;
            main.startColor = new Color(.7f, .76f, .82f, .3f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 3.5f * scale;
            shape.rotation = new Vector3(-90, 0, 0);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .4f;
            velocity.y = 1.8f;
            velocity.z = 0;
            var emission = ps.emission;
            emission.rateOverTime = 1.6f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 2));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ───────────────────────── Terrain ─────────────────────────

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        static float RiverZ(float x) => 158 + 5 * Mathf.Sin(x * .013f + .6f);
        static bool InSite(float x, float z) => Mathf.Abs(x) < 112 && z > -95 && z < 141;
        // Dans le champ de la baie vitrée (avec marge pour se pencher) et à l'intérieur du dôme de ciel.
        static bool Visible(float x, float z, float margin = 30) => Mathf.Abs(x) < z * 1.35f + margin && x * x + z * z < 316 * 316;

        static float Height(float x, float z)
        {
            if (InSite(x, z)) return G;
            float h = .6f * Mathf.PerlinNoise(x * .05f + 20, z * .05f + 20);
            h += Smooth(Mathf.InverseLerp(176, 245, z)) *
                 (6 + 32 * Mathf.PerlinNoise(x * .009f + 4.2f, z * .011f + 1.3f) + 8 * Mathf.PerlinNoise(x * .035f + 9, z * .035f));
            h += Smooth(Mathf.InverseLerp(140, 260, Mathf.Abs(x))) * Smooth(Mathf.InverseLerp(30, 110, z)) *
                 (10 + 22 * Mathf.PerlinNoise(x * .012f + 2, z * .012f + 5));
            float dz = Mathf.Abs(z - RiverZ(x));
            h = Mathf.Lerp(h, -1.7f, Smooth(Mathf.InverseLerp(RiverHalf + 4, RiverHalf - 1, dz)));
            return G + h;
        }

        static bool OnRoad(float x, float z, float margin)
        {
            var p = new Vector2(x, z);
            foreach (var (a, b, w) in roads)
            {
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < w * .5f + margin) return true;
            }
            foreach (var r in pads) if (r.Contains(p)) return true;
            return false;
        }

        static Color GroundColor(float x, float z)
        {
            float n = Mathf.PerlinNoise(x * .07f + 11, z * .07f + 3) - .5f;
            if (InSite(x, z)) return Gravel * (1 + n * .06f);
            if (Mathf.Abs(z - RiverZ(x)) < RiverHalf + 5) return Mud * (1 + n * .2f);
            return Color.Lerp(Grass, GrassFar, Mathf.InverseLerp(170, 320, z)) * (1 + n * .45f);
        }

        static Color SurfaceColor(float x, float z)
        {
            if (OnRoad(x, z, 0)) return Asphalt;
            return GroundColor(x, z);
        }

        static void Terrain(Kit k)
        {
            var xs = new List<float>();
            for (float x = -420; x <= 420; x += 10) xs.Add(x);
            var zs = new List<float>();
            // Le sol s'étend aussi derrière et sur les côtés de la salle : il est visible quand le joueur est
            // projeté dans les airs pendant la fusion.
            for (float z = -97; z < 143; z += 10) zs.Add(z);
            for (float z = 143; z < 180; z += 3) zs.Add(z);
            for (float z = 180; z <= 340; z += 8) zs.Add(z);
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < zs.Count; j++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f;
                    if (cx * cx + cz * cz > 316 * 316) continue;
                    var p00 = new Vector3(x0, Height(x0, z0), z0);
                    var p10 = new Vector3(x1, Height(x1, z0), z0);
                    var p11 = new Vector3(x1, Height(x1, z1), z1);
                    var p01 = new Vector3(x0, Height(x0, z1), z1);
                    var n = Vector3.Cross((p01 - p00) + (p11 - p10), (p10 - p00) + (p11 - p01));
                    k.Quad(p00, p10, p11, p01, n, GroundColor((x0 + x1) * .5f, (z0 + z1) * .5f));
                }
            // Fleuve : bande d'eau qui suit le méandre.
            for (float x = -420; x < 420; x += 10)
            {
                if (!Visible(x + 5, 158, 60)) continue;
                float za = RiverZ(x), zb = RiverZ(x + 10), w = RiverHalf + 2.5f;
                k.Quad(new Vector3(x, WaterY, za - w), new Vector3(x + 10, WaterY, zb - w), new Vector3(x + 10, WaterY, zb + w),
                    new Vector3(x, WaterY, za + w), Vector3.up, Water);
            }
        }

        static Vector3 At(Vector2 p, float lift) => new Vector3(p.x, Height(p.x, p.y) + (InSite(p.x, p.y) ? lift : lift + .3f), p.y);

        static void Road(Kit k, Vector2 a, Vector2 b, float width, bool center, bool edges = true)
        {
            roads.Add((a, b, width));
            var dir = b - a;
            float len = dir.magnitude;
            dir /= len;
            var side = new Vector2(-dir.y, dir.x);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / 6));
            for (int i = 0; i < steps; i++)
            {
                var p0 = a + dir * (len * i / steps);
                var p1 = a + dir * (len * (i + 1) / steps);
                k.Quad(At(p0 + side * width * .5f, .04f), At(p1 + side * width * .5f, .04f), At(p1 - side * width * .5f, .04f),
                    At(p0 - side * width * .5f, .04f), Vector3.up, Asphalt);
                if (center && i % 2 == 0) Stripe(k, p0, p1, Vector2.zero, side, .14f);
                if (edges)
                {
                    Stripe(k, p0, p1, side * (width * .5f - .35f), side, .12f);
                    Stripe(k, p0, p1, -side * (width * .5f - .35f), side, .12f);
                }
            }
        }

        static void Stripe(Kit k, Vector2 p0, Vector2 p1, Vector2 offset, Vector2 side, float w)
        {
            var s = side * (w * .5f);
            k.Quad(At(p0 + offset + s, .055f), At(p1 + offset + s, .055f), At(p1 + offset - s, .055f), At(p0 + offset - s, .055f), Vector3.up, Paint);
        }

        static void Roads(Kit near, Kit plant, Kit far)
        {
            Road(near, new Vector2(-112, 32.5f), new Vector2(112, 32.5f), 6.5f, true);
            Road(near, new Vector2(0, 35.5f), new Vector2(0, 38.5f), 6, false, false);
            Road(near, new Vector2(12.5f, 28), new Vector2(12.5f, 29.5f), 5, false, false);
            Road(plant, new Vector2(-112, 102.5f), new Vector2(112, 102.5f), 6, true);
            Road(plant, new Vector2(-88, 35.5f), new Vector2(-88, 99.5f), 6, true);
            Road(plant, new Vector2(88, 35.5f), new Vector2(88, 50), 6, true);
            Road(far, new Vector2(-110, 105.5f), new Vector2(-122, 138), 6, true);
            Road(far, new Vector2(-122, 176), new Vector2(-140, 230), 6, true);
            Road(far, new Vector2(-140, 230), new Vector2(-175, 262), 6, true);
            // Parking du personnel et aire du poste électrique.
            pads.Add(new Rect(4, 14, 22, 14));
            pads.Add(new Rect(76, 64, 40, 35));
            pads.Add(new Rect(-11, 19, 16, 8));
            near.Quad(new Vector3(4, G + .035f, 14), new Vector3(26, G + .035f, 14), new Vector3(26, G + .035f, 28), new Vector3(4, G + .035f, 28), Vector3.up, Asphalt);
            plant.Quad(new Vector3(76, G + .03f, 64), new Vector3(116, G + .03f, 64), new Vector3(116, G + .03f, 99), new Vector3(76, G + .03f, 99), Vector3.up, Yard);
        }

        // ───────────────────────── Premier plan ─────────────────────────

        static void Foreground(Kit k, Rng rng)
        {
            // Dalle sous les réservoirs existants (ils reposaient à 0 m, le sol est à -0,5 m).
            k.Block(-3, 23, 16, 8, .5f, ConcreteDark, Concrete);

            // Clôture de la zone protégée.
            for (float x = -120; x <= 120; x += 3)
            {
                var b = new Vector3(x, G, 9.5f);
                k.Beam(b, b + Vector3.up * 2.6f, .08f, Steel);
                k.Beam(b + Vector3.up * 2.6f, b + new Vector3(0, 3f, .4f), .05f, Steel);
            }
            for (float x = -120; x < 120; x += 30)
            {
                foreach (float y in new[] { .25f, 1.3f, 2.5f }) k.Beam(new Vector3(x, G + y, 9.5f), new Vector3(x + 30, G + y, 9.5f), .045f, Steel);
                k.Beam(new Vector3(x, G + 2.8f, 9.72f), new Vector3(x + 30, G + 2.8f, 9.72f), .04f, SteelDark);
                k.Beam(new Vector3(x, G + 2.96f, 9.9f), new Vector3(x + 30, G + 2.96f, 9.9f), .04f, SteelDark);
            }

            // Bâtiment administratif (3 étages éclairés) et mâts de drapeaux.
            Office(k, rng, -46, 21, 16, 9, 11.5f, 3, Beige, .55f, Window);
            k.Block(-46, 16, 7, 2.6f, .35f, SteelDark, Steel, G + 3.2f);
            for (int i = 0; i < 2; i++)
            {
                var b = new Vector3(-33.5f + i * 1.6f, G, 15.5f);
                k.Beam(b, b + Vector3.up * 8, .07f, Steel);
                Flag(k, b + Vector3.up * 7.9f, i == 0);
            }

            // Parking : marquages, voitures, lampadaires.
            for (int i = 0; i <= 7; i++)
            {
                float x = 5.5f + i * 2.6f;
                Stripe(k, new Vector2(x, 15), new Vector2(x, 19.8f), Vector2.zero, Vector2.right, .1f);
                Stripe(k, new Vector2(x, 22.2f), new Vector2(x, 27), Vector2.zero, Vector2.right, .1f);
            }
            Color[] paints = { White, White, new Color(.7f, .72f, .74f), new Color(.08f, .09f, .1f), new Color(.14f, .22f, .42f), new Color(.6f, .1f, .08f), new Color(.4f, .42f, .44f) };
            for (int i = 0; i < 7; i++)
            {
                if (rng.NextDouble() < .8) Car(k, 6.8f + i * 2.6f, 17.4f, 0, paints[rng.Next(paints.Length)], rng.Next(3) == 0 ? 1 : 0);
                if (rng.NextDouble() < .7) Car(k, 6.8f + i * 2.6f, 24.6f, 180, i % 3 == 1 ? White : paints[rng.Next(paints.Length)], i % 3 == 1 ? 2 : rng.Next(2));
            }
            Lamp(k, 9, 21, Vector3.right);
            Lamp(k, 21, 21, Vector3.left);

            // Lampadaires de la route d'accès.
            for (float x = -98; x <= 98; x += 14) Lamp(k, x, 28.6f, Vector3.forward);

            // Conteneurs et petit atelier côté droit.
            Color[] boxes = { new Color(.15f, .3f, .55f), new Color(.6f, .14f, .1f), new Color(.75f, .45f, .12f), new Color(.4f, .42f, .4f) };
            for (int i = 0; i < 5; i++)
            {
                k.Block(31 + i * 2.7f, 20, 2.44f, 6.06f, 2.6f, boxes[i % boxes.Length]);
                if (i % 2 == 0) k.Block(31 + i * 2.7f, 20, 2.44f, 6.06f, 2.6f, boxes[(i + 1) % boxes.Length], null, G + 2.6f);
            }
            Warehouse(k, rng, 52, 21, 16, 10, 7);
        }

        static void Flag(Kit k, Vector3 top, bool french)
        {
            var right = Vector3.right * .55f;
            var down = Vector3.down * 1.1f;
            if (french)
            {
                Color[] c = { new Color(.05f, .15f, .55f), White, new Color(.85f, .1f, .12f) };
                for (int i = 0; i < 3; i++)
                {
                    var a = top + right * i;
                    k.Quad(a, a + right, a + right + down, a + down, Vector3.back, c[i]);
                    k.Quad(a, a + right, a + right + down, a + down, Vector3.forward, c[i]);
                }
            }
            else
            {
                var r3 = right * 3;
                k.Quad(top, top + r3, top + r3 + down, top + down, Vector3.back, new Color(.05f, .2f, .6f));
                k.Quad(top, top + r3, top + r3 + down, top + down, Vector3.forward, new Color(.05f, .2f, .6f));
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6;
                    k.Dot(top + r3 * .5f + down * .5f + new Vector3(Mathf.Cos(a) * .33f, Mathf.Sin(a) * .33f, -.02f), .08f, new Color(1, .85f, .1f), .2f);
                }
            }
        }

        static void Car(Kit k, float x, float z, float yaw, Color paint, int style = 0) =>
            CarModel(k, new Vector3(x, G, z), Quaternion.Euler(0, yaw, 0), paint, style, false);

        /// <summary>
        /// Voiture low poly sculptée : carrosserie extrudée d'après une silhouette de profil (capot, pare-brise,
        /// toit, coffre), habitacle rétréci vers le toit, vitres, roues à jantes, optiques. L'avant est +Z local.
        /// style 0 = berline compacte, 1 = break, 2 = utilitaire.
        /// </summary>
        static void CarModel(Kit k, Vector3 origin, Quaternion q, Color paint, int style, bool lightsOn)
        {
            var under = new Color(.05f, .05f, .055f);
            var trim = new Color(.16f, .17f, .18f);
            Vector2[] body, cabin;
            float bodyHw, roofHw, wheelR, axle;
            switch (style)
            {
                case 1:
                    body = new[] { new Vector2(-2.25f, .36f), new Vector2(2.25f, .36f), new Vector2(2.32f, .68f), new Vector2(2.12f, .9f), new Vector2(1.0f, 1.02f), new Vector2(-2.2f, 1.06f), new Vector2(-2.32f, .7f) };
                    cabin = new[] { new Vector2(1.0f, 1.02f), new Vector2(.3f, 1.55f), new Vector2(-2.0f, 1.58f), new Vector2(-2.2f, 1.06f) };
                    bodyHw = .92f; roofHw = .74f; wheelR = .34f; axle = 1.42f;
                    break;
                case 2:
                    body = new[] { new Vector2(-2.55f, .42f), new Vector2(2.5f, .42f), new Vector2(2.58f, .78f), new Vector2(2.4f, 1.08f), new Vector2(1.65f, 1.18f), new Vector2(-2.58f, 1.18f), new Vector2(-2.62f, .78f) };
                    cabin = new[] { new Vector2(1.65f, 1.18f), new Vector2(.95f, 2.08f), new Vector2(-2.5f, 2.12f), new Vector2(-2.58f, 1.18f) };
                    bodyHw = 1.0f; roofHw = .95f; wheelR = .37f; axle = 1.62f;
                    break;
                default:
                    body = new[] { new Vector2(-2.1f, .33f), new Vector2(2.1f, .33f), new Vector2(2.16f, .62f), new Vector2(2.0f, .82f), new Vector2(.92f, .95f), new Vector2(-1.62f, .99f), new Vector2(-2.06f, .9f), new Vector2(-2.16f, .62f) };
                    cabin = new[] { new Vector2(.92f, .95f), new Vector2(.12f, 1.42f), new Vector2(-1.05f, 1.44f), new Vector2(-1.62f, .99f) };
                    bodyHw = .88f; roofHw = .7f; wheelR = .32f; axle = 1.32f;
                    break;
            }
            // Carrosserie : bas de caisse sombre, pare-chocs gris, le reste en couleur.
            var bodyHws = new float[body.Length];
            for (int i = 0; i < body.Length; i++) bodyHws[i] = bodyHw;
            k.Prism(origin, q, body, bodyHws, paint, i => i == 0 ? under : i == 1 || i == body.Length - 1 ? trim : paint);
            // Habitacle : vitré sur les côtés (utilitaire : tôlé à l'arrière), pare-brise et lunette en verre.
            var cabinHws = new float[cabin.Length];
            for (int i = 0; i < cabin.Length; i++) cabinHws[i] = Mathf.Lerp(bodyHw - .05f, roofHw, Mathf.InverseLerp(cabin[0].y, cabin[1].y, cabin[i].y));
            k.Prism(origin, q, cabin, cabinHws, style == 2 ? paint : Glass, i => i == 1 ? paint : i == 3 ? paint : Glass);
            if (style == 2)
            {
                // Vitres latérales avant de l'utilitaire.
                foreach (float s in new[] { -1f, 1f })
                {
                    float wx = s * (bodyHw - .02f);
                    k.Quad(origin + q * new Vector3(wx, 1.3f, 1.55f), origin + q * new Vector3(wx, 1.3f, .55f), origin + q * new Vector3(wx, 1.95f, .55f), origin + q * new Vector3(wx, 1.95f, 1.05f),
                        q * new Vector3(s, 0, 0), Glass);
                }
            }
            else
            {
                // Montant central (pilier B) en couleur.
                float mz = Mathf.Lerp(cabin[0].x, cabin[3].x, .5f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float wx = s * (Mathf.Lerp(bodyHw, roofHw, .5f) + .01f);
                    k.Quad(origin + q * new Vector3(wx, cabin[3].y, mz - .07f), origin + q * new Vector3(wx, cabin[3].y, mz + .07f),
                        origin + q * new Vector3(wx, cabin[2].y - .02f, mz + .07f), origin + q * new Vector3(wx, cabin[2].y - .02f, mz - .07f), q * new Vector3(s, 0, 0), paint);
                }
            }
            // Roues.
            foreach (float s in new[] { -1f, 1f })
                foreach (float az in new[] { -axle, axle })
                    k.Wheel(origin + q * new Vector3(s * (bodyHw - .1f), wheelR, az), q * new Vector3(s, 0, 0), wheelR, .24f);
            // Optiques : phares à l'avant, feux rouges à l'arrière.
            float front = body[1].x + .02f, rear = body[0].x - .02f, ly = Mathf.Lerp(body[1].y, body[3].y, .55f);
            foreach (float s in new[] { -1f, 1f })
            {
                var hc = origin + q * new Vector3(s * (bodyHw - .28f), ly, front + .06f);
                var tc = origin + q * new Vector3(s * (bodyHw - .2f), ly + .05f, rear - .02f);
                k.Box(hc, new Vector3(.36f, .14f, .06f), q.eulerAngles.y, new Color(1f, .95f, .82f), null, lightsOn ? 6 : .15f);
                k.Box(tc, new Vector3(.3f, .12f, .06f), q.eulerAngles.y, new Color(.85f, .06f, .04f), null, lightsOn ? 3 : .08f);
            }
        }

        /// <summary>Avion de ligne low poly (pas de marque) : fuselage profilé, ailes en flèche, réacteurs, empennage.</summary>
        static void AirlinerModel(Kit k)
        {
            var white = new Color(.86f, .88f, .9f);
            var grey = new Color(.55f, .58f, .62f);
            var tail = new Color(.16f, .3f, .55f);
            var dark = new Color(.1f, .11f, .13f);
            // Fuselage : du cône de queue (−Z) au nez (+Z), le dessous de la queue remonte.
            float[] zs = { -19, -16, -11, -6, 9, 13.5f, 16.2f, 18 };
            float[] rs = { .3f, 1.15f, 1.85f, 1.95f, 1.95f, 1.75f, 1.1f, .25f };
            float[] ys = { 1.55f, 1.15f, .35f, 0, 0, -.05f, -.22f, -.38f };
            k.LoftZ(zs, rs, ys, 14, i => i == 0 ? grey : white);
            // Pare-brise : bandeau sombre sur le haut du nez.
            k.Quad(new Vector3(-.95f, .95f, 14.6f), new Vector3(.95f, .95f, 14.6f), new Vector3(.75f, .7f, 15.9f), new Vector3(-.75f, .7f, 15.9f), new Vector3(0, 1, .8f), dark);
            // Ailes (dièdre, flèche), stabilisateurs, dérive.
            foreach (float s in new[] { -1f, 1f })
            {
                k.Fin(new Vector3(s * 1.7f, -.75f, 4.2f), new Vector3(s * 1.7f, -.75f, -3.4f), new Vector3(s * 17.5f, .55f, -4.6f), new Vector3(s * 17.5f, .55f, -6.6f), .55f, .16f, Vector3.up, grey);
                k.Fin(new Vector3(s * .7f, 1.25f, -13.6f), new Vector3(s * .7f, 1.25f, -17.6f), new Vector3(s * 6.2f, 1.55f, -17.4f), new Vector3(s * 6.2f, 1.55f, -18.9f), .3f, .1f, Vector3.up, grey);
                // Réacteur sous l'aile, avec son mât.
                k.LoftZ(new[] { 1.2f, 2f, 5.6f, 6.6f }, new[] { .75f, 1.05f, 1.0f, .55f }, new[] { -1.75f, -1.75f, -1.75f, -1.75f }, 10, i => i == 0 ? dark : white, s * 6.2f);
                k.Fin(new Vector3(s * 6.2f, -1.0f, 5.0f), new Vector3(s * 6.2f, -1.0f, 1.6f), new Vector3(s * 6.2f, -.3f, 3.6f), new Vector3(s * 6.2f, -.3f, .4f), .25f, .2f, Vector3.right, grey);
            }
            k.Fin(new Vector3(0, 1.6f, -11.8f), new Vector3(0, 1.6f, -17.6f), new Vector3(0, 7.8f, -16.4f), new Vector3(0, 7.8f, -18.7f), .35f, .12f, Vector3.right, tail);
            // Feux : navigation rouge (gauche) / verte (droite), flashs blancs, balises rouges dessus et dessous.
            k.Box(new Vector3(-17.6f, .6f, -5.2f), Vector3.one * .45f, 0, RedLight, null, 12);
            k.Box(new Vector3(17.6f, .6f, -5.2f), Vector3.one * .45f, 0, new Color(.2f, 1f, .35f), null, 12);
            k.Box(new Vector3(-17.6f, .6f, -6.2f), Vector3.one * .4f, 0, White, null, 18, 2.42f);
            k.Box(new Vector3(17.6f, .6f, -6.2f), Vector3.one * .4f, 0, White, null, 18, 2.42f);
            k.Box(new Vector3(0, 1.7f, -19.2f), Vector3.one * .4f, 0, White, null, 18, 2.3f);
            k.Box(new Vector3(0, 2.05f, -2), Vector3.one * .4f, 0, RedLight, null, 10, .6f);
            k.Box(new Vector3(0, -2.05f, 2), Vector3.one * .4f, 0, RedLight, null, 10, .1f);
        }

        static void Lamp(Kit k, float x, float z, Vector3 arm, float h = 9)
        {
            var b = new Vector3(x, Height(x, z), z);
            var top = b + Vector3.up * h;
            var end = top + arm * 1.6f + Vector3.up * .15f;
            k.Beam(b, top, .16f, SteelDark);
            k.Beam(top, end, .09f, SteelDark);
            k.Box(end - Vector3.up * .08f, new Vector3(.45f, .14f, .45f), 0, Sodium, null, 2.4f);
            var g = new Vector3(end.x, b.y + (OnRoad(end.x, end.z, 0) ? .07f : .045f), end.z);
            k.Pool(g, 5.8f, Sodium, .2f, SurfaceColor);
        }

        // ───────────────────────── Bâtiments ─────────────────────────

        static void Windows(Kit k, Rng rng, Vector3 face, Vector3 normal, Vector3 along, float width, float y0, int floors, float floorH,
            float spacing, float w, float h, float lit, Color light, float emit = 1.1f)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt(width / spacing));
            var hu = along * (w * .5f);
            var hv = Vector3.up * (h * .5f);
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < cols; c++)
                {
                    var p = face + along * ((c - (cols - 1) * .5f) * spacing) + Vector3.up * (y0 + f * floorH) + normal * .06f;
                    bool on = rng.NextDouble() < lit;
                    k.Quad(p - hu - hv, p + hu - hv, p + hu + hv, p - hu + hv, normal, on ? light : Glass, on ? emit : 0);
                }
        }

        static void Office(Kit k, Rng rng, float x, float z, float w, float d, float h, int floors, Color wall, float lit, Color light)
        {
            k.Block(x, z, w, d, h, wall, Roof);
            k.Block(x, z, w + .3f, d + .3f, .45f, ConcreteDark, Roof, G + h);
            float fh = h / floors;
            Windows(k, rng, new Vector3(x, G, z - d * .5f), Vector3.back, Vector3.right, w - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            Windows(k, rng, new Vector3(x + w * .5f, G, z), Vector3.right, Vector3.forward, d - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            Windows(k, rng, new Vector3(x - w * .5f, G, z), Vector3.left, Vector3.forward, d - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            for (int i = 0; i < 3; i++)
                k.Block(x + R(rng, -.35f, .35f) * w, z + R(rng, -.3f, .3f) * d, R(rng, 1.5f, 3), R(rng, 1.5f, 3), R(rng, .8f, 1.6f), SteelDark, Steel, G + h + .45f);
        }

        static void Gable(Kit k, float x, float z, float w, float d, float y, float rise, Color roof, Color wall)
        {
            Vector3 fl = new Vector3(x - w * .5f, y, z - d * .5f), fr = new Vector3(x + w * .5f, y, z - d * .5f),
                bl = new Vector3(x - w * .5f, y, z + d * .5f), br = new Vector3(x + w * .5f, y, z + d * .5f),
                rl = new Vector3(x - w * .5f, y + rise, z), rr = new Vector3(x + w * .5f, y + rise, z);
            k.Quad(fl, fr, rr, rl, new Vector3(0, d * .5f, -rise), roof);
            k.Quad(bl, br, rr, rl, new Vector3(0, d * .5f, rise), roof);
            k.TriFlat(fl, bl, rl, Vector3.left, wall);
            k.TriFlat(fr, br, rr, Vector3.right, wall);
        }

        static void Warehouse(Kit k, Rng rng, float x, float z, float w, float d, float h)
        {
            var wall = rng.NextDouble() < .5 ? new Color(.55f, .52f, .46f) : new Color(.42f, .48f, .5f);
            k.Block(x, z, w, d, h, wall, Roof);
            Gable(k, x, z, w, d, G + h, 2, Roof, wall);
            for (float px = x - w * .5f + 2; px <= x + w * .5f - 2; px += 2)
                k.Box(new Vector3(px, G + h * .5f, z - d * .5f - .05f), new Vector3(.12f, h, .1f), 0, wall * .8f);
            k.Quad(new Vector3(x - 2.5f, G, z - d * .5f - .1f), new Vector3(x + 2.5f, G, z - d * .5f - .1f),
                new Vector3(x + 2.5f, G + 4.5f, z - d * .5f - .1f), new Vector3(x - 2.5f, G + 4.5f, z - d * .5f - .1f), Vector3.back, Window, .55f);
            k.Box(new Vector3(x, G + 5.2f, z - d * .5f - .4f), new Vector3(.6f, .15f, .4f), 0, Sodium, null, 2.2f);
            k.Pool(new Vector3(x, G + .045f, z - d * .5f - 2.5f), 4.5f, Sodium, .2f, SurfaceColor);
        }

        static void Units(Kit k, Rng rng)
        {
            // Les deux tranches encadrent la baie : l'axe central reste ouvert sur les tours et l'horizon.
            foreach (int side in new[] { -1, 1 })
            {
                Reactor(k, side * 61, 52);
                TurbineHall(k, rng, side * 36, 48, 18, 20, 16);
                Office(k, rng, side * 79, 34, 10, 9, 13, 4, Concrete, .3f, WindowCool);
                Stack(k, side * 52, 70, 48, side == 1 ? .2f : .6f);
                // Galerie de tuyauteries entre réacteur et salle des machines.
                k.Box(new Vector3(side * 45.8f, G + 9, 50), new Vector3(3, 2.2f, 4), 0, ConcreteDark, Roof);
            }
            // Petit bâtiment électrique bas au centre, sans boucher la vue.
            Office(k, rng, 0, 52, 14, 8, 5, 1, Beige, .5f, Window);
        }

        static void Reactor(Kit k, float x, float z)
        {
            const float Rr = 11, H = 20;
            var hs = new List<float> { 0, H - 1.4f, H - 1.4f, H };
            var rs = new List<float> { Rr, Rr, Rr + .25f, Rr + .25f };
            for (int i = 1; i <= 9; i++)
            {
                float a = i / 9f * Mathf.PI * .5f;
                hs.Add(H + Rr * Mathf.Sin(a));
                rs.Add(Rr * Mathf.Cos(a));
            }
            var o = new Vector3(x, G, z);
            k.Lathe(o, hs.ToArray(), rs.ToArray(), 36, i => i == 2 || i == 3 ? ConcreteDark : Color.Lerp(Concrete, Concrete * .93f, i / 12f));
            // Bâtiment annulaire autour du pied de l'enceinte.
            k.Lathe(o, new[] { 0f, 7, 7 }, new[] { Rr + 3.5f, Rr + 3.5f, Rr }, 36, i => i == 2 ? Roof : Beige);
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2 / 18;
                var p = o + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (Rr + 3.56f) + Vector3.up * 4.2f;
                var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var t = Vector3.Cross(Vector3.up, n) * .7f;
                bool lit = i % 3 != 0;
                k.Quad(p - t - Vector3.up * .5f, p + t - Vector3.up * .5f, p + t + Vector3.up * .5f, p - t + Vector3.up * .5f, n, lit ? WindowCool : Glass, lit ? .8f : 0);
            }
            // Sas d'accès matériel face au joueur.
            k.Box(o + new Vector3(0, 9, -Rr - .6f), new Vector3(5.5f, 5.5f, 1.6f), 0, ConcreteDark);
            // Feux d'obstacle au sommet.
            k.Box(o + Vector3.up * (H + Rr + .3f), new Vector3(.7f, .6f, .7f), 0, RedLight, null, 3, .1f + x * .001f);        }

        static void TurbineHall(Kit k, Rng rng, float x, float z, float w, float d, float h)
        {
            k.Block(x, z, w, d, h, Cladding, CladdingRoof);
            Gable(k, x, z, w, d, G + h, 2.6f, CladdingRoof, Cladding);
            for (float px = x - w * .5f + 1.4f; px < x + w * .5f - 1; px += 2.2f)
            {
                bool lit = rng.NextDouble() < .75;
                var p = new Vector3(px, G + h - 2.4f, z - d * .5f - .06f);
                k.Quad(p + new Vector3(-.9f, -1.1f, 0), p + new Vector3(.9f, -1.1f, 0), p + new Vector3(.9f, 1.1f, 0), p + new Vector3(-.9f, 1.1f, 0),
                    Vector3.back, lit ? WindowCool : Glass, lit ? .9f : 0);
            }
            for (float px = x - w * .5f + 4; px < x + w * .5f; px += 4)
                k.Box(new Vector3(px, G + h * .5f - 1.5f, z - d * .5f - .1f), new Vector3(.18f, h - 3, .2f), 0, Cladding * .75f);
            k.Quad(new Vector3(x - 3, G, z - d * .5f - .08f), new Vector3(x + 3, G, z - d * .5f - .08f), new Vector3(x + 3, G + 7, z - d * .5f - .08f),
                new Vector3(x - 3, G + 7, z - d * .5f - .08f), Vector3.back, new Color(.2f, .23f, .26f));
            k.Box(new Vector3(x, G + 7.6f, z - d * .5f - .4f), new Vector3(.7f, .16f, .5f), 0, Sodium, null, 2.2f);
        }

        static void Transformer(Kit k, float x, float z)
        {
            k.Block(x, z, 7, 5, 4.6f, Olive, Olive * .85f);
            for (int i = 0; i < 6; i++) k.Box(new Vector3(x - 2.5f + i, G + 2.2f, z - 2.9f), new Vector3(.12f, 3.4f, .8f), 0, Olive * .8f);
            for (int i = 0; i < 3; i++)
            {
                var b = new Vector3(x - 2 + i * 2, G + 4.6f, z);
                k.Beam(b, b + new Vector3(0, 2.4f, -.4f), .3f, Insulator);
            }
            k.Block(x, z, 9, 7, .3f, ConcreteDark);
        }

        static void Stack(Kit k, float x, float z, float H, float phase)
        {
            var hs = new List<float>();
            var rs = new List<float>();
            var cs = new List<Color>();
            void Ring(float y, Color c) { hs.Add(y); rs.Add(Mathf.Lerp(2f, 1.35f, y / H)); cs.Add(c); }
            Ring(0, Concrete);
            Ring(H - 15, Concrete);
            for (int b = 0; b < 5; b++) { var c = b % 2 == 0 ? Red : White; Ring(H - 15 + b * 3, c); Ring(H - 12 + b * 3, c); }
            hs.Add(H); rs.Add(.9f); cs.Add(Interior);
            k.Lathe(new Vector3(x, G, z), hs.ToArray(), rs.ToArray(), 14, i => cs[i]);
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * Mathf.PI / 6, a1 = (i + 1) * Mathf.PI / 6;
                k.Beam(new Vector3(x + Mathf.Sin(a0) * 2.4f, G + H - 7, z + Mathf.Cos(a0) * 2.4f), new Vector3(x + Mathf.Sin(a1) * 2.4f, G + H - 7, z + Mathf.Cos(a1) * 2.4f), .12f, SteelDark);
            }
            foreach (float y in new[] { H + .2f, H * .55f })
                for (int i = 0; i < 2; i++)
                    k.Box(new Vector3(x + (i == 0 ? -1.6f : 1.6f), G + y, z - .4f), new Vector3(.45f, .45f, .45f), 0, RedLight, null, 3, phase);        }

        static Vector3 CoolingTower(Kit k, Rng rng, float x, float z, float s)
        {
            float[] f = { 0, .1f, .3f, .46f, .6f, .73f, .86f, .95f, 1 };
            float[] rr = { 14.4f, 13.6f, 11.6f, 10.4f, 9.95f, 9.6f, 10.2f, 10.8f, 11.2f };
            float H = 35.2f * s, leg = 2.8f * s;
            var hs = new float[f.Length];
            var rs = new float[f.Length];
            var cs = new Color[f.Length];
            for (int i = 0; i < f.Length; i++)
            {
                hs[i] = leg + f[i] * (H - leg);
                rs[i] = rr[i] * s;
                cs[i] = Color.Lerp(TowerC, TowerStain, Smooth(Mathf.InverseLerp(.55f, 1, f[i]))) * R(rng, .96f, 1.04f);
            }
            var o = new Vector3(x, G, z);
            // Coque éclairée par des projecteurs au pied : lumineuse en bas, plus sombre vers le sommet.
            k.Lathe(o, hs, rs, 44, i => cs[i] * 1.15f, 0, i => Mathf.Lerp(.55f, .12f, f[i]));
            k.Lathe(o, new[] { H, H + .5f, H + .5f }, new[] { rs[rs.Length - 1], rs[rs.Length - 1] + .15f, rs[rs.Length - 1] - .3f }, 44, i => ConcreteDark);            float r0 = rs[0];
            for (int j = 0; j < 40; j++)
            {
                float a = j * Mathf.PI * 2 / 40, da = Mathf.PI / 40;
                Vector3 P(float ang, float y) => o + new Vector3(Mathf.Sin(ang) * r0, y, Mathf.Cos(ang) * r0);
                k.Beam(P(a, 0), P(a + da, leg + .2f), .5f * s, ConcreteDark);
                k.Beam(P(a, 0), P(a - da, leg + .2f), .5f * s, ConcreteDark);
            }
            k.Lathe(o, new[] { 0f, leg + .3f, leg + .3f }, new[] { r0 * .9f, r0 * .9f, 0 }, 24, i => Interior);
            k.Lathe(o, new[] { 0f, .9f, .9f }, new[] { r0 + 2, r0 + 2, r0 + 1.4f }, 44, i => ConcreteDark);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f + Mathf.PI * .25f;
                k.Box(o + new Vector3(Mathf.Sin(a) * (rs[rs.Length - 1] + .3f), H + .7f, Mathf.Cos(a) * (rs[rs.Length - 1] + .3f)),
                    new Vector3(.8f, .7f, .8f), 0, RedLight, null, 3, .35f + i * .02f);
            }
            return new Vector3(x, G + H, z);
        }

        static void WaterTower(Kit k, float x, float z)
        {
            var o = new Vector3(x, G, z);
            k.Lathe(o, new[] { 0f, 22 }, new[] { 2.8f, 2.3f }, 18, i => Concrete);
            k.Lathe(o, new[] { 22f, 24.5f, 28.5f, 30.8f, 31.8f, 32.6f }, new[] { 2.3f, 6.8f, 8.8f, 8.8f, 6.2f, 0 }, 28,
                i => i == 3 ? new Color(.45f, .58f, .66f) : White * .92f);
            k.Box(o + Vector3.up * 33, new Vector3(.6f, .6f, .6f), 0, RedLight, null, 3, .7f);
            k.Lamp(o + new Vector3(0, 1, -3.2f));
        }

        static void Crane(Kit k, float x, float z, float H, float jib, float counter, float yawDeg)
        {
            const float m = .95f;
            var b = new Vector3(x, G, z);
            Vector3 C(int i, float y) => b + new Vector3((i == 0 || i == 3) ? -m : m, y, i < 2 ? -m : m);
            for (int i = 0; i < 4; i++) k.Beam(C(i, 0), C(i, H), .22f, Yellow);
            for (float y = 0; y < H - .1f; y += 3)
                for (int i = 0; i < 4; i++)
                    k.Beam(C(i, y), C((i + 1) % 4, y + 3), .1f, Yellow);
            var dir = Quaternion.Euler(0, yawDeg, 0) * Vector3.right;
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            var t = b + Vector3.up * H;
            // Flèche (treillis triangulaire) et contre-flèche.
            Vector3 L(float d) => t + dir * d + side * .8f;
            Vector3 Rt(float d) => t + dir * d - side * .8f;
            Vector3 Up(float d) => t + dir * d + Vector3.up * Mathf.Lerp(1.9f, .5f, Mathf.Clamp01(d / jib));
            k.Beam(L(-counter), L(jib), .14f, Yellow);
            k.Beam(Rt(-counter), Rt(jib), .14f, Yellow);
            k.Beam(Up(0), Up(jib), .14f, Yellow);
            for (float d = 0; d < jib; d += 3)
            {
                k.Beam(L(d), Up(d + 1.5f), .07f, Yellow);
                k.Beam(Rt(d), Up(d + 1.5f), .07f, Yellow);
                k.Beam(L(d), Rt(d + 3), .06f, Yellow);
            }
            var apex = t + Vector3.up * 8;
            for (int i = 0; i < 4; i++) k.Beam(C(i, H), apex, .14f, Yellow);
            k.Beam(apex, Up(jib * .65f), .05f, SteelDark);
            k.Beam(apex, L(-counter) - side * .8f, .05f, SteelDark);
            k.Box(t - dir * (counter - 2.2f) + Vector3.down * 1.4f, new Vector3(2.6f, 3, 2.6f), yawDeg, ConcreteDark);
            k.Box(t + dir * 1.6f + Vector3.down * 1.2f, new Vector3(2, 2.2f, 2), yawDeg, White);
            k.Quad(t + dir * 2.61f + Vector3.down * 1.6f - side * .7f, t + dir * 2.61f + Vector3.down * 1.6f + side * .7f,
                t + dir * 2.61f + Vector3.down * .5f + side * .7f, t + dir * 2.61f + Vector3.down * .5f - side * .7f, dir, Window, .8f);
            var trolley = t + dir * jib * .62f;
            k.Beam(trolley, new Vector3(trolley.x, G + 20, trolley.z), .05f, SteelDark);
            k.Box(new Vector3(trolley.x, G + 19.5f, trolley.z), new Vector3(.6f, 1, .4f), yawDeg, Yellow);
            k.Box(apex + Vector3.up * .3f, new Vector3(.6f, .6f, .6f), 0, RedLight, null, 3, .5f);
            k.Box(Up(jib) + Vector3.up * .3f, new Vector3(.5f, .5f, .5f), 0, RedLight, null, 3, .55f);        }

        static void Switchyard(Kit k, Rng rng)
        {
            float[] rows = { 68, 82, 96 };
            foreach (float z in rows)
            {
                for (float x = 78; x <= 114; x += 9) k.Beam(new Vector3(x, G, z), new Vector3(x, G + 14, z), .45f, Steel);
                k.Beam(new Vector3(77.5f, G + 14, z), new Vector3(114.5f, G + 14, z), .5f, Steel);
                k.Beam(new Vector3(77.5f, G + 11, z), new Vector3(114.5f, G + 11, z), .3f, Steel);
            }
            for (float x = 82.5f; x <= 110; x += 9)
                for (int r = 0; r < 2; r++)
                    k.Catenary(new Vector3(x, G + 11, rows[r]), new Vector3(x, G + 11, rows[r + 1]), .8f, SteelDark);
            for (float x = 80; x <= 113; x += 4)
                foreach (float z in new[] { 72f, 76, 86, 90 })
                {
                    var b = new Vector3(x, G, z);
                    k.Beam(b, b + Vector3.up * 3.6f, .32f, Insulator);
                    k.Box(b + Vector3.up * 3.8f, new Vector3(.7f, .4f, .7f), 0, Steel);
                }
            foreach (float x in new[] { 96f, 108 }) Transformer(k, x, 58);
            for (float x = 78; x <= 116; x += 19) k.Lamp(new Vector3(x, G, 65));
            k.Lamp(new Vector3(117, G, 82));
        }

        static void Pylon(Kit k, Vector3 b, Vector3 forward, out Vector3[] attach)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            float th = Mathf.Max(1, Vector3.Distance(b, Eye) / 70);
            Vector3 P(int sx, int sz, float t)
            {
                float half = Mathf.Lerp(3.4f, .9f, t);
                return b + right * (sx * half) + forward * (sz * half) + Vector3.up * (27 * t);
            }
            int[,] corners = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
            for (int i = 0; i < 4; i++) k.Beam(P(corners[i, 0], corners[i, 1], 0), P(corners[i, 0], corners[i, 1], 1), .34f * th, Steel);
            float[] bands = { 0, .26f, .5f, .74f, 1 };
            for (int f = 0; f < 4; f++)
            {
                int ax = corners[f, 0], az = corners[f, 1], bx = corners[(f + 1) % 4, 0], bz = corners[(f + 1) % 4, 1];
                for (int s = 0; s + 1 < bands.Length; s++)
                {
                    k.Beam(P(ax, az, bands[s]), P(bx, bz, bands[s + 1]), .13f * th, Steel);
                    k.Beam(P(bx, bz, bands[s]), P(ax, az, bands[s + 1]), .13f * th, Steel);
                }
            }
            var top = b + Vector3.up * 31;
            for (int i = 0; i < 4; i++) k.Beam(P(corners[i, 0], corners[i, 1], 1), top, .2f * th, Steel);
            var low = b + Vector3.up * 20.5f;
            var high = b + Vector3.up * 25.5f;
            k.Beam(low - right * 8, low + right * 8, .3f * th, Steel);
            k.Beam(high - right * 6, high + right * 6, .26f * th, Steel);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    k.Beam(low + right * (sx * 8), P(sx, sz, .62f), .12f * th, Steel);
                    k.Beam(high + right * (sx * 6), P(sx, sz, .86f), .12f * th, Steel);
                }
            attach = new Vector3[5];
            int a = 0;
            foreach (var (arm, half) in new[] { (low, 7.6f), (high, 5.6f) })
                foreach (int sx in new[] { -1, 1 })
                {
                    var end = arm + right * (sx * half);
                    k.Beam(end, end + Vector3.down * 2.3f, .2f * th, Insulator);
                    attach[a++] = end + Vector3.down * 2.3f;
                }
            attach[4] = top;
        }

        static Vector3[] PowerLine(Kit k, Vector2[] route, Vector3[] start, Vector2? before = null)
        {
            var prev = start;
            for (int i = 0; i < route.Length; i++)
            {
                var inDir = i > 0 ? route[i] - route[i - 1] : before.HasValue ? route[0] - before.Value : route[1] - route[0];
                var outDir = i + 1 < route.Length ? route[i + 1] - route[i] : inDir;
                var dir = inDir.normalized + outDir.normalized;
                var b = new Vector3(route[i].x, Height(route[i].x, route[i].y) - .2f, route[i].y);
                Pylon(k, b, new Vector3(dir.x, 0, dir.y), out var attach);
                if (prev != null)
                    for (int w = 0; w < attach.Length && w < prev.Length; w++)
                        k.Catenary(prev[w], attach[w], w == 4 ? 2.5f : 4f, SteelDark);
                prev = attach;
            }
            return prev;
        }

        static void PowerLines(Kit plant, Kit far)
        {
            var gantry = new[]
            {
                new Vector3(114.5f, G + 13.6f, 78), new Vector3(114.5f, G + 13.6f, 80), new Vector3(114.5f, G + 13.6f, 84),
                new Vector3(114.5f, G + 13.6f, 86), new Vector3(114.5f, G + 14.2f, 82),
            };
            var right = PowerLine(plant, new[] { new Vector2(132, 100), new Vector2(146, 132) }, gantry);
            PowerLine(far, new[] { new Vector2(160, 172), new Vector2(174, 212), new Vector2(186, 248) }, right, new Vector2(146, 132));
            var left = PowerLine(plant, new[] { new Vector2(-96, 40), new Vector2(-110, 82), new Vector2(-126, 128) }, null);
            PowerLine(far, new[] { new Vector2(-142, 176), new Vector2(-158, 218), new Vector2(-172, 256) }, left, new Vector2(-126, 128));
        }

        static void Warehouses(Kit k, Rng rng)
        {
            Warehouse(k, rng, -72, 70, 26, 16, 10);
            Warehouse(k, rng, -76, 92, 18, 12, 8);
            Warehouse(k, rng, 30, 92, 14, 10, 7);
            Color[] boxes = { new Color(.15f, .3f, .55f), new Color(.6f, .14f, .1f), new Color(.75f, .45f, .12f), new Color(.3f, .45f, .3f) };
            for (int i = 0; i < 8; i++) k.Block(-56, 76 + i * 2.7f, 6.06f, 2.44f, 2.6f, boxes[rng.Next(boxes.Length)], null, G + (i % 3 == 0 ? 2.6f : 0));
            for (float z = 50; z <= 98; z += 16) k.Lamp(new Vector3(-92, G, z));
            for (float x = -98; x <= 98; x += 16) k.Lamp(new Vector3(x, G, 99));
        }

        // ───────────────────────── Fleuve, arbres, villages ─────────────────────────

        static void Riverside(Kit k, Rng rng)
        {
            // Station de pompage sur la berge.
            Office(k, rng, 0, 137.5f, 17, 7, 8, 2, Concrete, .5f, Window);
            for (int i = 0; i < 3; i++) k.Lamp(new Vector3(-6 + i * 6, G, 132.5f), 6);
            for (int i = 0; i < 5; i++) Streak(k, -7 + i * 3.5f + R(rng, -.4f, .4f), Sodium, .35f);
            // Pont routier.
            float bx = -122, bz = RiverZ(bx);
            k.Box(new Vector3(bx, G + 1.6f, bz), new Vector3(9, .9f, 34), 0, ConcreteDark, Asphalt);
            foreach (float dz in new[] { -6f, 6f }) k.Box(new Vector3(bx, G - .5f, bz + dz), new Vector3(2.4f, 4, 2.4f), 0, ConcreteDark);
            foreach (float dx in new[] { -4.4f, 4.4f }) k.Beam(new Vector3(bx + dx, G + 2.6f, bz - 17), new Vector3(bx + dx, G + 2.6f, bz + 17), .12f, Steel);
            foreach (float dz in new[] { -10f, 10f })
            {
                k.Lamp(new Vector3(bx + 4.4f, G + 2.05f, bz + dz), 6, false);
                Streak(k, bx + 4.4f + R(rng, -.3f, .3f), Sodium, .35f);
            }
            // Reflet de la lune sur l'eau.
            float mx = 158 * Mathf.Tan(-24 * Mathf.Deg2Rad);
            for (int i = 0; i < 9; i++) Streak(k, mx + R(rng, -3, 3), new Color(.7f, .8f, 1f), .18f, R(rng, 1.5f, 4));
        }

        static void Streak(Kit k, float x, Color c, float emit, float width = .7f)
        {
            float z = RiverZ(x), y = WaterY + .03f, half = width * .5f;
            k.Quad(new Vector3(x - half, y, z - 8), new Vector3(x + half, y, z - 8), new Vector3(x + half, y, z + 6), new Vector3(x - half, y, z + 6), Vector3.up, c, emit);
        }

        static void Trees(Kit k, Rng rng)
        {
            int placed = 0;
            for (int attempt = 0; attempt < 12000 && placed < 950; attempt++)
            {
                float x = R(rng, -380, 380), z = R(rng, 12, 300);
                if (!Visible(x, z, 25)) continue;
                if (Mathf.Abs(x) < 118 && z < 146) continue;
                float dz = Mathf.Abs(z - RiverZ(x));
                if (dz < RiverHalf + 3.5f || OnRoad(x, z, 3)) continue;
                // Bosquets : bruit de densité, plus serré sur les berges et les collines.
                float density = Mathf.PerlinNoise(x * .02f + 7, z * .02f + 3) + (dz < 30 ? .35f : 0) + (z > 180 ? .2f : 0);
                if (rng.NextDouble() > density - .35f) continue;
                float y = Height(x, z) - .2f;
                float h = R(rng, 7, 14) * (z > 200 ? 1.3f : 1), r = h * R(rng, .22f, .3f);
                var o = new Vector3(x, y, z);
                if (rng.NextDouble() < .6)
                {
                    var c = Pine * R(rng, .85f, 1.2f);
                    if (z < 175) k.Lathe(o, new[] { 0, h * .18f, h * .18f, h }, new[] { r * .12f, r * .12f, r, 0 }, 6, i => i < 2 ? Trunk : c);
                    else k.Lathe(o, new[] { 0, h }, new[] { r, 0 }, 6, i => c);
                }
                else
                {
                    var c = Leaf * R(rng, .8f, 1.25f);
                    float cy = h * .55f;
                    k.Lathe(o, new[] { 0, cy - r * .6f, cy - r * .6f, cy + r * .1f, cy + r * .7f, cy + r * .95f },
                        new[] { r * .1f, r * .1f, r * .7f, r * 1.1f, r * .7f, 0 }, 6, i => i < 2 ? Trunk : c);
                }
                placed++;
            }
        }

        static void Villages(Kit k, Rng rng)
        {
            var spots = new[] { (-160f, 222f, 34, 36f), (-62f, 262f, 24, 28f), (112f, 244f, 32, 32f), (212f, 192f, 26, 28f), (36f, 205f, 12, 16f) };
            Color[] walls = { new Color(.62f, .58f, .52f), new Color(.7f, .67f, .6f), new Color(.5f, .48f, .45f) };
            foreach (var (cx, cz, count, spread) in spots)
            {
                for (int i = 0; i < count; i++)
                {
                    float x = cx + R(rng, -1, 1) * spread, z = cz + R(rng, -.6f, .6f) * spread;
                    if (Mathf.Abs(z - RiverZ(x)) < RiverHalf + 5 || !Visible(x, z, 60)) continue;
                    float y = Height(x, z), w = R(rng, 6, 10), d = R(rng, 7, 11), h = R(rng, 4, 7);
                    float yaw = R(rng, -25, 25);
                    k.Box(new Vector3(x, y + h * .5f - .4f, z), new Vector3(w, h, d), yaw, walls[rng.Next(walls.Length)], new Color(.35f, .22f, .18f));
                    if (rng.NextDouble() < .75) k.Dot(new Vector3(x + R(rng, -1.5f, 1.5f), y + h * .45f, z - d * .55f), 1.1f, Window, 1.4f);
                    if (rng.NextDouble() < .35) k.Dot(new Vector3(x + R(rng, -2, 2), y + h * .45f, z - d * .55f), 1, Window, 1.4f);
                }
                for (int i = 0; i < count / 3; i++)
                {
                    float x = cx + R(rng, -1, 1) * spread, z = cz + R(rng, -.5f, .5f) * spread;
                    k.Dot(new Vector3(x, Height(x, z) + 6, z), 1.3f, Sodium, 2.2f);
                }
            }
        }

        // ───────────────────────── Ciel ─────────────────────────

        static void Sky(Kit k, Rng rng)
        {
            const float Rs = 330;
            var center = new Vector3(0, G, 0);
            float[] elev = { -14, -2, 0, 1.5f, 4, 8, 13, 19, 27, 37, 49, 63, 77, 89 };
            const int Seg = 28;
            const float A0 = -128, A1 = 128;
            Vector3 Dir(float az, float el)
            {
                float a = az * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
            }
            float Horizon(float el) => 1 - Mathf.Clamp01(Mathf.Sin(el * Mathf.Deg2Rad));
            int start = k.Count;
            foreach (float e in elev)
                for (int s = 0; s <= Seg; s++)
                {
                    var d = Dir(Mathf.Lerp(A0, A1, s / (float)Seg), e);
                    k.Vert(center + d * Rs, -d, new Color(Horizon(e), 0, 0));
                }
            for (int i = 0; i + 1 < elev.Length; i++)
                for (int s = 0; s < Seg; s++)
                {
                    int a = start + i * (Seg + 1) + s, b = a + 1, c = a + Seg + 1, d = c + 1;
                    k.Tri(a, b, d);
                    k.Tri(a, d, c);
                }
            // Étoiles (réparties uniformément sur la sphère), lune et halo.
            for (int i = 0; i < 560; i++)
            {
                float az = R(rng, A0 + 4, A1 - 4);
                float el = Mathf.Asin(Mathf.Lerp(Mathf.Sin(5 * Mathf.Deg2Rad), .995f, (float)rng.NextDouble())) * Mathf.Rad2Deg;
                float size = .5f + .7f * (float)(rng.NextDouble() * rng.NextDouble());
                float bright = .2f + .8f * (float)(rng.NextDouble() * rng.NextDouble());
                SkyDisc(k, center + Dir(az, el) * (Rs - 4), size, new Color(Horizon(el), bright, 0), new Color(Horizon(el), bright, 0), 4);
            }
            var moon = Dir(-24, 23);
            SkyDisc(k, center + moon * (Rs - 8), 26, new Color(Horizon(23), .16f, 0), new Color(Horizon(23), 0, 0), 16);
            SkyDisc(k, center + moon * (Rs - 10), 6.5f, new Color(Horizon(23), 1, 0), new Color(Horizon(23), .9f, 0), 16);
        }

        static void SkyDisc(Kit k, Vector3 p, float radius, Color middle, Color rim, int seg)
        {
            var inward = (new Vector3(0, G, 0) - p).normalized;
            var right = Vector3.Cross(Vector3.up, inward).normalized;
            var up = Vector3.Cross(inward, right).normalized;
            int c = k.Vert(p, inward, middle);
            int first = k.Count;
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2 / seg + Mathf.PI * .25f;
                k.Vert(p + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius, inward, rim);
            }
            for (int s = 0; s < seg; s++) k.Tri(c, first + s, first + s + 1);
        }

        static float R(Rng rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ───────────────────────── Maillage ─────────────────────────

        sealed class Kit
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<Vector2> u = new List<Vector2>();
            readonly List<int> t = new List<int>();
            public bool Linear = true;
            public int Count => v.Count;
            public int Triangles => t.Count / 3;

            public int Vert(Vector3 p, Vector3 normal, Color col, float emit = 0, float blink = 0)
            {
                v.Add(p);
                n.Add(normal);
                c.Add(Linear ? col.linear : col);
                u.Add(new Vector2(emit, blink));
                return v.Count - 1;
            }

            /// <summary>Triangle orienté automatiquement du côté des normales de ses sommets.</summary>
            public void Tri(int a, int b, int d)
            {
                var face = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
                if (Vector3.Dot(face, n[a] + n[b] + n[d]) < 0) { t.Add(a); t.Add(d); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(d); }
            }

            public void TriFlat(Vector3 a, Vector3 b, Vector3 d, Vector3 normal, Color col)
            {
                normal.Normalize();
                int i = Vert(a, normal, col);
                Vert(b, normal, col);
                Vert(d, normal, col);
                Tri(i, i + 1, i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 normal, Color col, float emit = 0, float blink = 0)
            {
                normal.Normalize();
                int i = Vert(a, normal, col, emit, blink);
                Vert(b, normal, col, emit, blink);
                Vert(cc, normal, col, emit, blink);
                Vert(d, normal, col, emit, blink);
                Tri(i, i + 1, i + 2);
                Tri(i, i + 2, i + 3);
            }

            void Face(Vector3 center, Vector3 half, Vector3 a, Vector3 b, Color col, float emit, float blink)
            {
                var o = center + half;
                Quad(o - a - b, o + a - b, o + a + b, o - a + b, half, col, emit, blink);
            }

            public void Box(Vector3 center, Vector3 size, float yaw, Color side, Color? top = null, float emit = 0, float blink = 0)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 x = q * new Vector3(size.x * .5f, 0, 0), y = new Vector3(0, size.y * .5f, 0), z = q * new Vector3(0, 0, size.z * .5f);
                Face(center, x, y, z, side, emit, blink);
                Face(center, -x, y, z, side, emit, blink);
                Face(center, z, x, y, side, emit, blink);
                Face(center, -z, x, y, side, emit, blink);
                Face(center, y, x, z, top ?? side, emit, blink);
            }

            public void Block(float x, float z, float w, float d, float h, Color side, Color? top = null, float y0 = G)
                => Box(new Vector3(x, y0 + h * .5f, z), new Vector3(w, h, d), 0, side, top);

            public void Beam(Vector3 a, Vector3 b, float w, Color col, float emit = 0, float blink = 0)
            {
                var dir = b - a;
                if (dir.sqrMagnitude < 1e-6f) return;
                dir.Normalize();
                var s = Vector3.Cross(dir, Mathf.Abs(dir.y) < .95f ? Vector3.up : Vector3.right).normalized * (w * .5f);
                var r = Vector3.Cross(dir, s).normalized * (w * .5f);
                Quad(a + s + r, b + s + r, b + s - r, a + s - r, s, col, emit, blink);
                Quad(a - s + r, b - s + r, b - s - r, a - s - r, -s, col, emit, blink);
                Quad(a + r + s, b + r + s, b + r - s, a + r - s, r, col, emit, blink);
                Quad(a - r + s, b - r + s, b - r - s, a - r - s, -r, col, emit, blink);
            }

            public void Catenary(Vector3 a, Vector3 b, float sag, Color col)
            {
                const int Seg = 10;
                var prev = a;
                for (int i = 1; i <= Seg; i++)
                {
                    float f = i / (float)Seg;
                    var p = Vector3.Lerp(a, b, f) + Vector3.down * (sag * 4 * f * (1 - f));
                    Beam(prev, p, .07f * Mathf.Max(1, Vector3.Distance(p, Eye) / 35), col);
                    prev = p;
                }
            }

            public void Lathe(Vector3 o, float[] h, float[] r, int seg, Func<int, Color> ring, float emit = 0, Func<int, float> ringEmit = null)
            {
                int rings = h.Length, start = v.Count;
                for (int i = 0; i < rings; i++)
                {
                    int p = Mathf.Max(0, i - 1), q = Mathf.Min(rings - 1, i + 1);
                    float dy = h[q] - h[p], dr = r[q] - r[p];
                    var col = ring(i);
                    float e = ringEmit != null ? ringEmit(i) : emit;
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * Mathf.PI * 2 / seg;
                        var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                        var normal = radial * dy - Vector3.up * dr;
                        if (normal.sqrMagnitude < 1e-8f) normal = Vector3.up;
                        Vert(o + radial * r[i] + Vector3.up * h[i], normal.normalized, col, e);
                    }
                }
                for (int i = 0; i + 1 < rings; i++)
                {
                    if (r[i] <= 0 && r[i + 1] <= 0) continue;
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * (seg + 1) + s, b = a + 1, cc = a + seg + 1, d = cc + 1;
                        Tri(a, b, d);
                        Tri(a, d, cc);
                    }
                }
            }

            /// <summary>Halo lumineux au sol : centre émissif, bord de la couleur du sol (dégradé par sommet).</summary>
            public void Pool(Vector3 center, float radius, Color glow, float emit, Func<float, float, Color> rim, int seg = 12)
            {
                int ci = Vert(center, Vector3.up, glow, emit);
                int first = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2 / seg;
                    var p = center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
                    Vert(p, Vector3.up, rim(p.x, p.z));
                }
                for (int s = 0; s < seg; s++) Tri(ci, first + s, first + s + 1);
            }

            /// <summary>Point lumineux tourné vers le joueur (fenêtres lointaines, éclairage de village).</summary>
            public void Dot(Vector3 p, float size, Color col, float emit, float blink = 0)
            {
                var f = Eye - p;
                f.y = 0;
                f.Normalize();
                var right = Vector3.Cross(Vector3.up, f).normalized * (size * .5f);
                var up = Vector3.up * (size * .5f);
                Quad(p - right - up, p + right - up, p + right + up, p - right + up, f, col, emit, blink);
            }

            /// <summary>
            /// Profil latéral (x = longueur vers l'avant, y = hauteur) extrudé en largeur, demi-largeur par point
            /// (habitacle qui se resserre vers le toit). Flancs en éventail, pourtour en bandes de couleur par arête.
            /// </summary>
            public void Prism(Vector3 o, Quaternion q, Vector2[] prof, float[] hw, Color side, Func<int, Color> edge)
            {
                int n = prof.Length;
                var c = Vector2.zero;
                foreach (var p in prof) c += p;
                c /= n;
                float avg = 0;
                foreach (var h in hw) avg += h;
                avg /= n;
                Vector3 W(float x, Vector2 p) => o + q * new Vector3(x, p.y, p.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    var nrm = q * new Vector3(s, 0, 0);
                    int ci = Vert(W(s * avg, c), nrm, side);
                    int first = v.Count;
                    for (int i = 0; i <= n; i++) Vert(W(s * hw[i % n], prof[i % n]), nrm, side);
                    for (int i = 0; i < n; i++) Tri(ci, first + i, first + i + 1);
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var d = prof[j] - prof[i];
                    var n2 = new Vector2(d.y, -d.x);
                    if (Vector2.Dot(n2, (prof[i] + prof[j]) * .5f - c) < 0) n2 = -n2;
                    Quad(W(-hw[i], prof[i]), W(-hw[j], prof[j]), W(hw[j], prof[j]), W(hw[i], prof[i]), q * new Vector3(0, n2.y, n2.x), edge(i));
                }
            }

            /// <summary>Roue : pneu à pans, flanc extérieur, jante claire. <paramref name="axis"/> pointe vers l'extérieur.</summary>
            public void Wheel(Vector3 c, Vector3 axis, float r, float width, int seg = 10)
            {
                axis.Normalize();
                var u = Vector3.up;
                var w = Vector3.Cross(axis, u).normalized;
                var tire = new Color(.045f, .045f, .05f);
                var rim = new Color(.6f, .62f, .65f);
                float ho = width * .5f;
                Vector3 Ring(float a, float rad, float off) => c + axis * off + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * rad;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg, am = (a0 + a1) * .5f;
                    Quad(Ring(a0, r, -ho), Ring(a1, r, -ho), Ring(a1, r, ho), Ring(a0, r, ho), u * Mathf.Cos(am) + w * Mathf.Sin(am), tire);
                    Quad(Ring(a0, r, ho), Ring(a1, r, ho), Ring(a1, r * .62f, ho), Ring(a0, r * .62f, ho), axis, tire);
                    TriFlat(c + axis * (ho + .015f), Ring(a0, r * .62f, ho + .01f), Ring(a1, r * .62f, ho + .01f), axis, rim);
                }
            }

            /// <summary>Corps de révolution le long de Z (fuselage, nacelle) : rayon et hauteur du centre par station.</summary>
            public void LoftZ(float[] z, float[] r, float[] y, int seg, Func<int, Color> ring, float x = 0)
            {
                int n = z.Length, start = v.Count;
                for (int i = 0; i < n; i++)
                {
                    int p = Mathf.Max(0, i - 1), q = Mathf.Min(n - 1, i + 1);
                    float dz = z[q] - z[p], dr = r[q] - r[p];
                    var col = ring(i);
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * Mathf.PI * 2 / seg;
                        var radial = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                        var normal = radial * dz - Vector3.forward * dr;
                        Vert(new Vector3(x, y[i], z[i]) + radial * r[i], normal.sqrMagnitude > 1e-8f ? normal.normalized : radial, col);
                    }
                }
                for (int i = 0; i + 1 < n; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * (seg + 1) + s, b = a + 1, cc = a + seg + 1, d = cc + 1;
                        Tri(a, b, d);
                        Tri(a, d, cc);
                    }
                // Bouchons aux deux bouts.
                foreach (var (i, dir) in new[] { (0, -1f), (n - 1, 1f) })
                {
                    var center = new Vector3(x, y[i], z[i] + dir * r[i] * .4f);
                    for (int s = 0; s < seg; s++)
                    {
                        float a0 = s * Mathf.PI * 2 / seg, a1 = (s + 1) * Mathf.PI * 2 / seg;
                        TriFlat(center, new Vector3(x, y[i], z[i]) + new Vector3(Mathf.Sin(a0), Mathf.Cos(a0), 0) * r[i],
                            new Vector3(x, y[i], z[i]) + new Vector3(Mathf.Sin(a1), Mathf.Cos(a1), 0) * r[i], Vector3.forward * dir, ring(i));
                    }
                }
            }

            /// <summary>
            /// Surface portante effilée (aile, stabilisateur, dérive, mât) : emplanture et saumon donnés par leurs bords
            /// d'attaque et de fuite, épaisseur selon <paramref name="axis"/>, bord de fuite aminci.
            /// </summary>
            public void Fin(Vector3 rootLE, Vector3 rootTE, Vector3 tipLE, Vector3 tipTE, float rootThick, float tipThick, Vector3 axis, Color col)
            {
                axis.Normalize();
                Vector3 A(Vector3 p, float t, float s) => p + axis * (t * .5f * s);
                var rlT = A(rootLE, rootThick, 1); var rtT = A(rootTE, rootThick * .3f, 1); var tlT = A(tipLE, tipThick, 1); var ttT = A(tipTE, tipThick * .3f, 1);
                var rlB = A(rootLE, rootThick, -1); var rtB = A(rootTE, rootThick * .3f, -1); var tlB = A(tipLE, tipThick, -1); var ttB = A(tipTE, tipThick * .3f, -1);
                var lead = ((rootLE + tipLE) - (rootTE + tipTE)).normalized;
                var tip = ((tipLE + tipTE) - (rootLE + rootTE)).normalized;
                Quad(rlT, tlT, ttT, rtT, axis, col);
                Quad(rlB, tlB, ttB, rtB, -axis, col * .85f);
                Quad(rlT, tlT, tlB, rlB, lead, col);
                Quad(rtT, ttT, ttB, rtB, -lead, col * .9f);
                Quad(tlT, ttT, ttB, tlB, tip, col);
            }

            /// <summary>Disque lumineux rond tourné vers le joueur (feux d'obstacle, avion).</summary>
            public void Disc(Vector3 p, float radius, Color col, float emit, float blink = 0, int seg = 10)
            {
                var f = (Eye - p).normalized;
                var right = Vector3.Cross(Vector3.up, f).normalized * radius;
                var up = Vector3.Cross(f, right).normalized * radius;
                int c0 = Vert(p, f, col, emit, blink);
                int first = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2 / seg;
                    Vert(p + right * Mathf.Cos(a) + up * Mathf.Sin(a), f, col, emit, blink);
                }
                for (int s = 0; s < seg; s++) Tri(c0, first + s, first + s + 1);
            }

            /// <summary>Petit lampadaire générique (mât + tête au sodium + halo).</summary>
            public void Lamp(Vector3 b, float h = 8, bool onGround = true)
            {
                if (onGround) b.y = Height(b.x, b.z);
                var head = b + Vector3.up * h;
                Beam(b, head, .14f, SteelDark);
                Box(head, new Vector3(.4f, .14f, .4f), 0, Sodium, null, 2.4f);
                if (onGround) Pool(new Vector3(b.x, b.y + .05f, b.z), 5, Sodium, .18f, SurfaceColor);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetColors(c);
                m.SetUVs(0, u);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }

    /// <summary>Génère (ou régénère) le paysage dès que la scène de jeu est ouverte avec une version périmée.</summary>
    [InitializeOnLoad]
    static class PlantLandscapeAutoBuild
    {
        static PlantLandscapeAutoBuild()
        {
            EditorApplication.delayCall += Check;
            EditorSceneManager.sceneOpened += (_, __) => EditorApplication.delayCall += Check;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!EditorApplication.isPlaying) EditorApplication.delayCall += Check;
                return;
            }
            var systems = Object.FindAnyObjectByType<RepairMapSystems>(FindObjectsInactive.Include);
            if (systems == null) return;
            var existing = Object.FindAnyObjectByType<PlantLandscape>(FindObjectsInactive.Include);
            if (existing != null && existing.version >= PlantLandscape.CurrentVersion) return;
            var scene = systems.gameObject.scene;
            bool wasDirty = scene.isDirty;
            try
            {
                var land = PlantLandscapeBuilder.Build(systems);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasDirty) EditorSceneManager.SaveScene(scene);
                PlantLandscapeBuilder.Capture();
                Debug.Log($"LANDSCAPE_BUILT: paysage v{land.version}, {land.triangles} triangles dans « {scene.name} »." + (wasDirty ? " Pense à enregistrer la scène." : ""));
            }
            catch (Exception error)
            {
                Debug.LogError("Landscape build failed: " + error);
            }
        }
    }
}
