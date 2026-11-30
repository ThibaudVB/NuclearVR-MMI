using System;using System.Collections.Generic;using System.Linq;using NuclearShift;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering.Universal;using UnityEngine.EventSystems;using UnityEngine.XR.Interaction.Toolkit.UI;using UnityEngine.XR.Interaction.Toolkit;using UnityEngine.XR.Interaction.Toolkit.Interactables;using UnityEngine.XR.Interaction.Toolkit.Interactors;using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
public sealed class MenuQAHand:XRBaseInteractor
{
    public XRBaseInteractable target;public bool selecting;public override bool isSelectActive=>selecting;public override void GetValidTargets(List<IXRInteractable> list){list.Clear();if(target!=null)list.Add(target);}
}
public sealed class MenuQAMotor:MonoBehaviour,IXRHapticImpulseProvider,IXRHapticImpulseChannelGroup,IXRHapticImpulseChannel
{
    public float amplitude;public int count;public int channelCount=>1;public IXRHapticImpulseChannelGroup GetChannelGroup()=>this;public IXRHapticImpulseChannel GetChannel(int channel=0)=>this;public bool SendHapticImpulse(float a,float d,float f=0){amplitude=a;count++;return true;}
}
public static class PlayerMenusQA
{
    static int stage,frame,stageFrame;static float until,originalTimeScale;static bool exception;static string key,path,originalProduction;static PlantMenuController menu;static PlantPlayerSettings settings;static MenuQAHand hand;static XRInteractionManager manager;static HapticImpulsePlayer player;static MenuQAMotor motor;
    [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("MenuQA",false))EditorApplication.update+=Tick;}
    public static void Run()
    {
        path=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_MenuQA.unity");AssetDatabase.CopyAsset("Assets/NuclearShift/Outdoor/NuclearPlant.unity",path);EditorSceneManager.OpenScene(path);
        key="NuclearShift.MenuQA."+Guid.NewGuid().ToString("N");var prefs=UnityEngine.Object.FindAnyObjectByType<PlantPlayerSettings>();prefs.storageKey=key;EditorSceneManager.SaveScene(prefs.gameObject.scene);
        SessionState.SetString("MenuQAKey",key);SessionState.SetString("MenuQAPath",path);SessionState.SetString("MenuQAProduction",PlayerPrefs.GetString("NuclearShift.Options.v1",""));SessionState.SetBool("MenuQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Wait(int next,float delay){Debug.Log("MENU_QA_STAGE "+next);stage=next;stageFrame=Time.frameCount;until=Time.unscaledTime+delay;}
    static PlantMenuControl Control(PlantMenuCommand command,PlantOption option=PlantOption.Master)=>menu.GetComponentsInChildren<PlantMenuControl>(true).First(c=>c.command==command&&((command!=PlantMenuCommand.Increase&&command!=PlantMenuCommand.Decrease)||c.option==option));
    static void Press(PlantMenuControl control)
    {
        hand.target=control.GetComponent<XRSimpleInteractable>();hand.selecting=true;hand.transform.position=control.transform.position;manager.SelectEnter((IXRSelectInteractor)hand,(IXRSelectInteractable)hand.target);
    }
    static void Release(){hand.selecting=false;hand.target=null;if(hand.hasSelection)manager.SelectExit((IXRSelectInteractor)hand,hand.firstInteractableSelected);}
    static void Render(string file)
    {
        var go=new GameObject("Menu QA camera");var camera=go.AddComponent<Camera>();camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.01f,.02f,.03f);camera.fieldOfView=67;camera.farClipPlane=180;
        camera.transform.SetPositionAndRotation(menu.window.position-menu.window.forward*1.05f+Vector3.up*.12f,menu.window.rotation);
        var rt=new RenderTexture(1500,1100,24);rt.antiAliasing=4;rt.Create();camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;var texture=new Texture2D(1500,1100,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1500,1100),0,0);texture.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(),file),texture.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);
    }
    static void Cleanup(){if(settings!=null)settings.SaveNow();PlayerPrefs.DeleteKey(SessionState.GetString("MenuQAKey",""));PlayerPrefs.Save();SessionState.SetBool("MenuQA",false);EditorApplication.update-=Tick;}
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(stage==0){Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception&&!s.Contains("UnityEditor.Search."))exception=true;};key=SessionState.GetString("MenuQAKey","");path=SessionState.GetString("MenuQAPath","");originalProduction=SessionState.GetString("MenuQAProduction","");originalTimeScale=Time.timeScale;Wait(1,.6f);return;}
            if(frame==Time.frameCount||Time.unscaledTime<until||((stage==1||stage==4)&&Time.frameCount<stageFrame+5))return;frame=Time.frameCount;
            if(stage==1)
            {
                menu=UnityEngine.Object.FindAnyObjectByType<PlantMenuController>();settings=menu.settings;manager=UnityEngine.Object.FindAnyObjectByType<XRInteractionManager>();
                Check(menu.Visible&&menu.Page=="home"&&menu.game.Round.Phase==RepairPhase.Ready,"Welcome missing or starts game automatically: visible="+menu.Visible+" page="+menu.Page+" phase="+menu.game.Round.Phase);Check(settings.storageKey==key,"QA preferences not isolated");Check(Mathf.Abs(settings.Get(PlantOption.Radio)-.9f)<.001f,"Default radio level changed");
                Check(menu.GetComponentsInChildren<PlantMenuControl>(true).All(c=>c.GetComponent<Collider>().isTrigger),"Menu blocks physical objects");
                Check(!menu.GetComponentsInChildren<PlantVisualFeedback>(true).Any(),"Menu acquired duplicate world-control badges");
                var good=PlantOptionValues.Decode("{\"master\":2,\"radio\":-1,\"haptics\":0.7}");Check(good.master==1&&good.radio==0&&Mathf.Abs(good.haptics-.7f)<.001f,"Unsafe settings range");Check(PlantOptionValues.Decode("broken").radio==.9f,"Corrupt profile does not fall back");
                Render("NuclearWelcomeMenu.png");hand=new GameObject("QA menu controller").AddComponent<MenuQAHand>();hand.interactionManager=manager;
                var button=Control(PlantMenuCommand.Settings);var origin=menu.window.position-menu.window.forward*.95f;var ray=new Ray(origin,(button.GetComponent<Collider>().bounds.center-origin).normalized);Check(PlantMenuControl.FromRay(ray)==button,"Mouse/ray does not hit menu target");
                var data=new TrackedDeviceEventData(EventSystem.current){rayPoints=new List<Vector3>{origin,origin+ray.direction*2},layerMask=~0,button=PointerEventData.InputButton.Left};
                var results=new List<RaycastResult>();menu.window.GetComponent<TrackedDeviceGraphicRaycaster>().Raycast(data,results);
                Check(results.Count>0&&results[0].gameObject.GetComponentInParent<PlantMenuControl>()==button,"Native XR UI ray does not target settings");
                ExecuteEvents.ExecuteHierarchy(results[0].gameObject,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.ExecuteHierarchy(results[0].gameObject,data,ExecuteEvents.pointerUpHandler);
                Wait(2,.15f);return;
            }
            if(stage==2)
            {
                Check(menu.Page=="settings"&&menu.Visible,"XR selection did not open settings");Release();Check(menu.game.Round.Phase==RepairPhase.Ready,"Settings changed game state");
                var button=Control(PlantMenuCommand.Decrease);var stroke=button.GetComponent<PlantButtonStroke>();var poke=new GameObject("QA menu finger").AddComponent<XRPokeInteractor>();poke.interactionManager=manager;
                var surface=stroke.transform.TransformPoint(stroke.surfacePoint);var travel=stroke.cap.parent.TransformVector(stroke.localDirection*stroke.travel);poke.transform.position=surface-travel.normalized*.01f;Check(!stroke.Process(poke,button.GetComponent<XRSimpleInteractable>()),"Untouched menu button activates");poke.transform.position=surface+travel*.5f;Check(!stroke.Process(poke,button.GetComponent<XRSimpleInteractable>()),"Menu button activates at half stroke");poke.transform.position=surface+travel*.9f;Check(stroke.Process(poke,button.GetComponent<XRSimpleInteractable>()),"Menu poke does not activate at full stroke");
                manager.SelectEnter((IXRSelectInteractor)poke,(IXRSelectInteractable)button.GetComponent<XRSimpleInteractable>());UnityEngine.Object.Destroy(poke.gameObject);Wait(3,.15f);return;
            }
            if(stage==3)
            {
                Check(Mathf.Abs(settings.Get(PlantOption.Master)-.95f)<.001f&&Mathf.Abs(AudioListener.volume-.95f)<.001f,"Poked master volume not applied");
                settings.Set(PlantOption.Master,.6f);float authored=settings.game.pump.volume;settings.Set(PlantOption.Machines,.25f);Check(settings.game.pump.volume==authored,"Volume setting overwrites gameplay pump level");
                Check(settings.mixer.GetFloat("MachinesGain",out float machineDb)&&Mathf.Abs(machineDb-PlantPlayerSettings.GainToDb(.25f))<.01f,"Machine mixer gain not applied");settings.Set(PlantOption.Alerts,0);Check(settings.mixer.GetFloat("AlertsGain",out float alertDb)&&alertDb<=-79,"Alerts not muted");
                settings.Set(PlantOption.Effects,.3f);settings.Set(PlantOption.Radio,.35f);Check(Mathf.Abs(settings.radio.Volume-.35f)<.001f,"Radio option ignored");settings.Route(settings.radio.GetComponent<AudioSource>());Check(settings.radio.GetComponent<AudioSource>().outputAudioMixerGroup!=settings.effectsGroup,"Radio incorrectly follows command effects");
                settings.radio.SetVolume(.42f);settings.Set(PlantOption.Master,.7f);Check(Mathf.Abs(settings.radio.Volume-.42f)<.001f,"Other option resets recent physical radio input");settings.Set(PlantOption.Master,.6f);settings.SaveNow();
                var saved=PlantOptionValues.Decode(PlayerPrefs.GetString(key));Check(Mathf.Abs(saved.radio-.42f)<.001f&&Mathf.Abs(saved.master-.6f)<.001f,"Save omits latest radio/master value");
                var device=new GameObject("QA generic haptics");device.transform.SetParent(settings.xrRoot,false);motor=device.AddComponent<MenuQAMotor>();player=device.AddComponent<HapticImpulsePlayer>();player.amplitudeMultiplier=.8f;settings.Set(PlantOption.Haptics,.5f);Check(Mathf.Abs(player.amplitudeMultiplier-.4f)<.001f,"Generic haptic multiplier ignored");player.SendHapticImpulse(.5f,.02f);Check(Mathf.Abs(motor.amplitude-.2f)<.001f,"Native XRI channel gets wrong user gain");settings.Set(PlantOption.Haptics,0);Check(player.amplitudeMultiplier==0&&!PlantMechanicalHaptics.Pulse(hand,.5f,.02f),"Haptics zero ignored");settings.Set(PlantOption.Haptics,1);Check(Mathf.Abs(player.amplitudeMultiplier-.8f)<.001f,"Haptic gain compounded");
                Render("NuclearSettingsMenu.png");settings.SaveNow();EditorSceneManager.LoadSceneInPlayMode(path,new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));Wait(4,.65f);return;
            }
            if(stage==4)
            {
                menu=UnityEngine.Object.FindAnyObjectByType<PlantMenuController>();settings=menu.settings;Check(menu.Visible&&menu.Page=="home","Welcome not restored on scene load");Check(Mathf.Abs(AudioListener.volume-.6f)<.001f&&Mathf.Abs(settings.radio.Volume-.42f)<.001f,"Saved settings not reapplied");
                hand=new GameObject("QA menu controller reload").AddComponent<MenuQAHand>();manager=UnityEngine.Object.FindAnyObjectByType<XRInteractionManager>();hand.interactionManager=manager;Press(Control(PlantMenuCommand.Tutorial));Wait(5,.15f);return;
            }
            if(stage==5)
            {
                Check(!menu.Visible&&menu.game.Round.Training&&menu.game.Round.Running,"Tutorial button not linked to existing game");Release();menu.OpenHome();Press(Control(PlantMenuCommand.Play));Wait(6,.15f);return;
            }
            if(stage==6)
            {
                Check(!menu.Visible&&menu.game.Round.Running&&!menu.game.Round.Training,"Play button not linked to existing game");Release();menu.OpenSettings();Check(menu.Page=="settings"&&(menu.settingsFootnote==null||!menu.settingsFootnote.gameObject.activeSelf),"Settings show unwanted helper text");Check(Time.timeScale==originalTimeScale,"Menu changes simulation time scale");Press(Control(PlantMenuCommand.Back));Wait(7,.15f);return;
            }
            if(stage==7)
            {
                Check(!menu.Visible,"Back from in-game settings does not resume view");Release();menu.OpenHome();int round=menu.game.Round.Round;menu.Execute(PlantMenuCommand.Quit);Check(menu.Page=="quit","Quit has no confirmation");menu.Execute(PlantMenuCommand.CancelQuit);Check(menu.Page=="home"&&menu.game.Round.Round==round,"Quit cancel resets gameplay");
                menu.OpenSettings();menu.Execute(PlantMenuCommand.Reset);Check(settings.Get(PlantOption.Master)==1&&settings.Get(PlantOption.Radio)==.9f&&settings.Get(PlantOption.Haptics)==1,"Defaults not restored");menu.Close();Check(PlayerPrefs.GetString("NuclearShift.Options.v1","")==originalProduction,"QA touched real player preferences");Check(!exception,"Runtime exception in player menus");
                Debug.Log("MENU_QA_PASS: welcome without automatic start, native tracked-device UI ray/pointer navigation and poke threshold, mouse/ray hit, six clamped settings, dedicated audio groups preserving authored levels and radio isolation, native haptic multiplier/mute, actual save/reload, existing tutorial/play actions, in-game return, minimal menu copy, quit cancel, defaults and isolated test preferences. No Quest hardware latency/performance claim.");Cleanup();EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);Cleanup();EditorApplication.Exit(1);}
    }
}
