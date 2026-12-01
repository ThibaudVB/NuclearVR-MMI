using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// UN OBJET QU'ON PREND EN MAIN ET QUI A UNE PLACE (fusible, tablette, écran mobile).
    /// - Au départ, l'objet est posé sur son support et ne bouge pas.
    /// - On le prend : il suit la main. On le lâche : il tombe (on peut le lancer).
    /// - Lâché près de son support, il glisse tout seul à sa place.
    /// - Tombé loin ou hors de la salle, il revient à sa place.
    /// - L'écran mobile, lui, reste en l'air là où on l'a lâché.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public sealed class PlantPhysicalProp : MonoBehaviour
    {
        [Tooltip("La place de l'objet. Vide = la position de départ.")]
        public Transform support;
        [Tooltip("Distance à laquelle l'objet est « aimanté » par son support.")]
        [Min(.02f)] public float dockingRadius = .09f;
        [Range(5, 90)] public float dockingAngle = 45;
        [Tooltip("Au-dessus de cette vitesse, l'objet passe sans s'arrêter sur le support.")]
        [Min(.05f)] public float dockingSpeed = .35f;
        [Tooltip("En dessous de cette hauteur, l'objet est perdu : il revient.")]
        public float lostHeight = -2;
        public bool pickupSound = true;
        [Tooltip("Retour automatique au support quand l'objet est laissé ailleurs (secondes, 0 = jamais).")]
        [Min(0)] public float returnHomeAfter;

        bool docked;     // posé sur son support, immobile
        bool returning;  // en train de glisser vers son support
        bool floatingDisplay; // écran mobile : reste en l'air
        Rigidbody body;
        XRGrabInteractable grab;
        Vector3 startPosition;
        Quaternion startRotation;
        float releasedAt, grabbedAt, nearSupportTime, lostTime, abandonedTime, nextImpactSound;

        Vector3 HomePosition => support != null ? support.position : startPosition;
        Quaternion HomeRotation => support != null ? support.rotation : startRotation;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
            startPosition = transform.position;
            startRotation = transform.rotation;
            floatingDisplay = GetComponent<RepairMovableMonitor>() != null;

            docked = true;
            Freeze();
            body.useGravity = !floatingDisplay;
            if (floatingDisplay)
            {
                grab.throwOnDetach = false;
                grab.forceGravityOnDetach = false;
            }
        }

        void OnEnable()
        {
            grab.selectEntered.AddListener(OnPickup);
            grab.selectExited.AddListener(OnRelease);
        }

        void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnPickup);
            grab.selectExited.RemoveListener(OnRelease);
        }

        // « Figé » = la physique ne bouge plus l'objet, c'est nous qui le plaçons.
        void Freeze()
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true;
        }

        void StopMoving()
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        void OnPickup(SelectEnterEventArgs args)
        {
            docked = false;
            returning = false;
            nearSupportTime = 0;
            lostTime = 0;
            grabbedAt = Time.time;

            // Posé dans un emplacement (socket) : on reste figé.
            bool inSocket = args.interactorObject is XRSocketInteractor;
            // Les objets qui suivent la main « directement » restent figés : le texte ne tremble pas.
            body.isKinematic = inSocket || grab.movementType != XRBaseInteractable.MovementType.VelocityTracking;
            body.constraints = RigidbodyConstraints.None;
            body.WakeUp();
            body.collisionDetectionMode = body.isKinematic
                ? CollisionDetectionMode.ContinuousSpeculative
                : CollisionDetectionMode.ContinuousDynamic;
            grab.throwOnDetach = !inSocket && !floatingDisplay;

            if (pickupSound && !inSocket) PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Pickup, transform, .7f);
        }

        void OnRelease(SelectExitEventArgs args)
        {
            releasedAt = Time.time;
            nearSupportTime = 0;
            lostTime = 0;
            abandonedTime = 0;
            if (grab.isSelected) return; // encore tenu par l'autre main

            if (floatingDisplay)
            {
                // L'écran reste exactement là où on l'a lâché.
                StopMoving();
                Freeze();
                body.useGravity = false;
                return;
            }

            body.isKinematic = false;
            body.constraints = RigidbodyConstraints.None;
            body.WakeUp();
            if (Time.time - grabbedAt > .1f && IsNearSupport()) ReturnToSupport();
        }

        /// <summary>Renvoie l'objet à sa place (il y glisse doucement).</summary>
        public bool ReturnToSupport()
        {
            if (grab.isSelected) return false;
            if (docked || returning) return true;

            returning = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Freeze();
            grab.throwOnDetach = false;
            nearSupportTime = 0;
            lostTime = 0;
            return true;
        }

        /// <summary>Pose l'objet tout de suite sur un autre emplacement (utilisé pour les fusibles).</summary>
        internal void DockAt(Transform slot)
        {
            if (grab.isSelected) return;
            if (docked && support == slot) return;

            support = slot;
            StopMoving();
            Freeze();
            body.position = slot.position;
            body.rotation = slot.rotation;
            docked = true;
            returning = false;
        }

        void FixedUpdate()
        {
            if (grab.isSelected) return;

            if (docked)
            {
                body.MovePosition(HomePosition);
                body.MoveRotation(HomeRotation);
                return;
            }

            if (returning)
            {
                GlideHome();
                return;
            }

            if (floatingDisplay) return;
            if (Time.time - releasedAt < .25f) return; // on laisse l'objet tomber un peu

            // Posé tranquillement près du support : il s'y met.
            nearSupportTime = IsNearSupport() ? nearSupportTime + Time.fixedDeltaTime : 0;
            if (nearSupportTime >= .14f)
            {
                ReturnToSupport();
                return;
            }

            if (returnHomeAfter > 0 && CheckAbandoned()) return;

            CheckLost();
        }

        void GlideHome()
        {
            body.MovePosition(Vector3.MoveTowards(body.position, HomePosition, 1.2f * Time.fixedDeltaTime));
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, HomeRotation, 540 * Time.fixedDeltaTime));

            bool arrived = Vector3.Distance(body.position, HomePosition) < .003f
                && Quaternion.Angle(body.rotation, HomeRotation) < 2;
            if (!arrived) return;

            body.position = HomePosition;
            body.rotation = HomeRotation;
            docked = true;
            returning = false;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Return, transform, .65f);
        }

        // Tombé par terre ou laissé loin du poste : une fois immobile depuis un moment, il revient.
        // Posé sur un bureau à portée, il reste où le joueur l'a laissé.
        bool CheckAbandoned()
        {
            bool still = body.isKinematic || body.IsSleeping() || body.linearVelocity.sqrMagnitude < .0025f;
            bool farFromHome = body.position.y < HomePosition.y - .3f
                || Vector3.Distance(body.position, HomePosition) > 2.5f;

            abandonedTime = still && farFromHome ? abandonedTime + Time.fixedDeltaTime : 0;
            if (abandonedTime < returnHomeAfter) return false;

            abandonedTime = 0;
            ReturnToSupport();
            return true;
        }

        // Sorti de la salle (passé sous le sol, lancé très loin) : il réapparaît à sa place.
        void CheckLost()
        {
            bool lost = body.position.y < lostHeight || Vector3.Distance(body.position, HomePosition) > 15;
            lostTime = lost ? lostTime + Time.fixedDeltaTime : 0;
            if (lostTime <= 1.5f) return;

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = HomePosition;
            body.rotation = HomeRotation;
            Freeze();
            docked = true;
            lostTime = 0;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Return, transform, .5f);
        }

        bool IsNearSupport()
        {
            return Vector3.Distance(body.position, HomePosition) <= dockingRadius
                && Quaternion.Angle(body.rotation, HomeRotation) <= dockingAngle
                && body.linearVelocity.sqrMagnitude <= dockingSpeed * dockingSpeed
                && body.angularVelocity.sqrMagnitude < 4;
        }

        // Petit bruit quand l'objet tape quelque chose assez fort.
        void OnCollisionEnter(Collision collision)
        {
            if (docked || returning) return;
            if (Time.time < nextImpactSound) return;
            if (collision.relativeVelocity.sqrMagnitude < .36f) return;

            nextImpactSound = Time.time + .2f;
            float loudness = Mathf.Clamp(collision.relativeVelocity.magnitude * .12f, .08f, .45f);
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Insert, transform, loudness);
        }
    }
}
