using System;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantHandsAccessEditor
    {
        const string HandsPrefab = "Assets/Samples/XR Interaction Toolkit/3.4.1/Hands Interaction Demo/Prefabs/XR Origin Hands (XR Rig).prefab";
        const string Folder = "Assets/NuclearShift/Management";
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Fix shift start and enable tracked hands")]
        public static void ApplyMenu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) ApplyBatch();
        }
        public static void ApplyBatch() => Configure(true);
        public static void ConfigureGeneratedScene() => Configure(false);
        static void Configure(bool saveAndBackUp)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var game = Object.FindAnyObjectByType<PlantGameController>();
            var rig = Object.FindAnyObjectByType<XROrigin>();
            if (game == null || rig == null || string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Open the saved NuclearPlant management scene first.");
            string backup = "Covered by the management builder scene backup.";
            if (saveAndBackUp)
            {
                backup = AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeHands.unity");
                if (!AssetDatabase.CopyAsset(scene.path, backup)) throw new IOException("Cannot back up the scene.");
            }
            var modality = rig.GetComponent<XRInputModalityManager>();
            if (modality == null || modality.leftHand == null || modality.rightHand == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandsPrefab);
                if (prefab == null) throw new FileNotFoundException(HandsPrefab);
                Vector3 position = rig.transform.position; Quaternion rotation = rig.transform.rotation;
                float fallbackHeight = rig.CameraYOffset;
                // Disable the old action manager before enabling the replacement, since they share an action asset.
                rig.gameObject.SetActive(false); rig.name = "Legacy_ControllerRig_Disabled";
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = "XR Origin - Hands and Controllers";
                rig = instance.GetComponent<XROrigin>();
                rig.transform.SetPositionAndRotation(position, rotation); rig.CameraYOffset = fallbackHeight;
                if (rig.CameraFloorOffsetObject != null)
                {
                    var offset = rig.CameraFloorOffsetObject.transform.localPosition; offset.y = fallbackHeight;
                    rig.CameraFloorOffsetObject.transform.localPosition = offset;
                }
                modality = rig.GetComponent<XRInputModalityManager>();
                if (modality == null || modality.leftHand == null || modality.rightHand == null) throw new InvalidOperationException("Hands prefab has no hand modality bindings.");
            }
            var manager = Object.FindAnyObjectByType<XRInteractionManager>();
            foreach (var interactor in rig.GetComponentsInChildren<XRBaseInteractor>(true)) interactor.interactionManager = manager;
            if (rig.Camera != null)
            {
                rig.Camera.farClipPlane = 700;
                foreach (var pointer in Object.FindObjectsByType<PlantDesktopPointer>(FindObjectsSortMode.None)) pointer.playerCamera = rig.Camera;
            }
            // Required features exist already; enable the two needed by the sample on PC and Quest builds.
            foreach (var feature in AssetDatabase.LoadAllAssetsAtPath("Assets/XR/Settings/OpenXRPackageSettings.asset"))
                if (feature != null && (feature.name.StartsWith("HandTracking ") || feature.name.StartsWith("MetaHandTrackingAim ")))
                {
                    var serialized = new SerializedObject(feature); var enabled = serialized.FindProperty("m_enabled");
                    if (enabled != null) { enabled.boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo(); }
                }
            BuildLaunchStation(game);
            Validate();
            EditorSceneManager.MarkSceneDirty(scene);
            if (saveAndBackUp) { EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); }
            File.WriteAllText(Folder + "/HandsSetupReport.txt", "Active XR rig: tracked left/right hand visuals, finger poke and pinch near/far interactors with controller fallback.\n" +
                "Old controller-only rig disabled. Hand Tracking and Meta Hand Tracking Aim enabled for Standalone and Android.\n" +
                "Launch button moved inside reach, increased to 28 x 18 cm; live countdown and live hand-data status added.\n" +
                "Desktop mouse fallback is allowed in Unity while Quest Link is connected.\nBackup: " + backup + "\n");
            if (saveAndBackUp) AssetDatabase.Refresh();
            Debug.Log("HANDS_ACCESS_COMPLETE: hand rig connected; reachable launch button and live tracking/countdown display configured.");
        }
        static void BuildLaunchStation(PlantGameController game)
        {
            var button = game.GetComponentsInChildren<PlantPushButton>().Single(b => b.action == PlantAction.BeginShift);
            var existing = game.transform.Find("ReachableLaunchStation");
            // Keep and relocate the existing button, so there remains exactly one start command.
            button.transform.SetParent(game.transform, true);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var stand = new GameObject("ReachableLaunchStation").transform; stand.SetParent(game.transform, false);
            stand.localPosition = new Vector3(0, .83f, .58f); stand.localRotation = Quaternion.Euler(-12, 0, 0);
            button.transform.SetParent(stand, false); button.transform.localPosition = Vector3.zero; button.transform.localRotation = Quaternion.identity;
            foreach (Transform child in button.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            button.colliders.Clear();
            var paint = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Console_GreyGreen.mat");
            var steel = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/BrushedSteel.mat");
            var green = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/StatusLamp.mat");
            Box("StartButtonHousing", button.transform, new Vector3(0, -.025f, 0), new Vector3(.4f, .055f, .3f), steel);
            var cap = Box("PressableStartCap", button.transform, new Vector3(0, .03f, -.02f), new Vector3(.28f, .04f, .18f), green);
            var hit = cap.AddComponent<BoxCollider>(); button.cap = cap.transform; button.colliders.Add(hit);
            var filter = button.GetComponent<XRPokeFilter>();
            filter.pokeCollider = hit; filter.pokeInteractable = button.Interactable;
            filter.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.NegativeY, interactionDepthOffset = .012f, pokeAngleThreshold = 80 });
            var face = TextCard(button.transform, "LargeStartButtonLabel", new Vector3(0, .052f, -.02f), Quaternion.Euler(90, 0, 0), .25f, .14f, 32);
            face.text = "LANCER\n5 MINUTES"; face.color = new Color(.015f, .06f, .025f);
            var status = game.GetComponent<PlantHandStatus>(); if (status == null) status = game.gameObject.AddComponent<PlantHandStatus>();
            status.game = game;
            status.shiftStatus = TextCard(stand, "LiveShiftCountdown", new Vector3(0, .14f, .18f), Quaternion.Euler(40, 0, 0), .6f, .2f, 40);
            status.trackingStatus = TextCard(stand, "LiveHandsStatus", new Vector3(0, -.17f, -.05f), Quaternion.Euler(65, 0, 0), .68f, .17f, 24);
            status.Refresh();
            // A short, non-solid bracket leaves the operator's spawn and rear access free.
            Box("LaunchBracket", stand, new Vector3(0, -.19f, .15f), new Vector3(.11f, .38f, .1f), paint);
        }
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>()); var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go;
        }
        static TMP_Text TextCard(Transform parent, string name, Vector3 position, Quaternion rotation, float width, float height, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas)); var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.localPosition = position; rect.localRotation = rotation; rect.localScale = Vector3.one * .001f; rect.sizeDelta = new Vector2(width * 1000, height * 1000); go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)); var bg = backdrop.GetComponent<RectTransform>(); bg.SetParent(rect, false); bg.sizeDelta = rect.sizeDelta;
            backdrop.GetComponent<Image>().color = new Color(.015f, .025f, .03f); backdrop.GetComponent<Image>().raycastTarget = false;
            if (name == "LargeStartButtonLabel") backdrop.SetActive(false);
            var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)); var t = text.GetComponent<RectTransform>(); t.SetParent(rect, false); t.sizeDelta = rect.sizeDelta - new Vector2(20, 8); t.localPosition = new Vector3(0, 0, -.1f);
            var tmp = text.GetComponent<TextMeshProUGUI>(); tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset"); tmp.fontSize = fontSize; tmp.alignment = TextAlignmentOptions.Center; tmp.color = Color.white; tmp.raycastTarget = false;
            return tmp;
        }
        [MenuItem("Nuclear Shift/Validate tracked hands and start access")]
        public static void Validate()
        {
            var game = Object.FindAnyObjectByType<PlantGameController>(); var rig = Object.FindAnyObjectByType<XROrigin>();
            if (game == null || rig == null) throw new InvalidOperationException("Game or active rig missing.");
            var modality = rig.GetComponent<XRInputModalityManager>();
            if (modality == null || modality.leftHand == null || modality.rightHand == null) throw new InvalidOperationException("Both tracked hand roots must be assigned.");
            if (modality.leftHand.GetComponentsInChildren<XRPokeInteractor>(true).Length == 0 || modality.rightHand.GetComponentsInChildren<XRPokeInteractor>(true).Length == 0)
                throw new InvalidOperationException("Each hand needs a finger poke interactor.");
            if (rig.GetComponentsInChildren<NearFarInteractor>(true).Length < 2) throw new InvalidOperationException("Pinch interactors missing.");
            var button = game.GetComponentsInChildren<PlantPushButton>().Single(b => b.action == PlantAction.BeginShift);
            Physics.SyncTransforms();
            Vector3 eye = rig.transform.position + Vector3.up * 1.65f;
            Vector3 target = button.cap.position; Vector3 ray = target - eye;
            if (!Physics.Raycast(eye, ray.normalized, out var hit, ray.magnitude + .1f) || hit.collider.GetComponentInParent<PlantPushButton>() != button)
                throw new InvalidOperationException("A collider blocks pointing at the launch button: " + (hit.collider == null ? "none" : hit.collider.name));
            if (Vector2.Distance(new Vector2(target.x, target.z), new Vector2(rig.transform.position.x, rig.transform.position.z)) > (game.transform.Find("ReachableLaunchStation") == null ? 1.2f : .8f))
                throw new InvalidOperationException("Launch button is outside the intended reach.");
            Debug.Log("HANDS_ACCESS_VALIDATED: both hand roots, finger poke, pinch interactors, clear ray and launch reach passed.");
        }
    }
}
