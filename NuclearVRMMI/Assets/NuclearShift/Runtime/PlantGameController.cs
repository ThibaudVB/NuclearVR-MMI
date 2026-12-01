using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NuclearShift
{
    // Les commandes « à valeur » (la scène enregistre ce numéro sur le levier : ne pas changer l'ordre).
    public enum PlantControl { Power, Cooling, Turbine }

    // Les actions déclenchées par les gros boutons du pupitre (même remarque : garder l'ordre).
    public enum PlantAction { BeginShift, StartDiesel, Repair, InjectWater, Scram, BeginTutorial }

    /// <summary>
    /// RELAIS ENTRE LES COMMANDES ET LA PARTIE (posé sur « SalleDeControle »).
    /// - Les boutons PRÊT / TUTORIEL et le levier passent par ici, puis vont à RepairGameController.
    /// - Il prévient les objets qui doivent se mettre à jour (événement StateChanged).
    /// - Il gère aussi les raccourcis clavier pour jouer sans casque (voir DesktopShortcuts).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlantGameController : MonoBehaviour
    {
        public RepairGameController repairs;

        /// <summary>Prévient le levier (et autres) qu'il faut se redessiner. Envoyé 10 fois par seconde.</summary>
        public event Action StateChanged;

        float nextRefresh;

        /// <summary>Le joueur a bougé le levier de puissance (valeur 0..1).</summary>
        public void SetControl(PlantControl control, float value)
        {
            if (repairs != null && repairs.enabled && control == PlantControl.Power)
                repairs.Round.SetLever(value);
            StateChanged?.Invoke();
        }

        /// <summary>Un bouton du pupitre a été pressé (PRÊT ou TUTORIEL).</summary>
        public bool Execute(PlantAction action)
        {
            if (repairs == null || !repairs.enabled) return false;
            bool accepted = repairs.Execute(action);
            StateChanged?.Invoke();
            return accepted;
        }

        void Update()
        {
            DesktopShortcuts();

            nextRefresh -= Time.deltaTime;
            if (nextRefresh <= 0)
            {
                nextRefresh = .1f;
                StateChanged?.Invoke();
            }
        }

        // ─────────────── Jouer au clavier (sans casque) ───────────────
        // Entrée = PRÊT        T = tutoriel
        // 1 / 2  = levier -/+  3 / 4 = curseur de débit -/+
        // ← / →  = vanne       Q W E = pompes P1 P2 P3     A S D = cadrans A B C
        // K / L  = clés        B / N = fiche précédente / suivante de la tablette
        // Dans l'éditeur seulement : F = provoquer une panne, M = fusion du cœur (pour tester).
        void DesktopShortcuts()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || repairs == null || !repairs.enabled) return;
            var round = repairs.Round;
            var systems = GetComponent<RepairMapSystems>();

            if (keyboard.enterKey.wasPressedThisFrame) Execute(PlantAction.BeginShift);
            if (keyboard.tKey.wasPressedThisFrame) Execute(PlantAction.BeginTutorial);
            if (!round.JournalMode) return;

            if (keyboard.digit1Key.wasPressedThisFrame) SetControl(PlantControl.Power, round.LeverValue - .25f);
            if (keyboard.digit2Key.wasPressedThisFrame) SetControl(PlantControl.Power, round.LeverValue + .25f);

            float valveSpeed = Time.deltaTime * .25f;
            if (keyboard.leftArrowKey.isPressed) round.SetValve(round.ValveValue - valveSpeed);
            if (keyboard.rightArrowKey.isPressed) round.SetValve(round.ValveValue + valveSpeed);

            if (keyboard.qKey.wasPressedThisFrame) round.PressSwitch(0);
            if (keyboard.wKey.wasPressedThisFrame) round.PressSwitch(1);
            if (keyboard.eKey.wasPressedThisFrame) round.PressSwitch(2);

            if (keyboard.aKey.wasPressedThisFrame) round.SelectSensor(0);
            if (keyboard.sKey.wasPressedThisFrame) round.SelectSensor(1);
            if (keyboard.dKey.wasPressedThisFrame) round.SelectSensor(2);

            if (systems != null)
            {
                if (keyboard.kKey.wasPressedThisFrame) systems.TurnKey(0);
                if (keyboard.lKey.wasPressedThisFrame) systems.TurnKey(1);
                if (keyboard.digit3Key.wasPressedThisFrame) systems.SetCooling(systems.Cooling - .25f);
                if (keyboard.digit4Key.wasPressedThisFrame) systems.SetCooling(systems.Cooling + .25f);
            }

            if (repairs.Tablet != null)
            {
                if (keyboard.bKey.wasPressedThisFrame) repairs.Tablet.Flip(-1);
                if (keyboard.nKey.wasPressedThisFrame) repairs.Tablet.Flip(1);
            }

#if UNITY_EDITOR
            if (keyboard.fKey.wasPressedThisFrame) round.BreakRandomControl();
            // On cherche la touche qui affiche « m » sur ce clavier (marche aussi en AZERTY).
            var meltdownKey = keyboard.FindKeyOnCurrentKeyboardLayout("m");
            if (meltdownKey != null && meltdownKey.wasPressedThisFrame) round.ForceMeltdown();
#endif
        }
    }
}
