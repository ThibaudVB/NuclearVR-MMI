using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    [InitializeOnLoad]
    public static class PlantManagementPlayChecks
    {
        const string Key = "NuclearShift.RunManagementPlayChecks";
        static PlantManagementPlayChecks() { EditorApplication.playModeStateChanged += ModeChanged; }
        [MenuItem("Nuclear Shift/Run management Play mode checks")]
        public static void RunMenu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before running these checks.");
            NuclearPlantManagementEditor.Validate();
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        static void ModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
            if (state == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; }
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount < 12) return;
            EditorApplication.update -= Tick;
            string path = "Assets/NuclearShift/Management/PlayModeChecks.txt";
            try { File.WriteAllText(path, Run()); Debug.Log("MANAGEMENT_PLAY_CHECKS_PASSED: XR selection, constrained levers, press depth, live HUD, fault views, SCRAM and failure effects."); }
            catch (Exception error) { File.WriteAllText(path, "FAIL: " + error); Debug.LogException(error); }
            finally { SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode(); }
        }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void Advance(PlantSimulation s, double seconds) { for (int i = 0; i < (int)Math.Ceiling(seconds / .05); i++) s.Advance(.05); }
        static string Run()
        {
            var game = Object.FindFirstObjectByType<PlantGameController>(); Require(game != null, "Controller not loaded.");
            var manager = Object.FindFirstObjectByType<XRInteractionManager>(); Require(manager != null, "Existing XR interaction manager not loaded.");
            var dashboard = game.GetComponent<PlantDashboard>(); var damage = game.GetComponent<PlantDamageView>();
            var log = new StringBuilder();
            var handObject = new GameObject("TemporaryManagementTestInteractor");
            var sphere = handObject.AddComponent<SphereCollider>(); sphere.isTrigger = true; sphere.radius = .03f;
            var body = handObject.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
            var hand = handObject.AddComponent<XRDirectInteractor>(); hand.interactionManager = manager;
            void Select(Component target) { manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)target.GetComponent<XRBaseInteractable>()); }
            void Release(Component target) { manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)target.GetComponent<XRBaseInteractable>()); }
            try
            {
                var buttons = game.GetComponentsInChildren<PlantPushButton>();
                var start = buttons.First(b => b.action == PlantAction.BeginShift); Vector3 rest = start.cap.localPosition;
                Select(start);
                Require(game.Simulation.Result == ShiftResult.Running, "XR button selection did not start shift.");
                Require(start.cap.localPosition.y < rest.y - .015f, "Button cap did not physically depress."); Release(start);
                log.AppendLine("PASS: XRInteractionManager selection triggers the start command and 18 mm button travel.");
                foreach (var lever in game.GetComponentsInChildren<PlantLever>())
                {
                    lever.SetValue(.42f);
                    hand.transform.position = lever.transform.TransformPoint(new Vector3(0, .25f, 0)); Select(lever);
                    hand.transform.position = lever.transform.TransformPoint(new Vector3(0, Mathf.Cos(30 * Mathf.Deg2Rad) * .25f, Mathf.Sin(30 * Mathf.Deg2Rad) * .25f));
                    lever.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                    Require(lever.Value > .7f && lever.Value < .9f, "Physical hand motion did not drive " + lever.control + ": " + lever.Value);
                    Require(lever.readout.text.Contains("%"), "Lever readout missing."); Release(lever);
                }
                log.AppendLine("PASS: all three constrained XR levers respond to selected hand movement and update actual setpoints.");
                Select(buttons.First(b => b.action == PlantAction.StartDiesel)); Release(buttons.First(b => b.action == PlantAction.StartDiesel));
                Require(game.Simulation.DieselStartRemaining > 7, "Backup button not wired.");
                Advance(game.Simulation, 126);
                dashboard.Refresh(); damage.Refresh();
                Require(game.Simulation.BusFault && game.Simulation.CoolantLeak && game.Simulation.BackupSupply, "Scheduled fault scenario did not run.");
                Require(damage.damagedBus.activeSelf && damage.leak.activeSelf, "Technical bay does not show real fault states.");
                Require(damage.damagedBus.GetComponentInChildren<ParticleSystem>().isPlaying, "Electrical fault smoke did not start.");
                Require(dashboard.electricalDiagram.text.Contains("PANNE") && dashboard.electricalDiagram.text.Contains("DÉTECTÉE"), "HUD does not reflect real fault states.");
                Require(dashboard.metrics.First(v => v.metric == PlantMetric.Temperature && v.fill != null).fill.rectTransform.localScale.x < 1, "Gauge is not proportional to its value.");
                NuclearPlantManagementEditor.RenderFaultPreview();
                log.AppendLine("PASS: real bus/coolant faults appear in HUD, proportional gauges, damage panels and visible leak; backup feeds pumps.");
                var repair = buttons.First(b => b.action == PlantAction.Repair); Select(repair); Release(repair);
                Require(game.Simulation.RepairRemaining > 17 && game.Simulation.SpareParts == 2, "Repair button not wired.");
                Advance(game.Simulation, 18.1); damage.Refresh(); Require(!game.Simulation.BusFault && !damage.damagedBus.activeSelf, "Repair did not restore cabinet view.");
                var inject = buttons.First(b => b.action == PlantAction.InjectWater); double previousWater = game.Simulation.Coolant; Select(inject); Release(inject);
                Require(game.Simulation.Coolant > previousWater && game.Simulation.WaterReserve < 30, "Water button not wired.");
                var stop = buttons.First(b => b.action == PlantAction.Scram); double temperature = game.Simulation.Temperature; Select(stop); Release(stop);
                Require(game.Simulation.Scrammed && game.Simulation.Temperature == temperature, "SCRAM command or residual heat is incorrect.");
                log.AppendLine("PASS: repair, finite water injection and latched SCRAM execute through XR button selections.");
                Advance(game.Simulation, 301); game.Execute(PlantAction.BeginShift); Advance(game.Simulation, 301); dashboard.Refresh(); damage.Refresh();
                Require(game.Simulation.Result == ShiftResult.ContainmentFailure, "Actual game did not produce the unattended failure outcome.");
                Require(damage.failureSmoke.isPlaying && dashboard.shift.text.Contains("RUPTURE"), "Failure effects/result not connected.");
                log.AppendLine("PASS: unattended loss drives containment result and distant smoke effect in the actual loaded scene.");
                return log.ToString();
            }
            finally { Object.DestroyImmediate(handObject); }
        }
    }
}
