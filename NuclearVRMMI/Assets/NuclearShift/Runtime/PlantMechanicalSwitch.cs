using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// INTERRUPTEUR À BASCULER À LA MAIN (manettes des pompes, clés).
    /// Le joueur attrape la manette et la pousse : elle suit sa main, et quand il l'a poussée
    /// assez loin (engageTravel = 65 % de la course), l'interrupteur bascule pour de bon.
    /// Ensuite la manette se cale sur la position décidée par le jeu (haut ou bas).
    /// Avec un simple appui (doigt ou rayon), c'est RepairInputButton / RepairAuxButton qui gèrent.
    /// </summary>
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMechanicalSwitch : MonoBehaviour
    {
        [Tooltip("La pièce qui tourne.")]
        public Transform handle;
        public Vector3 rotationAxis = Vector3.right;
        [Tooltip("Angles de la manette en position éteinte / allumée.")]
        public float offAngle = 35, onAngle = -35;
        [Tooltip("Suivre la rotation du poignet (clés) plutôt que la position de la main (manettes).")]
        public bool useWristRotation;
        [Tooltip("Part de la course à parcourir avant que l'interrupteur bascule.")]
        [Range(.2f, .9f)] public float engageTravel = .65f;
        [Tooltip("Force de la vibration quand l'interrupteur bascule.")]
        [Range(0, 1)] public float hapticGain = .7f;

        XRSimpleInteractable interaction;
        RepairInputButton pumpButton; // si c'est une manette de pompe
        RepairAuxButton keyButton;    // si c'est une clé
        IXRSelectInteractor hand;
        Vector3 startVector;
        float angle, gestureStartAngle;
        bool wasOnAtStart, flipped, useUpDirection;

        /// <summary>Position décidée par le jeu : vrai = en haut (pompe) ou à plat (clé).</summary>
        public bool IsOn
        {
            get
            {
                if (pumpButton != null && pumpButton.game != null)
                {
                    var round = pumpButton.game.Round;
                    // Avant la première partie, les pompes sont en haut.
                    return !round.JournalMode || round.IsPumpOn(pumpButton.index);
                }
                if (keyButton != null && keyButton.systems != null && keyButton.systems.game != null)
                {
                    var round = keyButton.systems.game.Round;
                    int key = keyButton.action == RepairAuxAction.KeyOne ? 0 : 1;
                    return round.JournalMode && round.KeyFlat(key);
                }
                return false;
            }
        }

        void Awake()
        {
            interaction = GetComponent<XRSimpleInteractable>();
            pumpButton = GetComponent<RepairInputButton>();
            keyButton = GetComponent<RepairAuxButton>();
            angle = IsOn ? onAngle : offAngle;
        }

        void OnEnable()
        {
            interaction.selectEntered.AddListener(OnGrab);
            interaction.selectExited.AddListener(OnRelease);
        }

        void OnDisable()
        {
            interaction.selectEntered.RemoveListener(OnGrab);
            interaction.selectExited.RemoveListener(OnRelease);
            hand = null;
            if (handle != null) handle.localRotation = Quaternion.AngleAxis(IsOn ? onAngle : offAngle, rotationAxis);
        }

        /// <summary>
        /// Vrai si ce geste doit être suivi à la main (main qui attrape, ou manette).
        /// Faux pour un appui du doigt ou un rayon de main : là, c'est un simple « clic ».
        /// </summary>
        public bool UsesPhysicalInput(IXRSelectInteractor actor)
        {
            if (!isActiveAndEnabled || actor is XRPokeInteractor || actor is XRRayInteractor) return false;
            if (!(actor is NearFarInteractor nearFar)) return true;
            // De loin, seule une manette peut basculer l'interrupteur (en suivant le point visé).
            return nearFar.selectionRegion.Value != NearFarInteractor.Region.Far || PlantControllerInput.IsController(actor);
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            if (!UsesPhysicalInput(args.interactorObject) || handle == null) return;

            hand = args.interactorObject;
            wasOnAtStart = IsOn;
            gestureStartAngle = wasOnAtStart ? onAngle : offAngle;
            flipped = false;
            useUpDirection = false;
            if (useWristRotation && HandVector().sqrMagnitude < .01f) useUpDirection = true;
            startVector = HandVector();
        }

        void OnRelease(SelectExitEventArgs args)
        {
            if (hand == args.interactorObject) hand = null;
        }

        // Direction de la main vue depuis l'axe de rotation (ou orientation du poignet pour les clés).
        Vector3 HandVector()
        {
            var attach = hand.GetAttachTransform(interaction);
            Vector3 axis = rotationAxis.normalized;
            if (useWristRotation)
            {
                Quaternion local = Quaternion.Inverse(transform.rotation) * attach.rotation;
                Vector3 pointing = local * (useUpDirection ? Vector3.up : Vector3.forward);
                return Vector3.ProjectOnPlane(pointing, axis);
            }
            Vector3 fromHandle = transform.InverseTransformPoint(attach.position) - transform.InverseTransformPoint(handle.position);
            return Vector3.ProjectOnPlane(fromHandle, axis);
        }

        void LateUpdate()
        {
            if (handle == null) return;

            float targetAngle = IsOn ? onAngle : offAngle;

            if (hand != null && !flipped)
            {
                Vector3 now = HandVector();
                if (startVector.sqrMagnitude > .0001f && now.sqrMagnitude > .0001f)
                {
                    // La manette suit la main, sans dépasser ses butées.
                    float handTurn = Vector3.SignedAngle(startVector, now, rotationAxis);
                    float preview = Mathf.Clamp(gestureStartAngle + handTurn, Mathf.Min(offAngle, onAngle), Mathf.Max(offAngle, onAngle));
                    float otherEnd = wasOnAtStart ? offAngle : onAngle;
                    float progress = Mathf.InverseLerp(gestureStartAngle, otherEnd, preview);

                    if (progress >= engageTravel)
                    {
                        // Assez loin : on bascule (une seule fois par geste) et on vibre.
                        flipped = true;
                        bool before = IsOn;
                        if (pumpButton != null) pumpButton.Press();
                        else if (keyButton != null) keyButton.Press();
                        float strength = IsOn != before ? .48f : .22f;
                        PlantMechanicalHaptics.Pulse(hand, hapticGain * strength, .035f);
                        targetAngle = IsOn ? onAngle : offAngle;
                    }
                    else
                    {
                        targetAngle = preview;
                    }
                }
            }

            float speed = flipped || hand == null ? 600 : 420;
            angle = Mathf.MoveTowards(angle, targetAngle, Time.unscaledDeltaTime * speed);
            handle.localRotation = Quaternion.AngleAxis(angle, rotationAxis);
        }
    }
}
