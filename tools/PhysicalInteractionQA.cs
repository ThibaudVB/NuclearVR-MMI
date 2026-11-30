using System;
using System.Collections.Generic;
using System.Linq;
using NuclearShift;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class PhysicalQAHand : XRBaseInteractor
{
    public XRBaseInteractable target;
    public bool selecting;
    public override bool isSelectActive => selecting;
    public override void GetValidTargets(List<IXRInteractable> targets) { targets.Clear(); if(target!=null)targets.Add(target); }
}
public static class PhysicalInteractionQA
{
    static int stage, frame, motionFrames;
    static float until;
    static bool exception;
    static PhysicalQAHand hand;
    static XRInteractionManager manager;
    static PlantPhysicalProp radio;
    static XRGrabInteractable grab;
    static Rigidbody body;
    static PlantLever lever;
    static XRPokeInteractor poke;
    static PlantButtonStroke stroke;
    static PlantPhysicalProp fuseProp;
    static XRSocketInteractor socket;
    static int clicks;
    static Vector3 contact, direction;
    [InitializeOnLoadMethod] static void Resume(){if(SessionState.GetBool("PhysicalQA",false))EditorApplication.update+=Tick;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");SessionState.SetBool("PhysicalQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();}
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Wait(int next,float delay){Debug.Log("PHYSICAL_QA_STAGE "+next);stage=next;until=Time.time+delay;}
    static void Select(XRBaseInteractable target){hand.target=target;hand.selecting=true;manager.SelectEnter(hand,(IXRSelectInteractable)target);}
    static void Release(){hand.selecting=false;hand.target=null;if(hand.hasSelection)manager.SelectExit(hand,hand.firstInteractableSelected);}
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(stage==0)
            {
                Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception&&!s.Contains("UnityEditor.Search."))exception=true;};
                Wait(1,.7f);return;
            }
            if(frame==Time.frameCount||Time.time<until)return;frame=Time.frameCount;
            if(stage==1)
            {
                var props=UnityEngine.Object.FindObjectsByType<PlantPhysicalProp>(FindObjectsSortMode.None);
                Check(props.Length==8,"Expected 8 active physical props, found "+props.Length);
                foreach(var p in props){var g=p.GetComponent<XRGrabInteractable>();bool monitor=p.GetComponent<RepairMovableMonitor>()!=null;Check(g.throwOnDetach==!monitor&&g.forceGravityOnDetach==!monitor,"Unexpected throw configuration: "+p.name);Check(g.GetComponent<PlantGripPose>()!=null,"Missing grip pose");}
                Check(UnityEngine.Object.FindAnyObjectByType<RepairPhoneReceiver>()!=null,"Telephone still inactive");
                radio=props.First(p=>p.GetComponent<RadioPlayer>()!=null);grab=radio.GetComponent<XRGrabInteractable>();body=radio.GetComponent<Rigidbody>();
                Check(radio.Docked,"Radio fell off initial support");Check(radio.GetComponent<BoxCollider>().size.magnitude<.5f,"Oversized radio collision");
                manager=UnityEngine.Object.FindAnyObjectByType<XRInteractionManager>();
                hand=new GameObject("QA right hand").AddComponent<PhysicalQAHand>();hand.interactionManager=manager;hand.handedness=InteractorHandedness.Right;
                hand.transform.SetPositionAndRotation(new Vector3(0,1.8f,-1.2f),Quaternion.identity);
                Select(grab);Wait(2,.6f);return;
            }
            if(stage==2)
            {
                Check(grab.isSelected&&!radio.Docked,"Pickup did not release support");
                var pose=grab.GetComponent<PlantGripPose>();
                Check(Vector3.Distance(grab.transform.TransformPoint(pose.gripPosition),hand.transform.position)<.08f,"Radio handle not aligned to hand");
                Check(body.constraints==RigidbodyConstraints.None&&!body.isKinematic,"Held body cannot collide");
                motionFrames=0;stage=3;
            }
            if(stage==3)
            {
                hand.transform.position+=new Vector3(.035f,.012f,0);motionFrames++;
                if(motionFrames<12)return;
                Release();Wait(4,.045f);return;
            }
            if(stage==4)
            {
                Check(!body.isKinematic&&body.useGravity&&!grab.isSelected,"Release left floating/kinematic object");
                Check(body.linearVelocity.magnitude>.15f,"XRI did not apply throw velocity: "+body.linearVelocity);
                Check(!radio.Returning,"Thrown object returned immediately");Wait(5,1.5f);return;
            }
            if(stage==5)
            {
                Check(!radio.Docked&&!radio.Returning,"Object was recalled instead of resting on floor");
                Check(body.position.y>-.08f&&body.position.y<.4f,"Floor did not catch thrown radio: "+body.position);
                Check(radio.ReturnToSupport(),"Explicit return refused");Wait(6,3);return;
            }
            if(stage==6)
            {
                Check(radio.Docked&&Vector3.Distance(body.position,radio.support.position)<.005f,"Return did not settle at exact support pose: "+body.position);
                Select(grab);Check(!radio.ReturnToSupport(),"Held object was recalled");Wait(7,.15f);return;
            }
            if(stage==7)
            {
                // Deliberately release slowly within the authored support volume.
                body.position=radio.support.position+Vector3.up*.02f;body.rotation=radio.support.rotation;body.linearVelocity=body.angularVelocity=Vector3.zero;
                Release();Wait(8,.5f);return;
            }
            if(stage==8)
            {
                Check(radio.Docked,"Slow release near support did not dock");
                var phone=UnityEngine.Object.FindAnyObjectByType<RepairPhoneReceiver>();
                var phoneGrab=phone.GetComponent<XRGrabInteractable>();var phonePose=phone.GetComponent<PlantGripPose>();
                foreach(var side in new[]{InteractorHandedness.Left,InteractorHandedness.Right})
                {
                    hand.handedness=side;Select(phoneGrab);var target=Pose.identity;var scale=Vector3.one;phonePose.Process(phoneGrab,XRInteractionUpdateOrder.UpdatePhase.Dynamic,ref target,ref scale);
                    var local=Quaternion.Euler(side==InteractorHandedness.Left?phonePose.leftEuler:phonePose.rightEuler);
                    Check(Quaternion.Angle(target.rotation*local,hand.transform.rotation)<.1f,"Phone grip orientation wrong for "+side);Release();
                }
                phone.GetComponent<PlantPhysicalProp>().ReturnToSupport();
                lever=UnityEngine.Object.FindAnyObjectByType<PlantLever>();
                var round=lever.game.repairs.Round;round.Deterministic=true;round.Start(true);for(int i=0;i<200&&!(round.Playable&&round.Task==RepairTask.Lever);i++)round.Tick(.1f);Check(round.Playable&&round.Task==RepairTask.Lever,"No active lever task");lever.SetValue(.5f);
                hand.transform.position=lever.transform.TransformPoint(new Vector3(0,.27f,0));Select(lever);
                hand.transform.position=lever.transform.TransformPoint(Quaternion.Euler(65,0,0)*new Vector3(0,.27f,0));
                lever.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);Check(lever.Value>.99f,"Lever did not follow pull to top stop");
                hand.transform.position=lever.transform.TransformPoint(Quaternion.Euler(-65,0,0)*new Vector3(0,.27f,0));
                lever.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);Check(lever.Value<.01f,"Lever did not follow push to bottom stop");Release();
                stroke=UnityEngine.Object.FindObjectsByType<PlantButtonStroke>(FindObjectsSortMode.None).First(s=>s.GetComponent<RadioPlayer>()==null&&s.GetComponentInParent<RadioPlayer>()!=null);
                var interactable=stroke.GetComponent<XRSimpleInteractable>();interactable.selectEntered.AddListener(_=>clicks++);
                poke=new GameObject("QA finger").AddComponent<XRPokeInteractor>();poke.interactionManager=manager;
                Check(!stroke.GetComponent<XRPokeFilter>().enabled,"Legacy depth filter still active");
                contact=stroke.transform.TransformPoint(stroke.surfacePoint);direction=stroke.cap.parent.TransformVector(stroke.localDirection.normalized*stroke.travel);
                poke.transform.position=contact-direction.normalized*.015f;manager.HoverEnter((IXRHoverInteractor)poke,(IXRHoverInteractable)interactable);Wait(9,.05f);return;
            }
            if(stage==9)
            {
                var input=stroke.GetComponent<XRSimpleInteractable>();
                poke.transform.position=contact-direction.normalized*.015f;
                Check(!stroke.Process(poke,input),"Button activated before touching face");
                poke.transform.position=contact+direction*.5f;
                Check(!stroke.Process(poke,input),"Button fires at half travel");
                Check(Mathf.Abs(stroke.DepressionAt(poke.transform.position)-.5f)<.02f,"Half travel not geometric");
                stroke.ApplyDepression(.5f);Check(Mathf.Abs(stroke.Depression-.5f)<.01f,"Cap did not follow finger");
                poke.transform.position=contact+direction*.9f;
                Check(stroke.Process(poke,input),"Full press did not pass filter");
                
                manager.SelectEnter((IXRSelectInteractor)poke,(IXRSelectInteractable)input);Wait(10,.1f);return;
            }
            if(stage==10)
            {
                Check(clicks==1,"Press caused duplicate action: "+clicks);
                poke.transform.position=contact-direction.normalized*.03f;
                if(poke.hasSelection)manager.SelectExit(poke,poke.firstInteractableSelected);
                var input=stroke.GetComponent<XRSimpleInteractable>();manager.HoverExit((IXRHoverInteractor)poke,(IXRHoverInteractable)input);poke.enabled=false;
                Wait(11,.35f);return;
            }
            if(stage==11)
            {
                Check(stroke.Depression<.01f,"Button failed to spring back");Check(!exception,"Runtime exception in physical interactions");
                Debug.Log("PHYSICAL_QA_PASS: 8 props, radio collision, handle alignment, two-hand phone poses, actual XRI release velocity, floor collision without recall, support return, held return refusal, slow docking, lever travel/endstops, geometric button threshold, single action and spring return.");
                
                var fuse=UnityEngine.Object.FindObjectsByType<RepairFuse>(FindObjectsSortMode.None).First();fuseProp=fuse.GetComponent<PlantPhysicalProp>();var fg=fuse.GetComponent<XRGrabInteractable>();
                var sg=new GameObject("QA socket");sg.SetActive(false);sg.AddComponent<SphereCollider>().isTrigger=true;socket=sg.AddComponent<XRSocketInteractor>();socket.interactionManager=manager;socket.socketActive=false;sg.transform.position=new Vector3(0,1.4f,-1);sg.SetActive(true);
                manager.SelectEnter((IXRSelectInteractor)socket,(IXRSelectInteractable)fg);
                Check(fg.isSelected&&fg.GetComponent<Rigidbody>().isKinematic,"Socket fuse was left dynamic");
                Check(!fuseProp.ReturnToSupport(),"Socket-held fuse was recalled");
                var pose=Pose.identity;var scale=Vector3.one;fg.GetComponent<PlantGripPose>().Process(fg,XRInteractionUpdateOrder.UpdatePhase.Dynamic,ref pose,ref scale);
                Check(Vector3.Distance(pose.position,socket.GetAttachTransform(fg).position)<.001f&&Quaternion.Angle(pose.rotation,socket.GetAttachTransform(fg).rotation)<.1f,"Hand pose corrupted fuse insertion pose");
                manager.SelectExit((IXRSelectInteractor)socket,(IXRSelectInteractable)fg);
                Wait(12,.1f);return;
            }
            if(stage==12)
            {
                Select(fuseProp.GetComponent<XRGrabInteractable>());Release();
                var fb=fuseProp.GetComponent<Rigidbody>();fb.position=new Vector3(0,-3,-1);fb.transform.position=fb.position;fb.linearVelocity=Vector3.zero;Physics.SyncTransforms();Wait(13,2.2f);return;
            }
            if(stage==13)
            {
                Check(fuseProp.Docked&&Vector3.Distance(fuseProp.transform.position,fuseProp.support.position)<.01f,"Lost fuse was not rescued: pos="+fuseProp.transform.position+" docked="+fuseProp.Docked+" returning="+fuseProp.Returning+" selected="+fuseProp.GetComponent<XRGrabInteractable>().isSelected+" threshold="+fuseProp.lostHeight);
                Select(grab);Release();radio.ReturnToSupport();Check(radio.Returning,"Return did not begin");Select(grab);
                Check(!radio.Returning&&grab.isSelected&&grab.throwOnDetach&&!body.isKinematic,"Regrab did not interrupt return cleanly");Release();
                Check(!stroke.Process(poke,stroke.GetComponent<XRSimpleInteractable>()),"Withdrawn poke selected button");
                Debug.Log("PHYSICAL_SOCKET_QA_PASS: socket insertion pose preserved, socket-held body stable, no recall while inserted, lost fuse rescue, interrupted return can be regrabbed and thrown.");
                SessionState.SetBool("PhysicalQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool("PhysicalQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
