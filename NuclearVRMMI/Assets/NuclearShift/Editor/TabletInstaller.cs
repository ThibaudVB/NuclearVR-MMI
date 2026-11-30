using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Remplace le classeur de procédures par la tablette (UserAssets/Tablet/Tablet.glb) :
    /// importe le modèle avec sa texture, le pose à la place du classeur (même prise en main),
    /// crée l'écran et ses zones tactiles (flèches + 5 onglets) et branche RepairTablet.
    /// Relançable : une tablette déjà installée est reconstruite.
    /// </summary>
    public static class TabletInstaller
    {
        const string Folder = "Assets/NuclearShift/UserAssets/Tablet";
        const string Source = Folder + "/Tablet.glb";
        const string Prefab = Folder + "/Tablet.prefab";
        const float TargetWidth = .2f; // largeur de la tablette (m)

        [Serializable] class Document { public Accessor[] accessors; public View[] bufferViews; public Model[] meshes; public Image[] images; }
        [Serializable] class Accessor { public int bufferView, byteOffset, componentType, count; public string type; }
        [Serializable] class View { public int buffer, byteOffset, byteLength, byteStride; }
        [Serializable] class Model { public Primitive[] primitives; }
        [Serializable] class Primitive { public Attributes attributes; public int indices = -1, mode = 4; }
        [Serializable] class Attributes { public int POSITION = -1, TEXCOORD_0 = -1; }
        [Serializable] class Image { public int bufferView = -1; }

        [MenuItem("Nuclear Shift/Install tablet (remplace le classeur)")]
        public static void Menu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            if (game == null) throw new InvalidOperationException("RepairGameController not found in the open scene.");
            Install(game);
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            EditorSceneManager.SaveScene(game.gameObject.scene);
            Debug.Log("TABLET_INSTALLED: le classeur est remplacé par la tablette (5 fiches, réglages tirés à chaque partie).");
        }

        /// <summary>Convertit le classeur de la console en tablette. Renvoie la tablette, ou null si le modèle manque.</summary>
        public static bool Available => AssetDatabase.LoadAssetAtPath<Object>(Source) != null;

        public static RepairTablet Install(RepairGameController game)
        {
            var tablet = game.GetComponentInChildren<RepairTablet>(true);
            var notebook = game.GetComponentInChildren<RepairNotebook>(true);
            var frame = tablet != null ? tablet.transform : notebook != null ? notebook.transform : null;
            if (frame == null) throw new InvalidOperationException("Neither a notebook nor a tablet was found under the console.");
            return Convert(frame, game);
        }

        /// <summary>Transforme l'objet classeur <paramref name="frame"/> en tablette.</summary>
        public static RepairTablet Convert(Transform frame, RepairGameController game)
        {
            if (!Available) return null;
            var tablet = frame.GetComponent<RepairTablet>();
            var notebook = frame.GetComponent<RepairNotebook>();

            var model = ImportModel(out var screenMin, out var screenMax, out float top);

            // Ancienne tablette : on repart de zéro.
            foreach (var name in new[] { "TabletModel", "TabletScreen" })
            {
                var old = frame.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var tabs = frame.GetComponentsInChildren<RepairNotebookTab>(true).ToList();

            // Le classeur disparaît (modèle, page, textes) mais garde sa place, sa prise en main et ses onglets.
            foreach (var r in frame.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in frame.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
            if (notebook != null) Object.DestroyImmediate(notebook);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, frame);
            instance.name = "TabletModel";
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 lossy = frame.lossyScale;
            instance.transform.localScale = new Vector3(1 / lossy.x, 1 / lossy.y, 1 / lossy.z);

            var screenRoot = new GameObject("TabletScreen").transform;
            screenRoot.SetParent(frame, false);
            screenRoot.localScale = instance.transform.localScale;
            screenRoot.SetLocalPositionAndRotation(
                Vector3.Scale(new Vector3((screenMin.x + screenMax.x) * .5f, top + .0007f, (screenMin.y + screenMax.y) * .5f), screenRoot.localScale),
                Quaternion.Euler(90, 0, 0));

            if (tablet == null) tablet = frame.gameObject.AddComponent<RepairTablet>();
            tablet.game = game;
            tablet.screenRoot = screenRoot;
            tablet.screenSize = new Vector2(screenMax.x - screenMin.x, screenMax.y - screenMin.y);
            tablet.font = game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;

            // Prise : boîte ajustée à la tablette.
            if (frame.TryGetComponent<BoxCollider>(out var grip))
            {
                grip.center = Vector3.Scale(new Vector3(0, top * .5f, 0), screenRoot.localScale);
                grip.size = Vector3.Scale(new Vector3(TargetWidth + .02f, Mathf.Max(top, .02f), TargetWidth * 71.68f / 53.76f + .02f), screenRoot.localScale);
            }

            WireTouchZones(tablet, tabs);
            tablet.layout = RepairTablet.CurrentLayout;
            EditorUtility.SetDirty(tablet);
            EditorUtility.SetDirty(frame.gameObject);
            return tablet;
        }

        // Flèches et onglets : les boutons tactiles du classeur sont réutilisés (poke XR déjà réglé).
        static void WireTouchZones(RepairTablet tablet, List<RepairNotebookTab> tabs)
        {
            if (tabs.Count == 0) { Debug.LogWarning("Tablet: no page buttons found to reuse; use B / N on the keyboard."); return; }
            var template = tabs[0];
            int needed = 2 + RepairTablet.PageCount;
            while (tabs.Count < needed)
            {
                var copy = Object.Instantiate(template.gameObject, template.transform.parent);
                tabs.Add(copy.GetComponent<RepairNotebookTab>());
            }
            for (int i = needed; i < tabs.Count; i++) Object.DestroyImmediate(tabs[i].gameObject);
            tabs.RemoveRange(needed, tabs.Count - needed);

            float metersPerPixel = tablet.DisplaySize.x / RepairTablet.Width;
            for (int i = 0; i < needed; i++)
            {
                var tab = tabs[i];
                Vector2 center; Vector2 size;
                if (i < 2)
                {
                    center = i == 0 ? RepairTablet.PreviousArrow : RepairTablet.NextArrow;
                    size = new Vector2(66, 66);
                    tab.direction = i == 0 ? -1 : 1;
                    tab.page = -1;
                    tab.name = i == 0 ? "TabletPrevious" : "TabletNext";
                }
                else
                {
                    var rect = RepairTablet.TabRect(i - 2);
                    center = rect.center;
                    size = rect.size;
                    tab.page = i - 2;
                    tab.name = "TabletTab_" + (i - 1);
                }
                tab.tablet = tablet;
                tab.book = null;
                var t = tab.transform;
                if (t.parent != tablet.transform) t.SetParent(tablet.transform, false);
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;
                t.localPosition = tablet.ScreenToLocal(center) + Vector3.up * .002f;
                foreach (var r in tab.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var c in tab.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
                if (tab.TryGetComponent<BoxCollider>(out var box))
                {
                    Vector3 lossy = tablet.transform.lossyScale;
                    box.center = Vector3.zero;
                    box.size = new Vector3(size.x * metersPerPixel / lossy.x, .012f / lossy.y, size.y * metersPerPixel / lossy.z);
                }
                EditorUtility.SetDirty(tab);
            }
        }

        /// <summary>Importe Tablet.glb (positions, UV, texture intégrée) en prefab, mis à l'échelle (20 cm de large, posé sur y = 0).</summary>
        static GameObject ImportModel(out Vector2 screenMin, out Vector2 screenMax, out float top)
        {
            byte[] bytes = File.ReadAllBytes(Source);
            if (BitConverter.ToUInt32(bytes, 0) != 0x46546c67 || BitConverter.ToInt32(bytes, 4) != 2) throw new IOException("Expected GLB 2: " + Source);
            int jsonSize = BitConverter.ToInt32(bytes, 12), bin = 20 + jsonSize + 8;
            var doc = JsonUtility.FromJson<Document>(Encoding.UTF8.GetString(bytes, 20, jsonSize));
            var primitive = doc.meshes[0].primitives[0];
            if (primitive.mode != 4) throw new IOException("Non-triangle GLB: " + Source);

            int Offset(Accessor a, int element, int width)
            {
                var v = doc.bufferViews[a.bufferView];
                return bin + v.byteOffset + a.byteOffset + element * (v.byteStride > 0 ? v.byteStride : width);
            }

            var pa = doc.accessors[primitive.attributes.POSITION];
            var raw = new Vector3[pa.count];
            for (int i = 0; i < pa.count; i++)
            {
                int o = Offset(pa, i, 12);
                raw[i] = new Vector3(BitConverter.ToSingle(bytes, o), BitConverter.ToSingle(bytes, o + 4), -BitConverter.ToSingle(bytes, o + 8));
            }
            var uv = new Vector2[pa.count];
            if (primitive.attributes.TEXCOORD_0 >= 0)
            {
                var ta = doc.accessors[primitive.attributes.TEXCOORD_0];
                for (int i = 0; i < ta.count; i++)
                {
                    int o = Offset(ta, i, 8);
                    uv[i] = new Vector2(BitConverter.ToSingle(bytes, o), 1 - BitConverter.ToSingle(bytes, o + 4));
                }
            }
            var ia = doc.accessors[primitive.indices];
            int size = ia.componentType == 5125 ? 4 : ia.componentType == 5123 ? 2 : 1;
            var indices = new int[ia.count];
            for (int i = 0; i < ia.count; i++)
            {
                int o = Offset(ia, i, size);
                indices[i] = size == 4 ? (int)BitConverter.ToUInt32(bytes, o) : size == 2 ? BitConverter.ToUInt16(bytes, o) : bytes[o];
            }
            for (int i = 0; i < indices.Length; i += 3) (indices[i], indices[i + 2]) = (indices[i + 2], indices[i]);

            // Mise à l'échelle : 20 cm de large, centrée, posée sur y = 0.
            var b = new Bounds(raw[0], Vector3.zero);
            foreach (var p in raw) b.Encapsulate(p);
            float scale = TargetWidth / Mathf.Max(b.size.x, b.size.z * .75f);
            var vertices = raw.Select(p => new Vector3((p.x - b.center.x) * scale, (p.y - b.min.y) * scale, (p.z - b.center.z) * scale)).ToArray();
            top = b.size.y * scale;

            byte[] png = null;
            if (doc.images != null && doc.images.Length > 0 && doc.images[0].bufferView >= 0)
            {
                var v = doc.bufferViews[doc.images[0].bufferView];
                png = new byte[v.byteLength];
                Array.Copy(bytes, bin + v.byteOffset, png, 0, v.byteLength);
            }

            FindScreen(vertices, uv, indices, png, top, out screenMin, out screenMax);

            var mesh = new Mesh { name = "Tablet" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveAsset(mesh, Folder + "/Tablet_Mesh.asset");

            Texture2D texture = null;
            if (png != null)
            {
                string texturePath = Folder + "/Tablet_Texture.png";
                File.WriteAllBytes(texturePath, png);
                AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.filterMode = FilterMode.Point; // texture « palette » : pas de mélange entre les cases de couleur
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }

            string materialPath = Folder + "/Tablet_Body.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Tablet_Body" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetColor("_BaseColor", Color.white);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", .55f);
            material.SetFloat("_Metallic", .1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var root = new GameObject("Tablet");
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Tablet_Mesh.asset");
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                return PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void SaveAsset(Object asset, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(asset, existing);
                Object.DestroyImmediate(asset);
            }
            else AssetDatabase.CreateAsset(asset, path);
        }

        /// <summary>
        /// La dalle : faces du dessus dont la couleur de texture est la plus sombre. À défaut,
        /// 88 % × 86 % du dessus, centrés.
        /// </summary>
        static void FindScreen(Vector3[] v, Vector2[] uv, int[] tri, byte[] png, float top, out Vector2 min, out Vector2 max)
        {
            var all = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) all.Encapsulate(p);
            min = new Vector2(all.min.x * .88f, all.min.z * .86f);
            max = new Vector2(all.max.x * .88f, all.max.z * .86f);
            if (png == null) return;
            var texture = new Texture2D(2, 2);
            try
            {
                if (!texture.LoadImage(png)) return;
                var faces = new List<(float luminance, int index)>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (v[tri[i]].y < top * .9f || v[tri[i + 1]].y < top * .9f || v[tri[i + 2]].y < top * .9f) continue;
                    var c = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3;
                    var color = texture.GetPixelBilinear(c.x, c.y);
                    faces.Add((color.grayscale, i));
                }
                if (faces.Count == 0) return;
                float darkest = faces.Min(f => f.luminance), brightest = faces.Max(f => f.luminance);
                if (brightest - darkest < .08f) return; // un seul matériau sur le dessus : on garde le cadrage par défaut
                var screen = new Bounds();
                bool any = false;
                foreach (var f in faces)
                {
                    if (f.luminance > darkest + .05f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        var p = v[tri[f.index + k]];
                        if (!any) { screen = new Bounds(p, Vector3.zero); any = true; }
                        else screen.Encapsulate(p);
                    }
                }
                // Une dalle crédible couvre au moins la moitié du dessus.
                if (!any || screen.size.x < all.size.x * .5f || screen.size.z < all.size.z * .5f) return;
                min = new Vector2(screen.min.x + .002f, screen.min.z + .002f);
                max = new Vector2(screen.max.x - .002f, screen.max.z - .002f);
            }
            finally { Object.DestroyImmediate(texture); }
        }
    }
}
