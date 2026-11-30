using System;using System.Collections.Generic;using System.Linq;using NuclearShift;using Unity.VRTemplate;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.XR.Interaction.Toolkit;using UnityEngine.XR.Interaction.Toolkit.Interactables;using UnityEngine.XR.Interaction.Toolkit.Interactors;using UnityEngine.XR.Interaction.Toolkit.Inputs;using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
public sealed class MechanicalQAProvider:MonoBehaviour,IXRHapticImpulseProvider,IXRHapticImpulseChannelGroup,IXRHapticImpulseChannel
{
    public int pulses;public float amplitude,duration;public int channelCount=>1;public IXRHapticImpulseChannelGroup GetChannelGroup()=>this;public IXRHapticImpulseChannel GetChannel(int channel=0)=>channel==0?this:null;
    public bool SendHapticImpulse(float a,float d,float f=0){pulses++;amplitude=a;duration=d;return true;}
}
public sealed class MechanicalQAHand:XRBaseInteractor
{
    public XRBaseInteractable target;public bool selecting;public override bool isSelectActive=>selecting;
    public override void GetValidTargets(List<IXRInteractable> list){list.Clear();if(target!=null)list.Add(target);}
}
public static class MechanicalFeelQA
{
    static int stage,frame,before,count,step,heldCount;static float until,detentAmplitude;static bool exception,initialOn;
    static RepairGameController game;static XRInteractionManager manager;static MechanicalQAHand left,right;static MechanicalQAProvider leftMotor,rightMotor;static HapticImpulsePlayer leftPlayer;static PlantLever lever;static PlantMechanicalSwitch toggle,key;static RadioPlayer radio;static PlantRadioVolumeKnob volume;
    [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("MechanicalQA",false))EditorApplication.update+=Tick;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");SessionState.SetBool("MechanicalQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Wait(int next,float delay){Debug.Log("MECHANICAL_QA_STAGE "+next);stage=next;until=Time.unscaledTime+delay;}
    static MechanicalQAHand Hand(string name,InteractorHandedness side,out MechanicalQAProvider motor)
    {
        var root=new GameObject(name);root.SetActive(false);motor=root.AddComponent<MechanicalQAProvider>();root.AddComponent<HapticImpulsePlayer>();var child=new GameObject("Interactor");child.transform.SetParent(root.transform,false);var hand=child.AddComponent<MechanicalQAHand>();hand.handedness=side;hand.interactionManager=manager;root.SetActive(true);return hand;
    }
    static void Select(MechanicalQAHand hand,XRBaseInteractable target){hand.target=target;hand.selecting=true;manager.SelectEnter((IXRSelectInteractor)hand,(IXRSelectInteractable)target);}
    static void Release(MechanicalQAHand hand){hand.selecting=false;hand.target=null;if(hand.hasSelection)manager.SelectExit((IXRSelectInteractor)hand,hand.firstInteractableSelected);}
    static void Prepare(RepairTask task)
    {
        game.Configure();var r=game.Round;r.Deterministic=true;r.Start(true);
        for(int i=0;i<2000;i++)
        {
            if(r.Task==task&&r.Playable){game.Refresh();return;}
            if(r.Playable)
            {
                if(r.Task==RepairTask.Lever)r.SetLever(.5f);
                else if(r.Task==RepairTask.Procedure){if(r.BackupProcedure){r.PressSwitch(3);r.PressSwitch(0);}else{r.PressSwitch(0);r.PressSwitch(2);r.PressSwitch(1);}}
                else if(r.Task==RepairTask.Fuse)r.InsertFuse(r.FuseColor);
                else if(r.Task==RepairTask.Sensors)r.SelectSensor(r.FaultySensor);
                else if(r.Task==RepairTask.Valve)r.SetValve(.5f);
            }
            r.Tick(.1f);
        }
        throw new Exception("Cannot reach task "+task);
    }
    static void PumpHand(float progress)
    {
        float start=initialOn?toggle.onAngle:toggle.offAngle,end=initialOn?toggle.offAngle:toggle.onAngle;
        var pivot=toggle.transform.InverseTransformPoint(toggle.handle.position);
        left.transform.position=toggle.transform.TransformPoint(pivot+Quaternion.AngleAxis(Mathf.Lerp(start,end,progress),Vector3.right)*Vector3.up*.06f);
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(stage==0){Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception&&!s.Contains("UnityEditor.Search."))exception=true;};Wait(1,.6f);return;}
            if(frame==Time.frameCount||Time.unscaledTime<until)return;frame=Time.frameCount;
            if(stage==1)
            {
                game=UnityEngine.Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);manager=UnityEngine.Object.FindAnyObjectByType<XRInteractionManager>();
                Check(game.GetComponentsInChildren<PlantMechanicalFeel>().Length==4&&game.GetComponentsInChildren<PlantMechanicalSwitch>().Length==5,"Mechanical setup incomplete");
                var detent=new PlantDetentMotion();detent.Reset();Check(Mathf.Abs(detent.Filter(.503f,20,.0075f,.014f)-.5f)<.00001f,"No stop capture");Check(detent.Filter(.513f,20,.0075f,.014f)==.5f,"Hysteresis releases too early");Check(Mathf.Abs(detent.Filter(.518f,20,.0075f,.014f)-.518f)<.00001f,"Continuous travel lost");
                left=Hand("QA left controller",InteractorHandedness.Left,out leftMotor);right=Hand("QA right controller",InteractorHandedness.Right,out rightMotor);leftPlayer=left.GetComponentInParent<HapticImpulsePlayer>();leftPlayer.amplitudeMultiplier=.5f;
                Prepare(RepairTask.Lever);lever=game.GetComponentInChildren<PlantLever>();lever.SetValue(.5f);left.transform.position=lever.transform.TransformPoint(Vector3.up*.28f);Select(left,lever);
                left.transform.position=lever.transform.TransformPoint(Quaternion.Euler(4,0,0)*Vector3.up*.28f);lever.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                Check(Mathf.Abs(lever.Value-.55f)<.0001f,"Lever did not catch actual hand-driven stop");Check(leftMotor.pulses==1&&rightMotor.pulses==0,"Detent not routed only to active hand");detentAmplitude=leftMotor.amplitude;Check(detentAmplitude>.04f&&detentAmplitude<.1f,"Existing haptic amplitude multiplier ignored");Wait(2,.12f);return;
            }
            if(stage==2)
            {
                before=leftMotor.pulses;for(int i=0;i<200;i++)lever.SetValue(.55f+Mathf.Sin(i)*.003f);Check(leftMotor.pulses==before&&Mathf.Abs(lever.Value-.55f)<.00001f,"Jitter causes repeated clicks");
                left.transform.position=lever.transform.TransformPoint(Quaternion.Euler(40,0,0)*Vector3.up*.28f);lever.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                Check(lever.Value>.999f&&leftMotor.pulses==before+1&&leftMotor.amplitude>detentAmplitude&&leftMotor.duration>.02f,"Endstop not distinct");Wait(3,.08f);return;
            }
            if(stage==3)
            {
                Release(left);before=leftMotor.pulses;lever.SetValue(.502f);Check(Mathf.Abs(lever.Value-.502f)<.00001f&&leftMotor.pulses==before,"Programmatic input snapped or vibrated");
                Prepare(RepairTask.Procedure);if(game.backupProcedure)game.Round.PressSwitch(3);game.Refresh();
                toggle=game.GetComponentsInChildren<PlantMechanicalSwitch>().First(s=>s.GetComponent<RepairInputButton>()!=null&&s.GetComponent<RepairInputButton>().index==0);initialOn=toggle.IsOn;PumpHand(0);step=game.Round.Step;Select(left,toggle.GetComponent<XRSimpleInteractable>());
                Check(game.Round.Step==step,"Switch fires on grab before travel");PumpHand(.4f);toggle.SendMessage("LateUpdate");Check(game.Round.Step==step,"Switch fires before threshold");Wait(4,.08f);return;
            }
            if(stage==4)
            {
                before=leftMotor.pulses;PumpHand(1);toggle.SendMessage("LateUpdate");Check(game.Round.Step==step+1&&toggle.IsOn!=initialOn,"Switch travel failed to commit game action");Check(leftMotor.pulses==before+1,"No switch snap impulse");heldCount=leftMotor.pulses;step=game.Round.Step;Wait(5,.45f);return;
            }
            if(stage==5)
            {
                Check(leftMotor.pulses==heldCount&&game.Round.Step==step,"Held switch repeats its action");Release(left);
                Prepare(RepairTask.Procedure);if(game.backupProcedure)game.Round.PressSwitch(3);game.Refresh();initialOn=toggle.IsOn;PumpHand(0);Select(left,toggle.GetComponent<XRSimpleInteractable>());step=game.Round.Step;PumpHand(.3f);toggle.SendMessage("LateUpdate");Release(left);Wait(6,.2f);return;
            }
            if(stage==6)
            {
                Check(game.Round.Step==step,"Partial gesture changed procedure");float expected=toggle.IsOn?toggle.onAngle:toggle.offAngle;Check(Quaternion.Angle(toggle.handle.localRotation,Quaternion.Euler(expected,0,0))<1,"Cancelled switch did not settle back");
                key=game.GetComponentsInChildren<PlantMechanicalSwitch>().First(s=>s.GetComponent<RepairAuxButton>()!=null&&s.GetComponent<RepairAuxButton>().action==RepairAuxAction.KeyOne);
                initialOn=key.IsOn;left.transform.position=key.handle.position+key.transform.up*.04f;left.transform.rotation=key.transform.rotation;Select(left,key.GetComponent<XRSimpleInteractable>());Check(key.IsOn==initialOn,"Key turns on grab");
                left.transform.rotation=key.transform.rotation*Quaternion.Euler(0,initialOn?-90:90,0);key.SendMessage("LateUpdate");Check(key.IsOn!=initialOn,"Wrist twist did not turn key");Release(left);
                Prepare(RepairTask.Valve);var valve=game.GetComponentInChildren<RepairValve>();game.Round.SetValve(.5f);valve.Knob.value=.5f;left.transform.position=valve.wheel.position+valve.transform.right*.15f;Select(left,valve.Knob);valve.Knob.value=.448f;
                Check(Mathf.Abs(valve.Value-.55f)<.0001f&&Mathf.Abs(valve.Knob.value-.45f)<.0001f,"Valve value/visual stop diverged");Release(left);
                var slider=game.GetComponentInChildren<RepairFlowSlider>();slider.SetValue(.65f);left.transform.position=slider.grip.position;Select(left,slider);slider.SetValue(.703f);Check(Mathf.Abs(slider.Value-.7f)<.0001f,"Flow slider stop missing");Release(left);Wait(7,.08f);return;
            }
            if(stage==7)
            {
                // Test the real XRI provider/channel routing, with the tracked-hand hierarchy explicitly active.
                var mode=UnityEngine.Object.FindAnyObjectByType<XRInputModalityManager>();Check(mode!=null&&mode.leftHand!=null,"No tracked hand hierarchy");bool wasActive=mode.leftHand.activeSelf;mode.leftHand.SetActive(true);
                var bare=Hand("QA bare hand",InteractorHandedness.Left,out var bareMotor);bare.transform.parent.SetParent(mode.leftHand.transform,false);
                Check(bare.gameObject.activeInHierarchy,"Bare hand test inactive");Check(!PlantMechanicalHaptics.Pulse(bare,.5f,.02f)&&bareMotor.pulses==0,"Bare hand vibrates an idle controller");mode.leftHand.SetActive(wasActive);UnityEngine.Object.Destroy(bare.transform.parent.gameObject);
                leftPlayer.enabled=false;before=leftMotor.pulses;Check(!PlantMechanicalHaptics.Pulse(left,.3f,.02f)&&leftMotor.pulses==before,"Disabled haptic player bypassed");leftPlayer.enabled=true;
                radio=game.GetComponentInChildren<RadioPlayer>();volume=radio.GetComponentInChildren<PlantRadioVolumeKnob>();Check(volume!=null,"Radio potentiometer missing");
                right.transform.position=new Vector3(.2f,1.7f,-1);Select(right,radio.GetComponent<XRGrabInteractable>());Wait(8,.2f);return;
            }
            if(stage==8)
            {
                int track=radio.Track;radio.ToggleMute();bool mute=radio.Muted;Check(mute,"Radio mute setup failed");
                var knob=volume.GetComponent<XRKnob>();left.transform.SetPositionAndRotation(volume.handle.position+volume.transform.up*.03f,volume.transform.rotation);Select(left,knob);before=leftMotor.pulses;int other=rightMotor.pulses;knob.value=.503f;
                Check(Mathf.Abs(radio.Volume-.5f)<.0001f&&Mathf.Abs(knob.value-.5f)<.0001f,"Radio volume stop failed");Check(radio.Muted==mute&&radio.Track==track,"Volume changes mute or track");Check(leftMotor.pulses==before+1&&rightMotor.pulses==other,"Volume pulses both hands");
                knob.value=.502f;Check(leftMotor.pulses==before+1,"Stationary potentiometer repeats haptics");Release(left);Release(right);radio.SetVolume(.37f);Check(Mathf.Abs(radio.Volume-.37f)<.00001f,"External volume forcibly quantized");Wait(9,.08f);return;
            }
            if(stage==9)
            {
                before=leftMotor.pulses;count=rightMotor.pulses;var button=radio.nextButton.GetComponent<XRSimpleInteractable>();left.transform.position=button.transform.position;Select(left,button);Check(leftMotor.pulses==before+1,"Button click has no synchronous impulse");
                Check(!PlantMechanicalHaptics.Pulse(left,.3f,.02f)&&leftMotor.pulses==before+1,"Global hand cooldown missing");Check(PlantMechanicalHaptics.Pulse(right,.3f,.02f)&&rightMotor.pulses==count+1,"Independent right channel blocked");Release(left);
                Check(!exception,"Runtime exception during mechanical QA");
                Debug.Log("MECHANICAL_QA_PASS: hand-driven lever detent, jitter hysteresis, stronger endpoint, continuous unselected values, switch threshold/single commit/cancel return, wrist key, valve visual/value sync, flow stops, held-radio volume/mute isolation, real XRI provider payload/multiplier, active-hand routing, bare-hand suppression, disabled-player respect and per-hand debounce. Controller motor sensation still requires Quest testing.");
                SessionState.SetBool("MechanicalQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool("MechanicalQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
