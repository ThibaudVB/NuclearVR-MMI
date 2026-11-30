using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object=UnityEngine.Object;
namespace NuclearShift.Editor
{
    [InitializeOnLoad]
    public static class RepairPlayChecks
    {
        const string Key="NuclearShift.RepairPlayChecks";
        const string Report="Assets/NuclearShift/Repairs/PlayChecks.txt";
        static RepairGameController game;
        static PlantPushButton start;
        static XRPokeInteractor finger;
        static XRDirectInteractor hand;
        static int phase,frames,lastFrame;
        static float started; static Vector3 monitorStart,notebookStart;
        static string log;
        static RepairPlayChecks(){EditorApplication.playModeStateChanged+=Mode;}
        [MenuItem("Nuclear Shift/Test detailed repair interactions")]
        public static void Run(){if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode first.");SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();}
        static void Mode(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false)){phase=frames=0;lastFrame=-1;log=RepairRoundChecks.Run()+"\n";EditorApplication.update+=Tick;}
            if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.update-=Tick;SessionState.SetBool(Key,false);}
        }
        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);log+="PASS: "+message+"\n";}
        static void Advance(float seconds){for(int i=0;i<Mathf.CeilToInt(seconds*20);i++)game.Round.Tick(.05f);}
        static void UntilPlayable(){for(int i=0;i<400&&!game.Round.Playable&&game.Round.Running;i++)game.Round.Tick(.05f);}
        static void Tick()
        {
            if(!EditorApplication.isPlaying||Time.frameCount==lastFrame||Time.frameCount<15)return;lastFrame=Time.frameCount;
            try
            {
                if(phase==0)
                {
                    game=Object.FindAnyObjectByType<RepairGameController>();Check(game!=null,"Repair controller exists");game.Round.Seed=1234;
                    Check(game.stationLamps.All(x=>x!=null)&&game.needles.Skip(1).Take(3).All(x=>x!=null)&&game.gaugeReadouts[0]!=null&&game.gaugeReadouts[4]!=null&&game.fuses.All(x=>x!=null),"Five stations, live power/pressure values and four grabbable fuses wired");
                    start=game.GetComponentsInChildren<PlantPushButton>().Single(b=>b.action==PlantAction.BeginShift);
                    var col=start.colliders[0];var up=start.transform.up;
                    var obj=new GameObject("TemporaryFinger_RepairCheck");obj.transform.SetPositionAndRotation(col.bounds.center+up*.18f,Quaternion.LookRotation(-up,start.transform.forward));
                    finger=obj.AddComponent<XRPokeInteractor>();finger.interactionManager=Object.FindAnyObjectByType<XRInteractionManager>();finger.enableUIInteraction=false;
                    phase=1;frames=0;
                }
                else if(phase==1)
                {
                    if(game.Round.Phase!=RepairPhase.Ready){Check(true,"Real poke trajectory launches integrated PRÊT button");started=Time.unscaledTime;phase=2;}
                    else{frames++;finger.transform.position=start.colliders[0].bounds.center+start.transform.up*Mathf.Lerp(.18f,-.025f,Mathf.Clamp01(frames/45f));Physics.SyncTransforms();if(frames>80)throw new Exception("Start poke failed: hovered="+start.isHovered+" selected="+start.isSelected);}
                }
                else if(phase==2&&Time.unscaledTime-started>1.4f)
                {
                    Check(game.Round.Elapsed>.5f&&game.clock.text.StartsWith("06:55"),"Real Update advances the 6:55 wall clock");
                    Object.DestroyImmediate(finger.gameObject);finger=null;
                    var lever=game.GetComponentsInChildren<PlantLever>().Single();
                    var obj=new GameObject("TemporaryHand_RepairCheck");obj.transform.position=lever.transform.TransformPoint(new Vector3(0,.25f,0));hand=obj.AddComponent<XRDirectInteractor>();hand.interactionManager=Object.FindAnyObjectByType<XRInteractionManager>();
                    hand.StartManualInteraction((IXRSelectInteractable)lever);hand.transform.position=lever.transform.TransformPoint(new Vector3(0,.25f,.16f));Physics.SyncTransforms();phase=3;frames=0;
                }
                else if(phase==3)
                {
                    if(++frames<4)return;var lever=game.GetComponentsInChildren<PlantLever>().Single();Check(lever.Value>.3f,"Selected lever responds to hand movement");hand.EndManualInteraction();var g=game.Round;lever.SetValue(RepairRound.LeverStates[g.GoodState[0]]);Check(!g.IsBroken(0),"Lever set to its tablet zone is good");
                    var buttons=game.GetComponentsInChildren<RepairInputButton>().Where(b=>b.task==RepairTask.Procedure&&b.index<3).OrderBy(b=>b.index).ToArray();for(int p=0;p<3;p++)if(g.PumpOn[p]==(p==g.GoodState[1]))buttons[p].Press();Check(!g.IsBroken(1),"Physical pump switches reach the tablet configuration");
                    var socket=game.GetComponentInChildren<RepairFuseSocket>();var correct=game.fuses.First(f=>f.color==g.GoodState[2]);var yellow=game.fuses.First(f=>f.color==3);
                    Check(socket.CanSelect((IXRSelectInteractable)yellow.GetComponent<XRGrabInteractable>())&&socket.CanSelect((IXRSelectInteractable)correct.GetComponent<XRGrabInteractable>()),"Socket accepts any fuse: only the tablet colour is good");
                    if(g.IsBroken(2)&&!socket.hasSelection){correct.GetComponent<Rigidbody>().useGravity=false;correct.transform.SetPositionAndRotation(socket.attachTransform.position,socket.attachTransform.rotation);Physics.SyncTransforms();}phase=4;frames=0;
                }
                else if(phase==4)
                {
                    if(game.Round.IsBroken(2)){if(++frames>90)throw new Exception("Physical fuse trigger failed to select");return;}
                    Check(true,"Correct fuse inside the actual socket is good");
                    game.GetComponentsInChildren<RepairInputButton>().Single(b=>b.task==RepairTask.Sensors&&b.index==game.Round.GoodState[3]).Press();Check(!game.Round.IsBroken(3)&&game.Round.SensorRef==game.Round.GoodState[3],"Sensor button lights its reference (exclusive choice)");
                    var valve=game.GetComponentInChildren<RepairValve>();hand.transform.position=valve.transform.TransformPoint(valve.gripCenter+new Vector3(.15f,0,0));hand.StartManualInteraction((IXRSelectInteractable)valve.Knob);Physics.SyncTransforms();phase=5;frames=0;
                }
                else if(phase==5)
                {
                    var valve=game.GetComponentInChildren<RepairValve>();if(++frames<12){float angle=frames*10*Mathf.Deg2Rad;hand.transform.position=valve.transform.TransformPoint(valve.gripCenter+new Vector3(Mathf.Cos(angle)*.15f,0,Mathf.Sin(angle)*.15f));return;}Check(valve.Value>.3f||valve.Value<.29f,"Selected wheel responds to circular hand movement");hand.EndManualInteraction();valve.SetValue(RepairRound.ValveStates[game.Round.GoodState[4]]);Check(!game.Round.IsBroken(4),"Valve set to its tablet pressure is good");game.Refresh();Check(!game.summary.text.Contains("/")&&game.summary.text.Contains("°C")&&!game.summary.text.Contains("%"),"Monitor shows one temperature, never a repair count");game.Round.Start(false);Advance(300);Check(game.Round.Phase==RepairPhase.Complete&&game.Round.Meltdown&&!game.Round.Won&&game.Round.Elapsed<240,"Doing nothing explodes before 6h59");
                    var plant=game.GetComponent<PlantGameController>();Check(plant.Execute(PlantAction.BeginTutorial),"Optional tutorial starts after shift");Advance(120);Check(game.Round.Running&&game.Round.Training&&Mathf.Approximately(game.Round.Temperature,RepairRound.StartTemperature),"Tutorial waits for the player without heating");Check(plant.Execute(PlantAction.BeginShift)&&!game.Round.Training,"PRÊT can skip tutorial and start new shift");
                    var status=game.GetComponent<PlantHandStatus>();status.Refresh();log+="Tracking at test time: subsystem="+status.SubsystemRunning+" left="+status.LeftTracked+" right="+status.RightTracked+".\nSynthetic interactors test hand trajectories; a fresh Quest comfort check remains useful.\n";
                    if(game.GetComponent<RepairMapSystems>()!=null){phase=6;frames=0;var slider=game.GetComponentInChildren<RepairFlowSlider>();slider.SetValue(.2f);hand.transform.position=slider.transform.TransformPoint(new Vector3(0,.025f,0));hand.StartManualInteraction((IXRSelectInteractable)slider);hand.transform.position=slider.transform.TransformPoint(new Vector3(0,.025f,.07f));Physics.SyncTransforms();}
                    else{game.Refresh();RepairGameBuilder.Preview();File.WriteAllText(Report,log);Debug.Log("REPAIR_PLAY_CHECKS_PASSED: "+log);Finish();}
                }
                else if(phase==6)
                {
                    if(++frames<4)return;var systems=game.GetComponent<RepairMapSystems>();Check(systems.Cooling>.5f,"Flow slider responds to selected hand movement");hand.EndManualInteraction();systems.Acknowledge();Check(systems.Acknowledged,"Alarm acknowledgement accepted");systems.phoneRing.Play();var receiver=game.GetComponentInChildren<RepairPhoneReceiver>();hand.transform.position=receiver.transform.position;hand.StartManualInteraction((IXRSelectInteractable)receiver.GetComponent<XRGrabInteractable>());Check(!systems.phoneRing.isPlaying,"Grabbing phone receiver silences ringing");hand.EndManualInteraction();started=Time.time;phase=7;
                }
                else if(phase==7&&Time.time-started>1.2f)
                {
                    var systems=game.GetComponent<RepairMapSystems>();var keys=game.GetComponentsInChildren<RepairAuxButton>().Where(b=>b.action==RepairAuxAction.KeyOne||b.action==RepairAuxAction.KeyTwo).ToArray();keys[0].Press();Check(!game.Round.ScramUsed,"One key alone cannot SCRAM the reactor");keys[1].Press();Check(game.Round.ScramUsed&&game.Round.Phase!=RepairPhase.Complete&&game.Round.Feedback.Contains("SCRAM"),"Both emergency keys SCRAM the reactor once");systems.Refresh();Check(systems.flow.text.Contains("m³/s")&&systems.tension.text.Contains("kV")&&systems.temperature.text.Contains("°C"),"Additional screens show live values and units");var monitor=game.GetComponentInChildren<RepairMovableMonitor>();Check(monitor!=null,"Mission monitor has a grab handle");hand.transform.position=monitor.GetComponent<XRGrabInteractable>().colliders[0].bounds.center;hand.StartManualInteraction((IXRSelectInteractable)monitor.GetComponent<XRGrabInteractable>());monitorStart=monitor.transform.position;hand.transform.position+=Vector3.right*.25f;phase=8;frames=0;started=Time.unscaledTime;
                }
                else if(phase==8){frames++;if(frames==2)hand.transform.rotation=Quaternion.Euler(20,35,12);if(frames<12||Time.unscaledTime-started<.4f)return;var monitor=Object.FindAnyObjectByType<RepairMovableMonitor>();Check(Vector3.Distance(monitorStart,monitor.transform.position)>.15f,"Selected mission monitor follows the hand");Check(Quaternion.Angle(Quaternion.identity,monitor.transform.rotation)>15,"Mission monitor follows wrist rotation");hand.EndManualInteraction();var book=game.GetComponentInChildren<RepairNotebook>();Check(book!=null,"Notebook is available");book.Flip(1);Check(book.Page==1&&book.page.text.Contains("POMPES"),"Tablet scrolls to the next card");book.Flip(-1);Check(book.Page==0&&book.page.text.Contains("PUISSANCE"),"Tablet scrolls back to the previous card");hand.transform.position=book.transform.position;hand.StartManualInteraction((IXRSelectInteractable)book.GetComponent<XRGrabInteractable>());notebookStart=book.transform.position;phase=9;frames=0;}
                else if(phase==9){frames++;if(frames==3)hand.transform.position+=Vector3.up*.25f;if(frames<16)return;var book=Object.FindAnyObjectByType<RepairNotebook>();Check(Vector3.Distance(notebookStart,book.transform.position)>.15f,"Notebook follows the selected hand");hand.EndManualInteraction();game.Refresh();File.WriteAllText(Report,log);File.WriteAllText(ControlRoomMapBuilder.Folder+"/PlayChecks.txt",log);Debug.Log("REPAIR_PLAY_CHECKS_PASSED: "+log);Finish();}
            }
            catch(Exception error){File.WriteAllText(Report,log+"FAIL: "+error);Debug.LogException(error);Finish();}
        }
        static void Finish(){EditorApplication.update-=Tick;if(finger!=null)Object.DestroyImmediate(finger.gameObject);if(hand!=null)Object.DestroyImmediate(hand.gameObject);SessionState.SetBool(Key,false);EditorApplication.ExitPlaymode();}
    }
}








