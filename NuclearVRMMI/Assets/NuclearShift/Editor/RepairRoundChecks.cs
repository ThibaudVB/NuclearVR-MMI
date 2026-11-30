using System;
using System.Linq;
namespace NuclearShift.Editor
{
    /// <summary>Rule checks for the MVP 1 loop (fixed seeds, no Unity scene needed).</summary>
    public static class RepairRoundChecks
    {
        static int assertions;
        static void Check(bool ok,string message){assertions++;if(!ok)throw new Exception(message);}
        const float Dt=.05f;

        /// <summary>Puts one instrument back in its good state, the way a player would.</summary>
        public static void Fix(RepairRound g,int i)
        {
            int good=g.GoodState[i];
            switch((RepairTask)i)
            {
                case RepairTask.Lever:g.SetLever(RepairRound.LeverStates[good]);break;
                case RepairTask.Procedure:for(int p=0;p<3;p++)g.SetPump(p,p!=good);break;
                case RepairTask.Fuse:g.InsertFuse(good);break;
                case RepairTask.Sensors:g.SelectSensor(good);break;
                case RepairTask.Valve:g.SetValve(RepairRound.ValveStates[good]);break;
            }
        }
        static void FixAll(RepairRound g){for(int i=0;i<RepairRound.Instruments;i++)Fix(g,i);}
        static RepairRound Game(int seed){var g=new RepairRound{Seed=seed};g.Start(false);return g;}
        static int[] Tablet(int seed)=>(int[])Game(seed).GoodState.Clone();

        public static string Run()
        {
            assertions=0;
            // Start: 6:55, 600 °C, three instruments broken, good states drawn among three.
            var g=Game(1);
            Check(g.Phase==RepairPhase.Active&&g.ClockText=="06:55:00","Shift starts at 6:55:00");
            Check(Math.Abs(g.Temperature-RepairRound.StartTemperature)<.01f,"Start at 600 °C");
            Check(g.BrokenCount==RepairRound.StartBroken,"Three instruments broken at start");
            Check(g.GoodState.All(s=>s>=0&&s<RepairRound.States),"Good states are 0, 1 or 2");

            // Doing nothing explodes before 6h59 (design: around 6h57:25).
            for(int seed=1;seed<=20;seed++)
            {
                var idle=Game(seed);idle.Advance(RepairRound.ShiftDuration+1,Dt);
                Check(idle.Meltdown&&!idle.Won&&idle.Elapsed<240,$"Doing nothing explodes before 6h59 (seed {seed}, {RepairRound.ClockShort(idle.Elapsed)})");
                Check(idle.Feedback.Contains("explosé"),"Meltdown message gives the time");
            }

            // Heat rule: n broken instruments heat n x (0.2 -> 0.6) °C/s; all good cools 3.5 °C/s down to 500 °C.
            g=Game(2);float t0=g.Temperature;int n=g.BrokenCount;g.Tick(1f*.1f);
            Check(Math.Abs(g.Temperature-t0-n*g.HeatPerBroken*.1f)<.05f,"Heat = broken count x heat per instrument");
            FixAll(g);Check(g.BrokenCount==0,"Putting every instrument in its tablet state repairs it");
            float before=g.Temperature;g.Tick(.1f);if(g.BrokenCount==0)Check(Math.Abs(before-g.Temperature-.35f)<.01f,"All good cools 3.5 °C/s");

            // Never below the 500 °C normal regime, and a player who fixes everything at once wins at 7:00.
            for(int seed=1;seed<=10;seed++)
            {
                var p=Game(seed);float lowest=float.MaxValue;
                while(p.Running){FixAll(p);p.Tick(Dt);lowest=Math.Min(lowest,p.Temperature);}
                Check(lowest>=RepairRound.NominalTemperature-.001f,$"Never below 500 °C (seed {seed})");
                Check(p.Won&&!p.Meltdown&&p.ClockText=="07:00:00","Reaching 7:00 below 800 °C wins");
            }

            // Repairing every instrument within 10 s of its breakdown wins.
            for(int seed=1;seed<=10;seed++)
            {
                var p=Game(seed);
                while(p.Running){for(int i=0;i<RepairRound.Instruments;i++)if(p.IsBroken(i)&&p.Elapsed-p.BrokenSince[i]>=10)Fix(p,i);p.Tick(Dt);}
                Check(p.Won&&!p.Meltdown,$"Fixing each instrument within 10 s wins (seed {seed}, peak {p.PeakTemperature:0} °C)");
            }

            // Two seeds give two different tablets (243 combinations).
            Check(!Tablet(1).SequenceEqual(Tablet(2)),"Two seeds give two different tablets");
            Check(Enumerable.Range(1,30).Select(s=>string.Join("",Tablet(s))).Distinct().Count()>20,"Tablets vary from game to game");

            // Cascade: an instrument forgotten 45 s (-> 40 s) breaks its neighbour.
            {
                var c=Game(3);int forgotten=Enumerable.Range(0,5).First(c.IsBroken);int neighbour=RepairRound.CascadeLinks[forgotten];
                float firstCascade=-1;
                while(c.Running&&c.Elapsed<60)
                {
                    for(int i=0;i<RepairRound.Instruments;i++)if(i!=forgotten&&(i!=neighbour||firstCascade<0))Fix(c,i);
                    int cascades=c.Cascades;c.Tick(Dt);
                    if(c.Cascades>cascades&&firstCascade<0)firstCascade=c.Elapsed;
                }
                Check(firstCascade>=RepairRound.CascadeDelayEnd&&firstCascade<=RepairRound.CascadeDelayStart+.2f,$"Cascade after 40-45 s of neglect (got {firstCascade:0.0} s)");
                Check(c.IsBroken(neighbour),"The cascade breaks the linked neighbour");
            }

            // Instruments: wrong fuse colour or yellow = broken; sensors are an exclusive choice; pumps need exactly one off.
            g=Game(4);FixAll(g);
            g.InsertFuse(3);Check(g.IsBroken((int)RepairTask.Fuse),"Yellow fuse is never good");
            g.InsertFuse((g.GoodState[2]+1)%3);Check(g.IsBroken((int)RepairTask.Fuse),"Wrong fuse colour is broken");
            g.RemoveFuse();Check(g.CurrentState[2]==-1,"Empty socket is broken");Fix(g,2);
            g.SelectSensor((g.GoodState[3]+1)%3);Check(g.IsBroken(3)&&g.SensorRef!=g.GoodState[3],"Pressing another reference changes the lit one");Fix(g,3);
            g.SetPump(0,false);g.SetPump(1,false);g.SetPump(2,false);Check(g.CurrentState[1]==-1,"All pumps off is no valid state");Fix(g,1);
            g.SetLever(RepairRound.LeverStates[g.GoodState[0]]+.12f);Check(g.IsBroken(0),"Lever outside its ±8 % zone is broken");Fix(g,0);
            Check(g.BrokenCount==0,"Everything back to good");

            // SCRAM: -60 °C and 8 s without heating, once per game.
            g=Game(5);g.Advance(20,Dt);float hot=g.Temperature;
            Check(g.EmergencyScram()&&g.ScramUsed&&Math.Abs(g.Temperature-(hot-RepairRound.ScramCooling))<.01f,"SCRAM: -60 °C");
            float frozen=g.Temperature;g.Advance(7.5f,Dt);
            Check(g.Temperature<=frozen+.01f,"SCRAM: 8 s without heating");
            Check(!g.EmergencyScram(),"SCRAM only once per game");

            // Tutorial: no heat and no clock; ends when everything is good.
            g=new RepairRound{Seed=6};g.Start(true);g.Advance(60,Dt);
            Check(g.Phase==RepairPhase.Tutorial&&Math.Abs(g.Temperature-RepairRound.StartTemperature)<.01f&&g.Elapsed==0,"Tutorial: no heat, no clock");
            Check(!g.EmergencyScram(),"No SCRAM in tutorial");
            FixAll(g);g.Tick(Dt);Check(g.Phase==RepairPhase.Complete&&g.Won,"Tutorial ends when all five are good");

            // Robustness.
            g=Game(7);float temperature=g.Temperature;g.Tick(float.NaN);g.Tick(-1);g.Tick(float.PositiveInfinity);
            Check(g.Temperature==temperature&&g.Elapsed==0,"Invalid dt ignored");

            return assertions+" assertions passed: start state, idle meltdown before 6h59, heat/cool rule, 500 °C floor, 10 s repairs win, random tablets, cascade, instrument states, SCRAM, tutorial.";
        }
    }
}
