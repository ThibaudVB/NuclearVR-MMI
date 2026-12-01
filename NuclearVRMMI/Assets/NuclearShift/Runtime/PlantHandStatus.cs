using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace NuclearShift
{
    /// <summary>
    /// SURVEILLE LE SUIVI DES MAINS DU CASQUE.
    /// Cinq fois par seconde, il regarde si la main gauche et la main droite sont détectées,
    /// et écrit un message dans la Console quand ça change (utile pour déboguer avec Quest Link).
    /// </summary>
    public sealed class PlantHandStatus : MonoBehaviour
    {
        public bool LeftTracked { get; private set; }
        public bool RightTracked { get; private set; }
        public bool SubsystemRunning { get; private set; }

        readonly List<XRHandSubsystem> handSystems = new List<XRHandSubsystem>();
        float nextCheck;
        string lastMessage;

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .2f;
            Refresh();
        }

        public void Refresh()
        {
            SubsystemManager.GetSubsystems(handSystems);
            LeftTracked = false;
            RightTracked = false;
            SubsystemRunning = false;

            foreach (var hands in handSystems)
            {
                if (!hands.running) continue;
                SubsystemRunning = true;
                if (hands.leftHand.isTracked) LeftTracked = true;
                if (hands.rightHand.isTracked) RightTracked = true;
            }

            if (!Application.isPlaying) return;
            string message = "subsystem=" + SubsystemRunning + " left=" + LeftTracked + " right=" + RightTracked;
            if (message == lastMessage) return;
            lastMessage = message;
            Debug.Log("NUCLEAR_HAND_TRACKING: " + message);
        }
    }
}
