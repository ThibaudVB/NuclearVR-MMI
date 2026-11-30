using TMPro;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>
    /// Runs the shift (RepairRound) and drives the shared displays: wall clock 6:55 -> 7:00, one temperature,
    /// gauges, pump handles. No lamp ever says which instrument is broken: the player compares with the tablet.
    /// </summary>
    public sealed class RepairGameController : MonoBehaviour
    {
        public RepairRound Round {get;private set;} = new RepairRound();
        public TMP_Text objective,clock,summary,binder,localHint;
        [Tooltip("One position per instrument (Lever, Pumps, Fuse, Sensors, Valve): kept dark, used to place sounds.")]
        public Renderer[] stationLamps;
        public Transform[] needles;
        public TMP_Text[] gaugeReadouts;
        public Transform[] switchHandles;
        public Renderer socketRim;
        public RepairFuse[] fuses;
        public AudioSource alarm,pump,ambience,shutdown;
        public GameObject sparks,leak,scorch;
        MaterialPropertyBlock block;
        public static readonly Color[] FuseColors={new Color(.85f,.08f,.055f),new Color(.05f,.25f,.85f),new Color(.06f,.65f,.2f),new Color(.98f,.74f,.035f)};
        static readonly string[] FuseNames={"ROUGE","BLEU","VERT","JAUNE"};
        static readonly string[] SensorNames={"T1","T2","SECOURS"};
        RepairPhase lastPhase;
        public int DesktopFuse {get;private set;}=-1;
        public bool Execute(PlantAction action)
        {
            if(action!=PlantAction.BeginShift&&action!=PlantAction.BeginTutorial)return false;
            if(Round.Phase!=RepairPhase.Ready&&Round.Phase!=RepairPhase.Complete&&!(Round.Training&&action==PlantAction.BeginShift))return false;
            DesktopFuse=-1;foreach(var f in fuses)if(f!=null)f.ResetToTray();
            Round.Start(action==PlantAction.BeginTutorial); PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Start,transform); Refresh(); return true;
        }
        void Awake(){Round.InstrumentFixed+=OnInstrumentFixed;}
        void OnDestroy(){Round.InstrumentFixed-=OnInstrumentFixed;}
        void Start(){Refresh();}
        void Update(){Round.Tick(Time.deltaTime);Refresh();}
        // Small confirmation when an instrument is back in its good state; nothing stays lit.
        void OnInstrumentFixed(int instrument){PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Confirm,StationPoint(instrument),.7f);}
        public Transform StationPoint(int instrument)=>stationLamps!=null&&instrument<stationLamps.Length&&stationLamps[instrument]!=null?stationLamps[instrument].transform:transform;
        public void PickFuse(int color){DesktopFuse=color;}
        public void InsertDesktopFuse(){if(DesktopFuse<0)return;Round.PlaceFuse(DesktopFuse);DesktopFuse=-1;}
        public static Color TemperatureColor(float t)=>t<RepairRound.WarningTemperature?new Color(.45f,1,.6f):t<RepairRound.CriticalTemperature?new Color(1,.68f,.15f):new Color(1,.2f,.12f);
        public void Refresh()
        {
            var r=Round;bool running=r.Running;
            if(objective!=null)objective.text=r.Phase==RepairPhase.Ready?"PRÊT  /  TUTORIEL":r.Feedback;
            if(clock!=null)
            {
                clock.text=r.Phase==RepairPhase.Ready?"CENTRALE":r.Training?"TUTORIEL":r.Meltdown?"EXPLOSION  "+r.ClockText:r.ClockText;
                bool hurry=running&&!r.Training&&RepairRound.ShiftDuration-r.Elapsed<30;
                clock.color=r.Meltdown?new Color(1,.25f,.15f):hurry?new Color(1,.8f,.35f):new Color(.52f,1,.68f);
            }
            if(summary!=null)
            {
                // One temperature, the simulation's, everywhere. Never how many instruments are broken.
                summary.text=r.Phase==RepairPhase.Ready?"RÉACTEUR STABLE":$"{r.Temperature:0} °C{(r.ScramUsed||r.Training?"":"     •     SCRAM : 2 CLÉS")}";
                summary.color=r.Phase==RepairPhase.Ready?new Color(1,.65f,.19f):TemperatureColor(r.Temperature);
            }
            if(localHint!=null)localHint.text=running?"Comparer avec la tablette."+(DesktopFuse>=0?"\nEN MAIN : "+FuseNames[DesktopFuse]:""):"PRÊT  /  TUTORIEL";
            if(binder!=null)binder.text=running?"TABLETTE\n\nLe bon état de chaque\ninstrument est sur la tablette.\n\nTant que ce n'est pas bon,\nça chauffe.":"PRÊT  /  TUTORIEL";
            // Station lamps no longer point at the broken instrument.
            if(stationLamps!=null)foreach(var lamp in stationLamps)Tint(lamp,new Color(.06f,.18f,.13f));
            float heat=Mathf.InverseLerp(RepairRound.NominalTemperature,RepairRound.MeltdownTemperature,r.Temperature);
            for(int i=0;i<needles.Length;i++)
            {
                float value=i==0?r.LeverValue:i==4?r.ValveValue:heat;
                if(needles[i]!=null)needles[i].localRotation=Quaternion.Euler(0,Mathf.Lerp(-120,120,value),0);
                if(i>=gaugeReadouts.Length||gaugeReadouts[i]==null)continue;
                if(i>=1&&i<=3)
                {
                    // Sensor references are an exclusive choice: the lit one is shown bright on its dial.
                    bool lit=r.SensorRef==i-1;
                    gaugeReadouts[i].text=SensorNames[i-1];
                    gaugeReadouts[i].color=lit?new Color(1,.72f,.22f):new Color(.35f,.38f,.36f);
                    continue;
                }
                gaugeReadouts[i].text=i==0?$"{value*100:0} %":$"{value*20:0.0} bar";
            }
            for(int i=0;i<switchHandles.Length;i++)if(switchHandles[i]!=null&&i<r.PumpOn.Length)switchHandles[i].localRotation=Quaternion.Euler(r.PumpOn[i]?-35:35,0,0);
            if(socketRim!=null)Tint(socketRim,new Color(.2f,.24f,.22f));
            // Station effects kept for the first headset tests (design doc): cut them if they make the tablet useless.
            if(sparks!=null)sparks.SetActive(running&&r.IsBroken((int)RepairTask.Fuse));
            if(leak!=null)leak.SetActive(running&&r.IsBroken((int)RepairTask.Valve));
            if(scorch!=null)scorch.SetActive(r.Temperature>=RepairRound.WarningTemperature||r.Meltdown);
            if(pump!=null){pump.volume=running?Mathf.Lerp(.06f,.16f,heat):.02f;pump.pitch=running?Mathf.Lerp(1,1.25f,heat):1;}
            if(lastPhase!=r.Phase)
            {
                if(r.Phase==RepairPhase.Complete&&r.Won&&!r.Meltdown)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Complete,transform);
                if(r.Phase==RepairPhase.Complete&&r.Meltdown)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Failure,transform);
                lastPhase=r.Phase;
            }
        }
        void Tint(Renderer r,Color color){if(r==null)return;if(block==null)block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetColor("_BaseColor",color);block.SetColor("_EmissionColor",color*.45f);r.SetPropertyBlock(block);}
    }
}
