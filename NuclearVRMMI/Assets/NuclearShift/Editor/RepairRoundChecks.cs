using System;
using System.Collections.Generic;
using System.Linq;
namespace NuclearShift.Editor
{
    public static class RepairRoundChecks
    {
        static int assertions;
        static void Check(bool ok,string message){assertions++;if(!ok)throw new Exception(message);}
        static void Advance(RepairRound g,float seconds){for(int i=0;i<(int)Math.Ceiling(seconds*20);i++)g.Tick(.05f);}
        static void UntilPlayable(RepairRound g){for(int i=0;i<400&&!g.Playable&&g.Running;i++)g.Tick(.05f);}
        static void Solve(RepairRound g)
        {
            switch(g.Task)
            {case RepairTask.Lever:for(int i=0;i<(g.HoldTarget+.4f)*20&&g.Phase!=RepairPhase.Success;i++){g.SetLever(.52f);g.Tick(.05f);}break;
             case RepairTask.Procedure:if(g.BackupProcedure){g.PressSwitch(1);g.PressSwitch(2);g.PressSwitch(0);}else{g.PressSwitch(0);g.PressSwitch(2);g.PressSwitch(1);}break;
             case RepairTask.Fuse:g.InsertFuse(g.FuseColor);break;
             case RepairTask.Sensors:g.SelectSensor(g.FaultySensor);break;
             case RepairTask.Valve:for(int i=0;i<(g.HoldTarget+.4f)*20&&g.Phase!=RepairPhase.Success;i++){g.SetValve(.52f);g.Tick(.05f);}break;}
        }
        public static string Run()
        {
            assertions=0;var g=new RepairRound{Deterministic=true};Check(g.Phase==RepairPhase.Ready,"Initial ready state");
            g.Start(false);Check(g.Core>0&&g.Core<.3f,"Shift starts with a warm but safe core");
            Advance(g,1.7f);Check(g.Playable&&g.Task==RepairTask.Lever,"First fault becomes playable after a short alert");
            Advance(g,5);Check(g.Score==0,"Lever must require actual manipulation");
            g.SetLever(.99f);Advance(g,3.2f);Check(g.Score==0,"Outside green never solves lever");
            g.SetLever(.52f);Advance(g,1.5f);g.SetLever(.95f);Advance(g,1.5f);Check(g.Hold<.1,"Leaving green removes hold progress");
            float hot=g.Core;Check(hot>.15f,"An open fault heats the core");Solve(g);Check(g.Score==1&&g.Core<hot,"Lever repair cools the core");
            UntilPlayable(g);Check(g.Task==RepairTask.Procedure&&g.Playable,"Next fault follows quickly");
            g.PressSwitch(1);Check(g.Step==0,"Wrong first switch resets");g.PressSwitch(0);g.PressSwitch(1);Check(g.Step==0,"Wrong second switch resets");Solve(g);Check(g.Score==2,"Correct procedure solved");
            UntilPlayable(g);g.InsertFuse((g.FuseColor+1)%4);Check(g.Score==2,"Wrong fuse rejected");Solve(g);Check(g.Score==3,"Correct fuse solved");
            UntilPlayable(g);g.SelectSensor((g.FaultySensor+1)%3);Check(g.Score==3,"Wrong sensor rejected");Solve(g);Check(g.Score==4,"Faulty sensor solved");
            UntilPlayable(g);Advance(g,4);Check(g.Score==4,"Valve never solves itself");Solve(g);Check(g.Score==5,"Valve solved");
            UntilPlayable(g);Check(g.Deadline<24*.7f,"Deadlines shrink as the night goes on");
            // Difficulty curve: deadlines, alert time and hold time all tighten with progression.
            Check(Math.Abs(g.Intensity-5/14f)<.01f&&g.HoldTarget<3,"Hold target shortens with intensity");
            // Ignoring faults melts the core long before dawn.
            g.Start(false);float before=g.Core;UntilPlayable(g);Advance(g,25);Check(g.Core>=before+.3f,"A missed fault makes the core surge");
            Advance(g,200);Check(g.Phase==RepairPhase.Complete&&g.Meltdown&&!g.Won&&g.Core>=1,"Ignored faults end in meltdown");Check(g.Feedback.Contains("FUSION"),"Meltdown is announced");
            g.Tick(.05f);Check(g.Phase==RepairPhase.Complete,"Meltdown is final until replay");
            // Repairing everything quickly reaches dawn.
            g.Start(false);int guard=0;while(g.Running&&guard++<20000){if(g.Playable)Solve(g);else g.Tick(.05f);}
            Check(g.Phase==RepairPhase.Complete&&g.Won&&!g.Meltdown&&g.Feedback.Contains("AUBE"),"Surviving until dawn wins");Check(g.Score>15,"Faults keep coming all night");
            // Random order: every task appears in each cycle, never twice in a row.
            var r=new RepairRound();r.Start(false);var tasks=new List<RepairTask>();guard=0;while(tasks.Count<15&&guard++<20000){UntilPlayable(r);tasks.Add(r.Task);Solve(r);}
            Check(tasks.Take(5).Distinct().Count()==5,"First five faults cover every station");Check(tasks.Zip(tasks.Skip(1),(a,b)=>a!=b).All(x=>x),"Same station never twice in a row");
            // SCRAM: once per shift, cools hard and briefly stops heating.
            g.Start(false);UntilPlayable(g);Advance(g,25);float core=g.Core;Check(g.EmergencyScram()&&g.Core<=core-.39f&&g.ScramUsed,"Two keys insert the control rods");core=g.Core;Advance(g,3);Check(g.Core<=core,"SCRAM briefly stops heating");Check(!g.EmergencyScram(),"SCRAM works only once per shift");
            // Tutorial.
            g.Start(true);Advance(g,3.2f);Advance(g,500);Check(g.Playable&&g.Core==0&&g.Remaining>900,"Tutorial has no timeout and no heat");Check(!g.EmergencyScram(),"No SCRAM in tutorial");
            for(int i=0;i<5;i++){Solve(g);UntilPlayable(g);}Check(g.Phase==RepairPhase.Complete&&g.Won&&g.Score==5,"Five tutorial tasks complete");
            g.Start(false);float rem=g.Remaining;g.Tick(float.NaN);g.Tick(-1);g.Tick(float.PositiveInfinity);Check(g.Remaining==rem&&g.ShiftRemaining==RepairRound.ShiftDuration,"Invalid dt ignored");
            var mapped=new RepairRound{BackupProcedure=true,UsesSegmentGauge=true};mapped.Start(true);UntilPlayable(mapped);Solve(mapped);UntilPlayable(mapped);Check(!mapped.IsPumpOn(0)&&!mapped.IsPumpOn(1)&&!mapped.IsPumpOn(2),"All pumps trip for the fault");
            mapped.PressSwitch(3);Check(mapped.Step==0,"Old backup control is ignored");
            mapped.PressSwitch(1);Check(mapped.Step==1&&mapped.IsPumpOn(1),"P2 starts first");
            mapped.PressSwitch(0);Check(mapped.Step==0&&!mapped.IsPumpOn(1),"Wrong pump trips the pumps again");
            Solve(mapped);Check(mapped.Score==2&&mapped.IsPumpOn(0)&&mapped.IsPumpOn(1)&&mapped.IsPumpOn(2),"P2, P3 and P1 complete the repair");
            UntilPlayable(mapped);Solve(mapped);UntilPlayable(mapped);Solve(mapped);UntilPlayable(mapped);for(int i=0;i<400;i++){mapped.DriftValve(.001f);mapped.Tick(.05f);}Check(mapped.Score==4,"Pressure drift cannot solve valve without player movement");
            return assertions+" assertions passed: five tasks, wrong inputs, hold/reset, core heating and cooling, difficulty curve, meltdown, dawn victory, random order, SCRAM, tutorial, mapped pump procedure, passive drift.";
        }
    }
}
