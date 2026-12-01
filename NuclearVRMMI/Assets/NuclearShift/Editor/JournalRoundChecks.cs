using System;

namespace NuclearShift.Editor
{
    /// <summary>
    /// TESTS AUTOMATIQUES DES RÈGLES DU JEU (sans lancer Unity en mode Play).
    /// Menu : Nuclear Shift → Tester les règles du jeu. Le résultat s'affiche dans la Console.
    /// Chaque Check vérifie une règle ; si une règle est cassée, le test s'arrête et dit laquelle.
    /// </summary>
    public static class JournalRoundChecks
    {
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Nuclear Shift/Tester les règles du jeu")]
        static void RunFromMenu()
        {
            try { UnityEngine.Debug.Log("TESTS OK : " + Run()); }
            catch (Exception error) { UnityEngine.Debug.LogError("TEST RATÉ : " + error.Message); }
        }
#endif

        public static string Run()
        {
            int count = 0;
            void Check(bool ok, string rule)
            {
                if (!ok) throw new InvalidOperationException(rule);
                count++;
            }

            // Les 3 zones de pression ne se chevauchent pas.
            for (int zone = 0; zone < 3; zone++)
            {
                Check(RepairRound.PressureNormal(RepairRound.PressureCenter(zone), zone), "Le centre d'une zone est dans la zone");
                Check(!RepairRound.PressureNormal(RepairRound.PressureCenter((zone + 1) % 3), zone), "Les zones de pression ne se chevauchent pas");
            }

            // Tutoriel : les 6 outils démarrent déréglés.
            foreach (var reference in JournalState.All)
                for (int seed = 0; seed < 40; seed++)
                {
                    var tutorial = new RepairRound();
                    tutorial.StartJournal(reference, true);
                    Check(tutorial.ActiveFaults == RepairRound.JournalInterventions && tutorial.Repaired == 0, "Tutoriel : les 6 outils sont déréglés");
                    for (int slot = 0; slot < 4; slot++) Check(tutorial.FuseAt(slot) != tutorial.TargetFuseAt(slot), "Tutoriel : aucun fusible à sa place");
                    for (int i = 0; i < 3; i++) Check(tutorial.GaugeAt(i) != reference.gaugeValues[i], "Tutoriel : aucun cadran sur la bonne valeur");
                    Check(!RepairRound.PressureNormal(tutorial.ValveValue, reference.pressureZone), "Tutoriel : la vanne est hors zone");
                    Check(tutorial.KeyFlat(0) != reference.keysFlat && tutorial.KeyFlat(1) != reference.keysFlat, "Tutoriel : les deux clés sont mal placées");
                }

            // Tutoriel : on répare tout, outil par outil, et le tutoriel se termine gagné.
            foreach (var reference in JournalState.All)
            {
                var round = new RepairRound { Deterministic = true };
                round.StartJournal(reference, true);
                for (int i = 0; i < 3; i++) if (round.IsPumpOn(i) != reference.pumpsUp[i]) round.PressSwitch(i);
                Check(round.Repaired == 1 && !round.HasFault(JournalControl.Pumps), "Remettre les pompes répare les pompes");
                round.SetLever(RepairRound.NotchValue(reference.leverNotch));
                Check(round.Repaired == 2, "Le levier sur le bon cran répare la puissance");
                for (int slot = 0; slot < 4; slot++) round.MoveJournalFuse(round.TargetFuseAt(slot), slot);
                Check(round.Repaired == 3, "Les 4 fusibles à leur place réparent les fusibles");
                for (int i = 0; i < 3; i++)
                    for (int press = 0; press < 5 && round.GaugeAt(i) != reference.gaugeValues[i]; press++) round.SelectSensor(i);
                Check(round.Repaired == 4, "Les cadrans sur les bonnes valeurs réparent les capteurs");
                round.SetSlider(RepairRound.NotchValue(reference.sliderNotch % 5 + 1));
                Check(round.Repaired == 4, "Le curseur de débit ne compte pas");
                round.SetValve(RepairRound.PressureCenter(reference.pressureZone));
                Check(round.Repaired == 5, "La vanne dans la bonne zone répare la pression");
                for (int i = 0; i < 2; i++) if (round.KeyFlat(i) != reference.keysFlat) round.ToggleJournalKey(i);
                Check(round.Repaired == 6 && round.Won, "Six réparations terminent le tutoriel");
            }

            // Un nouveau réglage change tous les outils.
            var rng = new System.Random(7);
            JournalState previous = null;
            for (int n = 0; n < 200; n++)
            {
                var next = JournalState.Random(rng, previous);
                Check(next.leverNotch >= 1 && next.leverNotch <= 5 && next.pressureZone >= 0 && next.pressureZone < 3, "Réglage tiré dans les bonnes limites");
                Check(next.pumpsUp[0] || next.pumpsUp[1] || next.pumpsUp[2], "Au moins une pompe en haut");
                foreach (var value in next.gaugeValues) Check(value % JournalState.GaugeStep == 0 && value >= 0 && value < 100, "Valeur de cadran sur une graduation");
                if (previous != null)
                {
                    Check(next.leverNotch != previous.leverNotch && next.pressureZone != previous.pressureZone, "Levier et pression changent");
                    Check(string.Join(",", next.fuseOrder) != string.Join(",", previous.fuseOrder), "L'ordre des fusibles change");
                    Check(string.Join(",", next.gaugeValues) != string.Join(",", previous.gaugeValues), "Les cadrans changent");
                }
                previous = next;
            }

            // Partie : tout va bien au départ, puis les pannes arrivent et le cœur chauffe.
            var reference0 = JournalState.Random(new System.Random(3));
            var shift = new RepairRound { Deterministic = true };
            shift.StartJournal(reference0, false);
            Check(shift.ActiveFaults == 0 && shift.Playable, "La partie démarre sans panne");
            Advance(shift, 6);
            Check(shift.ActiveFaults == 0 && shift.Core == 0, "Début calme : pas de panne, cœur à 500 °C");
            Advance(shift, 12);
            Check(shift.ActiveFaults >= 1, "Une première panne arrive après le début calme");
            float hot = shift.Core;
            Advance(shift, 5);
            Check(shift.Core > hot, "Une panne fait chauffer le cœur");
            Advance(shift, 400);
            Check(shift.Phase == RepairPhase.Complete && !shift.Won && shift.Meltdown, "Ignorer les pannes fait fondre le cœur");

            // Réparer chaque panne vite permet de gagner les 3 rounds.
            var player = new RepairRound { Deterministic = true };
            player.StartJournal(reference0, false);
            int frames = (int)(RepairRound.RoundsPerShift * (RepairRound.RoundDuration + RepairRound.IntermissionDuration)) * 20 + 40;
            for (int i = 0; i < frames && player.Running; i++)
            {
                player.Tick(.05f);
                if (i % 40 == 0) RepairAll(player);
            }
            Check(player.Won && !player.Meltdown && player.Repaired > 3 && player.JournalRound == RepairRound.RoundsPerShift - 1, "Réparer vite fait gagner les 3 rounds");

            // Fin de round : pause, puis nouveaux réglages et cœur froid.
            var rounds = new RepairRound { Deterministic = true };
            rounds.StartJournal(reference0, false);
            Check(rounds.Elapsed == 0, "L'horloge démarre à 6:55:00");
            for (int i = 0; i < RepairRound.RoundDuration * 20 - 10; i++) { rounds.Tick(.05f); RepairAll(rounds); }
            Check(rounds.Playable && rounds.JournalRound == 0 && Math.Abs(rounds.Elapsed - 100) < 1, "Le round 1 va de 6:55:00 à 6:56:40");
            for (int i = 0; i < 20; i++) rounds.Tick(.05f);
            Check(rounds.Intermission && !rounds.Playable && rounds.ActiveFaults == 0, "Le round 1 finit par une pause");
            for (int i = 0; i < RepairRound.IntermissionDuration * 20 + 5; i++) rounds.Tick(.05f);
            Check(rounds.Playable && rounds.JournalRound == 1 && rounds.Journal != reference0 && rounds.Core == 0, "Le round 2 démarre avec un nouveau réglage et un cœur froid");
            foreach (var control in RepairRound.IncidentControls) Check(rounds.Matches(control) && !rounds.HasFault(control), "Au round 2, chaque outil est bien réglé : " + control);

            // Une panne précise : seul cet outil est en panne, et le remettre l'éteint.
            var single = new RepairRound { Deterministic = true };
            single.StartJournal(reference0, false);
            single.BreakControl(JournalControl.Sensors);
            Check(single.HasFault(JournalControl.Sensors) && single.ActiveFaults == 1 && !single.Matches(JournalControl.Sensors), "Une panne de capteurs dérègle au moins un cadran");
            RepairAll(single);
            Check(!single.HasFault(JournalControl.Sensors) && single.ActiveFaults == 0 && single.Repaired == 1, "Remettre les cadrans éteint l'alarme");
            single.BreakControl(JournalControl.Pressure);
            Check(!RepairRound.PressureNormal(single.ValveValue, reference0.pressureZone), "Une panne de pression sort la vanne de sa zone");
            single.SetValve(RepairRound.PressureCenter(reference0.pressureZone));
            Check(!single.HasFault(JournalControl.Pressure), "Remettre la vanne dans sa zone éteint l'alarme");

            // Un outil dérangé à la main finit par sonner.
            var stray = new RepairRound { Deterministic = true };
            stray.StartJournal(reference0, false);
            float before = stray.Core;
            stray.SetLever(RepairRound.NotchValue(reference0.leverNotch % 5 + 1));
            Check(stray.Core > before, "Dérégler un outil qui allait bien chauffe le cœur");
            Advance(stray, 3);
            Check(stray.HasFault(JournalControl.Power), "Un outil laissé mal réglé déclenche son alarme");

            // Effet domino : une panne oubliée dérègle son voisin.
            var cascade = new RepairRound { Deterministic = true };
            cascade.StartJournal(reference0, false);
            cascade.BreakControl(JournalControl.Fuses);
            for (int i = 0; i < 46 * 20 && !cascade.HasFault(JournalControl.Sensors); i++) cascade.Tick(.05f);
            Check(cascade.HasFault(JournalControl.Sensors), "Des fusibles oubliés 45 s dérèglent les capteurs");

            return count + " règles vérifiées.";
        }

        // Remet tous les outils sur le bon réglage, comme un joueur parfait.
        static void RepairAll(RepairRound r)
        {
            var s = r.Journal;
            for (int i = 0; i < 3; i++) if (r.IsPumpOn(i) != s.pumpsUp[i]) r.PressSwitch(i);
            if (r.LeverNotch != s.leverNotch) r.SetLever(RepairRound.NotchValue(s.leverNotch));
            for (int slot = 0; slot < 4; slot++) r.MoveJournalFuse(r.TargetFuseAt(slot), slot);
            for (int i = 0; i < 3; i++)
                for (int press = 0; press < 5 && r.GaugeAt(i) != s.gaugeValues[i]; press++) r.SelectSensor(i);
            if (!RepairRound.PressureNormal(r.ValveValue, s.pressureZone)) r.SetValve(RepairRound.PressureCenter(s.pressureZone));
        }

        static void Advance(RepairRound round, int seconds)
        {
            for (int i = 0; i < seconds * 20; i++) round.Tick(.05f);
        }
    }
}
