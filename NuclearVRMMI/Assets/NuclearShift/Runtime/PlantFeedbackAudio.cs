using System.Collections.Generic;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>Short interaction cues only. Existing alarms, ambience and radio keep their own sources.</summary>
    public sealed class PlantFeedbackAudio : MonoBehaviour
    {
        public enum Cue { Click, Switch, Detent, Insert, Page, Confirm, Reject, Radio, Pickup, Return, Start, Complete, Fault, Failure }
        [Range(0,1)] public float volume=.65f;
        const int Voices=8;
        static PlantFeedbackAudio instance;
        readonly Dictionary<Cue,AudioClip> clips=new Dictionary<Cue,AudioClip>();
        readonly Dictionary<(Transform,Cue),float> lastCue=new Dictionary<(Transform,Cue),float>();
        AudioSource[] sources;
        int nextVoice;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){instance=null;}
        void Awake()
        {
            if(instance!=null&&instance!=this){Destroy(gameObject);return;}
            instance=this;DontDestroyOnLoad(gameObject);
            foreach(Cue cue in System.Enum.GetValues(typeof(Cue)))
            {
                var clip=Resources.Load<AudioClip>("NuclearShiftFeedback/"+cue);
                if(clip!=null)clips[cue]=clip;
                else Debug.LogWarning("Missing feedback clip: "+cue,this);
            }
            sources=new AudioSource[Voices];
            for(int i=0;i<Voices;i++)
            {
                var go=new GameObject("InteractionVoice_"+i);go.transform.SetParent(transform,false);
                var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;
                source.spatialBlend=1;source.dopplerLevel=0;source.minDistance=.5f;source.maxDistance=7;
                source.rolloffMode=AudioRolloffMode.Logarithmic;source.reverbZoneMix=.15f;source.priority=160;
                sources[i]=source;
            }
        }
        static PlantFeedbackAudio Get()
        {
            if(instance==null)new GameObject("InteractionAudio").AddComponent<PlantFeedbackAudio>();
            return instance;
        }
        public static void Play(Cue cue,Transform at,float gain=1)
        {
            if(!Application.isPlaying||at==null)return;
            var audio=Get();
            // Per-object/cue debounce: several colliders or hands must not stack identical clicks.
            var key=(at,cue);
            if(audio.lastCue.TryGetValue(key,out float last)&&Time.unscaledTime-last<.075f)return;
            if(audio.lastCue.Count>512)audio.lastCue.Clear();
            audio.lastCue[key]=Time.unscaledTime;
            if(audio.clips.TryGetValue(cue,out var clip))audio.Emit(clip,at.position,gain,cue==Cue.Start||cue==Cue.Complete||cue==Cue.Fault||cue==Cue.Failure);
        }
        public static void Custom(AudioClip clip,Transform at,float gain)
        {
            if(Application.isPlaying&&clip!=null&&at!=null)Get().Emit(clip,at.position,gain,false);
        }
        void Emit(AudioClip clip,Vector3 position,float gain,bool notification)
        {
            if(!isActiveAndEnabled||volume<=0)return;
            AudioSource source=null;
            for(int i=0;i<Voices;i++){var candidate=sources[(nextVoice+i)%Voices];if(!candidate.isPlaying){source=candidate;break;}}
            if(source==null)source=sources[nextVoice];nextVoice=(nextVoice+1)%Voices;
            if(PlantPlayerSettings.Current!=null)PlantPlayerSettings.Current.Route(source);
            source.Stop();source.transform.position=position;source.clip=clip;
            source.volume=Mathf.Clamp01(gain)*volume*(notification?.45f:.3f);
            source.spatialBlend=notification?0:1;source.pitch=notification?1:1+((nextVoice%3)-1)*.015f;source.Play();
        }
        void OnDestroy(){if(instance==this)instance=null;}
    }
    /// <summary>Accumulate deliberate motion, with a minimum interval; no sound while stationary.</summary>
    public struct PlantControlDetents
    {
        float travel,next;
        public void Tick(Transform at,float before,float after)
        {
            if(float.IsNaN(before)||float.IsNaN(after)||float.IsInfinity(before)||float.IsInfinity(after))return;
            float delta=Mathf.Abs(after-before);if(delta<.0001f)return;
            travel+=delta;
            if(travel<.055f||Time.unscaledTime<next)return;
            travel=0;next=Time.unscaledTime+.09f;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Detent,at,.65f);
        }
    }
}
