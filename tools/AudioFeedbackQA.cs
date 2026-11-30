using System;
using System.Linq;
using NuclearShift;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class AudioFeedbackQA
{
    [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("AudioQA",false))EditorApplication.update+=Tick;}
    public static void Run(){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool("AudioQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();}
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        EditorApplication.update-=Tick;
        try
        {
            var anchor=new GameObject("TestStation").transform;
            var detents=new PlantControlDetents();detents.Tick(anchor,.5f,.5f);
            Check(UnityEngine.Object.FindAnyObjectByType<PlantFeedbackAudio>()==null,"Stationary controls created audio");
            detents.Tick(anchor,.5f,.6f);
            var audio=UnityEngine.Object.FindAnyObjectByType<PlantFeedbackAudio>();Check(audio!=null,"Movement did not create audio service");
            var clips=Resources.LoadAll<AudioClip>("NuclearShiftFeedback");Check(clips.Length==14,"Missing resource cues");
            Check(clips.All(c=>c.channels==1&&c.length>0&&c.length<1),"Cues must be short mono samples");
            for(int i=0;i<100;i++)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click,anchor);
            Check(audio.GetComponentsInChildren<AudioSource>().Length==8,"Audio pool grew");
            Check(audio.GetComponentsInChildren<AudioSource>().Count(s=>s.clip!=null&&s.clip.name=="Click")==1,"Identical clicks were not debounced");
            var radio=new GameObject("TestRadio").AddComponent<RadioPlayer>();radio.tracks=clips.Take(2).ToArray();radio.ToggleMute();
            Check(radio.Muted&&radio.GetComponent<AudioSource>().mute,"Radio mute was altered by feedback");
            var gameObject=new GameObject("TestGame");gameObject.SetActive(false);var game=gameObject.AddComponent<RepairGameController>();
            game.fuses=Array.Empty<RepairFuse>();game.stationLamps=Array.Empty<Renderer>();game.needles=Array.Empty<Transform>();game.gaugeReadouts=Array.Empty<TMPro.TMP_Text>();game.switchHandles=Array.Empty<Transform>();
            game.Round.Deterministic=true;game.Round.Start(true);
            for(int i=0;i<200;i++){if(game.Round.Task==RepairTask.Procedure&&game.Round.Playable)break;game.Round.SetLever(.5f);game.Round.Tick(.1f);}
            Check(game.Round.Task==RepairTask.Procedure&&game.Round.Playable,"Test procedure not reached");
            var wrong=new GameObject("WrongButton");wrong.SetActive(false);var button=wrong.AddComponent<RepairInputButton>();button.game=game;button.task=RepairTask.Procedure;button.index=2;button.Press();
            Check(game.Round.Step==0,"Wrong input gameplay changed");
            Check(audio.GetComponentsInChildren<AudioSource>().Any(s=>s.clip!=null&&s.clip.name=="Reject"),"Missing rejection cue");
            var correct=new GameObject("CorrectButton");correct.SetActive(false);var ok=correct.AddComponent<RepairInputButton>();ok.game=game;ok.task=RepairTask.Procedure;ok.index=0;ok.Press();
            Check(game.Round.Step==1,"Correct input gameplay changed");
            Check(audio.GetComponentsInChildren<AudioSource>().Any(s=>s.clip!=null&&s.clip.name=="Confirm"),"Missing confirmation cue");
            for(int i=0;i<100;i++)PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Detent,new GameObject("RapidControl").transform);
            Check(audio.GetComponentsInChildren<AudioSource>().Length==8,"Rapid inputs exceeded voice budget");
            Debug.Log("AUDIO QA PASS: 14 mono resources; stationary silence; movement cue; click debounce; bounded 8-voice pool; radio mute preserved; wrong/right procedure cues and gameplay preserved.");
            SessionState.SetBool("AudioQA",false);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool("AudioQA",false);EditorApplication.Exit(1);}
    }
}
