using System;
using System.Text;

namespace NuclearShift.Editor
{
    public static class PlantSimulationChecks
    {
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void RunFor(PlantSimulation simulation, double duration, Action<PlantSimulation> policy = null, double frame = .05)
        {
            for (int i = 0; i < (int)Math.Ceiling(duration / frame); i++)
            {
                policy?.Invoke(simulation);
                simulation.Advance(frame);
                Require(simulation.Coolant >= 0 && simulation.Coolant <= 100 && simulation.Integrity >= 0 && simulation.Integrity <= 100 && simulation.Battery >= 0 && simulation.Battery <= 100, "State escaped bounds.");
            }
        }
        static void Manage(PlantSimulation s)
        {
            s.SetControl(PlantControl.Power, .65);
            s.SetControl(PlantControl.Cooling, .8);
            s.SetControl(PlantControl.Turbine, (s.DemandMW + 54) / 650);
            if (s.BusFault || s.CoolantLeak || s.DieselFault) s.Act(PlantAction.Repair);
            if (!s.NormalSupply) s.Act(PlantAction.StartDiesel);
        }
        public static string Run()
        {
            var log = new StringBuilder();
            var unattended = new PlantSimulation { BeginnerMode = false };
            unattended.Act(PlantAction.BeginShift);
            RunFor(unattended, 300);
            Require(unattended.Result == ShiftResult.ContainmentFailure, "Ignoring faults must cause a loss.");
            log.AppendLine("PASS: unattended faults cause containment failure at " + unattended.Elapsed.ToString("F1") + " s.");
            var managed = new PlantSimulation { BeginnerMode = false };
            managed.Act(PlantAction.BeginShift);
            RunFor(managed, 301, Manage);
            Require(managed.Result == ShiftResult.Survived, "Managed shift must be winnable: " + managed.LastEvent);
            Require(managed.SpareParts == 0 && !managed.BusFault && !managed.CoolantLeak && !managed.DieselFault, "All three incidents must be repaired.");
            log.AppendLine("PASS: managed shift survives, delivers " + (managed.DeliveryRatio * 100).ToString("F1") + " %, integrity " + managed.Integrity.ToString("F1") + " %.");
            var stopped = new PlantSimulation { BeginnerMode = false };
            stopped.Act(PlantAction.BeginShift);
            RunFor(stopped, 1);
            double before = stopped.Temperature;
            stopped.Act(PlantAction.Scram);
            Require(stopped.Temperature == before, "SCRAM must not instantly cool the plant.");
            RunFor(stopped, 301, s => { s.SetControl(PlantControl.Cooling, 1); if (s.BusFault || s.CoolantLeak || s.DieselFault) s.Act(PlantAction.Repair); if (!s.NormalSupply) s.Act(PlantAction.StartDiesel); });
            Require(stopped.Result == ShiftResult.SafeShutdown && stopped.ReactorPower == 0, "SCRAM must preserve safety but not award production victory.");
            log.AppendLine("PASS: SCRAM latches, retains heat, and ends as safe shutdown rather than production victory.");
            var timingA = new PlantSimulation { BeginnerMode = false }; var timingB = new PlantSimulation { BeginnerMode = false };
            timingA.Act(PlantAction.BeginShift); timingB.Act(PlantAction.BeginShift);
            RunFor(timingA, 60, frame: .02); RunFor(timingB, 60, frame: .1);
            Require(Math.Abs(timingA.Temperature - timingB.Temperature) < .0001 && timingA.BusFault && timingB.BusFault, "Frame rate changed the outcome.");
            Require(!timingA.Act(PlantAction.BeginShift), "Live shift must not be reset to bypass faults.");
            Require(timingA.Act(PlantAction.StartDiesel), "Backup start should be accepted.");
            RunFor(timingA, 7.9); Require(!timingA.DieselRunning, "Backup starts before its delay.");
            RunFor(timingA, .2); Require(timingA.DieselRunning, "Backup did not finish starting.");
            log.AppendLine("PASS: fixed-step timing, fault scheduling, diesel startup delay and live-reset guard.");
            Require(managed.Act(PlantAction.BeginShift) && managed.Elapsed == 0 && managed.SpareParts == 3 && !managed.Scrammed, "Replay did not restore initial state.");
            log.AppendLine("PASS: replay clears faults, resources and latches; all sampled resource bounds hold.");
            return log.ToString();
        }
    }
}
