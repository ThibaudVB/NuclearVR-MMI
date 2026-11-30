using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantPhysicalInteractionInstaller
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        [MenuItem("Nuclear Shift/Interactions/Install physical props and button travel")]
        public static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Apply();
        }
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var game = Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g => g.isActiveAndEnabled);
            var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            string before = EditorJsonUtility.ToJson(rig);
            Vector3 rigPosition = rig.transform.position, rigScale = rig.transform.lossyScale;
            if (!game.GetComponentsInChildren<PlantPhysicalProp>(true).Any())
                if (!AssetDatabase.CopyAsset(ScenePath, AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforePhysicalInteractions.unity")))
                    throw new InvalidOperationException("Could not back up scene");
            var supports = game.transform.Find("PropSupports");
            if (supports == null) { supports = new GameObject("PropSupports").transform; supports.SetParent(game.transform, false); }
            int props = 0, buttons = 0;
            foreach (var grab in game.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (grab.transform.GetComponent<RepairPhoneReceiver>() != null)
                {
                    grab.gameObject.SetActive(true);
                    var telephone = game.transform.Find("Control_Telephone_Direction_01");
                    if (telephone != null) telephone.gameObject.SetActive(true);
                }
                if (!grab.gameObject.activeInHierarchy) continue;
                ConfigureProp(grab, supports); props++;
            }
            foreach (var filter in game.GetComponentsInChildren<XRPokeFilter>(true))
            {
                var push = filter.GetComponent<PlantPushButton>();
                var input = filter.GetComponent<RepairInputButton>();
                var aux = filter.GetComponent<RepairAuxButton>();
                Transform cap = push != null ? push.cap : input != null ? input.cap : aux != null ? aux.cap : null;
                bool radio = filter.GetComponentInParent<RadioPlayer>() != null;
                if (cap == null && !radio) continue; // Switches, keys and gauges are not plungers.
                var stroke = filter.GetComponent<PlantButtonStroke>();
                if (stroke != null) continue;
                if (radio)
                {
                    var original = filter.GetComponent<MeshRenderer>();
                    var visual = new GameObject("MovingButtonCap", typeof(MeshFilter), typeof(MeshRenderer));
                    visual.transform.SetParent(filter.transform, false);
                    visual.GetComponent<MeshFilter>().sharedMesh = filter.GetComponent<MeshFilter>().sharedMesh;
                    EditorUtility.CopySerialized(original, visual.GetComponent<MeshRenderer>());
                    original.enabled = false; cap = visual.transform;
                    // The imported front is local +Z. The old filter's X axis allowed sideways touches.
                    filter.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData {
                        pokeDirection = PokeAxis.NegativeZ, interactionDepthOffset = .003f, pokeAngleThreshold = 65 });
                }
                var contact = filter.pokeCollider;
                if (contact != null && (contact.transform == cap || contact.transform.IsChildOf(cap)))
                {
                    var bounds = ColliderBounds(filter.transform, contact);
                    var stable = filter.gameObject.AddComponent<BoxCollider>();
                    stable.center = bounds.center; stable.size = bounds.size; stable.isTrigger = contact.isTrigger;
                    contact.enabled = false;
                    var interactable = filter.GetComponent<XRBaseInteractable>();
                    interactable.colliders.Remove(contact); interactable.colliders.Add(stable);
                    filter.pokeCollider = stable;
                }
                stroke = filter.gameObject.AddComponent<PlantButtonStroke>();
                stroke.cap = cap;
                foreach (var t in cap.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                Vector3 direction = radio ? Vector3.back : Vector3.down;
                Vector3 local = cap.parent.InverseTransformVector(filter.transform.TransformDirection(direction));
                stroke.localDirection = local.normalized;
                stroke.travel = local.magnitude * (radio ? .004f : push != null ? push.travel : .006f);
                var contactBounds = ColliderBounds(filter.transform, filter.pokeCollider);
                Vector3 outward = -direction;
                stroke.surfacePoint = contactBounds.center + Vector3.Scale(contactBounds.extents, outward);
                // Keep the old component for reversibility; the oriented plunger now provides IXRPokeFilter.
                filter.enabled = false;
                buttons++;
            }
            Physics.SyncTransforms();
            if (EditorJsonUtility.ToJson(rig) != before || rig.transform.position != rigPosition || rig.transform.lossyScale != rigScale)
                throw new InvalidOperationException("XR origin changed");
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"PHYSICAL_INSTALL_PASS props={props}, new plungers={buttons}; existing art, command positions and XR origin preserved.");
        }
        static void ConfigureProp(XRGrabInteractable grab, Transform supports)
        {
            var body = grab.GetComponent<Rigidbody>();
            foreach (var t in grab.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            bool radio = grab.GetComponent<RadioPlayer>() != null;
            bool fuse = grab.GetComponent<RepairFuse>() != null;
            bool phone = grab.GetComponent<RepairPhoneReceiver>() != null;
            bool monitor = grab.GetComponent<RepairMovableMonitor>() != null;
            var physical = grab.GetComponent<PlantPhysicalProp>();
            if (physical == null) physical = grab.gameObject.AddComponent<PlantPhysicalProp>();
            if (physical.support == null)
            {
                var support = new GameObject(grab.name + "_Support").transform;
                support.SetParent(supports, false); support.SetPositionAndRotation(grab.transform.position, grab.transform.rotation);
                physical.support = support;
            }
            physical.pickupSound = !fuse && !phone;
            physical.dockingRadius = fuse ? .055f : phone ? .11f : .14f;
            physical.dockingAngle = fuse ? 65 : 45;
            physical.lostHeight = supports.position.y - 2;
            body.mass = fuse ? .08f : phone ? .25f : monitor ? 1.8f : radio ? .9f : .4f;
            body.isKinematic = monitor; body.useGravity = !monitor; body.constraints = RigidbodyConstraints.None;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = .1f; body.angularDamping = .15f; body.maxAngularVelocity = 18;
            body.solverIterations = 8; body.solverVelocityIterations = 2;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = !monitor; grab.forceGravityOnDetach = !monitor;
            grab.throwSmoothingDuration = .12f; grab.throwVelocityScale = 1; grab.throwAngularVelocityScale = 1;
            grab.attachEaseInTime = .12f; grab.useDynamicAttach = true;
            grab.selectMode = InteractableSelectMode.Single;
            var pose = grab.GetComponent<PlantGripPose>();
            if (pose == null) pose = grab.gameObject.AddComponent<PlantGripPose>();
            // RepairNotebook configures its own two-handed reading grip at runtime.
            pose.preservePickedPose = monitor;
            pose.gripPosition = phone ? new Vector3(0, .005f, 0) : Vector3.zero;
            pose.rightEuler = phone ? new Vector3(0, 0, 90) : fuse ? new Vector3(0, 90, 0) : Vector3.zero;
            pose.leftEuler = phone ? new Vector3(0, 0, -90) : pose.rightEuler;
            grab.addDefaultGrabTransformers = false;
            grab.startingSingleGrabTransformers.Clear(); grab.startingSingleGrabTransformers.Add(pose);
            if (radio)
            {
                var shell = grab.GetComponent<BoxCollider>();
                var renderer = grab.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Radio_Body");
                var bounds = MeshBounds(grab.transform, renderer);
                shell.center = bounds.center; shell.size = bounds.size;
                var handle = grab.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Radio_HandleGrip");
                pose.gripPosition = grab.transform.InverseTransformPoint(handle.bounds.center);
                var gripCollider = handle.GetComponent<BoxCollider>();
                if (gripCollider == null) { gripCollider = handle.gameObject.AddComponent<BoxCollider>(); var hb = handle.GetComponent<MeshFilter>().sharedMesh.bounds; gripCollider.center = hb.center; gripCollider.size = hb.size; }
                grab.colliders.Clear(); grab.colliders.Add(shell); grab.colliders.Add(gripCollider);
                body.centerOfMass = bounds.center;
                if (!grab.GetComponents<BoxCollider>().Any(c => c != shell))
                {
                    var antenna = grab.gameObject.AddComponent<BoxCollider>();
                    antenna.center = new Vector3(-.135f, .332f, -.035f); antenna.size = new Vector3(.012f, .27f, .012f);
                }
            }
            if (monitor && grab.GetComponent<BoxCollider>() == null)
            {
                var box = grab.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(1.06f, .44f, .045f);
                // The display is held by its existing lower grip, while its frame collides with the room.
            }
        }
        static Bounds MeshBounds(Transform relativeTo, MeshRenderer renderer)
        {
            return ConvertBounds(relativeTo, renderer.transform, renderer.GetComponent<MeshFilter>().sharedMesh.bounds);
        }
        static Bounds ColliderBounds(Transform relativeTo, Collider collider)
        {
            if (collider is BoxCollider box) return ConvertBounds(relativeTo, box.transform, new Bounds(box.center, box.size));
            return ConvertBounds(relativeTo, null, collider.bounds);
        }
        static Bounds ConvertBounds(Transform relativeTo, Transform source, Bounds bounds)
        {
            var result = new Bounds(); bool first = true;
            for (int i = 0; i < 8; i++)
            {
                var p = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                p = relativeTo.InverseTransformPoint(source == null ? p : source.TransformPoint(p));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; } else result.Encapsulate(p);
            }
            return result;
        }
    }
}
