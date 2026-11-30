using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace NuclearShift
{
    // ANCIEN JEU DE GESTION (puissance, diesel, fuites) : ne tourne plus. Le jeu actif est RepairRound / RepairGameController.
    // Composant désactivé dans la scène NuclearPlant.
    public sealed class PlantHandStatus : MonoBehaviour
    {
        public PlantGameController game;
        public TMP_Text shiftStatus, trackingStatus;
        readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        float nextRefresh;
        string lastTrackingState;
        public bool LeftTracked { get; private set; }
        public bool RightTracked { get; private set; }
        public bool SubsystemRunning { get; private set; }
        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .2f;
            Refresh();
        }
        public void Refresh()
        {
            SubsystemManager.GetSubsystems(subsystems);
            LeftTracked = RightTracked = SubsystemRunning = false;
            foreach (var subsystem in subsystems)
            {
                if (!subsystem.running) continue;
                SubsystemRunning = true;
                LeftTracked |= subsystem.leftHand.isTracked;
                RightTracked |= subsystem.rightHand.isTracked;
            }
            if (Application.isPlaying)
            {
                string current = "subsystem=" + SubsystemRunning + " left=" + LeftTracked + " right=" + RightTracked;
                if (current != lastTrackingState) { lastTrackingState = current; Debug.Log("NUCLEAR_HAND_TRACKING: " + current); }
            }
            if (trackingStatus != null)
            {
                trackingStatus.text = LeftTracked || RightTracked
                    ? "MAINS : G " + (LeftTracked ? "OK" : "--") + " / D " + (RightTracked ? "OK" : "--") + "\nAppuyer avec l'index. Pincer pour saisir un levier."
                    : "MAINS NON DÉTECTÉES VIA LINK\nPoser les manettes et présenter les mains au casque.\nPC : Entrée lance le quart dans la vue Game.";
                trackingStatus.color = LeftTracked || RightTracked ? new Color(.3f, .9f, .5f) : new Color(1, .72f, .2f);
            }
            if (shiftStatus != null && game != null)
            {
                var s = game.Simulation;
                if (game.TutorialStep > 0) { shiftStatus.text = game.TutorialInstruction; return; }
                int seconds = Mathf.CeilToInt((float)System.Math.Max(0, PlantSimulation.ShiftDuration - s.Elapsed));
                string clock = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
                shiftStatus.text = s.Result == ShiftResult.Ready ? "PRÊT ? JOUER 5 MIN\nOu choisir TUTORIEL" : s.Result == ShiftResult.Running ? s.Progression + "\n" + clock + "  |  " + s.PriorityInstruction : "QUART TERMINÉ\nPRÊT pour rejouer";
            }
        }
    }
}
