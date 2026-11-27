using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using Object = UnityEngine.Object;
namespace NuclearShift.Editor
{
    public static class PlantBeginnerEditor
    {
        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Apply beginner progression and optional tutorial")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var game = Object.FindAnyObjectByType<PlantGameController>();
            if (game == null) throw new InvalidOperationException("Open NuclearPlant first.");
            var scene = game.gameObject.scene;
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.CopyAsset(scene.path, AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeBeginner.unity"));
            var start = game.GetComponentsInChildren<PlantPushButton>(true).Single(b => b.action == PlantAction.BeginShift);
            var panel = game.transform.Find("IndustrialSemicircularConsole/ControlPanel_1");
            start.transform.SetParent(panel, false); start.transform.localPosition = new Vector3(-.13f, .025f, -.13f); start.transform.localRotation = Quaternion.identity;
            start.transform.localScale = Vector3.one * .65f;
            var oldStation = game.transform.Find("ReachableLaunchStation");
            if (oldStation != null) Object.DestroyImmediate(oldStation.gameObject);
            foreach (var text in start.GetComponentsInChildren<TMP_Text>(true)) text.text = "PRÊT\nJOUER";
            var tutorial = game.GetComponentsInChildren<PlantPushButton>(true).First(b => b.action == PlantAction.StartDiesel || b.action == PlantAction.BeginTutorial);
            tutorial.action = PlantAction.BeginTutorial;
            foreach (var text in tutorial.GetComponentsInChildren<TMP_Text>(true)) text.text = "TUTORIEL";
            foreach (var button in game.GetComponentsInChildren<PlantPushButton>(true))
            {
                if (button.action == PlantAction.InjectWater) button.gameObject.SetActive(false);
                if (button.action == PlantAction.Repair)
                    foreach (var text in button.GetComponentsInChildren<TMP_Text>(true)) text.text = "RÉPARER";
            }
            foreach (var lever in game.GetComponentsInChildren<PlantLever>(true))
                if (lever.control == PlantControl.Turbine) lever.transform.parent.gameObject.SetActive(false);
            var status = game.GetComponent<PlantHandStatus>();
            var hud = game.GetComponent<PlantDashboard>();
            // Reuse the existing large wall display; no floating board in front of the operator.
            status.shiftStatus = null;
            status.trackingStatus = null;
            hud.eventLog.text = "2 leviers : PUISSANCE et REFROIDISSEMENT. Une panne ? RÉPARER.";
            if (hud.objective != null) hud.objective.text = "LE BUT\nTenir 5 minutes. Livrer 75 % de la demande.\n\n1. Monter PUISSANCE pour produire.\n2. Monter REFROIDISSEMENT si ça chauffe.\n3. Une panne ? Appuyer sur RÉPARER.\n\nTurbine et secours : automatiques.\nTutoriel facultatif, sans chronomètre.";
            foreach (string screen in new[] { "Right_ElectricalMonitor", "AuxiliaryResources" })
            { var t = game.transform.Find(screen); if (t != null) t.gameObject.SetActive(false); }
            // Keep the reactor monitor: hide secondary readouts individually, not its whole canvas.
            var reactor = game.transform.Find("Left_ReactorMonitor");
            if (reactor != null)
            {
                foreach (Transform t in reactor.GetComponentsInChildren<Transform>(true)) if (t.name == "LiveCanvas") t.gameObject.SetActive(true);
                foreach (var v in hud.metrics.Where(v => v.metric == PlantMetric.Pressure || v.metric == PlantMetric.Integrity))
                {
                    if (v.value != null) v.value.gameObject.SetActive(false);
                    if (v.state != null) v.state.gameObject.SetActive(false);
                    if (v.fill != null) v.fill.gameObject.SetActive(false);
                }
                foreach (var t in reactor.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("PRESSION CIRCUIT") || t.name.StartsWith("INTÉGRITÉ CONFINEMENT")) t.gameObject.SetActive(false);
            }
            status.Refresh();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("BEGINNER_COMPLETE: two levers, staged incidents, integrated ready button and optional interactive tutorial saved.");
        }
    }
}
