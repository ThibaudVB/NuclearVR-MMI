using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace NuclearShift
{
    public enum PlantOption { Master,Radio,Machines,Alerts,Effects,Haptics }
    [Serializable] public sealed class PlantOptionValues
    {
        public int version=1;
        public float master=1,radio=.9f,machines=1,alerts=1,effects=1,haptics=1;
        static float Safe(float value,float fallback)=>float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp01(value);
        public void Sanitize(){version=1;master=Safe(master,1);radio=Safe(radio,.9f);machines=Safe(machines,1);alerts=Safe(alerts,1);effects=Safe(effects,1);haptics=Safe(haptics,1);}
        public static PlantOptionValues Decode(string json)
        {
            var values=new PlantOptionValues();
            if(!string.IsNullOrWhiteSpace(json))try{JsonUtility.FromJsonOverwrite(json,values);}catch(ArgumentException){values=new PlantOptionValues();}
            if(values.version>1)values=new PlantOptionValues();values.Sanitize();return values;
        }
        public float Get(PlantOption option)=>option==PlantOption.Master?master:option==PlantOption.Radio?radio:option==PlantOption.Machines?machines:option==PlantOption.Alerts?alerts:option==PlantOption.Effects?effects:haptics;
        public void Set(PlantOption option,float value)
        {
            value=Safe(value,Get(option));
            switch(option){case PlantOption.Master:master=value;break;case PlantOption.Radio:radio=value;break;case PlantOption.Machines:machines=value;break;case PlantOption.Alerts:alerts=value;break;case PlantOption.Effects:effects=value;break;case PlantOption.Haptics:haptics=value;break;}
        }
    }
    [DefaultExecutionOrder(-50)]
    public sealed class PlantPlayerSettings : MonoBehaviour
    {
        public string storageKey="NuclearShift.Options.v1";
        public AudioMixer mixer;
        public AudioMixerGroup machinesGroup,alertsGroup,effectsGroup;
        public RepairGameController game;
        public RepairMapSystems systems;
        public RadioPlayer radio;
        public Transform xrRoot;
        public event Action Changed;
        public PlantOptionValues Values {get;private set;}
        public static PlantPlayerSettings Current {get;private set;}
        public static float HapticGain=>Current!=null&&Current.Values!=null?Current.Values.haptics:1;
        readonly Dictionary<AudioSource,AudioMixerGroup> routing=new Dictionary<AudioSource,AudioMixerGroup>();
        readonly Dictionary<HapticImpulsePlayer,float> hapticBases=new Dictionary<HapticImpulsePlayer,float>();
        readonly List<HapticImpulsePlayer> players=new List<HapticImpulsePlayer>();
        float originalListener,nextScan,nextRadio,saveAfter;
        bool started,dirty;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){Current=null;}
        void Awake(){Current=this;originalListener=AudioListener.volume;Values=PlantOptionValues.Decode(PlayerPrefs.GetString(storageKey,""));}
        void Start(){started=true;Apply(true);Scan();}
        public float Get(PlantOption option)=>Values.Get(option);
        public void Set(PlantOption option,float value)
        {
            if(Values==null)return;float before=Values.Get(option);Values.Set(option,value);
            if(Mathf.Abs(before-Values.Get(option))<.00001f)return;
            Apply(option==PlantOption.Radio);MarkDirty();Changed?.Invoke();
        }
        public void ResetDefaults(){Values=new PlantOptionValues();Apply(true);MarkDirty();Changed?.Invoke();}
        void MarkDirty(){dirty=true;saveAfter=Time.unscaledTime+.7f;}
        public void SaveNow(){if(!started||Values==null)return;if(radio!=null&&Mathf.Abs(radio.Volume-Values.radio)>.0001f){Values.radio=radio.Volume;dirty=true;}if(!dirty)return;PlayerPrefs.SetString(storageKey,JsonUtility.ToJson(Values));PlayerPrefs.Save();dirty=false;}
        public static float GainToDb(float gain)=>gain<=0?-80:20*Mathf.Log10(Mathf.Clamp(gain,.0001f,1));
        void Apply(bool applyRadio)
        {
            if(!started)return;
            AudioListener.volume=Values.master;
            if(applyRadio&&radio!=null)radio.SetVolume(Values.radio);
            if(mixer!=null){mixer.SetFloat("MachinesGain",GainToDb(Values.machines));mixer.SetFloat("AlertsGain",GainToDb(Values.alerts));mixer.SetFloat("EffectsGain",GainToDb(Values.effects));}
            if(xrRoot!=null){players.Clear();xrRoot.GetComponentsInChildren(true,players);foreach(var player in players)ApplyHapticPlayer(player);}
        }
        public void ApplyHapticPlayer(HapticImpulsePlayer player)
        {
            if(player==null)return;
            if(!hapticBases.TryGetValue(player,out float basis)){basis=player.amplitudeMultiplier;hapticBases.Add(player,basis);}
            player.amplitudeMultiplier=basis*Values.haptics;
        }
        public void Route(AudioSource source)
        {
            if(source==null||source.outputAudioMixerGroup!=null||routing.ContainsKey(source))return;
            if(radio!=null&&source.gameObject==radio.gameObject)return;
            AudioMixerGroup group=effectsGroup;
            if(game!=null&&(source==game.ambience||source==game.pump)||source.name=="ConsoleVentilation")group=machinesGroup;
            else if(game!=null&&(source==game.alarm||source==game.shutdown)||systems!=null&&source==systems.phoneRing)group=alertsGroup;
            if(group==null)return;routing.Add(source,source.outputAudioMixerGroup);source.outputAudioMixerGroup=group;
        }
        void Scan()
        {
            foreach(var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None))Route(source);
            if(xrRoot!=null){players.Clear();xrRoot.GetComponentsInChildren(true,players);foreach(var player in players)ApplyHapticPlayer(player);}
        }
        void Update()
        {
            float now=Time.unscaledTime;
            if(now>=nextScan){nextScan=now+1;Scan();}
            if(now>=nextRadio)
            {
                nextRadio=now+.15f;
                if(radio!=null&&Mathf.Abs(radio.Volume-Values.radio)>.0001f){Values.radio=Mathf.Clamp01(radio.Volume);MarkDirty();Changed?.Invoke();}
            }
            if(dirty&&now>=saveAfter)SaveNow();
        }
        void OnApplicationPause(bool paused){if(paused)SaveNow();}
        void OnApplicationFocus(bool focused){if(!focused)SaveNow();}
        void OnApplicationQuit()=>SaveNow();
        void OnDestroy()
        {
            SaveNow();foreach(var entry in routing)if(entry.Key!=null)entry.Key.outputAudioMixerGroup=entry.Value;
            foreach(var entry in hapticBases)if(entry.Key!=null)entry.Key.amplitudeMultiplier=entry.Value;
            if(Current==this){AudioListener.volume=originalListener;Current=null;}
        }
    }
}
