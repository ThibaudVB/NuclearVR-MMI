using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public sealed class PlantPhysicalProp : MonoBehaviour
    {
        public Transform support;
        [Min(.02f)] public float dockingRadius = .09f;
        [Range(5, 90)] public float dockingAngle = 45;
        [Min(.05f)] public float dockingSpeed = .35f;
        public float lostHeight = -2;
        public bool pickupSound = true;
        [Tooltip("Retour automatique au support quand l'objet est laissé ailleurs (secondes, 0 = jamais).")]
        [Min(0)] public float returnHomeAfter;
        public bool Docked { get; private set; }
        public bool Returning { get; private set; }
        bool floatingDisplay;
        Rigidbody body;
        XRGrabInteractable grab;
        Vector3 initialPosition;
        Quaternion initialRotation;
        float releasedAt, selectedAt, settleTime, lostTime, nextImpact, idleTime;
        Vector3 HomePosition => support != null ? support.position : initialPosition;
        Quaternion HomeRotation => support != null ? support.rotation : initialRotation;

        void Awake()
        {
            body = GetComponent<Rigidbody>(); grab = GetComponent<XRGrabInteractable>();
            initialPosition = transform.position; initialRotation = transform.rotation;
            floatingDisplay = GetComponent<RepairMovableMonitor>() != null;
            // A supported prop starts at rest, even when the authored support intersects its simplified collider.
            Docked = true; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true; body.useGravity = !floatingDisplay;
            if (floatingDisplay) { grab.throwOnDetach = false; grab.forceGravityOnDetach = false; }
        }
        void OnEnable()
        {
            grab.selectEntered.AddListener(Pickup); grab.selectExited.AddListener(Release);
        }
        void OnDisable()
        {
            grab.selectEntered.RemoveListener(Pickup); grab.selectExited.RemoveListener(Release);
        }
        void Pickup(SelectEnterEventArgs args)
        {
            Docked = Returning = false; settleTime = lostTime = 0;
            selectedAt = Time.time;
            // XRGrab restores this dynamic state on release and can then apply its measured throw velocity.
            bool socket = args.interactorObject is XRSocketInteractor;
            // Instantaneous/Kinematic grabs (classeur) stay kinematic in the hand so held text never jitters.
            body.isKinematic = socket || grab.movementType != XRBaseInteractable.MovementType.VelocityTracking;
            body.constraints = RigidbodyConstraints.None; body.WakeUp();
            body.collisionDetectionMode = body.isKinematic ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
            grab.throwOnDetach = !socket && !floatingDisplay;
            if (pickupSound && !socket)
                PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Pickup, transform, .7f);
        }
        void Release(SelectExitEventArgs args)
        {
            releasedAt = Time.time; settleTime = lostTime = idleTime = 0;
            if (floatingDisplay && !grab.isSelected)
            {
                // Keep the adjusted display pose. Hand-held props retain their throw physics.
                if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.isKinematic = true; body.useGravity = false;
                return;
            }
            if (!grab.isSelected) { body.isKinematic = false; body.constraints = RigidbodyConstraints.None; body.WakeUp(); }
            if (!grab.isSelected && Time.time - selectedAt > .1f && NearSupport()) ReturnToSupport();
        }
        public bool ReturnToSupport()
        {
            if (grab.isSelected) return false;
            if (Docked || Returning) return true;
            Docked = false; Returning = true;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true; grab.throwOnDetach = false;
            settleTime = lostTime = 0;
            return true;
        }
        internal void DockAt(Transform slot)
        {
            if (grab.isSelected || (Docked && support == slot)) return;
            support = slot;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true;
            body.position = slot.position;
            body.rotation = slot.rotation;
            Docked = true;
            Returning = false;
        }

        void FixedUpdate()
        {
            if (grab.isSelected) return;
            if (Docked)
            {
                body.MovePosition(HomePosition); body.MoveRotation(HomeRotation);
                return;
            }
            if (Returning)
            {
                body.MovePosition(Vector3.MoveTowards(body.position, HomePosition, 1.2f * Time.fixedDeltaTime));
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, HomeRotation, 540 * Time.fixedDeltaTime));
                if (Vector3.Distance(body.position, HomePosition) < .003f && Quaternion.Angle(body.rotation, HomeRotation) < 2)
                {
                    body.position = HomePosition; body.rotation = HomeRotation;
                    Docked = true; Returning = false;
                    PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Return, transform, .65f);
                }
                return;
            }
            if (floatingDisplay || Time.time - releasedAt < .25f) return;
            settleTime = NearSupport() ? settleTime + Time.fixedDeltaTime : 0;
            if (settleTime >= .14f) { ReturnToSupport(); return; }
            if (returnHomeAfter > 0)
            {
                // Tombé au sol ou abandonné loin du poste : il revient seul à sa place une fois immobile.
                // Posé sur un bureau à portée, il reste où le joueur l'a laissé.
                bool resting = body.isKinematic || body.IsSleeping() || body.linearVelocity.sqrMagnitude < .0025f;
                bool misplaced = body.position.y < HomePosition.y - .3f || Vector3.Distance(body.position, HomePosition) > 2.5f;
                idleTime = resting && misplaced ? idleTime + Time.fixedDeltaTime : 0;
                if (idleTime >= returnHomeAfter) { idleTime = 0; ReturnToSupport(); return; }
            }
            // Rescue only objects outside the playable room, never objects resting on its floor.
            bool lost = body.position.y < lostHeight || Vector3.Distance(body.position, HomePosition) > 15;
            lostTime = lost ? lostTime + Time.fixedDeltaTime : 0;
            if (lostTime > 1.5f)
            {
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                body.position = HomePosition; body.rotation = HomeRotation;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.isKinematic = true; Docked = true; lostTime = 0;
                PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Return, transform, .5f);
            }
        }
        bool NearSupport() => Vector3.Distance(body.position, HomePosition) <= dockingRadius &&
            Quaternion.Angle(body.rotation, HomeRotation) <= dockingAngle &&
            body.linearVelocity.sqrMagnitude <= dockingSpeed * dockingSpeed && body.angularVelocity.sqrMagnitude < 4;
        void OnCollisionEnter(Collision collision)
        {
            if (Docked || Returning || Time.time < nextImpact || collision.relativeVelocity.sqrMagnitude < .36f) return;
            nextImpact = Time.time + .2f;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Insert, transform, Mathf.Clamp(collision.relativeVelocity.magnitude * .12f, .08f, .45f));
        }
    }
}
