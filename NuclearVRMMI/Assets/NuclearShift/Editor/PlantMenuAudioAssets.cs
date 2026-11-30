using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace NuclearShift.Editor
{
    // Mixer authoring uses Unity's Editor-only factory. Runtime only uses the public AudioMixer API.
    public static class PlantMenuAudioAssets
    {
        public const string Path="Assets/NuclearShift/Menus/NuclearShiftAudio.mixer";
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        static Type Type(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).First(t=>t!=null);
        public static AudioMixer Ensure()
        {
            var existing=AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);if(existing!=null)return existing;
            if(!AssetDatabase.IsValidFolder("Assets/NuclearShift/Menus"))AssetDatabase.CreateFolder("Assets/NuclearShift","Menus");
            var type=Type("UnityEditor.Audio.AudioMixerController");
            var mixer=(AudioMixer)type.GetMethod("CreateMixerControllerAtPath",Flags).Invoke(null,new object[]{Path});
            object master=type.GetProperty("masterGroup",Flags).GetValue(mixer);
            var create=type.GetMethod("CreateNewGroup",Flags);var add=type.GetMethod("AddChildToParent",Flags);
            var exposedType=Type("UnityEditor.Audio.ExposedAudioParameter");
            var parameters=Array.CreateInstance(exposedType,3);
            string[] names={"Machines","Alerts","Effects"};
            for(int i=0;i<names.Length;i++)
            {
                object group=create.Invoke(mixer,new object[]{names[i],true});
                add.Invoke(add.IsStatic?null:mixer,new[]{group,master});
                object guid=group.GetType().GetMethod("GetGUIDForVolume",Flags).Invoke(group,null);
                object parameter=Activator.CreateInstance(exposedType);
                exposedType.GetField("guid",Flags).SetValue(parameter,guid);
                exposedType.GetField("name",Flags).SetValue(parameter,names[i]+"Gain");
                parameters.SetValue(parameter,i);
                EditorUtility.SetDirty((UnityEngine.Object)group);
            }
            type.GetProperty("exposedParameters",Flags).SetValue(mixer,parameters);
            EditorUtility.SetDirty(mixer);AssetDatabase.SaveAssets();
            foreach(string name in names)if(mixer.FindMatchingGroups(name).Length!=1)throw new InvalidOperationException("Mixer group missing: "+name);
            return mixer;
        }
        public static void TestCreate(){var mixer=Ensure();Debug.Log("MENU_MIXER_PASS "+mixer.name+" groups="+mixer.FindMatchingGroups("").Length);}
    }
}
