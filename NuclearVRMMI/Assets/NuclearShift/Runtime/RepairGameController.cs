using TMPro;
using UnityEngine;
namespace NuclearShift
{
    public sealed partial class RepairGameController : MonoBehaviour
    {
        public RepairRound Round {get;private set;} = new RepairRound();
        public TMP_Text objective,clock,summary,binder,localHint;
        public Renderer[] stationLamps;
        public Transform[] needles;
        public TMP_Text[] gaugeReadouts;
        public Transform[] switchHandles;
        public Renderer socketRim;
        public RepairFuse[] fuses;
        public AudioSource alarm,pump,ambience,shutdown;
        public GameObject sparks,leak,scorch;
        public bool backupProcedure,segmentPowerGauge;
        MaterialPropertyBlock block;
        PlantSoundscape soundscape;
        public static readonly Color[] FuseColors={new Color(.85f,.08f,.055f),new Color(.05f,.25f,.85f),new Color(.06f,.65f,.2f),new Color(.98f,.74f,.035f)};
        static readonly string[] FuseNames={"ROUGE","BLEU","VERT","JAUNE"};
        int lastRound=-1; RepairPhase lastPhase;
        public int DesktopFuse {get;private set;}=-1;
        public bool Execute(PlantAction action)
        {
            if(action!=PlantAction.BeginShift&&action!=PlantAction.BeginTutorial)return false;
            if(Round.Phase!=RepairPhase.Ready&&Round.Phase!=RepairPhase.Complete&&!(Round.Training&&action==PlantAction.BeginShift))return false;
            if (UsesJournal) BeginJournal(action == PlantAction.BeginTutorial);
            else Round.Start(action==PlantAction.BeginTutorial);
             PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Start,transform); Refresh(); return true;
        }
        void Awake(){soundscape=GetComponent<PlantSoundscape>();Configure();}
        public void Configure(){Round.BackupProcedure=backupProcedure;Round.UsesSegmentGauge=segmentPowerGauge;}
        void Start(){Configure();ConfigureJournal();Refresh();}
        void Update(){Round.Tick(Time.deltaTime);Refresh();}
        public void PickFuse(int color)
        {
            if (fuseRack != null && DesktopFuse >= 0 && color != DesktopFuse)
            {
                fuseRack.SwapDesktop(DesktopFuse, color);
                DesktopFuse = -1;
                return;
            }
            DesktopFuse = color;
        }
        public void InsertDesktopFuse(){if(DesktopFuse<0)return;Round.InsertFuse(DesktopFuse);if(Round.Phase==RepairPhase.Success)DesktopFuse=-1;}
        public static string Clock(float seconds){int s=Mathf.Max(0,Mathf.CeilToInt(seconds));return $"{s/60:00}:{s%60:00}";}
        public static Color CoreColor(float core)=>core<.5f?new Color(.45f,1,.6f):core<.75f?new Color(1,.68f,.15f):new Color(1,.2f,.12f);
        public void Refresh()
        {
            if (UsesJournal) { RefreshJournal(); return; }
            bool running=Round.Running;
            if(lastRound!=Round.Round){DesktopFuse=-1;foreach(var f in fuses)if(f!=null)f.ResetToTray();lastRound=Round.Round;}
            if(objective!=null) objective.text=Round.Phase==RepairPhase.Ready ? "PRÊT  /  TUTORIEL" : Round.Feedback;
            if(clock!=null)
            {
                clock.text=Round.Phase==RepairPhase.Ready?"CENTRALE":Round.Training?"TUTORIEL":Round.Phase==RepairPhase.Complete?(Round.Meltdown?"FUSION DU CŒUR":"AUBE"):
                    Round.Playable?$"AUBE DANS {Clock(Round.ShiftRemaining)}   |   PANNE {Mathf.CeilToInt(Round.Remaining):00} s":$"AUBE DANS {Clock(Round.ShiftRemaining)}";
                bool hurry=Round.Playable&&!Round.Training&&Round.Remaining<6;
                clock.color=hurry&&Mathf.Repeat(Time.time*4,1)<.5f?new Color(1,.25f,.15f):hurry?new Color(1,.6f,.3f):new Color(.52f,1,.68f);
            }
            if(summary!=null)
            {
                // Never announce how many faults are left or have been repaired: only the core matters.
                summary.text=Round.Training?"TUTORIEL  •  sans chronomètre":Round.Phase==RepairPhase.Ready?"CŒUR STABLE":
                    $"CŒUR {Round.Core*100:0} %{(Round.ScramUsed?"":"     •     SCRAM : 2 CLÉS")}";
                summary.color=Round.Training||Round.Phase==RepairPhase.Ready?new Color(1,.65f,.19f):CoreColor(Round.Core);
            }
            if(localHint!=null)localHint.text=Round.Playable?Round.Instruction+(Round.Task==RepairTask.Lever||Round.Task==RepairTask.Valve?$"\nMAINTIEN {Round.Hold:0.0} / {Round.HoldTarget:0.0} s":"")+(DesktopFuse>=0?"\nEN MAIN : "+FuseNames[DesktopFuse]:""):Round.Phase==RepairPhase.Briefing?"PANNE DÉTECTÉE — repérer la lampe orange.":"Attendre la consigne sur l'écran central.";
            if(binder!=null)binder.text=backupProcedure?$"PROCÉDURE POMPES\n\n{(Round.Step>0?"OK":"1")}  RELEVER P2\n\n{(Round.Step>1?"OK":"2")}  RELEVER P3\n\n{(Round.Step>2?"OK":"3")}  RELEVER P1":$"PROCÉDURE 02\n\n{(Round.Step>0?"✓":"1")}  VANNE A\n\n{(Round.Step>1?"✓":"2")}  POMPE 2\n\n{(Round.Step>2?"✓":"3")}  POMPE 1\n\nAppuyer dans cet ordre.";
            // The active station lamp blinks faster as its deadline approaches.
            float urgency=Round.Playable&&!Round.Training?1-Mathf.Clamp01(Round.Remaining/Mathf.Max(1,Round.Deadline)):0;
            float blink=Round.Playable&&urgency>.5f?(Mathf.Repeat(Time.time*Mathf.Lerp(2,9,urgency),1)<.5f?1:.25f):1;
            for(int i=0;i<stationLamps.Length;i++)Tint(stationLamps[i],running&&(int)Round.Task==i?Round.Phase==RepairPhase.Success?new Color(.1f,.8f,.2f):Round.Phase==RepairPhase.Failed?new Color(.9f,.025f,.01f):new Color(1,.48f,.02f)*(Round.Playable?blink:.7f):new Color(.06f,.18f,.13f));
            for(int i=0;i<needles.Length;i++)
            {
                bool sensorFault=running&&Round.Task==RepairTask.Sensors&&Round.Phase!=RepairPhase.Success&&i-1==Round.FaultySensor;
                float value=i==0?Round.LeverValue:i==4?Round.ValveValue:(sensorFault?.925f:.6f);
                if(needles[i]!=null)needles[i].localRotation=Quaternion.Euler(0,Mathf.Lerp(-120,120,value),0);
                if (i >= gaugeReadouts.Length || gaugeReadouts[i] == null) continue;
                int temperature = sensorFault ? 185 : 120;
                gaugeReadouts[i].text = i switch
                {
                    0 => $"{value * 100:0} %",
                    4 => $"{value * 20:0.0} bar",
                    >= 1 and <= 3 when segmentPowerGauge => ((char)('A' + i - 1)).ToString(),
                    _ => $"{temperature} °C"
                };
            }
            for(int i=0;i<switchHandles.Length;i++)if(switchHandles[i]!=null){int step=i==0?1:i==2?2:3;bool on=backupProcedure?Round.IsPumpOn(i):Round.Task==RepairTask.Procedure&&Round.Step>=step;switchHandles[i].localRotation=Quaternion.Euler(on?-35:35,0,0);}
            if(socketRim!=null)Tint(socketRim,Round.Task==RepairTask.Fuse&&running?FuseColors[Round.FuseColor]:new Color(.2f,.24f,.22f));
            if(sparks!=null)sparks.SetActive(running&&Round.Task==RepairTask.Fuse);
            if(leak!=null)leak.SetActive(running&&Round.Task==RepairTask.Valve);
            if(scorch!=null)scorch.SetActive(Round.Core>.6f||Round.Meltdown);
            if(pump!=null){pump.volume=running?Mathf.Lerp(.06f,.16f,Round.Core):.02f;pump.pitch=running?Mathf.Lerp(1,1.25f,Round.Core):1;}
            if(lastPhase!=Round.Phase){
                if(soundscape==null||!soundscape.isActiveAndEnabled)
                {
                    if(Round.Phase==RepairPhase.Success)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Confirm,transform);
                    if(Round.Phase==RepairPhase.Failed)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Failure,transform,.8f);
                    if(Round.Phase==RepairPhase.Briefing&&!Round.Training&&(Round.Task!=RepairTask.Fuse||alarm==null||alarm.clip==null))PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Fault,transform,.65f);
                }
                if(Round.Phase==RepairPhase.Complete&&Round.Won&&!Round.Meltdown)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Complete,transform);if(alarm!=null&&Round.Phase==RepairPhase.Briefing&&Round.Task==RepairTask.Fuse)alarm.Play();lastPhase=Round.Phase;}
        }
        void Tint(Renderer r,Color color){if(r==null)return;if(block==null)block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetColor("_BaseColor",color);block.SetColor("_EmissionColor",color*.45f);r.SetPropertyBlock(block);}
    }
}
