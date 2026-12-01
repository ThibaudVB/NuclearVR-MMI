using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// UN DES 4 FUSIBLES QU'ON PEUT ATTRAPER.
    /// Quand le joueur le lâche près d'un emplacement de la boîte, la boîte (JournalFuseRack) le range
    /// et le jeu vérifie si les couleurs sont dans le bon ordre.
    /// </summary>
    public sealed class RepairFuse : MonoBehaviour
    {
        [Tooltip("Couleur du fusible : 0 rouge, 1 bleu, 2 vert, 3 jaune.")]
        public int color;
        public RepairGameController game;

        /// <summary>La boîte à fusibles, renseignée au démarrage par JournalFuseRack.</summary>
        internal JournalFuseRack JournalRack { get; set; }

        Vector3 homePosition;
        Quaternion homeRotation;
        Rigidbody body;
        XRGrabInteractable grab;
        PlantPhysicalProp physical; // s'il existe, c'est lui qui gère la physique et le retour au support

        void Awake()
        {
            physical = GetComponent<PlantPhysicalProp>();
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
        }

        void OnEnable()
        {
            if (grab == null) return;
            grab.selectEntered.AddListener(OnPickedUp);
            grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnPickedUp);
            grab.selectExited.RemoveListener(OnReleased);
        }

        void OnPickedUp(SelectEnterEventArgs args)
        {
            // Être posé dans un emplacement compte aussi comme « attrapé » pour Unity : pas de son dans ce cas.
            if (args.interactorObject is XRSocketInteractor) return;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Pickup, transform, .7f);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (!grab.isSelected) JournalRack?.Released(this);
        }

        /// <summary>Remet le fusible à sa place de départ (s'il est tombé par terre, par exemple).</summary>
        public void ResetToTray()
        {
            if (!Application.isPlaying || grab == null || grab.isSelected) return;

            if (physical != null)
            {
                physical.ReturnToSupport();
                return;
            }

            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        // Fusible tombé sous le pupitre : il revient tout seul.
        void Update()
        {
            if (physical != null || grab == null || game == null || grab.isSelected) return;
            bool fellDown = transform.position.y < game.transform.position.y + .4f;
            if (fellDown) ResetToTray();
        }
    }
}
