using System;using System.Linq;using NuclearShift;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.Rendering.Universal;
public static class IndustrialAtmosphereQA
{
    static int stage,frame;static float until;static bool exception;static PlantIndustrialAtmosphere atmosphere;static PlantQuestFrameBudget budget;static Vector3[] homes;static Vector3 cameraHome;static RenderPipelineAsset previous;static int oldTarget;static string assetJson;
    [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool("IndustrialQA",false))EditorApplication.update+=Tick;}
    public static void Run(){EditorSceneManager.OpenScene("Assets/NuclearShift/Outdoor/NuclearPlant.unity");SessionState.SetBool("IndustrialQA",true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();}
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Wait(int next,float delay){stage=next;until=Time.unscaledTime+delay;Debug.Log("ATMOSPHERE_QA_STAGE "+next);}
    static void Render(string name,Vector3 position,Vector3 target)
    {
        var go=new GameObject("AtmosphereQA Camera");var camera=go.AddComponent<Camera>();camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.008f,.015f,.04f);camera.fieldOfView=85;camera.farClipPlane=200;camera.transform.position=position;camera.transform.LookAt(target);
        foreach(var steam in atmosphere.steam)steam.particles.Simulate(4,false,true);
        var rt=new RenderTexture(1600,1000,24);rt.antiAliasing=4;rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(),name),texture.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(go);
        foreach(var steam in atmosphere.steam)steam.particles.Play();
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
                atmosphere=UnityEngine.Object.FindAnyObjectByType<PlantIndustrialAtmosphere>();budget=atmosphere.GetComponent<PlantQuestFrameBudget>();Check(atmosphere!=null&&budget!=null,"Missing environment director");
                Check(atmosphere.machines.Length==4&&atmosphere.steam.Length==5&&atmosphere.beaconLenses.Length==2,"Unexpected cosmetic counts");
                Check(atmosphere.GetComponentsInChildren<Collider>(true).Length==0,"Ambience adds physical obstacles");
                Check(atmosphere.steam.Sum(s=>s.particles.main.maxParticles)==122,"Particle cap exceeds budget");
                foreach(var s in atmosphere.steam){Check(!s.particles.collision.enabled&&!s.particles.lights.enabled&&!s.particles.trails.enabled,"Expensive particle modules enabled");Check(s.particles.GetComponent<Renderer>().shadowCastingMode==ShadowCastingMode.Off,"Steam casts shadows");}
                homes=atmosphere.machines.Select(m=>m.rest).ToArray();cameraHome=atmosphere.listener.transform.localPosition;
                for(int i=0;i<homes.Length;i++)Check(Vector3.Distance(atmosphere.machines[i].target.localPosition,homes[i])<=atmosphere.machines[i].amplitude+.00001f,"Vibration exceeds authored amplitude");
                Check(atmosphere.ventilation.spatialBlend==1&&atmosphere.game.pump.spatialBlend==1,"Old uniform machinery loops remain");
                Check(atmosphere.secondaryVent.GetComponents<AudioSource>().Length==1,"Duplicate vent voice");
                Check(atmosphere.beaconLights.All(l=>l.shadows==LightShadows.None&&l.range<=1.2f),"Expensive safety lights");
                var metrics=new GameObject("QA stall metrics").AddComponent<PlantQuestFrameBudget>();metrics.adaptiveAtmosphere=false;for(int i=0;i<40;i++)metrics.ObserveFrame(.25f,8);Check(Mathf.Abs(metrics.AverageFps-4)<.01f,"Long foreground stalls were excluded from FPS");UnityEngine.Object.Destroy(metrics.gameObject);
                previous=QualitySettings.renderPipeline;oldTarget=Application.targetFrameRate;assetJson=EditorJsonUtility.ToJson(budget.questProfile);budget.ApplyProfileForSession();
                Check(QualitySettings.renderPipeline!=budget.questProfile&&QualitySettings.renderPipeline!=previous,"Profile not cloned");
                Check(Application.targetFrameRate==80&&Mathf.Abs(budget.FrameBudgetMilliseconds-12.5f)<.001f,"Wrong frame target");
                var profile=(UniversalRenderPipelineAsset)QualitySettings.renderPipeline;Check(profile.msaaSampleCount==4&&profile.renderScale==1&&!profile.supportsCameraDepthTexture&&!profile.supportsCameraOpaqueTexture&&!profile.supportsAdditionalLightShadows&&profile.mainLightShadowmapResolution==2048,"Quality profile budget mismatch");
                for(int i=0;i<1100;i++)budget.ObserveFrame(.0125f,12);
                Check(budget.BudgetTier==2&&Mathf.Abs(atmosphere.BudgetScale-.35f)<.01f&&profile.maxAdditionalLightsCount==2,"Overload does not reduce cosmetic cost");
                for(int i=0;i<2200;i++)budget.ObserveFrame(.0125f,8);
                Check(budget.BudgetTier==0&&atmosphere.BudgetScale==1&&profile.maxAdditionalLightsCount==4,"Headroom does not restore quality");
                Check(assetJson==EditorJsonUtility.ToJson(budget.questProfile),"Shared profile mutated at runtime");
                Render("NuclearIndustrialWorkstation.png",new Vector3(0,1.65f,-.12f),new Vector3(0,1,.9f));Render("NuclearIndustrialServices.png",new Vector3(0,1.65f,.6f),new Vector3(-.2f,2.35f,-1.9f));
                foreach(var lens in atmosphere.beaconLenses)Check(lens.sharedMaterial.IsKeywordEnabled("_EMISSION"),"Runtime lens emission keyword inactive after pipeline render: "+lens.sharedMaterial.shader.name);
                atmosphere.listener.transform.position+=Vector3.one*1000;Wait(2,.4f);return;
            }
            if(stage==2)
            {
                Check(atmosphere.steam.All(s=>s.particles.isStopped),"Distant particle systems remain active");
                atmosphere.listener.transform.localPosition=cameraHome;atmosphere.systems.LightingOverride=true;Wait(3,.4f);return;
            }
            if(stage==3)
            {
                Check(atmosphere.steam.All(s=>s.particles.isStopped)&&atmosphere.beaconLights.All(l=>!l.enabled),"Ambient effects fight finale lighting override");
                atmosphere.systems.LightingOverride=false;Wait(4,.4f);return;
            }
            if(stage==4)
            {
                Check(atmosphere.beaconLights.All(l=>l.enabled),"Safety lights failed to resume");
                atmosphere.enabled=false;for(int i=0;i<homes.Length;i++)Check(atmosphere.machines[i].target.localPosition==homes[i],"Disabled ambience left displaced machine");
                Check(atmosphere.secondaryVent.GetComponent<AudioSource>().isPlaying==false,"Disabled vent remains audible");
                atmosphere.enabled=true;Wait(5,.2f);return;
            }
            if(stage==5)
            {
                Check(atmosphere.secondaryVent.GetComponents<AudioSource>().Length==1&&atmosphere.secondaryVent.GetComponent<AudioSource>().isPlaying,"Reenable duplicates or loses vent sound");
                budget.enabled=false;Check(QualitySettings.renderPipeline==previous&&Application.targetFrameRate==oldTarget,"Profile failed to restore on disable");
                Check(assetJson==EditorJsonUtility.ToJson(budget.questProfile),"Shared quality asset changed");Check(atmosphere.listener.transform.localPosition==cameraHome,"Ambience moved camera");Check(!exception,"Runtime exception during atmosphere QA");
                Debug.Log("ATMOSPHERE_QA_PASS: 4 submillimetre visual motions, 5 systems capped at 122 particles, localized loop sources, 2 shadowless imported beacons, no new colliders, cosmetic overload/recovery hysteresis, shared profile immutability, distant culling, finale cooperation, disable/reenable cleanup and profile restoration. Synthetic timing inputs test policy only, not Quest FPS.");
                SessionState.SetBool("IndustrialQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Debug.LogException(e);SessionState.SetBool("IndustrialQA",false);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
