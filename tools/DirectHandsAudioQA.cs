using System;
using System.Collections;
using System.Linq;
using NuclearShift;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object=UnityEngine.Object;

public sealed class ContactQAHand:NearFarInteractor {public bool selecting;public override bool isSelectActive=>selecting;}
public static class DirectHandsAudioQA
{
 static IEnumerator run;static float until;static int frame,frames;static string key;static bool capture;
 [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("DirectQA",false))EditorApplication.update+=Tick;}
 public static void RunAudio(){SessionState.SetBool("DirectAudioOnly",true);Run();}
 public static void Run()
 {
  var path=AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_DirectQA.unity");
  AssetDatabase.CopyAsset("Assets/NuclearShift/Outdoor/NuclearPlant.unity",path);EditorSceneManager.OpenScene(path);
  var prefs=Object.FindAnyObjectByType<PlantPlayerSettings>();prefs.storageKey="NuclearShift.DirectQA."+Guid.NewGuid().ToString("N");
  SessionState.SetString("DirectQAKey",prefs.storageKey);EditorSceneManager.SaveScene(prefs.gameObject.scene);
  SessionState.SetBool("DirectQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
 }
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Finish(int result){foreach(var hand in Object.FindObjectsByType<ContactQAHand>(FindObjectsSortMode.None)){if(hand.hasSelection)hand.interactionManager.SelectExit((IXRSelectInteractor)hand,hand.firstInteractableSelected);hand.gameObject.SetActive(false);}if(PlantPlayerSettings.Current!=null)PlantPlayerSettings.Current.SaveNow();if(capture)AudioRenderer.Stop();Time.captureFramerate=0;PlayerPrefs.DeleteKey(SessionState.GetString("DirectQAKey",""));PlayerPrefs.Save();SessionState.SetBool("DirectQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(result);}
 static void Tick()
 {
  if(!EditorApplication.isPlaying||EditorApplication.isCompiling||frame==Time.frameCount)return;frame=Time.frameCount;
  if(++frames<10||Time.unscaledTime<until)return;
  try{if(run==null)run=Tests();if(!run.MoveNext()){Finish(0);return;}until=Time.unscaledTime+(run.Current is float delay?delay:0);}
  catch(Exception e){Debug.LogException(e);Finish(1);}
 }
 static IEnumerator CaptureEnergy(Action<float> result)
 {
  double sum=0;int count=0;
  for(int step=0;step<24;step++)
  {
   yield return 0f;
   int samples=AudioRenderer.GetSampleCountForCaptureFrame();if(samples<=0)continue;
   using(var data=new NativeArray<float>(samples*2,Allocator.Temp))
   {
    Check(AudioRenderer.Render(data),"Native audio render failed");
    if(step<4)continue;
    foreach(float value in data){sum+=value*value;count++;}
   }
  }
  result(count==0?float.NaN:Mathf.Sqrt((float)(sum/count)));
 }
 static IEnumerator Tests()
 {
  key=SessionState.GetString("DirectQAKey","");var menu=Object.FindAnyObjectByType<PlantMenuController>();var prefs=menu.settings;
  Check(prefs.storageKey==key,"Real player settings used");prefs.ResetDefaults();
  var listeners=Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Where(l=>l.isActiveAndEnabled).ToArray();
  Check(listeners.Length==1&&listeners[0].gameObject==menu.playerCamera.gameObject,"Expected one active headset listener");
  if(SessionState.GetBool("DirectAudioOnly",false))
  {
   SessionState.SetBool("DirectAudioOnly",false);var audio=AudioTests(prefs);while(audio.MoveNext())yield return audio.Current;yield break;
  }
  var nearHands=menu.xrRoot.GetComponentsInChildren<NearFarInteractor>(true);
  Check(nearHands.Length==4&&nearHands.All(h=>h.enableNearCasting&&h.enableFarCasting),"Hand and controller rays must stay enabled");
  Check(menu.xrRoot.GetComponentsInChildren<CurveVisualController>(true).Where(v=>v.curveInteractionDataProvider is NearFarInteractor).All(v=>!v.enabled&& !v.lineRenderer.enabled),"Grab beams still visible");
  var manager=Object.FindAnyObjectByType<XRInteractionManager>();
  var fingerGO=new GameObject("QA index finger");fingerGO.SetActive(false);var finger=fingerGO.AddComponent<XRPokeInteractor>();finger.interactionManager=manager;
  var settingsButton=menu.GetComponentsInChildren<PlantMenuControl>(true).First(c=>c.command==PlantMenuCommand.Settings);
  Vector3 face=settingsButton.face.transform.position;Vector3 forward=menu.window.forward;
  finger.transform.SetPositionAndRotation(face-forward*.045f,menu.window.rotation);fingerGO.SetActive(true);
  Canvas.ForceUpdateCanvases();yield return .3f;
  if(finger.TryGetUIModel(out var before))Debug.Log("UI_BEFORE "+before.position+" ray="+before.currentRaycast.gameObject+" select="+before.select+" face="+face);
  for(int step=1;step<=24;step++){finger.transform.position=face+forward*Mathf.Lerp(-.045f,.008f,step/24f);yield return 0f;}yield return .15f;
  if(finger.TryGetUIModel(out var after))Debug.Log("UI_AFTER "+after.position+" ray="+after.currentRaycast.gameObject+" select="+after.select+" page="+menu.Page);
  Check(menu.Page=="settings","Automatic XR finger UI press did not open settings, UI module="+UnityEngine.EventSystems.EventSystem.current.currentInputModule);
  finger.transform.position=face-forward*.18f;yield return .15f;menu.Close();
  var dock=menu.accessDock.GetComponentInChildren<PlantMenuControl>();
  face=dock.face.transform.position;forward=menu.accessDock.transform.forward;
  finger.transform.SetPositionAndRotation(face-forward*.045f,menu.accessDock.transform.rotation);yield return .2f;
  for(int step=1;step<=24;step++){finger.transform.position=face+forward*Mathf.Lerp(-.045f,.008f,step/24f);yield return 0f;}yield return .15f;
  Check(menu.Visible&&menu.Page=="home","Finger cannot reopen the menu at its dock");menu.Close();
  Debug.Log("DIRECT_UI_PASS: actual XRPokeInteractor and XRUIInputModule, no synthetic pointer/select events.");
  var stroke=menu.game.GetComponentsInChildren<PlantButtonStroke>().First(s=>s.GetComponentInParent<RadioPlayer>()!=null);
  var button=stroke.GetComponent<XRSimpleInteractable>();int clicks=0;button.selectEntered.AddListener(_=>clicks++);
  Vector3 surface=stroke.transform.TransformPoint(stroke.surfacePoint),travel=stroke.cap.parent.TransformVector(stroke.localDirection.normalized*stroke.travel);
  finger.transform.SetPositionAndRotation(surface-travel.normalized*.012f,Quaternion.LookRotation(travel.normalized));yield return .2f;
  Check(clicks==0,"World button activated before contact");
  finger.transform.position=surface+travel*.5f;yield return .2f;Check(clicks==0,"World button activated before full stroke");
  finger.transform.position=surface+travel*.92f;yield return .2f;Check(clicks==1,"Automatic world poke press count="+clicks);
  yield return .2f;Check(clicks==1,"Held finger repeated the world action");
  finger.transform.position=surface-travel.normalized*.05f;yield return .2f;Check(stroke.Depression<.05f,"Button did not spring back");fingerGO.SetActive(false);
  Debug.Log("DIRECT_POKE_PASS: physical query, geometric stroke, one action, release.");
  var radio=menu.game.GetComponentInChildren<RadioPlayer>();var prop=radio.GetComponent<PlantPhysicalProp>();var grab=radio.GetComponent<XRGrabInteractable>();
  var handGO=new GameObject("QA near hand");handGO.SetActive(false);var hand=handGO.AddComponent<ContactQAHand>();hand.interactionManager=manager;hand.enableFarCasting=false;hand.enableNearCasting=true;hand.enableUIInteraction=false;
  var collider=grab.colliders[0];var center=collider.bounds.center;
  hand.transform.position=center+Vector3.back*1.5f;hand.selecting=true;handGO.SetActive(true);((SphereInteractionCaster)hand.nearInteractionCaster).castRadius=.04f;yield return .3f;
  Check(!grab.isSelected,"Radio selected from a distance");
  hand.selecting=false;hand.transform.position=grab.transform.TransformPoint(grab.GetComponent<PlantGripPose>().gripPosition);yield return .2f;
  var targets=new System.Collections.Generic.List<IXRInteractable>();hand.GetValidTargets(targets);Debug.Log("NEAR_TARGETS "+string.Join(",",targets.Select(t=>t.transform.name))+" hand="+hand.transform.position+" cast="+((SphereInteractionCaster)hand.nearInteractionCaster).effectiveCastOrigin.position+" radio="+grab.transform.TransformPoint(grab.GetComponent<PlantGripPose>().gripPosition));
  hand.selecting=true;yield return .3f;Check(grab.isSelected&&hand.firstInteractableSelected==grab,"Nearby hand did not grab radio");
  Check(!stroke.Process(hand,button),"Pinch can activate a finger-only button");
  hand.transform.position+=new Vector3(.035f,.04f,-.2f);yield return .15f;hand.selecting=false;yield return .15f;
  Check(!grab.isSelected&&prop.GetComponent<Rigidbody>().useGravity&&!prop.GetComponent<Rigidbody>().isKinematic,"Radio release lost throw physics");handGO.SetActive(false);
  Debug.Log("DIRECT_GRAB_PASS: actual near caster and manager; distance rejected, near pickup and physical release retained.");
  var monitor=menu.game.GetComponentInChildren<RepairMovableMonitor>();var mg=monitor.GetComponent<XRGrabInteractable>();var body=monitor.GetComponent<Rigidbody>();
  Check(!body.useGravity&&body.isKinematic&&!mg.throwOnDetach&&!mg.forceGravityOnDetach,"Display can fall or be thrown");
  hand.selecting=false;hand.transform.position=mg.colliders[0].bounds.center;handGO.SetActive(true);yield return .2f;hand.selecting=true;yield return .2f;
  Check(mg.isSelected,"Display cannot be adjusted by near hand");hand.transform.position+=new Vector3(0,.08f,-.08f);yield return .3f;
  hand.selecting=false;yield return .2f;Check(!mg.isSelected&&body.isKinematic&&!body.useGravity,"Released display is dynamic");var pose=body.position;yield return .8f;
  Check(Vector3.Distance(pose,body.position)<.001f,"Released display drifted/fell");handGO.SetActive(false);
  Debug.Log("DIRECT_MONITOR_PASS: adjusted by hand and stays at released pose without gravity/throw.");
  Debug.Log("DIRECT_QA_PASS: real finger UI/world presses, near-only pickup and fixed released display; hardware hand tracking still needs Quest validation.");
 }
 static IEnumerator AudioTests(PlantPlayerSettings prefs)
 {
  // Render the real scene output, then isolate a known imported clip through every mixer bus.
  prefs.ResetDefaults();yield return .3f;
  Time.captureFramerate=60;Check(AudioRenderer.Start(),"Could not start native output capture");capture=true;
  float sceneEnergy=0;var sceneCapture=CaptureEnergy(v=>sceneEnergy=v);while(sceneCapture.MoveNext())yield return sceneCapture.Current;Debug.Log("AUDIO_SCENE_RMS "+sceneEnergy+" master="+AudioListener.volume+" paused="+AudioListener.pause);
  if(float.IsNaN(sceneEnergy)){Debug.LogWarning("AUDIO_OUTPUT_UNAVAILABLE: no output samples provided by this editor session. Quest audio not validated.");AudioRenderer.Stop();capture=false;Time.captureFramerate=0;yield break;}
  Check(sceneEnergy>0.00001f,"Scene output is silent with default settings");
  foreach(var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None))source.enabled=false;
  var tone=new GameObject("QA imported audio").AddComponent<AudioSource>();tone.playOnAwake=false;tone.spatialBlend=0;tone.volume=.5f;tone.loop=true;tone.clip=Resources.Load<AudioClip>("NuclearShiftFeedback/Click");tone.Play();
  foreach(var group in new[]{prefs.machinesGroup,prefs.alertsGroup,prefs.effectsGroup})
  {
   tone.outputAudioMixerGroup=group;float energy=0;var busCapture=CaptureEnergy(v=>energy=v);while(busCapture.MoveNext())yield return busCapture.Current;Debug.Log("AUDIO_BUS_RMS "+group.name+"="+energy);Check(energy>.00001f,"Silent mixer bus: "+group.name);
  }
  prefs.Set(PlantOption.Master,0);float muted=1;var muteCapture=CaptureEnergy(v=>muted=v);while(muteCapture.MoveNext())yield return muteCapture.Current;Check(muted<.000001f,"Master mute ignored");prefs.Set(PlantOption.Master,1);float unmuted=0;var unmuteCapture=CaptureEnergy(v=>unmuted=v);while(unmuteCapture.MoveNext())yield return unmuteCapture.Current;Check(unmuted>.00001f,"Master unmute failed");
  AudioRenderer.Stop();capture=false;Time.captureFramerate=0;
  Debug.Log("AUDIO_OUTPUT_QA_PASS: listener and nonzero actual output on all buses; master mute/unmute. Quest hardware not connected.");
 }
}
