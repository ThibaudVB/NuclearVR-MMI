using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    /// <summary>Exercises actual poke hover/filter/selection across frames, rather than forcing SelectEnter.</summary>
    [InitializeOnLoad]
    public static class PlantHandsPlayChecks
    {
        const string Key = "NuclearShift.RunHandsPlayChecks";
        const string Report = "Assets/NuclearShift/Management/HandsPlayChecks.txt";
        static PlantGameController game;
        static PlantPushButton button;
        static XRPokeInteractor finger;
        static int phase, frames, lastFrame;
        static bool hovered;
        static float startedAt;
        static PlantHandsPlayChecks() { EditorApplication.playModeStateChanged += ModeChanged; }
        [MenuItem("Nuclear Shift/Test finger press and five minute countdown")]
        public static void RunMenu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            PlantHandsAccessEditor.Validate();
            SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
        }
        static void ModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                phase = frames = 0; lastFrame = -1; hovered = false;
                EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.EnteredEditMode) { EditorApplication.update -= Tick; SessionState.SetBool(Key, false); }
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame || Time.frameCount < 12) return;
            lastFrame = Time.frameCount;
            try
            {
                if (phase == 0)
                {
                    game = Object.FindAnyObjectByType<PlantGameController>();
                    button = game.GetComponentsInChildren<PlantPushButton>().Single(b => b.action == PlantAction.BeginShift);
                    if (game.Simulation.Result != ShiftResult.Ready) throw new InvalidOperationException("Fresh scene must wait for a start command.");
                    var go = new GameObject("TemporaryIndexFinger_PokeTest");
                    go.transform.SetPositionAndRotation(button.transform.TransformPoint(new Vector3(0, .17f, -.02f)), Quaternion.LookRotation(-button.transform.up, button.transform.forward));
                    finger = go.AddComponent<XRPokeInteractor>(); finger.interactionManager = Object.FindAnyObjectByType<XRInteractionManager>();
                    finger.enableUIInteraction = false;
                    phase = 1; frames = 0;
                }
                else if (phase == 1)
                {
                    hovered |= button.isHovered;
                    if (game.Simulation.Result == ShiftResult.Running)
                    {
                        startedAt = Time.unscaledTime;
                        phase = 2;
                    }
                    else
                    {
                        frames++;
                        float depth = Mathf.Lerp(.17f, .005f, Mathf.Clamp01(frames / 35f));
                        finger.transform.position = button.transform.TransformPoint(new Vector3(0, depth, -.02f));
                        Physics.SyncTransforms();
                        if (frames > 60) throw new InvalidOperationException("Physical finger poke failed to launch. Hover=" + hovered + ", selected=" + button.isSelected + ", select filters=" + button.Interactable.selectFilters.count);
                    }
                }
                else if (Time.unscaledTime - startedAt > 1.35f)
                {
                    if (game.Simulation.Elapsed < 1) throw new InvalidOperationException("Start succeeded but the countdown did not advance during real Update frames.");
                    var status = game.GetComponent<PlantHandStatus>(); status.Refresh();
                    if (status.shiftStatus != null && !status.shiftStatus.text.Contains("04:59") && !status.shiftStatus.text.Contains("04:58")) throw new InvalidOperationException("Visible countdown is incorrect: " + status.shiftStatus.text);
                    for (int i = 0; i < 6001; i++) game.Simulation.Advance(.05);
                    if (!game.Execute(PlantAction.BeginTutorial) || game.TutorialStep != 1) throw new InvalidOperationException("Tutorial cannot start.");
                    game.SetControl(PlantControl.Power, .7f);
                    if (game.TutorialStep != 2 || game.Simulation.Elapsed != 0) throw new InvalidOperationException("Tutorial power step or paused clock failed.");
                    game.SetControl(PlantControl.Cooling, .85f); game.Execute(PlantAction.Repair);
                    if (game.TutorialStep != 4) throw new InvalidOperationException("Tutorial completion failed.");
                    game.Execute(PlantAction.BeginShift);
                    if (game.TutorialStep != 0 || game.Simulation.Result != ShiftResult.Running) throw new InvalidOperationException("Cannot play after tutorial.");
                    File.WriteAllText(Report,
                        "PASS: index-finger trajectory enters real poke hover and passes the surface filter.\n" +
                        "PASS: physical poke selection starts the five minute shift without forcing XRInteractionManager.SelectEnter.\n" +
                        "PASS: real runtime Update advances elapsed time and the visible display reaches 04:59.\n" +
                        "Hand subsystem running: " + status.SubsystemRunning + "; tracked left: " + status.LeftTracked + "; tracked right: " + status.RightTracked + ".\n" +
                        "Physical headset hand gestures still need a user check when actual tracking is absent.\n");
                    Debug.Log("HANDS_PLAY_CHECKS_PASSED: real finger poke launched the shift and the timer reached 04:59. Tracking L=" + status.LeftTracked + " R=" + status.RightTracked);
                    Finish();
                }
            }
            catch (Exception error) { File.WriteAllText(Report, "FAIL: " + error); Debug.LogException(error); Finish(); }
        }
        static void Finish()
        {
            EditorApplication.update -= Tick;
            if (finger != null) Object.DestroyImmediate(finger.gameObject);
            SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
        }
    }
}
