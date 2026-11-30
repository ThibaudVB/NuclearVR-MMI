using System;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>
    /// Procedural sound design: every clip is synthesised at start-up (no imported files, small memory footprint).
    /// Reactor hum and Geiger counter follow the core, each fault has a sound placed on its station,
    /// alerts, countdown ticks, heartbeat and siren build tension; PlantMeltdown drives the explosion sounds.
    /// </summary>
    public sealed class PlantSoundscape : MonoBehaviour
    {
        public RepairGameController game;
        public RepairMapSystems systems;
        [Range(0,1)] public float masterVolume=1;
        const int Rate=22050;
        AudioClip chatter,humClip,ventClip,klaxon,sirenClip,heartbeat,geiger,tick,chime,buzzer,steam,crackle,strain,overload,boom,rumbleClip,glass,tinnitus,scram,debris;
        AudioSource hum,vent,siren,rumble,ui;
        AudioSource[] fx;
        AudioSource[] stations;
        int fxIndex,lastScore=-1,lastTickSecond=-1,lastIntroduced=-1;
        RepairPhase lastPhase;
        bool lastScram,meltdown;
        float nextKlaxon,nextHeart,nextGeiger;
        System.Random rnd=new System.Random(7);

        void Awake()
        {
            BuildClips();
            hum=Source("ReactorHum",humClip,true,false);vent=Source("Ventilation",ventClip,true,false);
            siren=Source("CriticalSiren",sirenClip,true,false);rumble=Source("StructureRumble",rumbleClip,true,false);ui=Source("Alerts",null,false,false);
            fx=new AudioSource[4];for(int i=0;i<fx.Length;i++)fx[i]=Source("Fx_"+i,null,false,false);
            stations=new AudioSource[5];
            for(int i=0;i<5;i++)
            {
                var s=Source("StationFault_"+(RepairTask)i,null,true,true);
                var lamp=game!=null&&game.stationLamps!=null&&i<game.stationLamps.Length?game.stationLamps[i]:null;
                if(lamp!=null)s.transform.position=lamp.transform.position;
                s.clip=i==0?overload:i==1?strain:i==2?crackle:i==3?chatter:steam;stations[i]=s;
            }
            hum.volume=vent.volume=0;hum.Play();vent.Play();
        }
        AudioSource Source(string name,AudioClip clip,bool loop,bool spatial)
        {
            var go=new GameObject("Sfx_"+name);go.transform.SetParent(transform,false);go.transform.position=Camera.main!=null?Camera.main.transform.position:transform.position+Vector3.up*1.6f;
            var a=go.AddComponent<AudioSource>();a.clip=clip;a.loop=loop;a.playOnAwake=false;a.dopplerLevel=0;a.spatialBlend=spatial?1:0;
            if(spatial){a.rolloffMode=AudioRolloffMode.Logarithmic;a.minDistance=.35f;a.maxDistance=8;}
            return a;
        }
        void Fx(AudioClip clip,float volume,float pitch=1,float delay=0)
        {var a=fx[fxIndex++%fx.Length];a.Stop();a.clip=clip;a.volume=volume*masterVolume;a.pitch=pitch;if(delay>0)a.PlayDelayed(delay);else a.Play();}

        void Update()
        {
            if(game==null)return;
            var r=game.Round;float dt=Time.deltaTime,t=Time.time,core=r.Core;bool running=r.Running&&!meltdown;
            // Bed: reactor hum rises in pitch and level with the core; ventilation is constant.
            hum.volume=Mathf.MoveTowards(hum.volume,masterVolume*(meltdown?0:.05f+.16f*core),dt*.5f);hum.pitch=.88f+.4f*core;
            vent.volume=Mathf.MoveTowards(vent.volume,masterVolume*(meltdown?0:.07f),dt*.5f);
            // The faulty station makes its own noise, louder as the deadline nears: listen to find it.
            float urgency=r.Playable&&!r.Training?1-Mathf.Clamp01(r.Remaining/Mathf.Max(1,r.Deadline)):0;
            for(int i=0;i<stations.Length;i++)
            {
                bool on=!r.JournalMode&&running&&(int)r.Task==i&&(r.Phase==RepairPhase.Briefing||r.Playable);
                var s=stations[i];float target=on?masterVolume*(r.Training?.25f:Mathf.Lerp(.35f,.9f,urgency)):0;
                s.volume=Mathf.MoveTowards(s.volume,target,dt*2);
                if(target>0&&!s.isPlaying)s.Play();else if(target==0&&s.volume<=0&&s.isPlaying)s.Stop();
                s.pitch=i==3?1:1+urgency*.15f;
            }
            // Alerts.
            if(lastPhase!=r.Phase)
            {
                // Partie tablette : Briefing = pause entre deux rounds, on annonce la manche gagnée.
                if(r.Phase==RepairPhase.Briefing&&!r.Training){if(r.JournalMode)Play2D(chime,.6f);else{Play2D(klaxon,.55f);nextKlaxon=t+4;}}
                if(r.Phase==RepairPhase.Failed)Play2D(buzzer,.7f);
                lastPhase=r.Phase;
            }
            if(r.Score!=lastScore){if(lastScore>=0&&r.Score>lastScore)Play2D(chime,r.Training?.35f:.45f,1+Mathf.Min(r.Round,14)*.02f);lastScore=r.Score;}
            if(r.ScramUsed&&!lastScram)Fx(scram,.9f);lastScram=r.ScramUsed;
            // Klaxon repeats while an intervention is active.
            // Partie tablette : un seul coup de klaxon quand un outil se dérègle ; c'est ensuite
            // le gyrophare de l'outil qui bipe, pour qu'on trouve l'outil à l'oreille.
            if(r.JournalMode){if(running&&!r.Training&&r.IntroducedFaults>lastIntroduced&&lastIntroduced>=0)Play2D(klaxon,.45f);lastIntroduced=r.IntroducedFaults;}
            else if(running&&r.Playable&&!r.Training&&t>=nextKlaxon){Play2D(klaxon,.4f);nextKlaxon=t+Mathf.Lerp(4.5f,2.5f,r.Intensity);}
            // Countdown ticks in the last five seconds of a fault.
            int second=r.Playable&&!r.Training?(r.JournalMode?(r.ShiftRemaining<=5?Mathf.CeilToInt(r.ShiftRemaining):-1):(r.Remaining<=5?Mathf.CeilToInt(r.Remaining):-1)):-1;
            if(second>0&&second!=lastTickSecond)Play2D(tick,.5f,1+(5-second)*.09f);lastTickSecond=second;
            // Critical siren above 72 % core.
            float sirenTarget=running&&!r.Training&&core>.72f?masterVolume*Mathf.Lerp(.12f,.4f,(core-.72f)/.28f):meltdown?masterVolume*.45f:0;
            siren.volume=Mathf.MoveTowards(siren.volume,sirenTarget,dt*.6f);if(siren.volume>0&&!siren.isPlaying)siren.Play();else if(siren.volume<=0&&siren.isPlaying)siren.Stop();
            // Heartbeat above 55 %, faster as the core heats.
            if(running&&!r.Training&&core>.55f&&t>=nextHeart){float k=(core-.55f)/.45f;Play2D(heartbeat,Mathf.Lerp(.35f,.85f,k));nextHeart=t+Mathf.Lerp(1.05f,.42f,k);}
            // Geiger counter: random clicks, rate explodes with the core.
            if((running||meltdown)&&t>=nextGeiger){Play2D(geiger,.18f,.9f+(float)rnd.NextDouble()*.25f);float rate=meltdown?60:.6f+38*core*core*core;nextGeiger=t-Mathf.Log(1-(float)rnd.NextDouble()*.999f)/rate;}
            if(r.Phase==RepairPhase.Ready||(!r.Meltdown&&meltdown))ResetAfterMeltdown();
        }
        void Play2D(AudioClip clip,float volume,float pitch=1){ui.pitch=pitch;ui.PlayOneShot(clip,volume*masterVolume);}

        // ---- Meltdown cues (called by PlantMeltdown) ----
        public void MeltdownStart(){meltdown=true;foreach(var s in stations)s.Stop();rumble.volume=0;rumble.Play();Fx(klaxon,.8f,.8f);}
        public void SetRumble(float level){rumble.volume=masterVolume*Mathf.Clamp01(level);rumble.pitch=.8f+.4f*Mathf.Clamp01(level);}
        /// <summary>The flash is seen first: the blast reaches the control room after the sound delay.</summary>
        public void DistantExplosion(float soundDelay){Fx(boom,1,1,soundDelay);Fx(debris,.7f,1,soundDelay+.35f);Fx(glass,.9f,1,soundDelay+.05f);}
        public void FinalBlast(){Fx(boom,1,.7f);Fx(tinnitus,.35f,1,.25f);siren.Stop();rumble.Stop();hum.Stop();vent.Stop();}
        public void ResetAfterMeltdown()
        {
            if(!meltdown)return;meltdown=false;rumble.Stop();siren.Stop();foreach(var a in fx)a.Stop();
            if(!hum.isPlaying)hum.Play();if(!vent.isPlaying)vent.Play();
        }

        // ---- Synthesis ----
        static float Sin(float hz,float t)=>Mathf.Sin(2*Mathf.PI*hz*t);
        static AudioClip Make(string name,float[] data,float peak=.9f)
        {
            float max=1e-5f;foreach(var v in data)max=Mathf.Max(max,Mathf.Abs(v));
            for(int i=0;i<data.Length;i++)data[i]*=peak/max;
            var c=AudioClip.Create(name,data.Length,1,Rate,false);c.SetData(data,0);return c;
        }
        static float[] Gen(float seconds,Func<float,float> f){int n=(int)(seconds*Rate);var d=new float[n];for(int i=0;i<n;i++)d[i]=f(i/(float)Rate);return d;}
        float[] White(int n){var d=new float[n];for(int i=0;i<n;i++)d[i]=(float)rnd.NextDouble()*2-1;return d;}
        static void LowPass(float[] d,float hz){float a=1-Mathf.Exp(-2*Mathf.PI*hz/Rate),y=0;for(int i=0;i<d.Length;i++){y+=a*(d[i]-y);d[i]=y;}}
        static void HighPass(float[] d,float hz){float a=1-Mathf.Exp(-2*Mathf.PI*hz/Rate),y=0;for(int i=0;i<d.Length;i++){y+=a*(d[i]-y);d[i]-=y;}}
        /// <summary>Filtered noise whose end joins its start (cross-fade of two halves).</summary>
        float[] LoopNoise(float seconds,float low,float high)
        {
            int n=(int)(seconds*Rate);var s=White(n*2);if(high>0)LowPass(s,high);if(low>0)HighPass(s,low);
            var d=new float[n];for(int i=0;i<n;i++){float w=i/(float)n;d[i]=s[i]*w+s[i+n]*(1-w);}return d;
        }
        void BuildClips()
        {
            // Mains hum of the turbo-generators (50 Hz family), loops on whole cycles.
            var noise=LoopNoise(2,60,400);
            humClip=Make("ReactorHum",Gen(2,t=>Sin(50,t)*.5f+Sin(100,t)*.32f+Sin(150,t)*.14f+Sin(300,t)*.05f).Map((v,i)=>v+noise[i]*.35f),.8f);
            ventClip=Make("Ventilation",LoopNoise(3,120,900),.7f);
            // Two-tone industrial klaxon.
            klaxon=Make("Klaxon",Gen(1.4f,t=>{float seg=t%.35f;int k=(int)(t/.35f);float f=k%2==0?440:554;float env=Mathf.Clamp01(seg/.01f)*Mathf.Clamp01((.35f-seg)/.03f)*Mathf.Clamp01((1.4f-t)/.1f);return (float)Math.Tanh(4*Sin(f,t))*.6f*env+Sin(f*2,t)*.15f*env;}));
            // Rising and falling siren, 4 s period, whole number of cycles.
            {int n=4*Rate;var d=new float[n];double phase=0;for(int i=0;i<n;i++){float t=i/(float)Rate;float f=650+350*Mathf.Sin(2*Mathf.PI*t/4-Mathf.PI/2);phase+=2*Math.PI*f/Rate;d[i]=(float)Math.Tanh(2.5*Math.Sin(phase))*.7f+(float)Math.Sin(phase*2)*.12f;}sirenClip=Make("Siren",d,.8f);}
            heartbeat=Make("Heartbeat",Gen(.7f,t=>Thump(t)+Thump(t-.26f)*.7f));
            {var d=White((int)(.014f*Rate));for(int i=0;i<d.Length;i++){float t=i/(float)Rate;d[i]=d[i]*Mathf.Exp(-t*900)+Sin(3300,t)*Mathf.Exp(-t*1400)*.6f;}geiger=Make("GeigerClick",d);}
            // Instrument data chatter for the sensor fault: irregular short beeps.
            {var d=new float[2*Rate];for(int k=0;k<16;k++){float start=k*.125f,f=k%3==0?1250:k%2==0?1680:1420;if(rnd.NextDouble()<.3)continue;for(int i=(int)(start*Rate);i<(int)((start+.06f)*Rate)&&i<d.Length;i++){float t=i/(float)Rate-start;d[i]+=Sin(f,t)*Mathf.Clamp01(t/.004f)*Mathf.Clamp01((.06f-t)/.01f)*.5f;}}chatter=Make("SensorChatter",d,.6f);}
            tick=Make("CountdownTick",Gen(.07f,t=>Sin(1900,t)*Mathf.Exp(-t*70)+Sin(3800,t)*Mathf.Exp(-t*120)*.3f));
            chime=Make("RepairChime",Gen(1.1f,t=>Bell(660,t)+Bell(990,t-.12f)+Bell(1320,t-.24f)*.6f),.7f);
            buzzer=Make("FailBuzzer",Gen(1f,t=>{float saw=2*((98*t)%1)-1,saw2=2*((147*t)%1)-1;float env=Mathf.Clamp01(t/.02f)*Mathf.Clamp01((1-t)/.15f);return (saw*.5f+saw2*.4f)*(.65f+.35f*Sin(12,t))*env;}),.75f);
            steam=Make("SteamLeak",LoopNoise(2,1600,7000),.8f);
            {var d=Gen(2,t=>Sin(100,t)*.12f+Sin(300,t)*.05f);for(int i=0;i<d.Length;i++)if(rnd.NextDouble()<.0009){int len=150+rnd.Next(500);for(int k=0;k<len&&i+k<d.Length;k++)d[i+k]+=((float)rnd.NextDouble()*2-1)*Mathf.Exp(-k/(len*.25f));}crackle=Make("ElectricCrackle",d,.8f);}
            {var n=LoopNoise(2,40,300);strain=Make("PumpStrain",Gen(2,t=>(Sin(140,t)*.5f+Sin(280,t)*.3f+Sin(420,t)*.15f)*(.75f+.25f*Sin(3,t))).Map((v,i)=>v+n[i]*.6f),.75f);}
            overload=Make("PowerOverload",Gen(2,t=>(float)Math.Tanh(3*Sin(220,t))*(.6f+.4f*Sin(4,t))*.5f+Sin(660,t)*.08f),.6f);
            {int n=(int)(6f*Rate);var d=new float[n];var w=White(n);var c=White(n);LowPass(w,260);HighPass(c,2500);double phase=0;
             for(int i=0;i<n;i++){float t=i/(float)Rate;float f=25+55*Mathf.Exp(-t*2.5f);phase+=2*Math.PI*f/Rate;d[i]=(float)Math.Tanh(1.6*((float)Math.Sin(phase)*Mathf.Exp(-t*.9f)*1.1f+w[i]*6*Mathf.Exp(-t*1.3f)+c[i]*Mathf.Exp(-t*30)*.8f));}
             boom=Make("Explosion",d,.95f);}
            {var d=LoopNoise(3,18,95);for(int i=0;i<d.Length;i++)d[i]=(float)Math.Tanh(d[i]*20);rumbleClip=Make("Rumble",d,.9f);}
            {int n=(int)(1.8f*Rate);var d=White(n);HighPass(d,3000);for(int i=0;i<n;i++)d[i]*=Mathf.Exp(-i/(float)Rate*8)*.5f;
             for(int k=0;k<45;k++){float start=(float)rnd.NextDouble()*1.2f,f=2500+(float)rnd.NextDouble()*4000,amp=.2f+(float)rnd.NextDouble()*.3f;for(int i=(int)(start*Rate);i<n;i++){float t=i/(float)Rate-start;if(t>.25f)break;d[i]+=Sin(f,t)*Mathf.Exp(-t*28)*amp;}}
             glass=Make("GlassShatter",d,.85f);}
            {int n=(int)(3f*Rate);var d=new float[n];var w=White(n);LowPass(w,500);for(int k=0;k<70;k++){int s=(int)((float)rnd.NextDouble()*2.6f*Rate);int len=600+rnd.Next(2500);float amp=.3f+(float)rnd.NextDouble()*.7f;for(int i=0;i<len&&s+i<n;i++)d[s+i]+=w[s+i]*8*amp*Mathf.Exp(-i/(len*.3f));}debris=Make("FallingDebris",d,.85f);}
            tinnitus=Make("Tinnitus",Gen(5,t=>Sin(4100,t)*Mathf.Clamp01(t/.05f)*Mathf.Exp(-t*.55f)),.3f);
            {int n=3*Rate;var d=new float[n];var w=White(n);LowPass(w,400);double phase=0;for(int i=0;i<n;i++){float t=i/(float)Rate;float f=180+720*Mathf.Exp(-t*1.3f);phase+=2*Math.PI*f/Rate;d[i]=w[i]*3*Mathf.Exp(-t*25)+Sin(60,t)*Mathf.Exp(-t*10)*.8f+(float)Math.Sin(phase)*.25f*Mathf.Clamp01(t/.2f)*Mathf.Clamp01((3-t)/.6f);}scram=Make("Scram",d,.85f);}
        }
        static float Thump(float t)=>t<0?0:Mathf.Sin(2*Mathf.PI*48*t)*Mathf.Exp(-t*18)*(1-Mathf.Exp(-t*400))+Mathf.Sin(2*Mathf.PI*95*t)*Mathf.Exp(-t*30)*.3f;
        static float Bell(float f,float t)=>t<0?0:(Sin(f,t)+.3f*Sin(f*2.01f,t)+.12f*Sin(f*3.02f,t))*Mathf.Exp(-t*4.5f)*Mathf.Clamp01(t/.004f);
        void OnDestroy(){foreach(var c in new[]{chatter,humClip,ventClip,klaxon,sirenClip,heartbeat,geiger,tick,chime,buzzer,steam,crackle,strain,overload,boom,rumbleClip,glass,tinnitus,scram,debris})if(c!=null)Destroy(c);}
    }
    static class FloatArrayExtensions
    {
        public static float[] Map(this float[] data,Func<float,int,float> f){var d=new float[data.Length];for(int i=0;i<d.Length;i++)d[i]=f(data[i],i);return d;}
    }
}
