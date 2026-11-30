using System.Linq;
using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using NuclearShift;
using UnityEngine.XR.Interaction.Toolkit.Interactors;using UnityEngine.XR.Interaction.Toolkit.Interactables;
public static class InteractionAudioAudit
{
 static string Path(Transform t)=>t.parent==null?t.name:Path(t.parent)+"/"+t.name;
 public static void Run(){EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");
 foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))Debug.Log("IA_CAMERA "+Path(c.transform)+" active="+c.isActiveAndEnabled+" listener="+c.GetComponent<AudioListener>());
 foreach(var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include,FindObjectsSortMode.None))Debug.Log("IA_LISTENER "+Path(l.transform)+" active="+l.isActiveAndEnabled);
 foreach(var n in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include,FindObjectsSortMode.None))Debug.Log("IA_NEARFAR "+Path(n.transform)+" enabled="+n.enabled+" near="+n.enableNearCasting+" far="+n.enableFarCasting+" ui="+n.enableUIInteraction+" caster="+n.nearInteractionCaster);
 foreach(var p in Object.FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include,FindObjectsSortMode.None))Debug.Log("IA_POKE "+Path(p.transform)+" enabled="+p.enabled+" "+EditorJsonUtility.ToJson(p));
 foreach(var p in Object.FindObjectsByType<RepairMovableMonitor>(FindObjectsInactive.Include,FindObjectsSortMode.None))Debug.Log("IA_MONITOR "+Path(p.transform)+" "+string.Join(",",p.GetComponents<Component>().Select(c=>c.GetType().Name)));
 foreach(var p in Object.FindObjectsByType<PlantButtonStroke>(FindObjectsSortMode.None).Where(b=>b.GetComponent<PlantMenuControl>()==null))Debug.Log("IA_BUTTON "+Path(p.transform)+" colliders="+string.Join(",",p.GetComponents<Collider>().Select(c=>c.enabled+" trigger="+c.isTrigger)));
 }
}