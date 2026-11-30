using System;

namespace NuclearShift
{
    public enum JournalControl { Pumps, Power, Fuses, Sensors, Pressure, Keys }

    public sealed partial class RepairRound
    {
        public const int JournalInterventions = 6;
        public const int MaxChances = 3;
        readonly float[] faultTime = new float[JournalInterventions];
        readonly bool[] journalPumps = new bool[3];
        readonly int[] journalFuses = new int[4], normalFuses = new int[4];
        readonly int[] journalGauges = new int[3];
        readonly bool[] journalKeys = new bool[2];
        static readonly string[] JournalColors = { "rouge", "bleu", "vert", "jaune" };
        int introduced;
        public JournalState Journal { get; private set; }
        public bool JournalMode => Journal != null;
        public int Chances { get; private set; } = MaxChances;
        public int ActiveFaults { get; private set; }
        public int IntroducedFaults => introduced;
        public int SliderNotch { get; private set; }
        public int LeverNotch => Notch(LeverValue);
        public int FuseAt(int slot) => journalFuses[slot];
        public int TargetFuseAt(int slot) => normalFuses[slot];
        public int GaugeAt(int index) => journalGauges[index];
        public bool KeyFlat(int index) => journalKeys[index];
        public bool HasFault(JournalControl control) => faultTime[(int)control] > 0;
        public static int Notch(float value) => 1 + (int)Math.Round(Clamp01(value) * 4, MidpointRounding.AwayFromZero);
        public static float NotchValue(int notch) => (notch - 1) * .25f;
        public static int PressureDirection(float value) => value < .4f ? 1 : value > .65f ? -1 : 0;
        public static bool PressureNormal(float value) => PressureDirection(value) == 0;

        public void StartJournal(JournalState normal, bool training)
        {
            if (normal == null) throw new ArgumentNullException(nameof(normal));
            Journal = normal;
            Training = training;
            Round = Score = Step = introduced = ActiveFaults = 0;
            Chances = MaxChances;
            Won = Meltdown = ScramUsed = false;
            ScramProtection = Hold = 0;
            Core = PeakCore = training ? 0 : .15f;
            ShiftRemaining = ShiftDuration;
            rng = Deterministic ? new Random(1234) : new Random();
            Array.Clear(faultTime, 0, faultTime.Length);
            for (int i = 0; i < normalFuses.Length; i++)
                normalFuses[i] = Array.IndexOf(JournalColors, normal.fuseOrder[i]);
            // Début de partie : les six commandes sont toutes déréglées au hasard, aucune consigne
            // du journal n'est entamée (tous les compteurs partent de 0).
            for (int i = 0; i < JournalInterventions; i++) Scramble((JournalControl)i);
            Phase = training ? RepairPhase.Tutorial : RepairPhase.Active;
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
                    for (int i = 0; i < 3; i++) journalGauges[i] = Journal.gaugeValue;
                    break;
                case JournalControl.Pressure:
                    ValveValue = .5f;
                    SliderNotch = Journal.sliderNotch;
                    break;
                case JournalControl.Keys:
                    journalKeys[0] = journalKeys[1] = Journal.keysFlat;
                    break;
            }
        }

        int OtherNotch(int normal) => 1 + (normal - 1 + rng.Next(1, 5)) % 5;

        /// <summary>Dérègle entièrement une commande : chaque élément compté par le journal est faux.</summary>
        void Scramble(JournalControl control)
        {
            Restore(control);
            switch (control)
            {
                case JournalControl.Pumps:
                    // Une à trois pompes inversées ; seules celles-ci sont listées (0/1 chacune).
                    int mask = rng.Next(1, 8);
                    for (int i = 0; i < 3; i++) if ((mask & 1 << i) != 0) journalPumps[i] = !journalPumps[i];
                    break;
                case JournalControl.Power: LeverValue = NotchValue(OtherNotch(Journal.leverNotch)); break;
                case JournalControl.Fuses:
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
                    for (int i = 0; i < 3; i++) journalGauges[i] = (Journal.gaugeValue + 20 * rng.Next(1, 5)) % 100;
                    break;
                case JournalControl.Pressure:
                    ValveValue = rng.Next(2) == 0 ? .2f : .85f;
                    SliderNotch = 1 + rng.Next(5);
                    break;
                case JournalControl.Keys: journalKeys[0] = journalKeys[1] = !Journal.keysFlat; break;
            }
            faultTime[(int)control] = float.PositiveInfinity;
            introduced++;
            ActiveFaults++;
        }

        bool AnyFuseInPlace()
        {
            for (int i = 0; i < 4; i++) if (journalFuses[i] == normalFuses[i]) return true;
            return false;
        }

        bool Matches(JournalControl control)
        {
            switch (control)
            {
                case JournalControl.Pumps:
                    return journalPumps[0] == Journal.pumpsUp[0] &&
                        journalPumps[1] == Journal.pumpsUp[1] && journalPumps[2] == Journal.pumpsUp[2];
                case JournalControl.Power: return LeverNotch == Journal.leverNotch;
                case JournalControl.Fuses: return !AnyFuseMisplaced();
                case JournalControl.Sensors:
                    return journalGauges[0] == Journal.gaugeValue && journalGauges[1] == Journal.gaugeValue && journalGauges[2] == Journal.gaugeValue;
                case JournalControl.Pressure: return PressureNormal(ValveValue);
                case JournalControl.Keys: return journalKeys[0] == Journal.keysFlat && journalKeys[1] == Journal.keysFlat;
                default: return false;
            }
        }

        bool AnyFuseMisplaced()
        {
            for (int i = 0; i < 4; i++) if (journalFuses[i] != normalFuses[i]) return true;
            return false;
        }

        void Changed(JournalControl control, bool correctBefore, bool correctAfter)
        {
            if (correctBefore && !correctAfter && !Training) Heat(.035f);
            if (!HasFault(control) || !Matches(control) || !Running) return;
            faultTime[(int)control] = 0;
            ActiveFaults--;
            Score++;
            Round++;
            Core = Math.Max(0, Core - .12f);
            if (Round == JournalInterventions) CompleteJournal(true);
        }

        // Toutes les pannes sont ouvertes dès le départ : la pression vient de l'aube (5 min)
        // et du cœur qui chauffe tant qu'il reste des commandes déréglées.
        void TickJournal(float dt)
        {
            if (!Running || Training) return;
            ShiftRemaining = Math.Max(0, ShiftRemaining - dt);
            if (ShiftRemaining <= 0) { CompleteJournal(Round == JournalInterventions); return; }
            if (ActiveFaults > 0) Heat(dt * .0006f * ActiveFaults);
            else Core = Math.Max(0, Core - dt * .006f);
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
            bool before = PressureNormal(ValveValue);
            ValveValue = Clamp01(value);
            Changed(JournalControl.Pressure, before, PressureNormal(ValveValue));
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
            bool correct = journalPumps[index] == Journal.pumpsUp[index];
            journalPumps[index] = !journalPumps[index];
            Changed(JournalControl.Pumps, correct, !correct);
        }

        void CycleJournalGauge(int index)
        {
            if (!CanAdjust(JournalControl.Sensors) || index < 0 || index >= 3) return;
            bool before = journalGauges[index] == Journal.gaugeValue;
            journalGauges[index] = (journalGauges[index] + 20) % 100;
            Changed(JournalControl.Sensors, before, journalGauges[index] == Journal.gaugeValue);
        }

        public void ToggleJournalKey(int index)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Keys) || index < 0 || index >= 2) return;
            bool correct = journalKeys[index] == Journal.keysFlat;
            journalKeys[index] = !journalKeys[index];
            Changed(JournalControl.Keys, correct, !correct);
        }

        public bool MoveJournalFuse(int color, int slot)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Fuses) || slot < 0 || slot >= 4) return false;
            int from = Array.IndexOf(journalFuses, color);
            if (from < 0 || from == slot) return false;
            bool disturbedCorrectSlot = journalFuses[from] == normalFuses[from] || journalFuses[slot] == normalFuses[slot];
            (journalFuses[from], journalFuses[slot]) = (journalFuses[slot], journalFuses[from]);
            Changed(JournalControl.Fuses, disturbedCorrectSlot, false);
            return true;
        }
    }
}
