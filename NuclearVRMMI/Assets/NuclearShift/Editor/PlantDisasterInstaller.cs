using System;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Installe la séquence de fusion (PlantDisaster) sur la salle de contrôle et crée ses matériaux
    /// (feu additif, fumée, flash blanc, gravats). Automatique à l'ouverture de la scène ; menu pour forcer.
    /// </summary>
    [InitializeOnLoad]
    public static class PlantDisasterInstaller
    {
        const string Folder = "Assets/NuclearShift/Landscape";
        const string PuffTexture = "Assets/NuclearShift/ControlRoomMap/Textures/Vapour.png";

        static PlantDisasterInstaller()
        {
            EditorApplication.delayCall += Check;
            EditorSceneManager.sceneOpened += (_, __) => EditorApplication.delayCall += Check;
        }

        [MenuItem("Nuclear Shift/Install meltdown sequence")]
        static void Menu()
        {
            var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            if (game == null)
            {
                Debug.LogError("Ouvre la scène NuclearPlant.");
                return;
            }
            Install(game);
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        }

        // Installe la séquence si elle manque ou si sa version est ancienne.
        // Si Unity est occupé (Play, compilation...), on réessaie plus tard.
        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!EditorApplication.isPlaying) EditorApplication.delayCall += Check;
                return;
            }
            var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            if (game == null) return;
            var existing = game.GetComponent<PlantDisaster>();
            if (existing != null && existing.version >= PlantDisaster.CurrentVersion) return;
            var scene = game.gameObject.scene;
            bool wasDirty = scene.isDirty;
            try
            {
                Install(game);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasDirty) EditorSceneManager.SaveScene(scene);
                Debug.Log("DISASTER_INSTALLED: séquence de fusion installée dans « " + scene.name + " »." + (wasDirty ? " Pense à enregistrer la scène." : ""));
            }
            catch (Exception error)
            {
                Debug.LogError("Meltdown sequence install failed: " + error);
            }
        }

        public static PlantDisaster Install(RepairGameController game)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NuclearShift", "Landscape");
            var disaster = game.GetComponent<PlantDisaster>();
            if (disaster == null) disaster = game.gameObject.AddComponent<PlantDisaster>();
            disaster.game = game;
            disaster.systems = game.GetComponent<RepairMapSystems>();
            if (disaster.systems == null) disaster.systems = Object.FindAnyObjectByType<RepairMapSystems>(FindObjectsInactive.Include);
            var rig = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (rig != null)
            {
                disaster.rig = rig.transform;
                disaster.playerCamera = rig.Camera;
                disaster.cameraOffset = rig.CameraFloorOffsetObject != null ? rig.CameraFloorOffsetObject.transform : null;
            }
            else disaster.playerCamera = Camera.main;
            disaster.font = game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;
            var puff = AssetDatabase.LoadAssetAtPath<Texture2D>(PuffTexture);
            disaster.fireMaterial = Particle("DisasterFire", puff, true);
            disaster.smokeMaterial = Particle("DisasterSmoke", puff, false);
            disaster.flashMaterial = Flash();
            disaster.debrisMaterial = Debris();
            disaster.version = PlantDisaster.CurrentVersion;
            EditorUtility.SetDirty(disaster);
            AssetDatabase.SaveAssets();
            return disaster;
        }

        static Material Asset(string name, string shader)
        {
            string path = Folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shader);
            return mat;
        }

        static Material Particle(string name, Texture2D puff, bool additive)
        {
            var mat = Asset(name, "Universal Render Pipeline/Particles/Unlit");
            if (puff != null) mat.SetTexture("_BaseMap", puff);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", additive ? 2 : 0);
            mat.SetFloat("_SrcBlend", 5);
            mat.SetFloat("_DstBlend", additive ? 1 : 10);
            mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Flash()
        {
            var mat = Asset("DisasterFlash", "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Cull", 0);
            mat.renderQueue = 2000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Debris()
        {
            var mat = Asset("DisasterDebris", "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", new Color(.24f, .22f, .21f));
            mat.SetFloat("_Smoothness", .1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
