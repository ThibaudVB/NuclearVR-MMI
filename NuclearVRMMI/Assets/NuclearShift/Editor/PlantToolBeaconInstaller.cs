using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Remplace les petites lampes de tâche (ActiveTaskLamp_*) à côté des outils par le petit gyrophare
    /// de « fire_alarm_horn_and_light.glb » (la sirène n'est pas gardée), avec lumière rouge et bip.
    /// Relançable : les gyrophares déjà posés sont remplacés.
    /// </summary>
    public static class PlantToolBeaconInstaller
    {
        const string Model = "Gyrophare_Alarme";
        const string Folder = UserGlbImport.Output + "/" + Model;
        const string SmallPrefab = Folder + "/Gyrophare_Alarme_Petit.prefab";
        const string LensMaterial = Folder + "/Gyrophare_Alarme_Lens.mat";
        const string BeepClip = "Assets/Audio/Alarmes/Gyrophare_Bip.wav";
        const string Horn = "Cube.001_0";
        const string BeaconName = "ToolBeacon";
        const float Size = .07f; // diamètre visé du gyrophare (m)

        [MenuItem("Nuclear Shift/Install tool beacons (gyrophares)")]
        public static void Menu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Install();
        }

        public static void Install()
        {
            UserGlbImport.ImportAll();
            var prefab = BuildSmallPrefab();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(BeepClip);
            if (clip == null) throw new FileNotFoundException(BeepClip);

            var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            if (game == null || game.stationLamps == null) throw new InvalidOperationException("RepairGameController with station lamps not found in the open scene.");
            int placed = 0;
            for (int task = 0; task < game.stationLamps.Length; task++)
            {
                var lamp = game.stationLamps[task];
                if (lamp == null) continue;
                var parent = lamp.transform.parent;
                // Garde la pose d'un gyrophare déjà placé (éventuellement déplacé à la main).
                var previous = Object.FindObjectsByType<PlantToolBeacon>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(b => (int)b.task == task).ToArray();
                Transform keptParent = null; Vector3 keptPosition = default; Quaternion keptRotation = default; Vector3 keptScale = default;
                if (previous.Length > 0)
                {
                    var p = previous[0].transform;
                    keptParent = p.parent; keptPosition = p.localPosition; keptRotation = p.localRotation; keptScale = p.localScale;
                }
                foreach (var old in previous) Object.DestroyImmediate(old.gameObject);
                // L'ancienne lampe reste (références du jeu, étincelles, sons) mais n'est plus visible.
                lamp.enabled = false;
                EditorUtility.SetDirty(lamp);

                var beacon = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                beacon.name = BeaconName + "_" + (RepairTask)task;
                var t = beacon.transform;
                Vector3 up = lamp.transform.up;
                t.rotation = Quaternion.FromToRotation(Vector3.up, up);
                Vector3 lossy = parent.lossyScale;
                t.localScale = new Vector3(1 / lossy.x, 1 / lossy.y, 1 / lossy.z);
                t.position = lamp.transform.position;
                // Pose le pied du gyrophare sur la surface de l'ancienne lampe.
                var bounds = Bounds(beacon);
                float bottom = Vector3.Dot(bounds.center - t.position, up) - Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                t.position += up * (-bottom + lamp.bounds.extents.y);
                if (keptParent != null)
                {
                    t.SetParent(keptParent, false);
                    t.localPosition = keptPosition; t.localRotation = keptRotation; t.localScale = keptScale;
                }
                bounds = Bounds(beacon);

                var light = new GameObject("RedGlow").AddComponent<Light>();
                light.transform.SetParent(t, false);
                light.transform.position = bounds.center;
                light.type = LightType.Point;
                light.color = new Color(1f, .05f, .02f);
                light.range = .9f;
                light.intensity = 0;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                light.enabled = false;

                var audio = beacon.AddComponent<AudioSource>();
                audio.clip = clip;
                audio.playOnAwake = false;
                audio.loop = false;
                audio.spatialBlend = 1;
                audio.rolloffMode = AudioRolloffMode.Logarithmic;
                audio.minDistance = .6f;
                audio.maxDistance = 10;
                audio.volume = .55f;
                audio.priority = 60;

                var component = beacon.AddComponent<PlantToolBeacon>();
                component.task = (RepairTask)task;
                component.glow = light;
                component.beep = audio;
                component.lenses = beacon.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.sharedMaterial != null && r.sharedMaterial.name == "Gyrophare_Alarme_Lens").ToArray();
                placed++;
            }
            var scene = game.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"TOOL_BEACONS_INSTALLED: {placed} gyrophares (lumière rouge + bip, éteints par défaut).");
        }

        static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject BuildSmallPrefab()
        {
            var full = UserGlbImport.Prefab(Model);
            if (full == null) throw new FileNotFoundException("Converted model missing: " + Model);
            var lens = AssetDatabase.LoadAssetAtPath<Material>(LensMaterial);
            if (lens == null)
            {
                lens = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Gyrophare_Alarme_Lens" };
                lens.SetColor("_BaseColor", new Color(.5f, .012f, .006f));
                lens.SetFloat("_Smoothness", .55f);
                lens.EnableKeyword("_EMISSION");
                lens.SetColor("_EmissionColor", new Color(.35f, .0175f, .007f));
                lens.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                lens.enableInstancing = true;
                AssetDatabase.CreateAsset(lens, LensMaterial);
            }
            var root = (GameObject)PrefabUtility.InstantiatePrefab(full);
            try
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "Gyrophare_Alarme_Petit";
                var horn = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == Horn);
                if (horn == null) throw new InvalidDataException("Horn node not found: " + Horn);
                Object.DestroyImmediate(horn.gameObject);
                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                // Le dôme : matériaux rouges translucides ou émissifs du modèle.
                foreach (var r in renderers)
                {
                    var m = r.sharedMaterial;
                    if (m == null) continue;
                    var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.black;
                    bool emissive = m.IsKeywordEnabled("_EMISSION");
                    bool translucentRed = c.a < .99f && c.r - Mathf.Max(c.g, c.b) > .3f;
                    // Material_3 = corps du dôme (émissif dans le GLB, mot-clé perdu à l'import).
                    if (emissive || translucentRed || m.name == "Material_3") r.sharedMaterial = lens;
                    else if (m.name == "Material_2" || m.name == "Material_5")
                    {
                        // Socle et anneau : gris foncé mat, pour que seul le dôme soit rouge.
                        m.SetColor("_BaseColor", new Color(.06f, .06f, .065f));
                        m.SetFloat("_Smoothness", .3f);
                        EditorUtility.SetDirty(m);
                    }
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // Dans le modèle, le gyrophare est couché : on le redresse, dôme vers le haut.
                var lensRenderers = renderers.Where(r => r.sharedMaterial == lens).ToArray();
                if (lensRenderers.Length > 0)
                {
                    var all = renderers[0].bounds;
                    foreach (var r in renderers) all.Encapsulate(r.bounds);
                    var lensBounds = lensRenderers[0].bounds;
                    foreach (var r in lensRenderers) lensBounds.Encapsulate(r.bounds);
                    Vector3 d = lensBounds.center - all.center;
                    Vector3 axis = Mathf.Abs(d.x) >= Mathf.Abs(d.y) && Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0)
                        : Mathf.Abs(d.y) >= Mathf.Abs(d.z) ? new Vector3(0, Mathf.Sign(d.y), 0) : new Vector3(0, 0, Mathf.Sign(d.z));
                    root.transform.rotation = Quaternion.FromToRotation(axis, Vector3.up) * root.transform.rotation;
                }
                // Recentre sur le pied et ramène à la taille voulue.
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float scale = Size / Mathf.Max(b.size.x, b.size.z);
                var pivot = new GameObject("Gyrophare_Alarme_Petit");
                var bottomCenter = new Vector3(b.center.x, b.min.y, b.center.z);
                root.transform.position -= bottomCenter;
                root.transform.SetParent(pivot.transform, true);
                pivot.transform.localScale = Vector3.one * scale;
                var holder = new GameObject("Gyrophare_Alarme_Petit");
                pivot.name = "Model";
                pivot.transform.SetParent(holder.transform, false);
                var saved = PrefabUtility.SaveAsPrefabAsset(holder, SmallPrefab);
                Object.DestroyImmediate(holder);
                return saved;
            }
            finally { if (root != null) Object.DestroyImmediate(root); }
        }
    }
}
