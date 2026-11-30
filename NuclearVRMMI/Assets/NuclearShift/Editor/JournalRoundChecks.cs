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
            for (int zone = 0; zone < 3; zone++)
                Check(RepairRound.PressureNormal(RepairRound.PressureCenter(zone), zone) &&
                    !RepairRound.PressureNormal(RepairRound.PressureCenter((zone + 1) % 3), zone), "Pressure zones do not overlap");

            // Tutoriel : tout est déréglé au hasard, aucune consigne entamée.
            foreach (var normal in JournalState.All)
                for (int seed = 0; seed < 40; seed++)
                {
                    var fresh = new RepairRound();
                    fresh.StartJournal(normal, true);
                    Check(fresh.ActiveFaults == RepairRound.JournalInterventions && fresh.Score == 0, "Every control starts faulty in the tutorial");
                    bool anyPump = false;
                    for (int i = 0; i < 3; i++) anyPump |= fresh.IsPumpOn(i) != normal.pumpsUp[i];
                    Check(anyPump && fresh.LeverNotch != normal.leverNotch, "Pumps and lever start away from the journal");
                    for (int i = 0; i < 4; i++) Check(fresh.FuseAt(i) != fresh.TargetFuseAt(i), "No fuse starts in its slot");
                    for (int i = 0; i < 3; i++) Check(fresh.GaugeAt(i) != normal.gaugeValues[i], "No sensor starts on the journal value");
                    Check(!RepairRound.PressureNormal(fresh.ValveValue, normal.pressureZone), "The valve starts outside its zone");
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
                Check(round.Score == 2 && round.ShiftRemaining == RepairRound.RoundDuration, "The lever repairs without a clock in the tutorial");
                for (int slot = 0; slot < 4; slot++)
                {
                    int color = Array.IndexOf(JournalState.FuseColors, normal.fuseOrder[slot]);
                    Check(round.TargetFuseAt(slot) == color, "Local fuse target matches the journal");
                    round.MoveJournalFuse(color, slot);
                }
                Check(round.Score == 3, "Fuse slots require the complete recorded permutation");
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 5 && round.GaugeAt(i) != normal.gaugeValues[i]; j++) round.SelectSensor(i);
                Check(round.Score == 4, "Each sensor accepts the journal reading");
                round.SetSlider(RepairRound.NotchValue(normal.sliderNotch % 5 + 1));
                Check(round.Score == 4, "The flow slider is not part of the pressure procedure");
                round.SetValve(.5f);
                Check(round.Score == 5, "Bringing the valve back to the green zone repairs the pressure");
                for (int i = 0; i < 2; i++) if (round.KeyFlat(i) != normal.keysFlat) round.ToggleJournalKey(i);
                Check(round.Score == 6 && round.Won, "Six interventions complete the tutorial");
            }

            // Réglages de référence : un nouveau tirage change chaque outil.
            var rng = new Random(7);
            JournalState previous = null;
            for (int n = 0; n < 200; n++)
            {
                var next = JournalState.Random(rng, previous);
                Check(next.leverNotch >= 1 && next.leverNotch <= 5 && next.pressureZone >= 0 && next.pressureZone < 3, "Random reference is in range");
                Check(next.pumpsUp[0] || next.pumpsUp[1] || next.pumpsUp[2], "At least one pump stays up");
                foreach (var v in next.gaugeValues) Check(v % JournalState.GaugeStep == 0 && v >= 0 && v < 100, "Gauge reference is a graduation");
                if (previous != null)
                {
                    Check(next.leverNotch != previous.leverNotch && next.pressureZone != previous.pressureZone, "Lever and pressure change between rounds");
                    Check(string.Join(",", next.fuseOrder) != string.Join(",", previous.fuseOrder), "Fuse order changes between rounds");
                    Check(string.Join(",", next.gaugeValues) != string.Join(",", previous.gaugeValues), "Gauge needles change between rounds");
                    Check(next.pumpsUp[0] != previous.pumpsUp[0] || next.pumpsUp[1] != previous.pumpsUp[1] || next.pumpsUp[2] != previous.pumpsUp[2], "Pumps change between rounds");
                }
                previous = next;
            }

            // Partie : tout est normal au départ, puis les pannes arrivent avec le temps.
            var reference = JournalState.Random(new Random(3));
            var shift = new RepairRound { Deterministic = true };
            shift.StartJournal(reference, false);
            Check(shift.ActiveFaults == 0 && shift.Playable, "The shift starts with every tool on its reference");
            foreach (var c in RepairRound.IncidentControls) Check(shift.Matches(c) && !shift.HasFault(c), "Tool starts conform: " + c);
            float startCore = shift.Core;
            Advance(shift, 6);
            Check(shift.ActiveFaults == 0 && shift.Core == 0 && startCore == 0, "Calm start: no fault, core at 500 °C");
            Advance(shift, 2);
            Advance(shift, 10);
            Check(shift.ActiveFaults >= 1 && shift.IntroducedFaults >= 1, "A first tool breaks after the calm start");
            float hot = shift.Core;
            Advance(shift, 5);
            Check(shift.Core > hot, "An open fault heats the core");
            Advance(shift, 400);
            Check(shift.Phase == RepairPhase.Complete && !shift.Won && shift.Meltdown, "Ignoring every alarm melts the core before dawn");

            // Réparer chaque panne dès qu'elle arrive permet de tenir jusqu'à l'aube.
            var player = new RepairRound { Deterministic = true };
            player.StartJournal(reference, false);
            for (int i = 0; i < (RepairRound.RoundsPerShift * (RepairRound.RoundDuration + RepairRound.IntermissionDuration)) * 20 + 40 && player.Running; i++)
            {
                player.Tick(.05f);
                if (i % 40 == 0) RepairAll(player);
            }
            Check(player.Won && !player.Meltdown && player.Repaired > 3 && player.JournalRound == RepairRound.RoundsPerShift - 1, "Repairing alarms within two seconds wins the three rounds");

            // Rounds : à la fin d'un round, pause, puis nouveaux réglages, outils recalés, cœur à 500 °C.
            var rounds = new RepairRound { Deterministic = true };
            rounds.StartJournal(reference, false);
            Check(rounds.Elapsed == 0, "The clock starts at 6:55:00");
            for (int i = 0; i < RepairRound.RoundDuration * 20 - 10; i++) { rounds.Tick(.05f); RepairAll(rounds); }
            Check(rounds.Playable && rounds.JournalRound == 0 && Math.Abs(rounds.Elapsed - 100) < 1, "Round 1 covers 6:55:00 to 6:56:40");
            for (int i = 0; i < 20; i++) rounds.Tick(.05f);
            Check(rounds.Intermission && !rounds.Playable && rounds.ActiveFaults == 0, "Round 1 ends with a pause");
            for (int i = 0; i < RepairRound.IntermissionDuration * 20 + 5; i++) rounds.Tick(.05f);
            Check(rounds.Playable && rounds.JournalRound == 1 && rounds.Journal != reference && rounds.Core == 0, "Round 2 starts with a new reference and a cold core");
            foreach (var c in RepairRound.IncidentControls) Check(rounds.Matches(c) && !rounds.HasFault(c), "Every tool is moved onto the round 2 reference: " + c);
            Check(rounds.Journal.leverNotch != reference.leverNotch && rounds.Journal.pressureZone != reference.pressureZone, "Round 2 changes the references");

            // Une panne précise : seul l'outil concerné est en alarme, et le remettre l'éteint.
            var single = new RepairRound { Deterministic = true };
            single.StartJournal(reference, false);
            single.BreakControl(JournalControl.Sensors);
            Check(single.HasFault(JournalControl.Sensors) && single.ActiveFaults == 1 && !single.Matches(JournalControl.Sensors), "A sensor fault moves at least one needle");
            RepairAll(single);
            Check(!single.HasFault(JournalControl.Sensors) && single.ActiveFaults == 0 && single.Repaired == 1, "Returning the needles to the tablet values clears the alarm");
            single.BreakControl(JournalControl.Pressure);
            Check(!RepairRound.PressureNormal(single.ValveValue, reference.pressureZone), "A pressure fault leaves the tablet zone");
            single.SetValve(RepairRound.PressureCenter(reference.pressureZone));
            Check(!single.HasFault(JournalControl.Pressure), "Turning the valve back into the tablet zone clears the alarm");

            // Un outil déréglé à la main finit par déclencher son gyrophare.
            var stray = new RepairRound { Deterministic = true };
            stray.StartJournal(reference, false);
            float before = stray.Core;
            stray.SetLever(RepairRound.NotchValue(reference.leverNotch % 5 + 1));
            Check(stray.Core > before, "Moving a correct control away heats the core");
            Advance(stray, 3);
            Check(stray.HasFault(JournalControl.Power), "A control left off its reference raises its alarm");

            // Cascade : une panne oubliée dérègle son voisin.
            var cascade = new RepairRound { Deterministic = true };
            cascade.StartJournal(reference, false);
            cascade.BreakControl(JournalControl.Fuses);
            for (int i = 0; i < 46 * 20 && !cascade.HasFault(JournalControl.Sensors); i++) cascade.Tick(.05f);
            Check(cascade.HasFault(JournalControl.Sensors), "A fuse fault forgotten 45 s breaks the sensors");
            return $"{count} journal assertions passed.";
        }

        static void RepairAll(RepairRound r)
        {
            var s = r.Journal;
            for (int i = 0; i < 3; i++) if (r.IsPumpOn(i) != s.pumpsUp[i]) r.PressSwitch(i);
            if (r.LeverNotch != s.leverNotch) r.SetLever(RepairRound.NotchValue(s.leverNotch));
            for (int slot = 0; slot < 4; slot++) r.MoveJournalFuse(r.TargetFuseAt(slot), slot);
            for (int i = 0; i < 3; i++) for (int j = 0; j < 5 && r.GaugeAt(i) != s.gaugeValues[i]; j++) r.SelectSensor(i);
            if (!RepairRound.PressureNormal(r.ValveValue, s.pressureZone)) r.SetValve(RepairRound.PressureCenter(s.pressureZone));
        }

        static void Advance(RepairRound round, int seconds)
        {
            for (int i = 0; i < seconds * 20; i++) round.Tick(.05f);
        }
    }
}
