using System;
namespace NuclearShift
{
    /// <summary>The five instruments of the work plan (order kept: scene buttons store it as an int).</summary>
    public enum RepairTask { Lever, Procedure, Fuse, Sensors, Valve }
    public enum RepairPhase { Ready, Active, Tutorial, Complete }

    /// <summary>
    /// Shift from 6:55 to 7:00. Each instrument has a good state (drawn at random each game, shown on the tablet).
    /// While at least one instrument is not in its good state the reactor heats up; it only cools when all five are good.
    /// Instruments break on their own, more often near 7:00, and one left broken too long breaks its neighbour.
    /// 7:00 before 800 °C = victory, 800 °C before 7:00 = explosion.
    /// See "Nuclear Shift — Boucle de jeu &amp; équilibrage" (MVP 1).
    /// </summary>
    public sealed class RepairRound
    {
        // ---- Balancing (values from the design document) ----
        public const float ShiftDuration = 300;          // 6:55:00 -> 7:00:00
        public const int StartHour = 6, StartMinute = 55;
        public const float StartTemperature = 600;
        public const int StartBroken = 3;
        public const float MeltdownTemperature = 800;
        public const float NominalTemperature = 500;     // floor
        public const float HeatPerBrokenStart = .2f;     // °C/s per broken instrument at 6:55
        public const float HeatPerBrokenEnd = .6f;       // ... at 7:00
        public const float CoolingRate = 3.5f;           // °C/s when everything is good
        public const float BreakIntervalStart = 30;      // mean seconds between two breakdowns at 6:55
        public const float BreakIntervalEnd = 18;        // ... at 7:00
        public const float CascadeDelayStart = 45;       // a broken instrument breaks its neighbour after this long
        public const float CascadeDelayEnd = 40;
        public const float ScramCooling = 60;
        public const float ScramFreeze = 8;
        public const float WarningTemperature = 700;     // heartbeat
        public const float CriticalTemperature = 750;    // siren, red lights
        /// <summary>Who breaks whom: Power -> Pumps -> Valve -> Power, Fuse <-> Sensors.</summary>
        public static readonly int[] CascadeLinks = { (int)RepairTask.Procedure, (int)RepairTask.Valve, (int)RepairTask.Sensors, (int)RepairTask.Fuse, (int)RepairTask.Lever };

        // ---- Instrument states ----
        public const int Instruments = 5, States = 3;
        public static readonly float[] LeverStates = { .25f, .5f, .75f };   // BAS · MILIEU · HAUT
        public const float LeverTolerance = .08f;
        public static readonly float[] ValveStates = { .25f, .5f, .75f };   // 5 · 10 · 15 bar (valve value x 20)
        public const float ValveTolerance = .075f;                          // ±1.5 bar
        public static readonly string[] InstrumentNames = { "PUISSANCE", "POMPES", "FUSIBLE", "CAPTEURS", "VANNE" };
        public static readonly string[][] StateNames =
        {
            new[] { "BAS 25 %", "MILIEU 50 %", "HAUT 75 %" },
            new[] { "P1 COUPÉE", "P2 COUPÉE", "P3 COUPÉE" },
            new[] { "ROUGE", "BLEU", "VERT" },
            new[] { "RÉFÉRENCE T1", "RÉFÉRENCE T2", "RÉFÉRENCE SECOURS" },
            new[] { "BASSE 5 bar", "MOYENNE 10 bar", "HAUTE 15 bar" },
        };

        public RepairPhase Phase { get; private set; }
        public bool Training { get; private set; }
        public bool Won { get; private set; }
        public bool Meltdown { get; private set; }
        public float Elapsed { get; private set; }
        public float Temperature { get; private set; } = NominalTemperature;
        public float PeakTemperature { get; private set; }
        public bool ScramUsed { get; private set; }
        public float ScramProtection { get; private set; }
        public string Feedback { get; private set; } = "Choisir PRÊT ou TUTORIEL.";
        /// <summary>Fixed seed for automated checks (null = random game).</summary>
        public int? Seed { get; set; }

        /// <summary>Good state of each instrument for this game (0, 1 or 2). Never changes during a game.</summary>
        public readonly int[] GoodState = new int[Instruments];
        /// <summary>Current state of each instrument (0, 1, 2, or -1 when it is in none of them).</summary>
        public readonly int[] CurrentState = new int[Instruments];
        /// <summary>Elapsed time when each instrument last became broken (or last broke its neighbour); -1 when good.</summary>
        public readonly float[] BrokenSince = new float[Instruments];

        // Raw instrument values, written by the instruments and by breakdowns.
        public float LeverValue { get; private set; } = .5f;
        public float ValveValue { get; private set; } = .5f;
        public readonly bool[] PumpOn = { true, true, true };
        /// <summary>Fuse colour in the socket (0 red, 1 blue, 2 green, 3 yellow), -1 = empty.</summary>
        public int FuseInSocket { get; private set; } = -1;
        /// <summary>Lit sensor reference: 0 T1, 1 T2, 2 SECOURS.</summary>
        public int SensorRef { get; private set; }
        /// <summary>Incremented when the game itself moves the fuse (start, breakdown): the socket then follows.</summary>
        public int FuseVersion { get; private set; }
        public bool LeverHeld { get; set; }
        public bool ValveHeld { get; set; }

        /// <summary>Raised when an instrument goes back to its good state (index = RepairTask).</summary>
        public event Action<int> InstrumentFixed;
        /// <summary>Raised when an instrument breaks (on its own, by cascade, or at start).</summary>
        public event Action<int> InstrumentBroken;

        /// <summary>Incremented at every start: lets displays know the tablet changed.</summary>
        public int GameNumber { get; private set; }
        public int Repairs { get; private set; }
        public int Cascades { get; private set; }
        public float Progress => Math.Min(1, Elapsed / ShiftDuration);
        public bool Running => Phase == RepairPhase.Active || Phase == RepairPhase.Tutorial;
        public bool Playable => Running;
        public bool IsBroken(int i) => CurrentState[i] != GoodState[i];
        public int BrokenCount { get { int n = 0; for (int i = 0; i < Instruments; i++) if (IsBroken(i)) n++; return n; } }
        public float HeatPerBroken => Lerp(HeatPerBrokenStart, HeatPerBrokenEnd, Progress);
        public float BreakInterval => Lerp(BreakIntervalStart, BreakIntervalEnd, Progress);
        public float CascadeDelay => Lerp(CascadeDelayStart, CascadeDelayEnd, Progress);
        public string ClockText => Clock(Elapsed);
        public string GoodStateName(int i) => StateNames[i][GoodState[i]];

        Random rng = new Random();
        float nextBreak, driftClock;

        static float Lerp(float a, float b, float t) => a + (b - a) * Math.Max(0, Math.Min(1, t));
        static float Clamp01(float v) => Math.Max(0, Math.Min(1, v));
        /// <summary>Wall clock from 6:55:00, e.g. "06:58:12".</summary>
        public static string Clock(float elapsed)
        {
            int s = StartHour * 3600 + StartMinute * 60 + (int)Math.Floor(Math.Max(0, elapsed));
            return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }
        /// <summary>Short form for sentences, e.g. "6h59:12".</summary>
        public static string ClockShort(float elapsed)
        {
            int s = StartHour * 3600 + StartMinute * 60 + (int)Math.Floor(Math.Max(0, elapsed));
            return $"{s / 3600}h{s / 60 % 60:00}:{s % 60:00}";
        }

        public void Start(bool training)
        {
            rng = Seed.HasValue ? new Random(Seed.Value) : new Random();
            GameNumber++;
            Training = training; Won = Meltdown = ScramUsed = false; ScramProtection = 0;
            Elapsed = 0; Temperature = PeakTemperature = StartTemperature; Repairs = Cascades = 0; driftClock = 0;
            for (int i = 0; i < Instruments; i++) GoodState[i] = rng.Next(States);
            // Everything starts good, then three instruments (at random) are knocked out of their state.
            LeverValue = LeverStates[GoodState[0]];
            SetPumpsToState(GoodState[1]);
            FuseInSocket = GoodState[2];
            SensorRef = GoodState[3];
            ValveValue = ValveStates[GoodState[4]];
            for (int i = 0; i < Instruments; i++) { CurrentState[i] = GoodState[i]; BrokenSince[i] = -1; }
            FuseVersion++;
            Phase = training ? RepairPhase.Tutorial : RepairPhase.Active;
            var order = new[] { 0, 1, 2, 3, 4 };
            for (int i = order.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            for (int i = 0; i < StartBroken; i++) Break(order[i]);
            nextBreak = NextBreakDelay();
            Feedback = training
                ? "TUTORIEL : faire défiler la tablette et remettre chaque instrument dans son bon état."
                : "Comparer chaque instrument avec la tablette. Tant que ce n'est pas bon, ça chauffe.";
        }

        float NextBreakDelay()
        {
            // Exponential law around the mean interval.
            double u = rng.NextDouble();
            return (float)(-Math.Log(1 - u * .999) * BreakInterval);
        }

        public void Tick(float dt)
        {
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt) || !Running) return;
            dt = Math.Min(dt, .1f);
            if (Training)
            {
                // No heat, no clock, no new breakdowns: the tutorial ends when all five are good.
                UpdateStates();
                if (BrokenCount == 0) { Phase = RepairPhase.Complete; Won = true; Feedback = "TUTORIEL TERMINÉ — PRÊT pour jouer."; }
                return;
            }
            Elapsed += dt;
            if (Elapsed >= ShiftDuration) { Elapsed = ShiftDuration; Phase = RepairPhase.Complete; Won = true; Feedback = "7h00 — la relève arrive, la centrale a tenu."; return; }
            Drift(dt);
            UpdateStates();
            // Temperature: depends only on how many instruments are broken right now.
            if (ScramProtection > 0) ScramProtection = Math.Max(0, ScramProtection - dt);
            int n = BrokenCount;
            if (n > 0) { if (ScramProtection <= 0) Temperature += n * HeatPerBroken * dt; }
            else Temperature = Math.Max(NominalTemperature, Temperature - CoolingRate * dt);
            PeakTemperature = Math.Max(PeakTemperature, Temperature);
            if (Temperature >= MeltdownTemperature)
            {
                Temperature = MeltdownTemperature; Meltdown = true; Won = false; Phase = RepairPhase.Complete;
                Feedback = "La centrale a explosé à " + ClockShort(Elapsed) + ". PRÊT pour rejouer."; return;
            }
            // Random breakdowns, more frequent near 7:00.
            nextBreak -= dt;
            if (nextBreak <= 0) { BreakRandomGood(); nextBreak = NextBreakDelay(); }
            // Cascade: an instrument left broken too long breaks its neighbour, then its counter restarts.
            for (int i = 0; i < Instruments; i++)
            {
                if (!IsBroken(i) || Elapsed - BrokenSince[i] < CascadeDelay) continue;
                BrokenSince[i] = Elapsed;
                int neighbour = CascadeLinks[i];
                if (!IsBroken(neighbour)) { Break(neighbour); Cascades++; }
            }
        }

        // Near 7:00 the lever and the valve creep while they are held.
        void Drift(float dt)
        {
            float k = Progress;
            if (k < .5f) return;
            driftClock += dt;
            float amount = (float)Math.Sin(driftClock * 1.9) * .12f * (k - .5f) * 2 * dt;
            if (LeverHeld) LeverValue = Clamp01(LeverValue + amount);
            if (ValveHeld) ValveValue = Clamp01(ValveValue - amount);
        }

        void BreakRandomGood()
        {
            int good = Instruments - BrokenCount;
            if (good == 0) return;
            int pick = rng.Next(good);
            for (int i = 0; i < Instruments; i++) if (!IsBroken(i) && pick-- == 0) { Break(i); return; }
        }

        /// <summary>Puts a good instrument into one of its two bad states (the fuse is ejected).</summary>
        void Break(int i)
        {
            int bad = (GoodState[i] + 1 + rng.Next(States - 1)) % States;
            switch ((RepairTask)i)
            {
                case RepairTask.Lever: LeverValue = LeverStates[bad]; break;
                case RepairTask.Procedure: SetPumpsToState(bad); break;
                case RepairTask.Fuse: FuseInSocket = -1; FuseVersion++; break;
                case RepairTask.Sensors: SensorRef = bad; break;
                case RepairTask.Valve: ValveValue = ValveStates[bad]; break;
            }
            UpdateStates();
        }

        void SetPumpsToState(int off) { for (int p = 0; p < PumpOn.Length; p++) PumpOn[p] = p != off; }

        int ReadState(int i)
        {
            switch ((RepairTask)i)
            {
                case RepairTask.Lever: return Zone(LeverValue, LeverStates, LeverTolerance);
                case RepairTask.Procedure:
                {
                    int off = -1, count = 0;
                    for (int p = 0; p < PumpOn.Length; p++) if (!PumpOn[p]) { off = p; count++; }
                    return count == 1 ? off : -1;
                }
                case RepairTask.Fuse: return FuseInSocket >= 0 && FuseInSocket < States ? FuseInSocket : -1;
                case RepairTask.Sensors: return SensorRef;
                default: return Zone(ValveValue, ValveStates, ValveTolerance);
            }
        }
        static int Zone(float value, float[] centers, float tolerance)
        {
            for (int s = 0; s < centers.Length; s++) if (Math.Abs(value - centers[s]) <= tolerance) return s;
            return -1;
        }

        /// <summary>Reads every instrument, tracks when it broke and reports repairs.</summary>
        public void UpdateStates()
        {
            for (int i = 0; i < Instruments; i++)
            {
                bool wasBroken = CurrentState[i] != GoodState[i];
                CurrentState[i] = ReadState(i);
                bool broken = IsBroken(i);
                if (broken && !wasBroken) { BrokenSince[i] = Elapsed; if (Running) InstrumentBroken?.Invoke(i); }
                else if (!broken && wasBroken) { BrokenSince[i] = -1; if (Running) { Repairs++; InstrumentFixed?.Invoke(i); } }
            }
        }

        // ---- Player input (the instruments call these) ----
        public void SetLever(float value) { if (float.IsNaN(value)) return; LeverValue = Clamp01(value); UpdateStates(); }
        public void SetValve(float value) { if (float.IsNaN(value)) return; ValveValue = Clamp01(value); UpdateStates(); }
        public void SetPump(int index, bool on) { if (index < 0 || index >= PumpOn.Length) return; PumpOn[index] = on; UpdateStates(); }
        public void TogglePump(int index) { if (index >= 0 && index < PumpOn.Length) SetPump(index, !PumpOn[index]); }
        /// <summary>The player put a fuse in the socket (any colour is accepted; only the tablet's is good).</summary>
        public void InsertFuse(int color) { FuseInSocket = color; UpdateStates(); }
        public void RemoveFuse() { FuseInSocket = -1; UpdateStates(); }
        /// <summary>Desktop fallback: places a fuse in the socket without a hand (the socket then snaps the real fuse in).</summary>
        public void PlaceFuse(int color) { FuseInSocket = color; FuseVersion++; UpdateStates(); }
        /// <summary>The three sensor buttons are an exclusive choice: the pressed one becomes the lit reference.</summary>
        public void SelectSensor(int index) { if (index < 0 || index >= States) return; SensorRef = index; UpdateStates(); }

        /// <summary>Two keys: SCRAM. Once per game: -60 °C and 8 s without heating.</summary>
        public bool EmergencyScram()
        {
            if (!Running || Training) return false;
            if (ScramUsed) { Feedback = "SCRAM DÉJÀ UTILISÉ — plus de barres de contrôle disponibles."; return false; }
            ScramUsed = true; Temperature = Math.Max(NominalTemperature, Temperature - ScramCooling); ScramProtection = ScramFreeze;
            Feedback = "SCRAM ! Barres de contrôle insérées — la température baisse."; return true;
        }

        /// <summary>Simulates the shift without input (automated checks).</summary>
        public void Advance(float seconds, float step = .05f) { for (float t = 0; t < seconds && Running; t += step) Tick(step); }
    }
}
