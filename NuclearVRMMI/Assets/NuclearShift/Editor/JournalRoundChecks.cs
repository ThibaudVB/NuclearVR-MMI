using System;

namespace NuclearShift.Editor
{
    public static class JournalRoundChecks
    {
        public static string Run()
        {
            int count = 0;
            void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException(label);
                count++;
            }
            Check(RepairRound.PressureDirection(.39f) == 1 && RepairRound.PressureDirection(.66f) == -1,
                "Pressure gives opposite directions below and above the green range");
            Check(RepairRound.PressureDirection(.4f) == 0 && RepairRound.PressureDirection(.65f) == 0,
                "Both boundaries are part of the green pressure range");
            // Chaque début de partie : tout est déréglé au hasard, aucune consigne entamée.
            foreach (var normal in JournalState.All)
                for (int seed = 0; seed < 40; seed++)
                {
                    var fresh = new RepairRound();
                    fresh.StartJournal(normal, seed % 2 == 0);
                    Check(fresh.ActiveFaults == RepairRound.JournalInterventions && fresh.Score == 0, "Every control starts faulty");
                    bool anyPump = false;
                    for (int i = 0; i < 3; i++) anyPump |= fresh.IsPumpOn(i) != normal.pumpsUp[i];
                    Check(anyPump && fresh.LeverNotch != normal.leverNotch, "Pumps and lever start away from the journal");
                    for (int i = 0; i < 4; i++) Check(fresh.FuseAt(i) != fresh.TargetFuseAt(i), "No fuse starts in its slot");
                    for (int i = 0; i < 3; i++) Check(fresh.GaugeAt(i) != normal.gaugeValue, "No sensor starts on the journal value");
                    Check(!RepairRound.PressureNormal(fresh.ValveValue), "The valve starts outside the green zone");
                    Check(fresh.KeyFlat(0) != normal.keysFlat && fresh.KeyFlat(1) != normal.keysFlat, "Both keys start in the wrong position");
                }

            foreach (var normal in JournalState.All)
            {
                var round = new RepairRound { Deterministic = true };
                round.StartJournal(normal, true);
                Check(round.Training && round.ActiveFaults == 6, "Tutorial starts with the six controls to restore");
                round.PressSwitch(3);
                Check(round.ActiveFaults == 6 && round.Score == 0, "The removed backup switch cannot change the round");
                for (int i = 0; i < 3; i++)
                    if (round.IsPumpOn(i) != normal.pumpsUp[i]) round.PressSwitch(i);
                Check(round.Score == 1 && !round.HasFault(JournalControl.Pumps), "Restoring the pumps repairs the pump fault");
                round.SetLever(RepairRound.NotchValue(normal.leverNotch));
                Check(round.Score == 2 && round.ShiftRemaining == RepairRound.ShiftDuration, "The lever repairs without a clock in the tutorial");
                for (int slot = 0; slot < 4; slot++)
                {
                    int color = Array.IndexOf(new[]{"rouge","bleu","vert","jaune"}, normal.fuseOrder[slot]);
                    Check(round.TargetFuseAt(slot) == color, "Local fuse target matches the journal");
                    round.MoveJournalFuse(color, slot);
                }
                Check(round.Score == 3, "Fuse slots require the complete recorded permutation");
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 4 && round.GaugeAt(i) != normal.gaugeValue; j++) round.SelectSensor(i);
                Check(round.Score == 4, "Each sensor accepts the journal reading");
                round.SetSlider(RepairRound.NotchValue(normal.sliderNotch % 5 + 1));
                Check(round.Score == 4, "The flow slider is not part of the pressure procedure");
                round.SetValve(.5f);
                Check(round.Score == 5, "Bringing the valve back to the green zone repairs the pressure");
                for (int i = 0; i < 2; i++) if (round.KeyFlat(i) != normal.keysFlat) round.ToggleJournalKey(i);
                Check(round.Score == 6 && round.Won, "Six interventions complete the tutorial");
            }

            var shift = new RepairRound { Deterministic = true };
            shift.StartJournal(JournalState.All[0], false);
            float startCore = shift.Core;
            Advance(shift, 10);
            Check(shift.Core > startCore && shift.Running, "Open faults heat the core during a shift");
            Advance(shift, 400);
            Check(!shift.Won && shift.Phase == RepairPhase.Complete, "An unrepaired shift ends before or at dawn");
            var wrong = new RepairRound { Deterministic = true };
            wrong.StartJournal(JournalState.All[0], false);
            wrong.SetLever(RepairRound.NotchValue(wrong.Journal.leverNotch));
            float before = wrong.Core;
            wrong.SetLever(RepairRound.NotchValue(wrong.Journal.leverNotch % 5 + 1));
            Check(wrong.Core > before, "Moving a correct control away heats the core");
            return $"{count} journal assertions passed.";
        }

        static void Advance(RepairRound round, int seconds)
        {
            for (int i = 0; i < seconds * 20; i++) round.Tick(.05f);
        }
    }
}
