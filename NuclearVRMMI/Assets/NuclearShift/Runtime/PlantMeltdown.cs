using System.Collections.Generic;
using TMPro;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>
    /// Core at 100 %: lights fail, the reactor building outside explodes (flash first, blast a moment later),
    /// the control-room windows shatter, then a final white blast and the end screen.
    /// Everything is restored when PRÊT starts a new shift.
    /// </summary>
    public sealed class PlantMeltdown : MonoBehaviour
    {
        public RepairGameController game;
        public RepairMapSystems systems;
        public PlantSoundscape sound;
        public Camera playerCamera;
        [Tooltip("XR Origin camera offset: shaken briefly by the blast (the tracked camera itself is never moved).")]
        public Transform shakeRoot;
        [Tooltip("Reactor building that explodes.")]
        public Transform reactor;
        public GameObject reactorIntact,reactorRuin;
        public Renderer[] windowGlass;
        public TMP_FontAsset font;
        public Material fireMaterial,smokeMaterial,debrisMaterial;
        [Tooltip("Layer used alone by the camera during the end screen.")]
        public int endScreenLayer=31;
        [Range(0,.05f)] public float shakeAmplitude=.02f;

        enum Stage{Idle,Running,Ended}
        Stage stage;
        float t,soundDelay,nextFlicker;
        bool blasted,shockwave,whiteout,panelShown,restored;
        readonly List<GameObject> spawned=new List<GameObject>();
        Light flash;
        GameObject panel;
        int savedMask;CameraClearFlags savedClear;Color savedBackground;Vector3 shakeBase;Color savedAmbient;
        float shake;

        void Update()
        {
            if(game==null)return;
            var r=game.Round;
            if(stage==Stage.Idle&&r.Meltdown)Begin();
            else if(stage!=Stage.Idle&&!r.Meltdown){ResetAll();return;}
            if(stage==Stage.Running)Advance(Time.deltaTime);
            else if(stage==Stage.Ended)AfterMath();
        }

        void Begin()
        {
            stage=Stage.Running;t=0;blasted=shockwave=whiteout=panelShown=restored=false;
            if(systems!=null)systems.LightingOverride=true;
            if(playerCamera!=null){savedMask=playerCamera.cullingMask;savedClear=playerCamera.clearFlags;savedBackground=playerCamera.backgroundColor;}
            if(shakeRoot!=null)shakeBase=shakeRoot.localPosition;
            savedAmbient=RenderSettings.ambientLight;
            if(sound!=null)sound.MeltdownStart();
            // Sparks burst out of every station of the console.
            if(game.stationLamps!=null)foreach(var lamp in game.stationLamps)if(lamp!=null)Sparks(lamp.transform.position+Vector3.up*.05f);
        }

        void Advance(float dt)
        {
            t+=dt;
            // 0 – 3 s: the room fails. Lights stutter, the structure starts to rumble.
            if(!blasted)
            {
                if(t>=nextFlicker){nextFlicker=t+Random.Range(.05f,.18f);SetRoomLights(Random.value<.35f?0:Random.Range(.2f,1.4f),true);}
                shake=Mathf.Lerp(.1f,.35f,t/3);if(sound!=null)sound.SetRumble(Mathf.Lerp(.2f,.8f,t/3));
                if(t>=3.2f)ExplodeReactor();
            }
            if(blasted&&!shockwave&&t>=3.2f+soundDelay)Shockwave();
            if(flash!=null){float k=t-3.2f;flash.intensity=k<.15f?Mathf.Lerp(0,60,k/.15f):Mathf.Lerp(60,0,(k-.15f)/1.8f);RenderSettings.ambientLight=Color.Lerp(savedAmbient,new Color(1,.55f,.25f),Mathf.Clamp01(flash.intensity/60));}
            if(shockwave&&!whiteout){shake=Mathf.MoveTowards(shake,.15f,dt*.6f);if(t>=nextFlicker){nextFlicker=t+Random.Range(.08f,.3f);SetRoomLights(Random.value<.6f?0:.25f,true);}}
            // Final blast: the whole station goes.
            if(!whiteout&&t>=6.4f)FinalBlast();
            if(whiteout&&playerCamera!=null)
            {
                float k=t-6.4f;
                playerCamera.backgroundColor=k<.35f?Color.white:k<1.4f?Color.Lerp(Color.white,new Color(1,.45f,.1f),(k-.35f)/1.05f):Color.Lerp(new Color(1,.45f,.1f),Color.black,Mathf.Clamp01((k-1.4f)/1.8f));
            }
            if(whiteout&&!panelShown&&t>=7.8f)ShowPanel();
            // Back to the devastated room: the end panel stays in front of the player until PRÊT.
            if(whiteout&&!restored&&t>=14f){RestoreCamera();restored=true;stage=Stage.Ended;}
            ApplyShake();
        }
        void AfterMath()
        {
            shake=0;ApplyShake();
            float pulse=.5f+.5f*Mathf.Sin(Time.time*3);
            if(systems!=null){foreach(var l in systems.alarmLights)if(l!=null){l.enabled=true;l.intensity=.8f+pulse*.8f;}foreach(var l in systems.roomLights)if(l!=null)l.intensity=0;}
            RenderSettings.ambientLight=Color.Lerp(new Color(.08f,.03f,.03f),new Color(.16f,.06f,.04f),pulse);
        }

        void ExplodeReactor()
        {
            blasted=true;
            Vector3 p=reactor!=null?reactor.position:new Vector3(0,0,90);
            soundDelay=playerCamera!=null?Mathf.Clamp(Vector3.Distance(playerCamera.transform.position,p)/343f,.12f,.6f):.3f;
            if(sound!=null){sound.DistantExplosion(soundDelay);sound.SetRumble(1);}
            if(reactorIntact!=null)reactorIntact.SetActive(false);if(reactorRuin!=null)reactorRuin.SetActive(true);
            var lightGo=Track(new GameObject("ExplosionFlash"));lightGo.transform.position=p+Vector3.up*35+(playerCamera!=null?(playerCamera.transform.position-p).normalized*25:Vector3.zero);
            flash=lightGo.AddComponent<Light>();flash.type=LightType.Point;flash.range=600;flash.color=new Color(1,.72f,.4f);flash.intensity=0;
            Fireball(p+Vector3.up*30);SmokeColumn(p+Vector3.up*15);Fire(p+Vector3.up*10);Debris(p+Vector3.up*35);
        }
        void Shockwave()
        {
            shockwave=true;shake=1;
            if(windowGlass!=null)foreach(var g in windowGlass)if(g!=null){g.enabled=false;GlassShards(g.bounds.center,g.bounds.size);}
            SetRoomLights(0,true);
        }
        void FinalBlast()
        {
            whiteout=true;shake=.6f;if(sound!=null)sound.FinalBlast();
            if(playerCamera!=null){playerCamera.cullingMask=1<<endScreenLayer;playerCamera.clearFlags=CameraClearFlags.SolidColor;playerCamera.backgroundColor=Color.white;}
        }
        void ShowPanel()
        {
            panelShown=true;if(playerCamera==null)return;
            var cam=playerCamera.transform;var forward=Vector3.ProjectOnPlane(cam.forward,Vector3.up);if(forward.sqrMagnitude<.01f)forward=Vector3.forward;forward.Normalize();
            panel=new GameObject("MeltdownEndScreen");panel.transform.SetPositionAndRotation(cam.position+forward*1.7f+Vector3.up*.05f,Quaternion.LookRotation(forward));
            var r=game.Round;
            // In-game clock: the shift runs from 23:00 to dawn at 06:30.
            float hours=23+r.Elapsed/RepairRound.ShiftDuration*7.5f;int hh=(int)hours%24,mm=(int)((hours-(int)hours)*60);
            Line("FUSION DU CŒUR",new Vector3(0,.30f,0),1.6f,new Color(1,.18f,.08f),FontStyles.Bold);
            if(r.JournalMode)
            {
                // Partie tablette : horloge 6:55 → 7:00 sur les 3 rounds.
                Line($"La centrale a explosé à {RepairTablet.WallClock(RepairTablet.WallClockSeconds(r))}.",new Vector3(0,.10f,0),.62f,new Color(.95f,.9f,.85f),FontStyles.Normal);
                Line($"Round {r.JournalRound+1} / {RepairRound.RoundsPerShift}  •  {r.Repaired} pannes réparées.",new Vector3(0,-.02f,0),.5f,new Color(.8f,.78f,.75f),FontStyles.Normal);
            }
            else
            {
            Line($"La centrale a explosé à {hh:00} h {mm:00}.",new Vector3(0,.10f,0),.62f,new Color(.95f,.9f,.85f),FontStyles.Normal);
            Line($"Vous avez tenu {(int)r.Elapsed/60} min {(int)r.Elapsed%60:00} s avant l'aube.",new Vector3(0,-.02f,0),.5f,new Color(.8f,.78f,.75f),FontStyles.Normal);
            }
            Line("Appuyez sur PRÊT pour reprendre le quart.",new Vector3(0,-.24f,0),.46f,new Color(.55f,1,.6f),FontStyles.Normal);
            SetLayer(panel.transform,endScreenLayer);spawned.Add(panel);
        }
        void Line(string text,Vector3 local,float size,Color color,FontStyles style)
        {
            var go=new GameObject("Line");go.transform.SetParent(panel.transform,false);go.transform.localPosition=local;
            var tmp=go.AddComponent<TextMeshPro>();if(font!=null)tmp.font=font;tmp.text=text;tmp.fontSize=size;tmp.color=color;tmp.fontStyle=style;tmp.alignment=TextAlignmentOptions.Center;tmp.rectTransform.sizeDelta=new Vector2(2.4f,.3f);tmp.textWrappingMode=TextWrappingModes.NoWrap;
        }
        static void SetLayer(Transform t,int layer){t.gameObject.layer=layer;foreach(Transform c in t)SetLayer(c,layer);}

        void ApplyShake()
        {
            if(shakeRoot==null)return;
            float a=shake*shakeAmplitude;
            shakeRoot.localPosition=shakeBase+(a>0?new Vector3(Mathf.PerlinNoise(Time.time*25,1)-.5f,Mathf.PerlinNoise(2,Time.time*25)-.5f,Mathf.PerlinNoise(Time.time*25,3)-.5f)*2*a:Vector3.zero);
            if(shockwave&&!whiteout)shake=Mathf.MoveTowards(shake,.15f,Time.deltaTime*.8f);
        }
        void SetRoomLights(float level,bool alarm)
        {
            if(systems==null)return;
            foreach(var l in systems.roomLights)if(l!=null)l.intensity=2.5f*level;
            foreach(var l in systems.alarmLights)if(l!=null){l.enabled=alarm;l.intensity=2.2f+Mathf.Sin(Time.time*12)*.8f;}
        }
        void RestoreCamera()
        {
            if(playerCamera!=null&&(whiteout||playerCamera.cullingMask!=savedMask)){playerCamera.cullingMask=savedMask;playerCamera.clearFlags=savedClear;playerCamera.backgroundColor=savedBackground;}
        }
        void ResetAll()
        {
            RestoreCamera();
            foreach(var g in spawned)if(g!=null)Destroy(g);spawned.Clear();panel=null;flash=null;
            if(reactorIntact!=null)reactorIntact.SetActive(true);if(reactorRuin!=null)reactorRuin.SetActive(false);
            if(windowGlass!=null)foreach(var g in windowGlass)if(g!=null)g.enabled=true;
            shake=0;if(shakeRoot!=null)shakeRoot.localPosition=shakeBase;
            RenderSettings.ambientLight=savedAmbient;
            if(systems!=null)systems.LightingOverride=false;
            if(sound!=null)sound.ResetAfterMeltdown();
            stage=Stage.Idle;
        }

        // ---- Effects ----
        GameObject Track(GameObject g){spawned.Add(g);return g;}
        ParticleSystem Particles(string name,Vector3 position,Material material)
        {
            var go=new GameObject(name);go.SetActive(false);go.transform.position=position;Track(go);
            var ps=go.AddComponent<ParticleSystem>();var main=ps.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            return ps;
        }
        static Gradient Fade(params (Color c,float t)[] keys)
        {
            var g=new Gradient();var ck=new GradientColorKey[keys.Length];var ak=new GradientAlphaKey[keys.Length];
            for(int i=0;i<keys.Length;i++){ck[i]=new GradientColorKey(keys[i].c,keys[i].t);ak[i]=new GradientAlphaKey(keys[i].c.a,keys[i].t);}
            g.SetKeys(ck,ak);return g;
        }
        void Fireball(Vector3 p)
        {
            var ps=Particles("Fireball",p,fireMaterial);var m=ps.main;m.duration=3;m.loop=false;m.startLifetime=new ParticleSystem.MinMaxCurve(2.5f,4.5f);m.startSpeed=new ParticleSystem.MinMaxCurve(10,32);m.startSize=new ParticleSystem.MinMaxCurve(18,42);m.gravityModifier=-.12f;m.maxParticles=150;m.startColor=new Color(1,.85f,.55f);
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(0,90),new ParticleSystem.Burst(.25f,45)});
            var s=ps.shape;s.shapeType=ParticleSystemShapeType.Sphere;s.radius=9;
            var col=ps.colorOverLifetime;col.enabled=true;col.color=Fade((new Color(1,1,.85f,1),0),(new Color(1,.6f,.15f,.95f),.25f),(new Color(.6f,.12f,.03f,.6f),.6f),(new Color(.1f,.05f,.04f,0),1));
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.5f,1,1.7f));
            var drag=ps.limitVelocityOverLifetime;drag.enabled=true;drag.drag=1.4f;
            ps.gameObject.SetActive(true);ps.Play();
        }
        void SmokeColumn(Vector3 p)
        {
            var ps=Particles("SmokeColumn",p,smokeMaterial);var m=ps.main;m.loop=true;m.startLifetime=new ParticleSystem.MinMaxCurve(14,22);m.startSpeed=new ParticleSystem.MinMaxCurve(5,11);m.startSize=new ParticleSystem.MinMaxCurve(22,46);m.maxParticles=160;m.startColor=new Color(.13f,.12f,.11f,.8f);
            var e=ps.emission;e.rateOverTime=7;var s=ps.shape;s.shapeType=ParticleSystemShapeType.Cone;s.angle=18;s.radius=10;s.rotation=new Vector3(-90,0,0);
            var v=ps.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;v.x=new ParticleSystem.MinMaxCurve(1.2f);v.y=new ParticleSystem.MinMaxCurve(3);v.z=new ParticleSystem.MinMaxCurve(0);
            var col=ps.colorOverLifetime;col.enabled=true;col.color=Fade((new Color(.35f,.18f,.08f,0),0),(new Color(.16f,.14f,.13f,.85f),.12f),(new Color(.1f,.1f,.1f,.5f),.7f),(new Color(.08f,.08f,.08f,0),1));
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,2.2f));
            ps.gameObject.SetActive(true);ps.Play();
        }
        void Fire(Vector3 p)
        {
            var ps=Particles("ReactorFire",p,fireMaterial);var m=ps.main;m.loop=true;m.startLifetime=new ParticleSystem.MinMaxCurve(1,2);m.startSpeed=new ParticleSystem.MinMaxCurve(4,9);m.startSize=new ParticleSystem.MinMaxCurve(7,15);m.maxParticles=80;m.startColor=new Color(1,.55f,.15f,.9f);
            var e=ps.emission;e.rateOverTime=26;var s=ps.shape;s.shapeType=ParticleSystemShapeType.Circle;s.radius=13;s.rotation=new Vector3(-90,0,0);
            var col=ps.colorOverLifetime;col.enabled=true;col.color=Fade((new Color(1,.9f,.5f,0),0),(new Color(1,.5f,.1f,.9f),.2f),(new Color(.5f,.08f,.02f,0),1));
            ps.gameObject.SetActive(true);ps.Play();
            var glow=Track(new GameObject("FireGlow")).AddComponent<Light>();glow.transform.position=p+Vector3.up*6;glow.type=LightType.Point;glow.range=90;glow.intensity=25;glow.color=new Color(1,.45f,.12f);
        }
        void Sparks(Vector3 p)
        {
            var ps=Particles("ConsoleSparks",p,fireMaterial);var m=ps.main;m.loop=true;m.startLifetime=new ParticleSystem.MinMaxCurve(.3f,.7f);m.startSpeed=new ParticleSystem.MinMaxCurve(1.5f,4);m.startSize=new ParticleSystem.MinMaxCurve(.012f,.035f);m.gravityModifier=1;m.maxParticles=60;m.startColor=new Color(1,.8f,.35f);
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(0,new ParticleSystem.MinMaxCurve(10,25),12,.35f)});
            var s=ps.shape;s.shapeType=ParticleSystemShapeType.Cone;s.angle=40;s.radius=.02f;s.rotation=new Vector3(-90,0,0);
            ps.gameObject.SetActive(true);ps.Play();
        }
        void GlassShards(Vector3 center,Vector3 size)
        {
            Vector3 inward=playerCamera!=null?(playerCamera.transform.position-center).normalized:Vector3.back;
            var ps=Particles("GlassShards",center+inward*.05f,fireMaterial);var m=ps.main;m.loop=false;m.duration=.5f;m.startLifetime=new ParticleSystem.MinMaxCurve(1,2.2f);m.startSpeed=new ParticleSystem.MinMaxCurve(1.5f,5);m.startSize=new ParticleSystem.MinMaxCurve(.01f,.04f);m.gravityModifier=1.2f;m.maxParticles=160;m.startColor=new Color(.75f,.85f,1,.8f);
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(0,140)});
            var s=ps.shape;s.shapeType=ParticleSystemShapeType.Box;s.scale=new Vector3(Mathf.Max(.2f,size.x),Mathf.Max(.2f,size.y),.05f);
            var v=ps.velocityOverLifetime;v.enabled=true;v.space=ParticleSystemSimulationSpace.World;v.x=new ParticleSystem.MinMaxCurve(inward.x*3);v.y=new ParticleSystem.MinMaxCurve(inward.y*3);v.z=new ParticleSystem.MinMaxCurve(inward.z*3);
            ps.gameObject.SetActive(true);ps.Play();
        }
        void Debris(Vector3 p)
        {
            for(int i=0;i<36;i++)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Debris";Track(go);Destroy(go.GetComponent<Collider>());
                go.transform.position=p+Random.insideUnitSphere*10;go.transform.rotation=Random.rotation;go.transform.localScale=new Vector3(Random.Range(1,5f),Random.Range(.5f,2.5f),Random.Range(1,4f));
                var r=go.GetComponent<Renderer>();if(debrisMaterial!=null)r.sharedMaterial=debrisMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var body=go.AddComponent<Rigidbody>();var dir=(Random.onUnitSphere+Vector3.up*1.3f).normalized;body.linearVelocity=dir*Random.Range(18,48);body.angularVelocity=Random.insideUnitSphere*4;
                Destroy(go,14);
            }
        }
    }
}
