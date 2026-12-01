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
    ///
    /// OUTIL D'ÉDITEUR SEULEMENT (ne tourne pas dans le jeu). Il se relance tout seul quand on augmente
    /// PlantLandscape.CurrentVersion (voir PlantLandscapeAutoBuild), ou via le menu Nuclear Shift.
    ///
    /// Le générateur est coupé en 6 fichiers :
    ///  1. PlantLandscapeBuilder.cs             : le menu, Build() (le plan d'ensemble), la mise en scène ;
    ///  2. PlantLandscapeBuilder.Terrain.cs     : relief, fleuve, routes ;
    ///  3. PlantLandscapeBuilder.PremierPlan.cs : parking, voitures, lampadaires, avion ;
    ///  4. PlantLandscapeBuilder.Batiments.cs   : réacteurs, tours, grue, lignes électriques ;
    ///  5. PlantLandscapeBuilder.Nature.cs      : forêts, villages, ciel ;
    ///  6. PlantLandscapeBuilder.Maillage.cs    : Kit, la boîte à outils qui fabrique les formes.
    /// Les tirages au hasard utilisent toujours la même graine : le paysage est identique à chaque génération.
    /// </summary>
    public static partial class PlantLandscapeBuilder
    {
        const string Folder = "Assets/NuclearShift/Landscape";
        public const string PreviewFolder = "Temp/LandscapePreview";
        const string RootName = "PaysageCentrale";
        const float G = -.5f;                 // niveau du sol extérieur (Sol_Exterieur_01)
        const float RiverHalf = 9;            // demi-largeur du fleuve (m)
        const float WaterY = G - .55f;        // hauteur de l'eau
        static readonly Vector3 Eye = new Vector3(0, 1.6f, 0); // yeux du joueur dans la salle

        // Palette (sRGB, convertie en linéaire dans Kit).
        // Béton et bâtiments
        static readonly Color Concrete = new Color(.62f, .62f, .60f);
        static readonly Color ConcreteDark = new Color(.42f, .43f, .43f);
        static readonly Color TowerC = new Color(.52f, .54f, .55f);
        static readonly Color TowerStain = new Color(.38f, .39f, .40f);
        static readonly Color Interior = new Color(.08f, .08f, .09f);
        static readonly Color Cladding = new Color(.36f, .46f, .58f);
        static readonly Color CladdingRoof = new Color(.25f, .28f, .32f);
        static readonly Color Beige = new Color(.66f, .61f, .52f);
        static readonly Color Roof = new Color(.22f, .23f, .25f);
        static readonly Color Steel = new Color(.55f, .58f, .60f);
        static readonly Color SteelDark = new Color(.26f, .28f, .30f);
        // Sol
        static readonly Color Asphalt = new Color(.12f, .125f, .13f);
        static readonly Color Paint = new Color(.82f, .82f, .76f);
        static readonly Color Gravel = new Color(.36f, .36f, .35f);
        static readonly Color Yard = new Color(.30f, .30f, .29f);
        static readonly Color Grass = new Color(.15f, .23f, .13f);
        static readonly Color GrassFar = new Color(.14f, .19f, .16f);
        static readonly Color Mud = new Color(.22f, .20f, .16f);
        static readonly Color Water = new Color(.035f, .06f, .09f);
        // Couleurs vives et lumières
        static readonly Color Yellow = new Color(.88f, .66f, .10f);
        static readonly Color Red = new Color(.78f, .10f, .08f);
        static readonly Color White = new Color(.90f, .90f, .88f);
        static readonly Color Sodium = new Color(1f, .62f, .28f);     // lampadaires orange
        static readonly Color Window = new Color(1f, .84f, .58f);     // fenêtre allumée (chaude)
        static readonly Color WindowCool = new Color(.80f, .90f, 1f); // fenêtre allumée (froide)
        static readonly Color Glass = new Color(.06f, .08f, .10f);
        static readonly Color RedLight = new Color(1f, .10f, .05f);   // balises rouges des tours
        static readonly Color Olive = new Color(.27f, .31f, .26f);
        static readonly Color Insulator = new Color(.36f, .24f, .18f);
        // Arbres
        static readonly Color Trunk = new Color(.20f, .15f, .10f);
        static readonly Color Pine = new Color(.08f, .15f, .10f);
        static readonly Color Leaf = new Color(.12f, .20f, .10f);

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

    }
}
