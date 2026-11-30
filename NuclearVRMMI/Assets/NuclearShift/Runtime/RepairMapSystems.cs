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
        public float Cooling {get;private set;}=.65f;
        public bool[] KeyTurned {get;private set;}=new bool[2];
        public bool Acknowledged {get;private set;}
        /// <summary>Set by PlantMeltdown while it drives the lights itself.</summary>
        public bool LightingOverride {get;set;}
        float age;
        RepairPhase lastPhase;
        MaterialPropertyBlock block;
        public void SetCooling(float v){Cooling=Mathf.Clamp01(v);}
        public void Acknowledge(){if(!Acknowledged)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Confirm,transform,.6f);Acknowledged=true;if(game!=null&&game.alarm!=null)game.alarm.Stop();}
        public void AnswerPhone(){if(phoneRing!=null)phoneRing.Stop();}
        public void TurnKey(int index)
        {if(game==null||index<0||index>1||!game.Round.Running)return;if(game.Round.ScramUsed){game.Round.EmergencyScram();return;}KeyTurned[index]=!KeyTurned[index];if(KeyTurned[0]&&KeyTurned[1]&&game.Round.EmergencyScram()&&game.shutdown!=null)game.shutdown.Play();Refresh();}
        void Update()
        {
            if(game==null)return;
            var r=game.Round;
            // A new game: keys back to rest, alarm not acknowledged, default flow.
            if(lastPhase!=r.Phase){if(r.Running){KeyTurned[0]=KeyTurned[1]=false;Acknowledged=false;Cooling=.65f;}if(r.Phase==RepairPhase.Complete)AnswerPhone();lastPhase=r.Phase;}
            age+=Time.deltaTime;Refresh();
        }
        public void Refresh()
        {
            if(game==null)return;
            var r=game.Round;
            // Red alert (siren, red lights) from 750 °C. One temperature everywhere: the simulation's.
            bool critical=r.Running&&!r.Training&&r.Temperature>=RepairRound.CriticalTemperature||r.Meltdown;
            float heat=Mathf.InverseLerp(RepairRound.NominalTemperature,RepairRound.MeltdownTemperature,r.Temperature);
            if(tension!=null)tension.text="400 kV";
            if(temperature!=null)temperature.text=$"{r.Temperature:0} °C";
            if(flow!=null)flow.text=$"{Cooling*30:0.0} m³/s";
            if(systemStatus!=null)systemStatus.text=$"DÉBIT {Cooling*100:0} %  •  {(Acknowledged?"ALARME ACQUITTÉE":"COMPARER AVEC LA TABLETTE")}\nCLÉS : {(KeyTurned[0]?"1 ON":"1 OFF")} / {(KeyTurned[1]?"2 ON":"2 OFF")}  •  {(r.ScramUsed?"SCRAM UTILISÉ":"2 CLÉS = SCRAM (une fois)")}";
            Segments(powerSegments,r.LeverValue);Segments(pressureSegments,r.ValveValue);
            float[] values={1,r.ValveValue,r.LeverValue,heat,Cooling};
            for(int s=0;s<5;s++)for(int k=0;k<10;k++){int index=s*10+k;if(index<screenSegments.Length)Tint(screenSegments[index],k<Mathf.CeilToInt(values[s]*10)?new Color(.15f,.85f,.35f):new Color(.035f,.07f,.055f));}
            for(int i=0;i<pumpLamps.Length;i++)Tint(pumpLamps[i],i<r.PumpOn.Length&&!r.PumpOn[i]?new Color(1,.48f,.04f):new Color(.1f,.7f,.25f));
            for(int i=0;i<keys.Length;i++)if(keys[i]!=null)keys[i].localRotation=Quaternion.Euler(0,KeyTurned[i]?90:0,0);
            if(!LightingOverride)
            {
                foreach(var l in alarmLights)if(l!=null){l.enabled=critical;l.intensity=1.8f+Mathf.Sin(age*(r.Temperature>=780?9:5))*.6f;}
                foreach(var l in roomLights)if(l!=null)l.intensity=critical?.45f:2.5f;
            }
            foreach(var lamp in towerLamps)Tint(lamp,critical?new Color(1,.05f,.02f):new Color(.65f,.75f,.95f));
            if(phoneLamp!=null)Tint(phoneLamp,phoneRing!=null&&phoneRing.isPlaying&&Mathf.Sin(age*9)>0?new Color(1,.08f,.03f):new Color(.13f,.03f,.02f));
            float dawn=r.Training||r.Meltdown?0:Mathf.SmoothStep(0,1,r.Phase==RepairPhase.Complete&&r.Won?1:Mathf.InverseLerp(.4f,1,r.Progress));
            if(dayNightSun!=null){dayNightSun.intensity=Mathf.Lerp(.35f,1.1f,dawn);dayNightSun.color=Color.Lerp(new Color(.5f,.65f,1),new Color(1,.73f,.45f),dawn);}
            if(skyPanel!=null)Tint(skyPanel,Color.Lerp(new Color(.008f,.014f,.035f),new Color(.55f,.25f,.12f),dawn));
            if(!LightingOverride)RenderSettings.ambientLight=Color.Lerp(new Color(.16f,.20f,.27f),new Color(.40f,.34f,.30f),dawn);
            if(!LightingOverride)foreach(var light in towerFloodlights)if(light!=null){light.color=critical?new Color(1,.045f,.02f):new Color(.8f,.88f,1);light.intensity=Mathf.Lerp(75,5,dawn);}
        }
        // Plain level bar: no fixed green target any more (the target is on the tablet).
        void Segments(Renderer[] array,float value)
        {for(int i=0;i<array.Length;i++)Tint(array[i],i<=Mathf.RoundToInt(value*(array.Length-1))?new Color(.55f,.85f,.65f):new Color(.035f,.045f,.04f));}
        void Tint(Renderer renderer,Color c){if(renderer==null)return;if(block==null)block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor("_BaseColor",c);block.SetColor("_EmissionColor",c*.7f);renderer.SetPropertyBlock(block);}
    }
}
