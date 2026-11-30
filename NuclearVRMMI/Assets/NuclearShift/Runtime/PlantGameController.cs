using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NuclearShift
{
    [DisallowMultipleComponent]
    public sealed class PlantGameController : MonoBehaviour
    {
        public PlantSimulation Simulation { get; private set; } = new PlantSimulation();
        public RepairGameController repairs;
        public event Action StateChanged;
        float refresh;
        public int TutorialStep { get; private set; }
        public string TutorialInstruction => TutorialStep == 1 ? "TUTORIEL 1 / 3\nPincer le levier PUISSANCE et le monter à 65 %." : TutorialStep == 2 ? "TUTORIEL 2 / 3\nMonter REFROIDISSEMENT à 80 %. Il évacue la chaleur." : TutorialStep == 3 ? "TUTORIEL 3 / 3\nAppuyer sur RÉPARER pour envoyer une équipe." : "TUTORIEL TERMINÉ\nAppuyer sur PRÊT pour jouer 5 minutes.";
        public void SetControl(PlantControl control, float value)
        {
            Simulation.SetControl(control, value);
            if (repairs != null && repairs.enabled && control == PlantControl.Power) repairs.Round.SetLever(value);
            if (TutorialStep == 1 && control == PlantControl.Power && value >= .65f) TutorialStep = 2;
            else if (TutorialStep == 2 && control == PlantControl.Cooling && value >= .8f) TutorialStep = 3;
            StateChanged?.Invoke();
        }
        public bool Execute(PlantAction action)
        {
            if (repairs != null && repairs.enabled) return repairs.Execute(action);
            if (action == PlantAction.BeginTutorial)
            {
                if (Simulation.Result == ShiftResult.Running) return false;
                Simulation = new PlantSimulation(); TutorialStep = 1; StateChanged?.Invoke(); return true;
            }
            if (TutorialStep > 0 && action == PlantAction.Repair) { if (TutorialStep == 3) TutorialStep = 4; StateChanged?.Invoke(); return true; }
            if (action == PlantAction.BeginShift) TutorialStep = 0;
            bool accepted = Simulation.Act(action);
            StateChanged?.Invoke();
            return accepted;
        }
        void Update()
        {
            if (TutorialStep == 0 && (repairs == null || !repairs.enabled)) Simulation.Advance(Time.deltaTime);
            DesktopShortcuts();
            refresh += Time.deltaTime;
            if (refresh >= .1f) { refresh = 0; StateChanged?.Invoke(); }
        }
        void DesktopShortcuts()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame) Execute(PlantAction.BeginShift);
            if(repairs!=null&&repairs.enabled)
            {
                if(keyboard.tKey.wasPressedThisFrame)Execute(PlantAction.BeginTutorial);
                float delta=Time.deltaTime*.25f;
                if (repairs.Round.JournalMode)
                {
                    if(keyboard.digit1Key.wasPressedThisFrame)SetControl(PlantControl.Power,repairs.Round.LeverValue-.25f);
                    if(keyboard.digit2Key.wasPressedThisFrame)SetControl(PlantControl.Power,repairs.Round.LeverValue+.25f);
                }
                else
                {
                    if(keyboard.digit1Key.isPressed)SetControl(PlantControl.Power,repairs.Round.LeverValue-delta);
                    if(keyboard.digit2Key.isPressed)SetControl(PlantControl.Power,repairs.Round.LeverValue+delta);
                }
                if(keyboard.leftArrowKey.isPressed)repairs.Round.SetValve(repairs.Round.ValveValue-delta);
                if(keyboard.rightArrowKey.isPressed)repairs.Round.SetValve(repairs.Round.ValveValue+delta);
                if(keyboard.qKey.wasPressedThisFrame)repairs.Round.PressSwitch(0);
                if(keyboard.wKey.wasPressedThisFrame)repairs.Round.PressSwitch(1);
                if(keyboard.eKey.wasPressedThisFrame)repairs.Round.PressSwitch(2);
                if(keyboard.aKey.wasPressedThisFrame)repairs.Round.SelectSensor(0);
                if(keyboard.sKey.wasPressedThisFrame)repairs.Round.SelectSensor(1);
                if(keyboard.dKey.wasPressedThisFrame)repairs.Round.SelectSensor(2);
                var systems=GetComponent<RepairMapSystems>();
                if(systems!=null&&keyboard.kKey.wasPressedThisFrame)
                {
                    systems.TurnKey(0);
                    if(!repairs.Round.JournalMode)systems.TurnKey(1);
                }
                if (repairs.UsesTablet)
                {
                    // Tablette au clavier : B / N = fiche précédente / suivante. F (éditeur) = provoquer une panne.
                    if(keyboard.bKey.wasPressedThisFrame)repairs.Tablet.Flip(-1);
                    if(keyboard.nKey.wasPressedThisFrame)repairs.Tablet.Flip(1);
#if UNITY_EDITOR
                    if(keyboard.fKey.wasPressedThisFrame)repairs.Round.BreakRandomControl();
                    // M (selon la disposition du clavier, AZERTY compris) = fusion immédiate, pour tester la séquence finale.
                    var meltKey=keyboard.FindKeyOnCurrentKeyboardLayout("m");
                    if(meltKey!=null&&meltKey.wasPressedThisFrame)repairs.Round.ForceMeltdown();
#endif
                }
                if (systems!=null&&repairs.Round.JournalMode)
                {
                    if(keyboard.lKey.wasPressedThisFrame)systems.TurnKey(1);
                    if(keyboard.digit3Key.wasPressedThisFrame)systems.SetCooling(systems.Cooling-.25f);
                    if(keyboard.digit4Key.wasPressedThisFrame)systems.SetCooling(systems.Cooling+.25f);
                }
                return;
            }
            if (keyboard.gKey.wasPressedThisFrame) Execute(PlantAction.StartDiesel);
            if (keyboard.rKey.wasPressedThisFrame) Execute(PlantAction.Repair);
            if (keyboard.iKey.wasPressedThisFrame) Execute(PlantAction.InjectWater);
            if (keyboard.eKey.wasPressedThisFrame) Execute(PlantAction.Scram);
            float step = Time.deltaTime * .25f;
            if (keyboard.digit1Key.isPressed) SetControl(PlantControl.Power, (float)Simulation.PowerSetpoint - step);
            if (keyboard.digit2Key.isPressed) SetControl(PlantControl.Power, (float)Simulation.PowerSetpoint + step);
            if (keyboard.digit3Key.isPressed) SetControl(PlantControl.Cooling, (float)Simulation.CoolingSetpoint - step);
            if (keyboard.digit4Key.isPressed) SetControl(PlantControl.Cooling, (float)Simulation.CoolingSetpoint + step);
            if (keyboard.digit5Key.isPressed) SetControl(PlantControl.Turbine, (float)Simulation.TurbineSetpoint - step);
            if (keyboard.digit6Key.isPressed) SetControl(PlantControl.Turbine, (float)Simulation.TurbineSetpoint + step);
        }
    }
}
