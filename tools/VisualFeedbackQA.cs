using System;
using System.Linq;
using NuclearShift;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class VisualFeedbackQA
{
    static int stage,frame;
    static bool runtimeException;
    static float expiry;
    static GameObject root;
    static RepairGameController game;
    static RepairInputButton wrong,correct,unavailable;
    static Material original;
    static Camera camera;
    [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("VisualQA",false))EditorApplication.update+=Tick;}
    public static void Run(){NuclearShift.Editor.PlantVisualFeedbackAssets.Ensure();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool("VisualQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();}
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static RepairInputButton Button(string name,float x,int index,RepairTask task)
    {
        var go=new GameObject(name);go.transform.SetParent(root.transform);go.transform.position=new Vector3(x,1,.6f);
        var cap=GameObject.CreatePrimitive(PrimitiveType.Cube);cap.name="Cap";cap.transform.SetParent(go.transform,false);cap.transform.localScale=new Vector3(.12f,.035f,.12f);cap.GetComponent<Renderer>().sharedMaterial=original;
        var b=go.AddComponent<RepairInputButton>();b.cap=cap.transform;b.game=game;b.index=index;b.task=task;b.Interactable.colliders.Add(cap.GetComponent<Collider>());go.AddComponent<PlantVisualFeedback>();return b;
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(stage==0)
            {
                Application.logMessageReceived+=(message,stack,type)=>{if(type==LogType.Exception&&!stack.Contains("UnityEditor.Search."))runtimeException=true;};
                var cam=new GameObject("QA Camera");cam.tag="MainCamera";camera=cam.AddComponent<Camera>();cam.AddComponent<AudioListener>();camera.transform.position=new Vector3(0,1.23f,0);camera.transform.LookAt(new Vector3(0,1,.6f));camera.fieldOfView=50;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.04f,.055f);
                root=new GameObject("TestControls");root.SetActive(false);game=root.AddComponent<RepairGameController>();game.enabled=false;
                game.fuses=Array.Empty<RepairFuse>();game.stationLamps=Array.Empty<Renderer>();game.needles=Array.Empty<Transform>();game.gaugeReadouts=Array.Empty<TMPro.TMP_Text>();game.switchHandles=Array.Empty<Transform>();
                game.Round.Deterministic=true;game.Round.Start(true);
                for(int i=0;i<200;i++){if(game.Round.Task==RepairTask.Procedure&&game.Round.Playable)break;game.Round.SetLever(.5f);game.Round.Tick(.1f);}
                Check(game.Round.Task==RepairTask.Procedure,"No test procedure");
                original=new Material(Shader.Find("Universal Render Pipeline/Unlit"));original.SetColor("_BaseColor",Color.gray);
                wrong=Button("Rejected",-.17f,2,RepairTask.Procedure);correct=Button("Accepted",0,0,RepairTask.Procedure);unavailable=Button("Unavailable",.17f,1,RepairTask.Sensors);
                root.SetActive(true);stage=1;frame=Time.frameCount;return;
            }
            if(Time.frameCount==frame)return;frame=Time.frameCount;
            if(stage==1)
            {
                wrong.Press();correct.Press();unavailable.Press();
                Check(wrong.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Rejected,"Wrong-order visual result");
                Check(correct.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Accepted,"Missing accepted result");
                Check(unavailable.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Unavailable,"Unavailable input marked successful");
                Check(game.Round.Step==1&&game.Round.Score==1,"Visual feedback changed game state");
                for(int i=0;i<100;i++)PlantVisualFeedback.Report(correct.transform,PlantFeedbackResult.Accepted);
                Check(correct.GetComponents<PlantVisualFeedback>().Length==1,"Duplicate feedback components");
                stage=2;expiry=Time.unscaledTime+.29f;return;
            }
            if(stage==2&&Time.unscaledTime>=expiry)
            {
                wrong.GetComponent<PlantVisualFeedback>().Show(PlantFeedbackResult.Rejected);correct.GetComponent<PlantVisualFeedback>().Show(PlantFeedbackResult.Accepted);unavailable.GetComponent<PlantVisualFeedback>().Show(PlantFeedbackResult.Unavailable);
                foreach(var feedback in root.GetComponentsInChildren<PlantVisualFeedback>())feedback.SendMessage("LateUpdate");
                Check(UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Count(l=>l.enabled)>=7,"Feedback symbols not rendered");
                var lineBlock=new MaterialPropertyBlock();var redLine=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).First(l=>l.enabled&&l.transform.parent.name=="Feedback_Rejected");redLine.GetPropertyBlock(lineBlock);Check(lineBlock.GetColor("_BaseColor").r>.9f&&lineBlock.GetColor("_BaseColor").g<.3f,"Rejected symbol shader lost its color");
                Check(wrong.cap.localPosition.y>-.006f,"Button did not smoothly return");
                Check(correct.cap.GetComponent<Renderer>().sharedMaterial==original,"Feedback changed shared material");
                Check(root.GetComponentsInChildren<Collider>().Length==3,"Feedback added collision geometry");
                var rt=new RenderTexture(1400,900,24);rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                var image=new Texture2D(1400,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,900),0,0);image.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"NuclearVisualStates.png"),image.EncodeToPNG());
                RenderTexture.active=null;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
                wrong.gameObject.SetActive(false);Check(!UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Any(l=>l.transform.parent.name=="Feedback_Rejected"&&l.enabled),"Disabled control left ghost badge");
                stage=3;expiry=Time.unscaledTime+1;return;
            }
            if(stage==3&&Time.unscaledTime>=expiry)
            {
                Check(!UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Any(l=>l.enabled),"Feedback did not expire");
                Check(!runtimeException,"Runtime exception during visual feedback");
                Debug.Log("VISUAL QA PASS: error/accepted/unavailable symbols, correct gameplay outcome, bounded component count, shared materials preserved, no new colliders, smooth return, disable cleanup and result expiry.");
                EditorSceneManager.LoadSceneInPlayMode("Assets/NuclearShift/Outdoor/NuclearPlant.unity",new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
                stage=4;expiry=Time.unscaledTime+.5f;return;
            }
            if(stage==4&&Time.unscaledTime>=expiry)
            {
                game=UnityEngine.Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
                game.Round.Deterministic=true;game.Round.Start(true);
                for(int i=0;i<200;i++){if(game.Round.Task==RepairTask.Procedure&&game.Round.Playable)break;game.Round.SetLever(.5f);game.Round.Tick(.1f);}
                var inputs=game.GetComponentsInChildren<RepairInputButton>().Where(b=>b.isActiveAndEnabled).ToArray();
                int first=game.Round.BackupProcedure?3:0;
                wrong=inputs.First(b=>b.task==RepairTask.Procedure&&b.index!=first);correct=inputs.First(b=>b.task==RepairTask.Procedure&&b.index==first);unavailable=inputs.First(b=>b.task==RepairTask.Sensors);
                wrong.Press();correct.Press();unavailable.Press();
                Check(wrong.GetComponent<PlantVisualFeedback>()!=null&&correct.GetComponent<PlantVisualFeedback>()!=null,"Bootstrap did not install feedback in real scene");
                Check(wrong.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Rejected&&correct.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Accepted&&unavailable.GetComponent<PlantVisualFeedback>().LastResult==PlantFeedbackResult.Unavailable,"Real scene outcomes do not match feedback");
                stage=5;expiry=Time.unscaledTime+.06f;return;
            }
            if(stage==5&&Time.unscaledTime>=expiry)
            {
                foreach(var b in new[]{wrong,correct,unavailable}){var f=b.GetComponent<PlantVisualFeedback>();f.Show(f.LastResult);f.SendMessage("LateUpdate");}
                var view=new GameObject("VisualQA_RealCamera");camera=view.AddComponent<Camera>();camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.008f,.015f,.04f);camera.fieldOfView=88;camera.farClipPlane=180;
                var origin=UnityEngine.Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();camera.transform.position=origin.Camera.transform.position;camera.transform.LookAt(new Vector3(0,.95f,.65f));
                var rt=new RenderTexture(1600,1000,24);rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"NuclearVisualWorkstation.png"),image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
                Check(!runtimeException,"Runtime exception in real gameplay scene");
                Debug.Log("VISUAL REAL SCENE PASS: automatic installation on scene load, actual wrong/correct/inactive actions produce matching feedback; render captured.");
                SessionState.SetBool("VisualQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool("VisualQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
