using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NuclearShift.Editor
{
    public static class PlantIndustrialAtmosphereInstaller
    {
        const string ScenePath = "Assets/NuclearShift/Outdoor/NuclearPlant.unity";
        const string Folder = "Assets/NuclearShift/Atmosphere";
        [MenuItem("Nuclear Shift/Atmosphere/Install industrial ambience and Quest 80 profile")]
        public static void Menu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Apply(); }
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var game = Object.FindObjectsByType<RepairGameController>(FindObjectsSortMode.None).First(g=>g.isActiveAndEnabled);
            if (game.GetComponentInChildren<PlantIndustrialAtmosphere>(true) != null) { Debug.Log("Industrial ambience is already installed."); return; }
            if (!AssetDatabase.CopyAsset(ScenePath,AssetDatabase.GenerateUniqueAssetPath("Assets/NuclearShift/Outdoor/NuclearPlant_BeforeIndustrialAtmosphere.unity"))) throw new InvalidOperationException("Backup failed");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NuclearShift","Atmosphere");
            var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            string rigBefore = EditorJsonUtility.ToJson(rig);
            var root = new GameObject("IndustrialAtmosphere").transform; root.SetParent(game.transform,false);
            var atmosphere = root.gameObject.AddComponent<PlantIndustrialAtmosphere>();
            atmosphere.game = game; atmosphere.systems = game.GetComponent<RepairMapSystems>();
            atmosphere.ventilation = game.ambience;
            if(atmosphere.ventilation==null || atmosphere.ventilation.clip==null) throw new InvalidOperationException("Existing ambience clip missing");
            atmosphere.listener = rig.Camera;
            var ventilation = Anchor(root,"OverheadVentilation",new Vector3(-1.2f,2.65f,-1.65f));
            var machinery = Anchor(root,"PumpResonance",new Vector3(1.8f,.65f,.6f));
            atmosphere.secondaryVent = Anchor(root,"ConsoleVentilation",new Vector3(-.44f,.41f,.32f));
            atmosphere.ventilation.transform.position=ventilation.position;atmosphere.ventilation.spatialBlend=1;
            atmosphere.ventilation.minDistance=.8f;atmosphere.ventilation.maxDistance=10;atmosphere.ventilation.dopplerLevel=0;
            atmosphere.ventilation.spread=0;atmosphere.ventilation.priority=220;atmosphere.ventilation.reverbZoneMix=.15f;
            if (game.pump != null)
            {
                game.pump.transform.position = machinery.position; game.pump.spatialBlend = 1;
                game.pump.minDistance = .8f; game.pump.maxDistance = 10; game.pump.dopplerLevel = 0;
                game.pump.spread = 0; game.pump.priority = 210; game.pump.reverbZoneMix = .15f;
            }
            var machines = new List<PlantIndustrialAtmosphere.Machine>();
            foreach (var t in game.GetComponentsInChildren<Transform>().Where(t=>t.name=="CabinetAccessPanel").Take(4))
            {
                if (t.GetComponentsInChildren<Collider>(true).Length>0 || t.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>() != null) continue;
                foreach(var child in t.GetComponentsInChildren<Transform>()) child.gameObject.isStatic = false;
                machines.Add(new PlantIndustrialAtmosphere.Machine { target=t, axis=Vector3.forward, phase=machines.Count*1.73f, frequency=7.1f+machines.Count*.8f });
            }
            atmosphere.machines = machines.ToArray();
            var channels = new List<PlantIndustrialAtmosphere.Steam>();
            foreach (var p in game.GetComponentsInChildren<ParticleSystem>().Where(p=>p.name=="CoolingTowerVapour"))
            {
                var main = p.main; main.maxParticles = 48; main.cullingMode = ParticleSystemCullingMode.Pause;
                var renderer=p.GetComponent<ParticleSystemRenderer>(); renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
                channels.Add(new PlantIndustrialAtmosphere.Steam { particles=p,rate=2,distance=160 });
            }
            var vapour = AssetDatabase.LoadAssetAtPath<Material>("Assets/NuclearShift/ControlRoomMap/Materials/Vapour.mat");
            if (vapour == null) throw new InvalidOperationException("Existing vapour asset missing");
            var localVapour = CloneMaterial(vapour,"ServiceSteam");
            localVapour.SetColor("_BaseColor",new Color(.78f,.88f,.95f,.32f));
            localVapour.SetFloat("_SoftParticlesEnabled",0); localVapour.DisableKeyword("_SOFTPARTICLES_ON");
            EditorUtility.SetDirty(localVapour);
            Steam(root,channels,localVapour,"RearPipeBreath",new Vector3(-1.8f,2.64f,-1.68f),false);
            Steam(root,channels,localVapour,"SidePipeBreath",new Vector3(2.12f,2.65f,.85f),false);
            Steam(root,channels,localVapour,"YardPipeBreath",new Vector3(-3,.79f,16),true);
            atmosphere.steam = channels.ToArray();
            Beacons(root,atmosphere);
            foreach(var light in atmosphere.systems.roomLights) if(light!=null)light.shadows=LightShadows.None;
            var profile = root.gameObject.AddComponent<PlantQuestFrameBudget>(); profile.atmosphere=atmosphere; profile.questProfile=Profile();
            if (EditorJsonUtility.ToJson(rig)!=rigBefore) throw new InvalidOperationException("XR rig changed");
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"ATMOSPHERE_INSTALL_PASS: {machines.Count} cosmetic vibrations, {channels.Count} bounded steam systems, 2 imported beacons, localized audio; Quest profile ready, XR origin and controls preserved.");
        }
        static Transform Anchor(Transform root,string name,Vector3 position)
        { var t=new GameObject(name).transform;t.SetParent(root,false);t.position=position;return t; }
        static Material CloneMaterial(Material original,string name)
        {
            string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(original);m.name=name;AssetDatabase.CreateAsset(m,path);}return m;
        }
        static void Steam(Transform root,List<PlantIndustrialAtmosphere.Steam> channels,Material material,string name,Vector3 position,bool outside)
        {
            var t=Anchor(root,name,position);var ps=t.gameObject.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(410+channels.Count);
            var main=ps.main;main.loop=true;main.playOnAwake=true;main.prewarm=false;
            main.maxParticles=outside?10:8;main.startLifetime=new ParticleSystem.MinMaxCurve(outside?1.2f:.7f,outside?2:1.3f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.035f,outside?.14f:.07f);main.startSize=new ParticleSystem.MinMaxCurve(outside?.08f:.025f,outside?.32f:.10f);
            main.startColor=new Color(.72f,.84f,.91f,outside?.28f:.20f);main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.cullingMode=ParticleSystemCullingMode.Pause;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=12;shape.radius=outside?.035f:.012f;shape.rotation=new Vector3(-90,0,0);
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.x=outside?.12f:.025f;velocity.y=outside?.28f:.10f;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.35f,1,2));
            var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.7f,.18f),new GradientAlphaKey(0,1)});color.color=gradient;
            var emission=ps.emission;emission.rateOverTime=outside?2:1.8f;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;renderer.maxParticleSize=.06f;
            channels.Add(new PlantIndustrialAtmosphere.Steam{particles=ps,rate=outside?2:1.8f,distance=outside?40:10});
        }
        static void Beacons(Transform root,PlantIndustrialAtmosphere atmosphere)
        {
            var prefab=UserGlbImport.Prefab("Gyrophare");if(prefab==null)throw new InvalidOperationException("Imported Gyrophare prefab missing");
            var lenses=new List<Renderer>();var lights=new List<Light>();
            for(int i=0;i<2;i++)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);go.name="ServiceBeacon_"+i;
                go.transform.position=new Vector3(i==0?-2.15f:2.15f,2.16f,-1.92f);
                var renderers=go.GetComponentsInChildren<MeshRenderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                go.transform.localScale*=.18f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
                // Imported materials use numeric names; identify the actual red dome by its color.
                var lens=renderers.OrderByDescending(r=>{
                    var m=r.sharedMaterial;Color c=m!=null&&m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):Color.black;
                    return c.r-Mathf.Max(c.g,c.b);
                }).First();
                var ink=CloneMaterial(lens.sharedMaterial,"ServiceBeaconLens");ink.SetColor("_BaseColor",atmosphere.beaconColor*.6f);ink.EnableKeyword("_EMISSION");ink.SetColor("_EmissionColor",atmosphere.beaconColor*1.5f);
                // URP 17 validates _EMISSION from AnyEmissive; None silently disables it on import.
                // This flag keeps the surface emissive without enabling scene realtime GI.
                ink.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;lens.sharedMaterial=ink;lenses.Add(lens);
                foreach(var r in renderers)
                {
                    var m=r.sharedMaterial;if(m==null||!m.HasProperty("_BaseColor"))continue;
                    var c=m.GetColor("_BaseColor");if(c.r-Mathf.Max(c.g,c.b)>.15f)r.sharedMaterial=ink;
                }
                foreach(var r in renderers)if(r.sharedMaterial==ink)PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                EditorUtility.SetDirty(ink);
                var light=Anchor(go.transform,"ServiceWash",go.transform.position+Vector3.up*.12f).gameObject.AddComponent<Light>();light.type=LightType.Point;light.color=atmosphere.beaconColor;light.range=1.2f;light.intensity=.45f;light.shadows=LightShadows.None;lights.Add(light);
            }
            atmosphere.beaconLenses=lenses.ToArray();atmosphere.beaconLights=lights.ToArray();
        }
        static UniversalRenderPipelineAsset Profile()
        {
            const string path=Folder+"/Quest80Quality.asset";var profile=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if(profile==null){profile=Object.Instantiate(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Project Configuration/Performance URP Config.asset"));profile.name="Quest80Quality";AssetDatabase.CreateAsset(profile,path);}
            profile.msaaSampleCount=4;profile.renderScale=1;profile.supportsHDR=false;profile.supportsCameraDepthTexture=false;profile.supportsCameraOpaqueTexture=false;
            profile.mainLightShadowmapResolution=2048;profile.shadowDistance=18;profile.shadowCascadeCount=1;
            var serialized=new SerializedObject(profile);serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();
            profile.maxAdditionalLightsCount=4;profile.useSRPBatcher=true;
            EditorUtility.SetDirty(profile);return profile;
        }
    }
}
