using System;

namespace NuclearShift
{
    public enum JournalControl { Pumps, Power, Fuses, Sensors, Pressure, Keys }

    /// <summary>
    /// Partie « tablette » : la partie commence avec tous les outils dans leur réglage de référence.
    /// Avec le temps, un outil se dérègle (son gyrophare passe au rouge et bipe) : le joueur ouvre
    /// sa fiche sur la tablette et remet l'outil au réglage affiché. Le réglage de référence change
    /// à chaque partie. Le tutoriel garde l'ancien principe : tout est déréglé, sans chrono.
    /// </summary>
    public sealed partial class RepairRound
    {
        public const int JournalInterventions = 6;
        public const int MaxChances = 3;

        // ---- Équilibrage (voir « Nuclear Shift — Boucle de jeu & équilibrage ») ----
        /// <summary>Calme au début de la partie avant le premier dérèglement (s).</summary>
        public const float FirstIncidentDelay = 8f;
        /// <summary>Délai moyen entre deux dérèglements, de 6h55 à 7h00 (loi exponentielle).</summary>
        public const float BreakIntervalStart = 25f, BreakIntervalEnd = 14f;
        /// <summary>Délai minimal entre deux dérèglements (évite deux alarmes dans la même seconde).</summary>
        public const float MinBreakInterval = 4f;
        /// <summary>Un outil déréglé depuis ce temps dérègle son voisin (s).</summary>
        public const float CascadeDelayStart = 35f, CascadeDelayEnd = 25f;
        /// <summary>Chauffe du cœur par outil déréglé (0..1 par seconde ; 0..1 = 500..800 °C).</summary>
        public const float HeatPerFaultStart = .0035f, HeatPerFaultEnd = .008f;
        /// <summary>Refroidissement quand tout est conforme (0..1 par seconde).</summary>
        public const float CoolingRate = .008f;
        /// <summary>Un outil déréglé à la main reste ce temps sans alarme avant d'être signalé (s).</summary>
        public const float StrayGrace = 2.5f;

        // ---- Rounds : une partie = 3 rounds, l'horloge 6:55 → 7:00 est coupée en 3 ----
        public const int RoundsPerShift = 3;
        /// <summary>Durée réelle d'un round (s). L'horloge avance de 1 min 40 par round.</summary>
        public const float RoundDuration = 180f;
        /// <summary>Pause entre deux rounds : nouveaux réglages sur la tablette, outils remis à zéro (s).</summary>
        public const float IntermissionDuration = 6f;

        /// <summary>Outils surveillés par un gyrophare (les clés n'en ont pas : jamais déréglées en partie).</summary>
        public static readonly JournalControl[] IncidentControls =
            { JournalControl.Pumps, JournalControl.Power, JournalControl.Fuses, JournalControl.Sensors, JournalControl.Pressure };
        /// <summary>Puissance → Pompes → Vanne → Puissance. Fusible ↔ Capteurs.</summary>
        static readonly int[] CascadeLinks = { (int)JournalControl.Pressure, (int)JournalControl.Pumps, (int)JournalControl.Sensors, (int)JournalControl.Fuses, (int)JournalControl.Power, -1 };

        readonly bool[] faulty = new bool[JournalInterventions];
        readonly float[] faultAge = new float[JournalInterventions];
        readonly float[] strayTime = new float[JournalInterventions];
        readonly bool[] journalPumps = new bool[3];
        readonly int[] journalFuses = new int[4], normalFuses = new int[4];
        readonly int[] journalGauges = new int[3];
        readonly bool[] journalKeys = new bool[2];
        int introduced;
        float nextIncident;
        public JournalState Journal { get; private set; }
        public bool JournalMode => Journal != null;
        public int Chances { get; private set; } = MaxChances;
        public int ActiveFaults { get; private set; }
        public int IntroducedFaults => introduced;
        /// <summary>Dérèglements réparés pendant la partie (affiché sur l'écran de fin).</summary>
        public int Repaired { get; private set; }
        public int SliderNotch { get; private set; }
        public int LeverNotch => Notch(LeverValue);
        public int FuseAt(int slot) => journalFuses[slot];
        public int TargetFuseAt(int slot) => normalFuses[slot];
        public int GaugeAt(int index) => journalGauges[index];
        public bool KeyFlat(int index) => journalKeys[index];
        public bool HasFault(JournalControl control) => faulty[(int)control];
        /// <summary>Temps écoulé depuis le dérèglement de cet outil (s).</summary>
        public float FaultAge(JournalControl control) => faulty[(int)control] ? faultAge[(int)control] : 0;
        /// <summary>Round en cours (0, 1, 2).</summary>
        public int JournalRound { get; private set; }
        /// <summary>Pause entre deux rounds (les outils ne bougent pas, le cœur ne chauffe pas).</summary>
        public bool Intermission => JournalMode && !Training && Phase == RepairPhase.Briefing;
        /// <summary>Temps restant de la pause entre deux rounds (s).</summary>
        public float IntermissionRemaining { get; private set; }
        /// <summary>Progression de toute la partie (3 rounds), 0 au début, 1 à 7:00. Pilote la difficulté et l'horloge.</summary>
        public float ShiftProgress => Clamp01((JournalRound * RoundDuration + (RoundDuration - ShiftRemaining)) / (RoundsPerShift * RoundDuration));
        /// <summary>Secondes d'horloge écoulées depuis 6:55:00 (0 → 300 sur les 3 rounds).</summary>
        public float GameClock => ShiftProgress * 300f;
        public float BreakInterval => Lerp(BreakIntervalStart, BreakIntervalEnd, ShiftProgress);
        public float CascadeDelay => Lerp(CascadeDelayStart, CascadeDelayEnd, ShiftProgress);
        public float HeatPerFault => Lerp(HeatPerFaultStart, HeatPerFaultEnd, ShiftProgress);
        public static int Notch(float value) => 1 + (int)Math.Round(Clamp01(value) * 4, MidpointRounding.AwayFromZero);
        public static float NotchValue(int notch) => (notch - 1) * .25f;

        /// <summary>Plage de la vanne (0..1 = 0..20 bar) pour une zone : BASSE 3–7, MOYENNE 8–13, HAUTE 14–18 bar.</summary>
        public static float PressureMin(int zone) => zone == 0 ? .15f : zone == 2 ? .7f : .4f;
        public static float PressureMax(int zone) => zone == 0 ? .35f : zone == 2 ? .9f : .65f;
        public static float PressureCenter(int zone) => (PressureMin(zone) + PressureMax(zone)) * .5f;
        public static int PressureDirection(float value) => PressureDirection(value, 1);
        public static int PressureDirection(float value, int zone) => value < PressureMin(zone) ? 1 : value > PressureMax(zone) ? -1 : 0;
        public static bool PressureNormal(float value) => PressureDirection(value) == 0;
        public static bool PressureNormal(float value, int zone) => PressureDirection(value, zone) == 0;
        int PressureZone => Journal != null ? Journal.pressureZone : 1;

        public void StartJournal(JournalState normal, bool training)
        {
            if (normal == null) throw new ArgumentNullException(nameof(normal));
            Journal = normal;
            Training = training;
            Round = Score = Step = introduced = ActiveFaults = Repaired = 0;
            Chances = MaxChances;
            Won = Meltdown = ScramUsed = false;
            ScramProtection = Hold = 0;
            Core = PeakCore = 0;
            JournalRound = 0;
            IntermissionRemaining = 0;
            rng = Deterministic ? new Random(1234) : new Random();
            if (training)
            {
                // Tutoriel : les six commandes sont déréglées, sans chrono, à remettre une par une.
                SetReference(normal);
                ShiftRemaining = RoundDuration;
                for (int i = 0; i < JournalInterventions; i++) Scramble((JournalControl)i, false);
                Phase = RepairPhase.Tutorial;
            }
            else BeginRound(normal);
        }

        void SetReference(JournalState reference)
        {
            Journal = reference;
            Array.Clear(faulty, 0, faulty.Length);
            Array.Clear(faultAge, 0, faultAge.Length);
            Array.Clear(strayTime, 0, strayTime.Length);
            ActiveFaults = 0;
            for (int i = 0; i < normalFuses.Length; i++)
                normalFuses[i] = Array.IndexOf(JournalState.FuseColors, reference.fuseOrder[i]);
        }

        // Début d'un round : nouveaux réglages de référence, tous les outils dessus (gyrophares verts),
        // cœur à 500 °C, puis les pannes arrivent avec le temps.
        void BeginRound(JournalState reference)
        {
            SetReference(reference);
            for (int i = 0; i < JournalInterventions; i++) Restore((JournalControl)i);
            ShiftRemaining = RoundDuration;
            Core = 0;
            ScramProtection = 0;
            nextIncident = FirstIncidentDelay;
            Phase = RepairPhase.Active;
        }

        void EndRound()
        {
            if (JournalRound + 1 >= RoundsPerShift) { CompleteJournal(!Meltdown); return; }
            // Pause : tout se fige, la tablette annonce le round suivant.
            Array.Clear(faulty, 0, faulty.Length);
            ActiveFaults = 0;
            IntermissionRemaining = IntermissionDuration;
            Phase = RepairPhase.Briefing;
        }

        void Restore(JournalControl control)
        {
            switch (control)
            {
                case JournalControl.Pumps:
                    Array.Copy(Journal.pumpsUp, journalPumps, 3);
                    break;
                case JournalControl.Power: LeverValue = NotchValue(Journal.leverNotch); break;
                case JournalControl.Fuses: Array.Copy(normalFuses, journalFuses, 4); break;
                case JournalControl.Sensors:
                    for (int i = 0; i < 3; i++) journalGauges[i] = Journal.gaugeValues[i];
                    break;
                case JournalControl.Pressure:
                    ValveValue = PressureCenter(PressureZone);
                    SliderNotch = Journal.sliderNotch;
                    break;
                case JournalControl.Keys:
                    journalKeys[0] = journalKeys[1] = Journal.keysFlat;
                    break;
            }
        }

        int OtherNotch(int normal) => 1 + (normal - 1 + rng.Next(1, 5)) % 5;
        int OtherGauge(int normal) => (normal + JournalState.GaugeStep * rng.Next(1, 5)) % 100;

        /// <summary>
        /// Dérègle une commande. Tutoriel (<paramref name="incident"/> = false) : chaque élément est faux.
        /// Panne en partie : un dérèglement plus ciblé (une pompe, deux fusibles inversés, un ou deux cadrans…).
        /// </summary>
        void Scramble(JournalControl control, bool incident)
        {
            Restore(control);
            switch (control)
            {
                case JournalControl.Pumps:
                    int mask = incident ? 1 << rng.Next(3) | (rng.Next(3) == 0 ? 1 << rng.Next(3) : 0) : rng.Next(1, 8);
                    for (int i = 0; i < 3; i++) if ((mask & 1 << i) != 0) journalPumps[i] = !journalPumps[i];
                    break;
                case JournalControl.Power: LeverValue = NotchValue(OtherNotch(Journal.leverNotch)); break;
                case JournalControl.Fuses:
                    if (incident)
                    {
                        // Deux fusibles inversés.
                        int a = rng.Next(4), b = (a + rng.Next(1, 4)) % 4;
                        (journalFuses[a], journalFuses[b]) = (journalFuses[b], journalFuses[a]);
                        break;
                    }
                    // Dérangement : aucun fusible dans son emplacement (0/4).
                    do
                    {
                        for (int i = 3; i > 0; i--)
                        {
                            int j = rng.Next(i + 1);
                            (journalFuses[i], journalFuses[j]) = (journalFuses[j], journalFuses[i]);
                        }
                    } while (AnyFuseInPlace());
                    break;
                case JournalControl.Sensors:
                    if (incident)
                    {
                        int first = rng.Next(3);
                        journalGauges[first] = OtherGauge(Journal.gaugeValues[first]);
                        if (rng.Next(2) == 0) { int second = (first + rng.Next(1, 3)) % 3; journalGauges[second] = OtherGauge(Journal.gaugeValues[second]); }
                    }
                    else for (int i = 0; i < 3; i++) journalGauges[i] = OtherGauge(Journal.gaugeValues[i]);
                    break;
                case JournalControl.Pressure:
                {
                    int wrongZone = (PressureZone + rng.Next(1, 3)) % 3;
                    ValveValue = PressureCenter(wrongZone) + (float)(rng.NextDouble() - .5) * .08f;
                    if (!incident) SliderNotch = 1 + rng.Next(5);
                    break;
                }
                case JournalControl.Keys: journalKeys[0] = journalKeys[1] = !Journal.keysFlat; break;
            }
            MarkFaulty(control);
        }

        void MarkFaulty(JournalControl control)
        {
            int i = (int)control;
            if (faulty[i]) return;
            faulty[i] = true;
            faultAge[i] = 0;
            strayTime[i] = 0;
            introduced++;
            ActiveFaults++;
        }

        bool AnyFuseInPlace()
        {
            for (int i = 0; i < 4; i++) if (journalFuses[i] == normalFuses[i]) return true;
            return false;
        }

        /// <summary>L'outil est-il dans son réglage de référence ?</summary>
        public bool Matches(JournalControl control)
        {
            if (Journal == null) return true;
            switch (control)
            {
                case JournalControl.Pumps:
                    return journalPumps[0] == Journal.pumpsUp[0] &&
                        journalPumps[1] == Journal.pumpsUp[1] && journalPumps[2] == Journal.pumpsUp[2];
                case JournalControl.Power: return LeverNotch == Journal.leverNotch;
                case JournalControl.Fuses: return !AnyFuseMisplaced();
                case JournalControl.Sensors:
                    return journalGauges[0] == Journal.gaugeValues[0] && journalGauges[1] == Journal.gaugeValues[1] && journalGauges[2] == Journal.gaugeValues[2];
                case JournalControl.Pressure: return PressureNormal(ValveValue, PressureZone);
                case JournalControl.Keys: return journalKeys[0] == Journal.keysFlat && journalKeys[1] == Journal.keysFlat;
                default: return false;
            }
        }

        bool AnyFuseMisplaced()
        {
            for (int i = 0; i < 4; i++) if (journalFuses[i] != normalFuses[i]) return true;
            return false;
        }

        static bool IsIncidentControl(JournalControl control) => control != JournalControl.Keys;

        void Changed(JournalControl control, bool correctBefore, bool correctAfter)
        {
            // En partie, les clés n'ont pas de gyrophare : elles ne comptent pas.
            if (!Training && !IsIncidentControl(control)) return;
            if (correctBefore && !correctAfter && !Training && !HasFault(control)) Heat(.035f);
            if (!HasFault(control) || !Matches(control) || !Running) return;
            int i = (int)control;
            faulty[i] = false;
            faultAge[i] = strayTime[i] = 0;
            ActiveFaults--;
            Repaired++;
            Score++;
            Round++;
            if (Training)
            {
                if (Round == JournalInterventions) CompleteJournal(true);
                return;
            }
            Core = Math.Max(0, Core - .04f);
        }

        // Partie : tout est normal au départ, puis les outils se dérèglent au hasard (de plus en plus
        // souvent vers la fin). Tant qu'un outil est déréglé, le cœur chauffe ; tout conforme, il refroidit.
        void TickJournal(float dt)
        {
            if (!Running || Training) return;
            if (Phase == RepairPhase.Briefing)
            {
                IntermissionRemaining = Math.Max(0, IntermissionRemaining - dt);
                if (IntermissionRemaining > 0) return;
                JournalRound++;
                BeginRound(JournalState.Random(rng, Journal));
                return;
            }
            ShiftRemaining = Math.Max(0, ShiftRemaining - dt);
            if (ShiftRemaining <= 0) { EndRound(); return; }
            if (ScramProtection > 0) ScramProtection = Math.Max(0, ScramProtection - dt);

            nextIncident -= dt;
            if (nextIncident <= 0)
            {
                BreakRandomControl();
                // Loi exponentielle autour du délai moyen, jamais moins de MinBreakInterval.
                nextIncident = Math.Max(MinBreakInterval, -BreakInterval * (float)Math.Log(1 - rng.NextDouble()));
            }

            foreach (var control in IncidentControls)
            {
                int i = (int)control;
                if (faulty[i])
                {
                    faultAge[i] += dt;
                    // Cascade : un outil oublié trop longtemps dérègle son voisin, puis son compteur repart.
                    if (faultAge[i] >= CascadeDelay)
                    {
                        faultAge[i] = 0;
                        int next = CascadeLinks[i];
                        if (next >= 0 && !faulty[next]) Scramble((JournalControl)next, true);
                    }
                }
                else if (!Matches(control))
                {
                    // Outil dérangé à la main (ou repassé hors zone) : signalé après un court délai.
                    strayTime[i] += dt;
                    if (strayTime[i] >= StrayGrace) MarkFaulty(control);
                }
                else strayTime[i] = 0;
            }

            if (ActiveFaults > 0) { if (ScramProtection <= 0) Heat(dt * HeatPerFault * ActiveFaults); }
            else Core = Math.Max(0, Core - dt * CoolingRate);
        }

        /// <summary>Dérègle un outil encore conforme, tiré au hasard. Renvoie false si tout est déjà en panne.</summary>
        public bool BreakRandomControl()
        {
            if (!JournalMode || !Running) return false;
            int candidates = 0;
            foreach (var c in IncidentControls) if (!faulty[(int)c]) candidates++;
            if (candidates == 0) return false;
            int pick = rng.Next(candidates);
            foreach (var c in IncidentControls)
            {
                if (faulty[(int)c]) continue;
                if (pick-- == 0) { Scramble(c, true); return true; }
            }
            return false;
        }

        /// <summary>Pour les tests : dérègle cet outil tout de suite.</summary>
        public void BreakControl(JournalControl control)
        {
            if (JournalMode && Running && !faulty[(int)control]) Scramble(control, true);
        }

        void CompleteJournal(bool won) { Won = won; Phase = RepairPhase.Complete; }

        bool CanAdjust(JournalControl control) => Playable && (!Training || HasFault(control));

        void SetJournalLever(float value)
        {
            int old = LeverNotch;
            int next = Notch(value);
            if (!CanAdjust(JournalControl.Power) || old == next) return;
            LeverValue = NotchValue(next);
            Changed(JournalControl.Power, old == Journal.leverNotch, next == Journal.leverNotch);
        }

        void SetJournalValve(float value)
        {
            if (!CanAdjust(JournalControl.Pressure)) return;
            bool before = PressureNormal(ValveValue, PressureZone);
            ValveValue = Clamp01(value);
            Changed(JournalControl.Pressure, before, PressureNormal(ValveValue, PressureZone));
        }

        public void SetSlider(float value)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Pressure) || float.IsNaN(value)) return;
            // Le curseur de débit reste manipulable mais ne fait plus partie de la consigne.
            SliderNotch = Notch(value);
        }

        void ToggleJournalPump(int index)
        {
            if (!CanAdjust(JournalControl.Pumps) || index < 0 || index >= journalPumps.Length) return;
            bool correct = Matches(JournalControl.Pumps);
            journalPumps[index] = !journalPumps[index];
            Changed(JournalControl.Pumps, correct, Matches(JournalControl.Pumps));
        }

        void CycleJournalGauge(int index)
        {
            if (!CanAdjust(JournalControl.Sensors) || index < 0 || index >= 3) return;
            bool before = Matches(JournalControl.Sensors);
            journalGauges[index] = (journalGauges[index] + JournalState.GaugeStep) % 100;
            Changed(JournalControl.Sensors, before, Matches(JournalControl.Sensors));
        }

        public void ToggleJournalKey(int index)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Keys) || index < 0 || index >= 2) return;
            bool correct = Matches(JournalControl.Keys);
            journalKeys[index] = !journalKeys[index];
            Changed(JournalControl.Keys, correct, Matches(JournalControl.Keys));
        }

        public bool MoveJournalFuse(int color, int slot)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Fuses) || slot < 0 || slot >= 4) return false;
            int from = Array.IndexOf(journalFuses, color);
            if (from < 0 || from == slot) return false;
            bool before = !AnyFuseMisplaced();
            (journalFuses[from], journalFuses[slot]) = (journalFuses[slot], journalFuses[from]);
            Changed(JournalControl.Fuses, before, !AnyFuseMisplaced());
            return true;
        }
    }
}
