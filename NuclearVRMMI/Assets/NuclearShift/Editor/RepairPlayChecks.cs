using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    [InitializeOnLoad]
    public static class RepairPlayChecks
    {
        const string Key = "NuclearShift.RepairPlayChecks";
        static RepairGameController game;
        static RepairNotebook notebook;
        static Transform held;
        static XRDirectInteractor hand;
        static Vector3 bookStart;
        static int frames, lastFrame;
        static float movedAt;

        static RepairPlayChecks() => EditorApplication.playModeStateChanged += Mode;

        [MenuItem("Nuclear Shift/Test detailed repair interactions")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        static void Mode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                frames = 0;
                lastFrame = -1;
                EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= Tick;
                SessionState.SetBool(Key, false);
            }
        }

        static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            Debug.Log("PASS: " + description);
        }

        static void Tick()
        {
            if (Time.frameCount < 15 || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (frames++ == 0)
                {
                    Debug.Log(RepairRoundChecks.Run());
                    Debug.Log(JournalRoundChecks.Run());
                    game = Object.FindAnyObjectByType<RepairGameController>();
                    Check(game != null && game.UsesJournal, "Journal is connected to the active console");
                    if (game.UsesTablet)
                    {
                        held = game.Tablet.transform;
                        TabletChecks();
                        GrabHeld();
                        return;
                    }
                    notebook = game.GetComponentInChildren<RepairNotebook>();
                    held = notebook.transform;
                    for (int i = 0; i < RepairNotebook.PageCount; i++)
                        Check(notebook.images[i] != null && notebook.images[i].name == "Journal_page" + (i + 1),
                            "Journal image " + (i + 1) + " is the drawing of the matching control page");
                    var initial = notebook.CurrentImage;
                    notebook.Flip(1);
                    notebook.Refresh();
                    Check(notebook.Page == 1 && notebook.CurrentImage != initial && notebook.sheet.enabled &&
                        notebook.sheet.sharedMaterial == notebook.PageMaterial(1) &&
                        notebook.sheet.sharedMaterial.GetTexture("_BaseMap") == notebook.images[1] &&
                        notebook.CurrentText.Contains("levier"), "Page 2 shows the power drawing with the power instruction");
                    notebook.Flip(-1);
                    notebook.Refresh();
                    Check(notebook.Page == 0 && notebook.sheet.sharedMaterial.GetTexture("_BaseMap") == notebook.images[0],
                        "Notebook returns to the pump drawing");

                    var start = game.GetComponentsInChildren<PlantPushButton>()
                        .Single(b => b.action == PlantAction.BeginTutorial);
                    game.Round.Deterministic = true;
                    start.Press();
                    var round = game.Round;
                    Check(round.Training && round.ActiveFaults == RepairNotebook.PageCount && round.Journal == RepairNotebook.NormalState,
                        "Tutorial starts with every control out of the journal state");
                    for (int p = 0; p < RepairNotebook.PageCount; p++)
                    {
                        notebook.Flip(p - notebook.Page);
                        notebook.Refresh();
                        string text = notebook.CurrentText;
                        Check(text.Contains("PANNE EN COURS") && !text.Contains("CONFORME") &&
                            System.Text.RegularExpressions.Regex.IsMatch(text, @"\(0/\d\)") &&
                            !System.Text.RegularExpressions.Regex.IsMatch(text, @"\([1-9]/\d\)"),
                            "Page " + (p + 1) + " starts with no step done");
                    }
                    notebook.Flip(-notebook.Page);
                    notebook.Refresh();

                    var pumps = game.GetComponentsInChildren<RepairInputButton>()
                        .Where(b => b.task == RepairTask.Procedure && b.index < 3).OrderBy(b => b.index).ToArray();
                    Check(pumps.Length == 3, "The console has only three pump inputs");
                    var wrong = Enumerable.Range(0, 3).Where(i => round.IsPumpOn(i) != round.Journal.pumpsUp[i]).ToArray();
                    Check(wrong.Length > 0, "At least one pump is out of position");
                    foreach (int i in wrong)
                    {
                        var toggle = pumps[i].GetComponent<PlantMechanicalSwitch>();
                        if (toggle != null)
                            Check(toggle.IsOn == round.IsPumpOn(i) && toggle.onAngle == RepairGameController.PumpUpAngle,
                                "Pump handle P" + (i + 1) + " is drawn high exactly when the pump is HAUT");
                        string target = round.Journal.pumpsUp[i] ? "HAUT" : "BAS";
                        Check(notebook.CurrentText.Contains($"P{i + 1}</b> vers le <b>{target}"), "The journal asks P" + (i + 1) + " " + target);
                    }
                    foreach (var pumpInput in pumps)
                    {
                        var toggle = pumpInput.GetComponent<PlantMechanicalSwitch>();
                        if (toggle == null || toggle.handle == null) continue;
                        var saved = toggle.handle.localRotation;
                        // « HAUT » sur la plaque = manche penché vers le haut de la plaque, à l'opposé de l'étiquette P1/P2/P3.
                        var plate = pumpInput.transform;
                        var label = plate.Find("PumpLabel_P" + (pumpInput.index + 1));
                        Vector3 Tip(float angle)
                        {
                            toggle.handle.localRotation = Quaternion.AngleAxis(angle, toggle.rotationAxis);
                            var b = new Bounds();
                            bool any = false;
                            foreach (var r in toggle.handle.GetComponentsInChildren<Renderer>())
                                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                            return b.center;
                        }
                        Vector3 up = Tip(toggle.onAngle), down = Tip(toggle.offAngle);
                        toggle.handle.localRotation = saved;
                        Vector3 labelPos = label != null ? label.position : plate.TransformPoint(new Vector3(0, 0, -.041f));
                        float upFromLabel = Vector3.Distance(up, labelPos), downFromLabel = Vector3.Distance(down, labelPos);
                        var eye = Camera.main != null ? Camera.main.transform : null;
                        Vector3 eyePos = eye != null ? eye.position : Vector3.zero;
                        // Casque branché mais non porté : la caméra reste au sol. On juge depuis un joueur debout (1,6 m).
                        var origin = eye != null ? eye.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() : null;
                        float floor = origin != null ? origin.transform.position.y : 0;
                        if (eye != null && eyePos.y - floor < .5f) eyePos.y = floor + 1.6f;
                        Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
                        float upAway = Vector3.Distance(Flat(up), Flat(eyePos)), downAway = Vector3.Distance(Flat(down), Flat(eyePos));
                        // Projection dans l'image du joueur : « haut » = plus haut à l'écran.
                        float upScreen = eye != null ? Vector3.Dot(up - eyePos, eye.up) / Mathf.Max(.01f, Vector3.Dot(up - eyePos, eye.forward)) : 0;
                        float downScreen = eye != null ? Vector3.Dot(down - eyePos, eye.up) / Mathf.Max(.01f, Vector3.Dot(down - eyePos, eye.forward)) : 0;
                        Debug.Log($"P{pumpInput.index + 1}: HAUT y={up.y:0.0000} away={upAway:0.0000} screen={upScreen:0.0000} dLabel={upFromLabel:0.0000} | BAS y={down.y:0.0000} away={downAway:0.0000} screen={downScreen:0.0000} dLabel={downFromLabel:0.0000} | eye={eyePos} fwd={(eye != null ? eye.forward : Vector3.zero)}");
                        Check(upScreen > downScreen, "P" + (pumpInput.index + 1) + " stick looks higher to the player in the HAUT position");
                    }
                    Check(!game.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Retour local")),
                        "No local help panel gives away the solution");
                    foreach (int i in wrong)
                    {
                        pumps[i].Press();
                        Check(round.IsPumpOn(i) == round.Journal.pumpsUp[i], "Pressing P" + (i + 1) + " moves it to the journal position");
                    }
                    notebook.Refresh();
                    Check(!notebook.CurrentText.Contains("(0/1)") && notebook.CurrentText.Contains("CONFORME"),
                        "The journal page ticks the completed pump instructions");
                    Check(round.Score == 1 && round.ActiveFaults == RepairNotebook.PageCount - 1,
                        "Returning the pumps to the journal state validates only that repair");
                    Check(game.clock != null && !game.clock.text.Contains("PANNE") &&
                        (game.objective == null || !game.objective.isActiveAndEnabled), "Console has a compact display without mission instructions");

                    GrabHeld();
                    return;
                }
                if (frames == 4)
                {
                    hand.transform.position += Vector3.up * .25f;
                    movedAt = Time.realtimeSinceStartup;
                }
                if (frames < 18 || Time.realtimeSinceStartup - movedAt < .3f) return;
                Check(Vector3.Distance(bookStart, held.position) > .15f, "Notebook / tablet still follows the VR hand");
                hand.EndManualInteraction();
                Debug.Log("REPAIR_PLAY_CHECKS_PASSED");
                Finish();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish();
            }
        }

        static void GrabHeld()
        {
            var obj = new GameObject("TemporaryJournalTestHand");
            var trigger = obj.AddComponent<SphereCollider>();
            trigger.radius = .03f;
            trigger.isTrigger = true;
            var body = obj.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            hand = obj.AddComponent<XRDirectInteractor>();
            hand.interactionManager = Object.FindAnyObjectByType<XRInteractionManager>();
            hand.transform.position = held.position;
            bookStart = held.position;
            hand.StartManualInteraction((IXRSelectInteractable)held.GetComponent<XRGrabInteractable>());
            Check(hand.hasSelection, "The notebook / tablet can still be selected by a direct interactor");
        }

        // Tablette : tout est conforme au départ, une panne allume le gyrophare de l'outil et
        // la fiche de l'outil affiche le bon réglage ; le remettre éteint l'alarme.
        static void TabletChecks()
        {
            var tablet = game.Tablet;
            tablet.Redraw(true);
            Check(tablet.CurrentText == "PRÊT" && tablet.ScreenTexture != null, "The tablet shows the ready screen before a shift");
            foreach (var control in RepairRound.IncidentControls)
                Check(PlantToolBeacon.For(control) != null, "A beacon watches " + control);

            game.Round.Deterministic = true;
            Check(game.Execute(PlantAction.BeginShift), "PRÊT starts the shift");
            var round = game.Round;
            Check(round.Playable && !round.Training && round.ActiveFaults == 0 && tablet.Reference == round.Journal,
                "PRÊT starts a shift with every tool on the tablet reference");
            game.Refresh();
            foreach (var control in RepairRound.IncidentControls)
                Check(!PlantToolBeacon.For(control).alerting, "Beacon " + control + " is green at the start");

            for (int p = 0; p < RepairTablet.PageCount; p++)
            {
                tablet.ShowPage(p);
                Check(tablet.Page == p && tablet.CurrentText.Length > 10, "Tablet page " + (p + 1) + " is drawn");
            }
            tablet.Flip(1);
            Check(tablet.Page == 0, "The tablet wraps from the last page to the first");

            round.BreakControl(JournalControl.Sensors);
            game.Refresh();
            Check(PlantToolBeacon.For(JournalControl.Sensors).alerting && !PlantToolBeacon.For(JournalControl.Power).alerting,
                "Only the beacon of the broken tool turns red");
            tablet.ShowPage(System.Array.IndexOf(RepairTablet.Pages, JournalControl.Sensors));
            var s = round.Journal;
            Check(tablet.CurrentText.Contains($"A {s.gaugeValues[0]}") && tablet.CurrentText.Contains($"C {s.gaugeValues[2]}"),
                "The sensor page shows the reference needles");
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 5 && round.GaugeAt(i) != s.gaugeValues[i]; j++) round.SelectSensor(i);
            game.Refresh();
            Check(!round.HasFault(JournalControl.Sensors) && !PlantToolBeacon.For(JournalControl.Sensors).alerting,
                "Setting the sensors to the tablet values stops the alarm");
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            if (hand != null) Object.DestroyImmediate(hand.gameObject);
            SessionState.SetBool(Key, false);
            EditorApplication.ExitPlaymode();
        }
    }
}
