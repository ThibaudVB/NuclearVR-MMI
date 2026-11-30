using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NuclearShift.Editor
{
    /// <summary>Rend chaque fiche de la tablette en PNG (Temp/TabletPreview) pour vérifier la mise en page sans casque.</summary>
    public static class TabletPreview
    {
        public const string Folder = "Temp/TabletPreview";

        [MenuItem("Nuclear Shift/Export tablet previews")]
        public static void Export()
        {
            Directory.CreateDirectory(Folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(600, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            try
            {
                var root = new GameObject("PreviewTablet");
                SceneManager.MoveGameObjectToScene(root, scene);
                var screenRoot = new GameObject("TabletScreen").transform;
                screenRoot.SetParent(root.transform, false);
                screenRoot.localRotation = Quaternion.Euler(90, 0, 0);
                var tablet = root.AddComponent<RepairTablet>();
                tablet.screenRoot = screenRoot;
                tablet.screenSize = new Vector2(.18f, .24f);
                var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
                tablet.font = game != null && game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;

                var cameraObject = new GameObject("PreviewCamera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.AddComponent<Camera>();
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = .121f;
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 1;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.transform.SetPositionAndRotation(new Vector3(0, .3f, 0), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                camera.targetTexture = target;

                var reference = JournalState.Random(new System.Random(42));
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                for (int page = 0; page < RepairTablet.PageCount; page++)
                {
                    tablet.RenderPreview(reference, page);
                    Canvas.ForceUpdateCanvases();
                    foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>()) label.ForceMeshUpdate();
                    var request = new RenderPipeline.StandardRequest { destination = target };
                    if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                    else camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    image.Apply();
                    RenderTexture.active = previous;
                    File.WriteAllBytes($"{Folder}/page{page + 1}.png", image.EncodeToPNG());
                }
                Object.DestroyImmediate(image);
                Debug.Log("TABLET_PREVIEWS_EXPORTED: " + Path.GetFullPath(Folder));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(target);
            }
        }
    }
}
