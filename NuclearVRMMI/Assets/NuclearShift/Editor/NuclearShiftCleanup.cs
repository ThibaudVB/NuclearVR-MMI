using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NuclearShift.Editor
{
    /// <summary>Removes the disabled legacy rooms kept inside the playable scene and reports scene health.</summary>
    public static class NuclearShiftCleanup
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        const string ReportPath = "Logs/NuclearShiftCleanupReport.txt";
        // Disabled environments left behind by earlier generators. None of them is referenced by the active game.
        static readonly string[] LegacyRoots = { "Environment_HumanScale", "Overview_CommandDeck", "Legacy_ControllerRig_Disabled" };

        // Désactivé : ce menu reconstruit ou enregistre NuclearPlant.unity et écraserait la scène stable. Retirer "//" ci-dessous pour le réactiver.
        // [MenuItem("Nuclear Shift/Clean unused legacy rooms")]
        public static void CleanFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = Run(true) + "\nRepairRoundChecks: " + RepairRoundChecks.Run();
            File.WriteAllText(ReportPath, report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Nuclear Shift", "Nettoyage terminé. Rapport : " + ReportPath, "OK");
        }

        [MenuItem("Nuclear Shift/Report scene health")]
        public static void ReportFromMenu() { Debug.Log(Run(false)); }

        /// <summary>Entry point for -executeMethod.</summary>
        public static void Batch()
        {
            string report = Run(true);
            Debug.Log(report);
            report += "\nRepairRoundChecks: " + RepairRoundChecks.Run();
            File.WriteAllText(ReportPath, report);
            Debug.Log("NUCLEAR_CLEANUP_DONE");
        }

        /// <summary>Entry point for -executeMethod: health report only, no change.</summary>
        public static void BatchReport()
        {
            string report = Run(false) + "\nRepairRoundChecks: " + RepairRoundChecks.Run();
            File.WriteAllText(ReportPath, report);
            Debug.Log(report);
        }

        static string Run(bool clean)
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            sb.AppendLine("Scene: " + ScenePath);
            if (clean)
            {
                RemoveLegacyRooms(scene, sb);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Health(scene, sb);
            return sb.ToString();
        }

        /// <summary>Destroys the disabled legacy environments of the scene (does not save).</summary>
        public static int RemoveLegacyRooms(Scene scene, StringBuilder sb)
        {
            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!LegacyRoots.Contains(root.name)) continue;
                if (root.activeSelf) { sb.AppendLine("KEPT (active): " + root.name); continue; }
                int count = root.GetComponentsInChildren<Transform>(true).Length;
                sb.AppendLine($"REMOVED: {root.name} ({count} objects)");
                Object.DestroyImmediate(root);
                removed++;
            }
            return removed;
        }

        static void Health(Scene scene, StringBuilder sb)
        {
            var roots = scene.GetRootGameObjects();
            sb.AppendLine("Roots: " + string.Join(", ", roots.Select(r => r.name + (r.activeSelf ? "" : " (inactive)"))));
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();
            sb.AppendLine("GameObjects: " + all.Count);
            int missing = all.Sum(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g));
            sb.AppendLine("Missing scripts: " + missing);
            foreach (var g in all.Where(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g) > 0)) sb.AppendLine("  missing script on " + Path(g.transform));
            var cams = all.SelectMany(g => g.GetComponents<Camera>()).Where(c => c.isActiveAndEnabled || c.gameObject.activeInHierarchy).ToList();
            sb.AppendLine("Active cameras: " + string.Join(", ", cams.Select(c => Path(c.transform))));
            var listeners = all.SelectMany(g => g.GetComponents<AudioListener>()).Where(l => l.gameObject.activeInHierarchy && l.enabled).ToList();
            sb.AppendLine("Active AudioListeners: " + listeners.Count);
            foreach (var a in all.SelectMany(g => g.GetComponents<AudioSource>()))
                sb.AppendLine($"  AudioSource {Path(a.transform)} clip={(a.resource != null ? a.resource.name : "NONE")} loop={a.loop}");
            // Null object references on game components.
            foreach (var mb in all.SelectMany(g => g.GetComponents<MonoBehaviour>()).Where(m => m != null && m.GetType().Namespace == "NuclearShift"))
            {
                var so = new SerializedObject(mb); var p = so.GetIterator();
                var nulls = new List<string>();
                while (p.Next(true))
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && !p.propertyPath.Contains("m_"))
                        nulls.Add(p.propertyPath);
                if (nulls.Count > 0) sb.AppendLine($"  null refs {mb.GetType().Name} on {Path(mb.transform)}: {string.Join(", ", nulls)}");
            }
            foreach (var valve in all.SelectMany(g => g.GetComponents<RepairValve>()))
            {
                var w = valve.wheel;
                if (w == null) { sb.AppendLine("Valve wheel: NONE"); continue; }
                Vector3 axis = valve.transform.InverseTransformDirection(w.parent.TransformDirection(Vector3.up));
                Vector3 xInValve = valve.transform.InverseTransformDirection(w.parent.TransformDirection(Vector3.right));
                sb.AppendLine($"Valve wheel {Path(w)} parent={w.parent.name} localEuler={w.localEulerAngles} spinAxisInValve={axis} parentXInValve={xInValve} gripCenter={valve.gripCenter} degreesPerRange={valve.degreesPerRange}");
            }
            foreach (var fuse in all.SelectMany(g => g.GetComponents<RepairFuse>()))
                sb.AppendLine($"Fuse {fuse.name} color={fuse.color} y={fuse.transform.position.y:0.00} gameY={(fuse.game ? fuse.game.transform.position.y : float.NaN):0.00}");
        }

        static string Path(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
    }
}
