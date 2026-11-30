using System;
namespace NuclearShift
{
    public enum RepairTask { Lever, Procedure, Fuse, Sensors, Valve }
    public enum RepairPhase { Ready, Briefing, Active, Success, Failed, Complete, Tutorial }
    /// <summary>
    /// Night shift until dawn. Faults arrive faster and faster in random order; every second a fault stays
    /// open heats the core, an ignored fault makes it surge. Core at 100 % = meltdown (the station explodes).
    /// The number of repairs is never announced: only the core temperature and the time to dawn are shown.
    /// </summary>
    public sealed partial class RepairRound
    {
        public const float ShiftDuration=300;
        public const int TutorialTasks=5;
        public RepairPhase Phase {get;private set;}
        public RepairTask Task {get;private set;}
        /// <summary>Faults handled so far (internal: drives difficulty, never displayed during play).</summary>
        public int Round {get;private set;}
        public int Score {get;private set;}
        public int Step {get;private set;}
        public float Remaining {get;private set;}
        public float Deadline {get;private set;}
        public float Hold {get;private set;}
        public float ShiftRemaining {get;private set;}=ShiftDuration;
        public bool Won {get;private set;}
        public bool Meltdown {get;private set;}
        /// <summary>Core heat, 0 = cold, 1 = meltdown.</summary>
        public float Core {get;private set;}
        public float PeakCore {get;private set;}
        public bool ScramUsed {get;private set;}
        public float ScramProtection {get;private set;}
        public float LeverValue {get;private set;}=.5f;
        public float ValveValue {get;private set;}=.5f;
        public int FuseColor {get;private set;}
        public int FaultySensor {get;private set;}
        public bool Training {get;private set;}
        public bool BackupProcedure {get;set;}
        public bool UsesSegmentGauge {get;set;}
        /// <summary>Fixed task order and colours, for automated checks.</summary>
        public bool Deterministic {get;set;}
        public string Feedback {get;private set;}="Choisir PRÊT ou TUTORIEL.";
        /// <summary>Temps écoulé ; en partie tablette, secondes d'horloge depuis 6:55 sur les 3 rounds.</summary>
        public float Elapsed=>JournalMode?GameClock:ShiftDuration-ShiftRemaining;
        /// <summary>Difficulty 0..1, reached after about fourteen faults.</summary>
        public float Intensity=>Training?0:JournalMode?ShiftProgress:Math.Min(1f,Round/14f);
        public float HoldTarget=>Task==RepairTask.Lever?(Training?3f:Lerp(3f,1.8f,Intensity)):Task==RepairTask.Valve?(Training?2.5f:Lerp(2.5f,1.5f,Intensity)):0;
        public bool Playable=>Phase==RepairPhase.Active||Phase==RepairPhase.Tutorial;
        public bool Running=>Phase!=RepairPhase.Ready&&Phase!=RepairPhase.Complete;
        float transition,leverClock;
        bool valveMoved;
        float valveTravel;
        Random rng=new Random();
        int bagIndex=5;
        readonly RepairTask[] bag={RepairTask.Lever,RepairTask.Procedure,RepairTask.Fuse,RepairTask.Sensors,RepairTask.Valve};
        static float Lerp(float a,float b,float t)=>a+(b-a)*Math.Max(0,Math.Min(1,t));

        public void Start(bool training)
        {
            Journal=null;
            Training=training;Round=Score=Step=0;Hold=0;Won=Meltdown=ScramUsed=false;ScramProtection=0;ShiftRemaining=ShiftDuration;
            Core=PeakCore=training?0:.15f;rng=Deterministic?new Random(1234):new Random();bagIndex=5;
            Task=NextTask();Brief();
        }
        RepairTask NextTask()
        {
            if(Training||Deterministic)return (RepairTask)(Round%5);
            if(bagIndex>=bag.Length)
            {
                var last=Round>0?Task:(RepairTask)(-1);
                for(int i=bag.Length-1;i>0;i--){int j=rng.Next(i+1);var t=bag[i];bag[i]=bag[j];bag[j]=t;}
                if(bag[0]==last){var t=bag[0];bag[0]=bag[bag.Length-1];bag[bag.Length-1]=t;}
                bagIndex=0;
            }
            return bag[bagIndex++];
        }
        void Brief()
        {
            Step=0;Hold=0;valveMoved=false;valveTravel=0;
            FuseColor=Deterministic||Training?Round%4:rng.Next(4);
            FaultySensor=Deterministic||Training?Round%3:rng.Next(3);
            if(Task==RepairTask.Lever)LeverValue=Deterministic||Training||rng.Next(2)==0?.15f:.9f;
            if(Task==RepairTask.Valve)ValveValue=.15f;
            // 24 s at first, 8.5 % less per fault, never below 9 s.
            Deadline=Remaining=Training?999:Math.Max(9f,24f*(float)Math.Pow(.915,Round));
            Phase=RepairPhase.Briefing;transition=Training?2.5f:Lerp(1.6f,.6f,Intensity);
            Feedback="ALERTE — "+Instruction;
        }
        public void Tick(float dt)
        {
            if(dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            dt=Math.Min(dt,.1f);
            if (JournalMode) { TickJournal(dt); return; }
            if(!Running)return;
            if(!Training)
            {
                ShiftRemaining=Math.Max(0,ShiftRemaining-dt);
                if(ShiftRemaining<=0){Phase=RepairPhase.Complete;Won=true;Feedback="L'AUBE SE LÈVE — la centrale a tenu toute la nuit. PRÊT pour rejouer.";return;}
                if(ScramProtection>0)ScramProtection=Math.Max(0,ScramProtection-dt);
                // An open fault heats the core; between faults it slowly cools.
                if(Phase==RepairPhase.Active&&ScramProtection<=0)Heat(dt*Lerp(.009f,.019f,Intensity));
                else Core=Math.Max(0,Core-dt*.006f);
                if(Meltdown)return;
            }
            if(Phase==RepairPhase.Briefing||Phase==RepairPhase.Success||Phase==RepairPhase.Failed)
            {
                transition-=dt;if(transition>0)return;
                if(Phase==RepairPhase.Briefing){Phase=Training?RepairPhase.Tutorial:RepairPhase.Active;Feedback=Instruction;return;}
                if(Training&&Round>=TutorialTasks){Phase=RepairPhase.Complete;Won=true;Feedback="TUTORIEL TERMINÉ — PRÊT pour jouer.";return;}
                Task=NextTask();Brief();return;
            }
            if(!Playable)return;
            if(!Training)
            {
                Remaining-=dt;
                if(Remaining<=0)
                {
                    Remaining=0;Round++;Phase=RepairPhase.Failed;transition=Lerp(1.6f,.6f,Intensity);
                    Feedback="PANNE NON TRAITÉE — le cœur s'emballe !";
                    Heat(.20f+.08f*Intensity);return;
                }
            }
            if(Task==RepairTask.Lever)
            {
                // Late in the night the power lever creeps on its own: it has to be held, not just set.
                leverClock+=dt;if(!Training&&Intensity>.2f)LeverValue=Clamp01(LeverValue+(float)Math.Sin(leverClock*1.9)*.10f*Intensity*dt);
                if(LeverValue>=.45f&&LeverValue<=.6f)Hold+=dt;else Hold=Math.Max(0,Hold-dt*2);if(Hold>=HoldTarget)Win();
            }
            if(Task==RepairTask.Valve){if(valveMoved&&ValveValue>=.4f&&ValveValue<=.65f)Hold+=dt;else Hold=Math.Max(0,Hold-dt);if(Hold>=HoldTarget)Win();}
        }
        void Heat(float amount)
        {
            if(Training||Meltdown)return;
            Core=Math.Min(1,Core+amount);PeakCore=Math.Max(PeakCore,Core);
            if(Core>=1){Meltdown=true;Won=false;Phase=RepairPhase.Complete;Feedback="FUSION DU CŒUR — la centrale a explosé. PRÊT pour rejouer.";}
        }
        /// <summary>Test : porte immédiatement le cœur à 800 °C (fusion).</summary>
        public void ForceMeltdown(){if(Phase!=RepairPhase.Ready&&Phase!=RepairPhase.Complete&&!Training)Heat(1);}
        static float Clamp01(float v)=>Math.Max(0,Math.Min(1,v));
        public void SetLever(float value){if(float.IsNaN(value))return;if(JournalMode){SetJournalLever(value);return;}if(Playable&&Task==RepairTask.Lever)LeverValue=Clamp01(value);}
        public void SetValve(float value){if(float.IsNaN(value))return;if(JournalMode){SetJournalValve(value);return;}if(!Playable||Task!=RepairTask.Valve)return;
            // Cumulate travel: a slow hand or keyboard turn moves less than 1 % per frame but must still count.
            valveTravel+=Math.Abs(value-ValveValue);valveMoved|=valveTravel>.01f;ValveValue=Clamp01(value);}
        public void DriftValve(float delta){if(Playable&&Task==RepairTask.Valve&&!float.IsNaN(delta))ValveValue=Clamp01(ValveValue+delta);}
        static readonly int[] PumpOrder = { 1, 2, 0 };
        static readonly int[] LegacySwitchOrder = { 0, 2, 1 };

        public bool IsPumpOn(int index)
        {
            if (JournalMode) return journalPumps[index];
            if (Task != RepairTask.Procedure || (!Playable && Phase != RepairPhase.Briefing && Phase != RepairPhase.Success))
                return true;

            int position = Array.IndexOf(PumpOrder, index);
            return position >= 0 && position < Step;
        }

        public void PressSwitch(int index)
        {
            if (JournalMode) { ToggleJournalPump(index); return; }
            if (!Playable || Task != RepairTask.Procedure || index < 0 || index >= PumpOrder.Length)
                return;

            var order = BackupProcedure ? PumpOrder : LegacySwitchOrder;
            if (index != order[Step])
            {
                Step = 0;
                Feedback = BackupProcedure
                    ? "Ordre incorrect. Relever les leviers : P2, P3, P1."
                    : "Ordre incorrect. Reprendre : VANNE A, POMPE 2, POMPE 1.";
                return;
            }

            Step++;
            Feedback = $"ÉTAPE {Step} / {order.Length} VALIDÉE";
            if (Step == order.Length)
                Win();
        }
        /// <summary>Two keys: SCRAM. Inserts the control rods once per shift: big cooling, short heat immunity.</summary>
        public bool EmergencyScram()
        {
            if(!Running||Training)return false;
            if(ScramUsed){Feedback="SCRAM DÉJÀ UTILISÉ — plus de barres de contrôle disponibles.";return false;}
            ScramUsed=true;Core=Math.Max(0,Core-.4f);ScramProtection=8;Feedback="SCRAM ! Barres de contrôle insérées — le cœur refroidit.";return true;
        }
        public void InsertFuse(int color){if(!Playable||Task!=RepairTask.Fuse)return;if(color==FuseColor)Win();else Feedback="Mauvaise couleur : chercher "+ColorName+".";}
        public void SelectSensor(int index){if(JournalMode){CycleJournalGauge(index);return;}if(!Playable||Task!=RepairTask.Sensors)return;if(index==FaultySensor)Win();else Feedback="Comparer les trois valeurs. Deux sont identiques : la troisième est fausse.";}
        public string ColorName=>new[]{"ROUGE","BLEU","VERT","JAUNE"}[FuseColor];
        public string Instruction=>Task==RepairTask.Lever?(UsesSegmentGauge?"PUISSANCE : ramener le levier entre 45 et 60 % et le tenir.":"PUISSANCE : garder l'aiguille dans le vert."):Task==RepairTask.Procedure?(BackupProcedure?"POMPES : relever les leviers dans l’ordre indiqué dans le classeur.":"PROCÉDURE : VANNE A > POMPE 2 > POMPE 1."):Task==RepairTask.Fuse?"FUSIBLE : prendre le "+ColorName+" et le placer dans le logement éclairé.":Task==RepairTask.Sensors?"CAPTEUR : comparer T1, T2 et SECOURS. Appuyer sur celui qui est différent.":"VANNE : tourner la roue, puis garder la pression dans le vert.";
        void Win()
        {
            Score++;Round++;Phase=RepairPhase.Success;
            if(!Training)Core=Math.Max(0,Core-.12f);
            transition=Training?4:Lerp(2.5f,.5f,Intensity);
            Feedback=Training?"RÉPARATION VALIDÉE ! Exercice suivant dans 4 s.":"RÉPARATION VALIDÉE — restez prêt.";
        }
    }
}
