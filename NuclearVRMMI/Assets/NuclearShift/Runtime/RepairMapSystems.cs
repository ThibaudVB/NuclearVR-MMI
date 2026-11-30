using TMPro;
using UnityEngine;
namespace NuclearShift
{
    public sealed class RepairMapSystems : MonoBehaviour
    {
        public RepairGameController game;
        public TMP_Text tension,temperature,flow,systemStatus;
        public Renderer[] powerSegments,pressureSegments,screenSegments,pumpLamps,towerLamps;
        public Light[] roomLights,alarmLights;
        public Light dayNightSun;
        public Light[] towerFloodlights;
        public Renderer skyPanel;
        public AudioSource phoneRing;
        public Renderer phoneLamp;
        public Transform[] keys;
        float cooling=.65f;
        public float Cooling => game != null && game.Round.JournalMode ? RepairRound.NotchValue(game.Round.SliderNotch) : cooling;
        public bool[] KeyTurned {get;private set;}=new bool[2];
        /// <summary>Set by PlantMeltdown while it drives the lights itself.</summary>
        public bool LightingOverride {get;set;}
        float heat=284,age;
        int lastRound=-1;RepairPhase lastPhase;
        MaterialPropertyBlock block;
        public void SetCooling(float v){if(game!=null&&game.Round.JournalMode)game.Round.SetSlider(v);else cooling=Mathf.Clamp01(v);}
        public void AnswerPhone(){if(phoneRing!=null)phoneRing.Stop();}
        public void TurnKey(int index)
        {if(game!=null&&game.Round.JournalMode){game.Round.ToggleJournalKey(index);Refresh();return;}if(game==null||index<0||index>1||game.Round.Phase==RepairPhase.Ready||game.Round.Phase==RepairPhase.Complete)return;if(game.Round.ScramUsed){game.Round.EmergencyScram();return;}KeyTurned[index]=!KeyTurned[index];if(KeyTurned[0]&&KeyTurned[1]&&game.Round.EmergencyScram()&&game.shutdown!=null)game.shutdown.Play();Refresh();}
        void Update()
        {
            if(game==null)return;
            var r=game.Round;
            if(!r.JournalMode&&r.Playable&&r.Task==RepairTask.Valve)r.DriftValve(Time.deltaTime*(.009f+(1-Cooling)*.012f));
            // Partie tablette : même température que la tablette et l'horloge (500 → 800 °C).
            heat=r.JournalMode||game.UsesTablet?RepairTablet.CoreCelsius(r):Mathf.MoveTowards(heat,Mathf.Lerp(285,1150,r.Core)+r.LeverValue*40-Cooling*30,Time.deltaTime*(r.Meltdown?400:60));
            if(lastRound!=r.Round||lastPhase!=r.Phase)
            {
                if(r.Phase==RepairPhase.Briefing){if(r.Round==0){KeyTurned[0]=KeyTurned[1]=false;cooling=.65f;}if(phoneRing!=null){if(r.Task==RepairTask.Sensors)phoneRing.Play();else phoneRing.Stop();}}
                if(r.Phase==RepairPhase.Complete)AnswerPhone();lastRound=r.Round;lastPhase=r.Phase;
            }
            age+=Time.deltaTime;Refresh();
        }
        public void Refresh()
        {
            if(game==null)return;
            var r=game.Round;bool active=r.Phase!=RepairPhase.Ready&&r.Phase!=RepairPhase.Complete;
            bool electricFault=!r.JournalMode&&active&&r.Task==RepairTask.Fuse&&r.Phase!=RepairPhase.Success;
            // Partie tablette : ce sont les gyrophares des outils qui signalent les pannes ; la salle
            // ne passe au rouge que lorsque le cœur devient critique.
            bool critical=active&&!r.Training&&(r.JournalMode?r.Core>.72f:(r.Phase==RepairPhase.Failed||r.Core>.72f||r.Playable&&r.Remaining<5))||r.Meltdown;
            if(tension!=null)tension.text=electricFault?"0 kV":"400 kV";
            if(temperature!=null)temperature.SetText("{0:0} °C",heat);
            if(flow!=null){if(r.JournalMode)flow.SetText("CRAN {0}  •  {1:0.0} m³/s",r.SliderNotch,Cooling*30);else flow.SetText("{0:0.0} m³/s",Cooling*30);}
            if(systemStatus!=null && game.UsesJournal)systemStatus.SetText("");
            else if(systemStatus!=null)systemStatus.text=$"DÉBIT {Cooling*100:0} %  •  ORANGE = POSTE À RÉPARER\nCLÉS : {(KeyTurned[0]?"1 ON":"1 OFF")} / {(KeyTurned[1]?"2 ON":"2 OFF")}  •  {(r.ScramUsed?"SCRAM UTILISÉ":"2 CLÉS = SCRAM (une fois)")}";
            // Partie tablette : pas de zone verte sur les jauges, la bonne valeur est sur la tablette.
            if(r.JournalMode){Segments(powerSegments,r.LeverValue,-1,-1);Segments(pressureSegments,r.ValveValue,-1,-1);}
            else{Segments(powerSegments,r.LeverValue,.45f,.60f);Segments(pressureSegments,r.ValveValue,.4f,.65f);}

            for(int s=0;s<5;s++)for(int k=0;k<10;k++){int index=s*10+k;if(index<screenSegments.Length)Tint(screenSegments[index],k<Mathf.CeilToInt((s==0?(electricFault?0:1):s==1?r.ValveValue:s==2?r.LeverValue:s==3?r.Core:Cooling)*10)?new Color(.15f,.85f,.35f):new Color(.035f,.07f,.055f));}
            for(int i=0;i<pumpLamps.Length;i++)Tint(pumpLamps[i],!r.IsPumpOn(i)?(r.JournalMode?new Color(.025f,.11f,.05f):new Color(1,.48f,.04f)):new Color(.1f,.7f,.25f));
            for(int i=0;i<keys.Length;i++)if(keys[i]!=null)keys[i].localRotation=Quaternion.Euler(0,(r.JournalMode?r.KeyFlat(i):KeyTurned[i])?90:0,0);
            if(!LightingOverride)
            {
                foreach(var l in alarmLights)if(l!=null){l.enabled=critical;l.intensity=1.8f+Mathf.Sin(age*(r.Core>.85f?9:5))*.6f;}
                foreach(var l in roomLights)if(l!=null)l.intensity=critical?.45f:2.5f;
            }
            foreach(var lamp in towerLamps)Tint(lamp,critical?new Color(1,.05f,.02f):new Color(.65f,.75f,.95f));
            if(phoneLamp!=null)Tint(phoneLamp,phoneRing!=null&&phoneRing.isPlaying&&Mathf.Sin(age*9)>0?new Color(1,.08f,.03f):new Color(.13f,.03f,.02f));
            float dawn=r.Training||r.Meltdown?0:Mathf.SmoothStep(0,1,r.Phase==RepairPhase.Complete&&r.Won?1:Mathf.InverseLerp(.4f,1,r.JournalMode?r.ShiftProgress:1-r.ShiftRemaining/RepairRound.ShiftDuration));
            if(dayNightSun!=null){dayNightSun.intensity=Mathf.Lerp(.35f,1.1f,dawn);dayNightSun.color=Color.Lerp(new Color(.5f,.65f,1),new Color(1,.73f,.45f),dawn);}
            if(skyPanel!=null)Tint(skyPanel,Color.Lerp(new Color(.008f,.014f,.035f),new Color(.55f,.25f,.12f),dawn));
            if(!LightingOverride)RenderSettings.ambientLight=Color.Lerp(new Color(.16f,.20f,.27f),new Color(.40f,.34f,.30f),dawn);
            if(!LightingOverride)foreach(var light in towerFloodlights)if(light!=null){light.color=critical?new Color(1,.045f,.02f):new Color(.8f,.88f,1);light.intensity=Mathf.Lerp(75,5,dawn);}
        }
        void Segments(Renderer[] array,float value,float low,float high)
        {if(low<0){for(int i=0;i<array.Length;i++)Tint(array[i],i<=Mathf.RoundToInt(value*(array.Length-1))?new Color(.25f,.75f,.95f):new Color(.035f,.045f,.05f));return;}
         for(int i=0;i<array.Length;i++){float level=(i+.5f)/array.Length;Color c=level>=low&&level<=high?new Color(.1f,.85f,.28f):level>high?new Color(.95f,.20f,.04f):new Color(.85f,.55f,.07f);Tint(array[i],i<=Mathf.RoundToInt(value*(array.Length-1))?c:level>=low&&level<=high?new Color(.04f,.19f,.08f):new Color(.035f,.045f,.04f));}}
        void Tint(Renderer renderer,Color c){if(renderer==null)return;if(block==null)block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor("_BaseColor",c);block.SetColor("_EmissionColor",c*.7f);renderer.SetPropertyBlock(block);}
    }
}
