using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public enum PlantFeedbackResult { Accepted, Rejected, Unavailable }

    /// <summary>Presentation only: never executes actions, changes colliders or writes to shared materials.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PlantVisualFeedback : MonoBehaviour
    {
        static Material ink;
        static bool ownsInk;
        XRBaseInteractable interaction;
        RepairFuseSocket socket;
        RepairGameController game;
        RepairInputButton input;
        RepairValve valve;
        PlantLever lever;
        RepairFlowSlider slider;
        PlantPushButton push;
        RepairAuxButton auxiliary;
        Renderer[] surfaces;
        MaterialPropertyBlock[] savedBlocks,tintBlocks;
        Color[] baseColors,baseEmission;
        MaterialPropertyBlock inkColor;
        bool tinted;
        static readonly int BaseColorId=Shader.PropertyToID("_BaseColor"),EmissionId=Shader.PropertyToID("_EmissionColor");
        Transform badge;
        LineRenderer ring,mark,second;
        Camera viewer;
        float pulseUntil,releaseAt,radius;
        bool desktopHovered,desktopHeld;
        PlantFeedbackResult result;
        bool hovered,held,initialized;
        bool isFuse;
        int observedScore;
        const int Segments=28;
        readonly Vector3[] circle=new Vector3[Segments+1];
        public PlantFeedbackResult LastResult=>result;
        public bool IsShowingResult=>Time.unscaledTime<pulseUntil;
        public float Progress {get;private set;}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SceneManager.sceneLoaded-=SceneLoaded;
            if(ink!=null&&ownsInk)Destroy(ink);ink=null;ownsInk=false;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap(){SceneManager.sceneLoaded-=SceneLoaded;SceneManager.sceneLoaded+=SceneLoaded;Install();}
        static void SceneLoaded(Scene scene,LoadSceneMode mode)=>Install();
        static void Install()
        {
            foreach(var x in FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include))
                if(x.GetComponent<PlantMenuControl>()==null)
                if(x.GetComponentInParent<PlantGameController>(true)!=null||x.GetComponentInParent<RepairGameController>(true)!=null)
                    if(x.GetComponent<PlantVisualFeedback>()==null)x.gameObject.AddComponent<PlantVisualFeedback>();
            foreach(var x in FindObjectsByType<RepairFuseSocket>(FindObjectsInactive.Include))
                if(x.GetComponent<PlantVisualFeedback>()==null)x.gameObject.AddComponent<PlantVisualFeedback>();
        }
        public static void Report(Transform target,PlantFeedbackResult value)
        {
            if(!Application.isPlaying||target==null)return;
            var feedback=Resolve(target);
            if(feedback!=null&&feedback.isActiveAndEnabled)feedback.Show(value);
        }
        public static PlantVisualFeedback Resolve(Transform target)
        {
            if(target==null)return null;
            var existing=target.GetComponentInParent<PlantVisualFeedback>();if(existing!=null)return existing;
            var owner=target.GetComponentInParent<XRBaseInteractable>();
            if(owner!=null&&owner.GetComponent<PlantMenuControl>()!=null)return null;
            if(owner==null||owner.GetComponentInParent<RepairGameController>(true)==null&&owner.GetComponentInParent<PlantGameController>(true)==null)return null;
            return owner.gameObject.AddComponent<PlantVisualFeedback>();
        }
        public void SetDesktopInteraction(bool pointing,bool pressing)
        {
            if(desktopHeld&&!pressing)releaseAt=Time.unscaledTime+.16f;
            desktopHovered=pointing;desktopHeld=pressing;
        }
        void Awake()=>Initialize();
        void Initialize()
        {
            if(initialized)return;initialized=true;inkColor=new MaterialPropertyBlock();
            interaction=GetComponent<XRBaseInteractable>();socket=GetComponent<RepairFuseSocket>();
            input=GetComponent<RepairInputButton>();valve=GetComponent<RepairValve>();lever=GetComponent<PlantLever>();
            slider=GetComponent<RepairFlowSlider>();push=GetComponent<PlantPushButton>();auxiliary=GetComponent<RepairAuxButton>();
            game=input!=null?input.game:valve!=null?valve.game:lever!=null&&lever.game!=null?lever.game.repairs:socket!=null?socket.game:GetComponentInParent<RepairGameController>();
            isFuse=GetComponent<RepairFuse>()!=null;observedScore=game!=null?game.Round.Score:0;
            Transform visual=push!=null&&push.cap!=null?push.cap:input!=null&&input.cap!=null?input.cap:auxiliary!=null&&auxiliary.cap!=null?auxiliary.cap:valve!=null&&valve.wheel!=null?valve.wheel:lever!=null&&lever.handle!=null?lever.handle:slider!=null&&slider.grip!=null?slider.grip:transform;
            surfaces=visual.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is LineRenderer)&&r.GetComponent<TMPro.TMP_Text>()==null).ToArray();
            if(socket!=null&&game!=null&&game.socketRim!=null)surfaces=new[]{game.socketRim};
            if(socket!=null)surfaces=Array.Empty<Renderer>(); // The socket lamp is owned by the game controller.
            surfaces=surfaces.Where(r=>r.sharedMaterials.Length==1&&r.sharedMaterial!=null&&r.sharedMaterial.renderQueue<3000&&!r.sharedMaterial.shader.name.Contains("TextMeshPro")&&!r.name.Contains("Lamp")&&!r.name.Contains("Voyant")&&!r.name.Contains("LED")).ToArray();
            savedBlocks=new MaterialPropertyBlock[surfaces.Length];tintBlocks=new MaterialPropertyBlock[surfaces.Length];baseColors=new Color[surfaces.Length];baseEmission=new Color[surfaces.Length];
            for(int i=0;i<surfaces.Length;i++){savedBlocks[i]=new MaterialPropertyBlock();tintBlocks[i]=new MaterialPropertyBlock();}
            viewer=Camera.main;
            if(ink==null)
            {
                ink=Resources.Load<Material>("NuclearShiftFeedback/VisualFeedbackInk");
                if(ink==null)
                {
                    var shader=Shader.Find("Universal Render Pipeline/Unlit");
                    if(shader==null){Debug.LogError("Visual feedback requires its URP material resource.",this);enabled=false;return;}
                    ink=new Material(shader);ink.name="SharedInteractionFeedback";ink.enableInstancing=true;ownsInk=true;
                }
            }
            badge=new GameObject("Feedback_"+name).transform;
            ring=Stroke("ContextRing",true);mark=Stroke("ResultSymbol",false);second=Stroke("ResultSymbolSecond",false);
            Hide();
        }
        LineRenderer Stroke(string name,bool loop)
        {
            var go=new GameObject(name);go.transform.SetParent(badge,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=ink;line.useWorldSpace=false;line.loop=loop;
            line.widthMultiplier=.0022f;line.numCornerVertices=2;line.numCapVertices=2;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.lightProbeUsage=LightProbeUsage.Off;line.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return line;
        }
        void OnEnable()
        {
            Initialize();
            if(interaction!=null){interaction.hoverEntered.AddListener(Hover);interaction.hoverExited.AddListener(Unhover);interaction.selectEntered.AddListener(Select);interaction.selectExited.AddListener(Deselect);}
            if(socket!=null){socket.hoverEntered.AddListener(SocketHover);socket.hoverExited.AddListener(SocketUnhover);socket.selectEntered.AddListener(SocketSelect);}
        }
        void OnDisable()
        {
            if(interaction!=null){interaction.hoverEntered.RemoveListener(Hover);interaction.hoverExited.RemoveListener(Unhover);interaction.selectEntered.RemoveListener(Select);interaction.selectExited.RemoveListener(Deselect);}
            if(socket!=null){socket.hoverEntered.RemoveListener(SocketHover);socket.hoverExited.RemoveListener(SocketUnhover);socket.selectEntered.RemoveListener(SocketSelect);}
            hovered=held=desktopHovered=desktopHeld=false;pulseUntil=0;Hide();
        }
        void Hover(HoverEnterEventArgs args){hovered=true;}
        void Unhover(HoverExitEventArgs args){hovered=interaction!=null&&interaction.isHovered;}
        void Select(SelectEnterEventArgs args){held=true;}
        void Deselect(SelectExitEventArgs args){held=interaction!=null&&interaction.isSelected;releaseAt=Time.unscaledTime+.16f;}
        void SocketHover(HoverEnterEventArgs args)
        {
            hovered=true;
            var fuse=args.interactableObject.transform.GetComponent<RepairFuse>();
            if(fuse!=null&&game!=null&&game.Round.Playable&&game.Round.Task==RepairTask.Fuse)
                {if(fuse.color!=game.Round.FuseColor)Show(PlantFeedbackResult.Rejected);else pulseUntil=0;}
        }
        void SocketUnhover(HoverExitEventArgs args){hovered=socket!=null&&socket.hasHover;}
        void SocketSelect(SelectEnterEventArgs args)=>Show(PlantFeedbackResult.Accepted);
        public void Show(PlantFeedbackResult value)
        {
            Initialize();result=value;pulseUntil=Time.unscaledTime+(value==PlantFeedbackResult.Rejected?.85f:.65f);
        }
        bool Relevant()
        {
            if(game==null)return true;
            var round=game.Round;
            if(game.UsesJournal)return push!=null?round.Phase==RepairPhase.Ready||round.Phase==RepairPhase.Complete||round.Training:round.Playable;
            if(input!=null)return round.Playable&&round.Task==input.task;
            if(valve!=null)return round.Playable&&round.Task==RepairTask.Valve;
            if(lever!=null)return round.Playable&&round.Task==RepairTask.Lever;
            if(isFuse||socket!=null)return round.Playable&&round.Task==RepairTask.Fuse;
            if(push!=null)return round.Phase==RepairPhase.Ready||round.Phase==RepairPhase.Complete||round.Training;
            if(auxiliary!=null)
            {
                var systems=auxiliary.systems;if(systems==null)return false;
                if(auxiliary.action==RepairAuxAction.KeyOne||auxiliary.action==RepairAuxAction.KeyTwo)return round.Running&&!round.Training&&!round.ScramUsed;
            }
            return true;
        }
        void LateUpdate()
        {
            if(badge==null)return;
            if(game!=null&&game.Round.Score!=observedScore)
            {
                if(!game.UsesJournal&&game.Round.Score>observedScore&&((lever!=null&&game.Round.Task==RepairTask.Lever)||(valve!=null&&game.Round.Task==RepairTask.Valve)))Show(PlantFeedbackResult.Accepted);
                observedScore=game.Round.Score;
            }
            bool available=Relevant(),flash=IsShowingResult;
            bool selected=held||desktopHeld,pointed=hovered||desktopHovered;
            // No perpetual highlighting: relevant controls reveal themselves on actual hover, selection or action.
            if(!flash&&!pointed&&!selected&&Time.unscaledTime>=releaseAt){Hide();return;}
            if(viewer==null)viewer=Camera.main;
            if(viewer==null){Hide();return;}
            var bounds=Bounds();
            Vector3 anchor=bounds.center+Vector3.up*(bounds.extents.y+.035f);
            badge.position=anchor+(viewer.transform.position-anchor).normalized*.018f;badge.rotation=viewer.transform.rotation;
            float size=Mathf.Clamp(Mathf.Max(bounds.size.x,bounds.size.z)*.22f,.018f,.034f);
            float settle=flash?1+Mathf.Clamp01((pulseUntil-Time.unscaledTime-.4f)*4)*.12f:1;
            badge.localScale=Vector3.one;radius=size*settle;
            Color color=flash?result==PlantFeedbackResult.Accepted?new Color(.25f,1,.48f):result==PlantFeedbackResult.Rejected?new Color(1,.22f,.1f):new Color(1,.68f,.2f):selected?new Color(.9f,1,1):available?new Color(.25f,.85f,1):new Color(.6f,.64f,.68f);
            bool precision=game!=null&&!game.UsesJournal&&game.Round.Playable&&((lever!=null&&game.Round.Task==RepairTask.Lever)||(valve!=null&&game.Round.Task==RepairTask.Valve));
            bool inTarget=precision&&(lever!=null?game.Round.LeverValue>=.45f&&game.Round.LeverValue<=.6f:game.Round.ValveValue>=.4f&&game.Round.ValveValue<=.65f);
            if(selected&&precision&&!flash)color=inTarget?new Color(.3f,1,.5f):new Color(1,.68f,.2f);
            Tint(color);
            Progress=0;
            if(game!=null&&!game.UsesJournal&&game.Round.Playable&&game.Round.HoldTarget>0&&((lever!=null&&game.Round.Task==RepairTask.Lever)||(valve!=null&&game.Round.Task==RepairTask.Valve)))Progress=Mathf.Clamp01(game.Round.Hold/game.Round.HoldTarget);
            float arc=selected&&precision&&inTarget?Mathf.Max(.06f,Progress):1;
            for(int i=0;i<=Segments;i++){float a=(90-360*arc*i/Segments)*Mathf.Deg2Rad;circle[i]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius;}
            ring.loop=arc>=1;ring.positionCount=circle.Length;ring.SetPositions(circle);ring.enabled=true;ring.startColor=ring.endColor=color;SetInk(ring,color);
            ring.widthMultiplier=selected?.003f:.002f;
            mark.enabled=second.enabled=false;
            if(flash&&result==PlantFeedbackResult.Accepted)Symbol(mark,color,new Vector3(-.5f,0),new Vector3(-.12f,-.38f),new Vector3(.58f,.45f));
            else if(flash&&result==PlantFeedbackResult.Rejected){Symbol(mark,color,new Vector3(-.4f,-.4f),new Vector3(.4f,.4f));Symbol(second,color,new Vector3(-.4f,.4f),new Vector3(.4f,-.4f));}
            else if(flash&&result==PlantFeedbackResult.Unavailable)Symbol(mark,color,new Vector3(-.45f,0),new Vector3(.45f,0));
            else if(selected&&precision&&!inTarget)Symbol(mark,color,new Vector3(-.4f,0),new Vector3(.4f,0));
            else if(selected)Symbol(mark,color,new Vector3(0,-.35f),new Vector3(0,.35f));
        }
        void Tint(Color color)
        {
            if(!tinted)
            {
                for(int i=0;i<surfaces.Length;i++)
                {
                    if(surfaces[i]==null)continue;
                    surfaces[i].GetPropertyBlock(savedBlocks[i]);surfaces[i].GetPropertyBlock(tintBlocks[i]);
                    var m=surfaces[i].sharedMaterial;
                    baseColors[i]=savedBlocks[i].HasColor(BaseColorId)?savedBlocks[i].GetColor(BaseColorId):m!=null&&m.HasProperty(BaseColorId)?m.GetColor(BaseColorId):Color.gray;
                    baseEmission[i]=savedBlocks[i].HasColor(EmissionId)?savedBlocks[i].GetColor(EmissionId):m!=null&&m.HasProperty(EmissionId)?m.GetColor(EmissionId):Color.black;
                }
                tinted=true;
            }
            for(int i=0;i<surfaces.Length;i++)if(surfaces[i]!=null)
            {
                tintBlocks[i].SetColor(BaseColorId,Color.Lerp(baseColors[i],color,.22f));
                tintBlocks[i].SetColor(EmissionId,baseEmission[i]+color*.25f);
                surfaces[i].SetPropertyBlock(tintBlocks[i]);
            }
        }
        void RestoreTint()
        {if(!tinted)return;for(int i=0;i<surfaces.Length;i++)if(surfaces[i]!=null)surfaces[i].SetPropertyBlock(savedBlocks[i]);tinted=false;}
        Bounds Bounds()
        {
            if(interaction!=null&&interaction.colliders.Count>0&&interaction.colliders[0]!=null)
            {
                var b=interaction.colliders[0].bounds;
                foreach(var c in interaction.colliders)if(c!=null)b.Encapsulate(c.bounds);
                return b;
            }
            if(surfaces.Length>0&&surfaces[0]!=null){var b=surfaces[0].bounds;foreach(var r in surfaces)if(r!=null)b.Encapsulate(r.bounds);return b;}
            return new Bounds(transform.position,Vector3.one*.04f);
        }
        void Symbol(LineRenderer line,Color color,Vector3 a,Vector3 b)
        {line.positionCount=2;line.SetPosition(0,a*radius);line.SetPosition(1,b*radius);line.startColor=line.endColor=color;SetInk(line,color);line.widthMultiplier=.0028f;line.enabled=true;}
        void Symbol(LineRenderer line,Color color,Vector3 a,Vector3 b,Vector3 c)
        {Symbol(line,color,a,b);line.positionCount=3;line.SetPosition(2,c*radius);}
        void SetInk(LineRenderer line,Color color){inkColor.SetColor(BaseColorId,color);line.SetPropertyBlock(inkColor);}
        void Hide(){RestoreTint();if(ring!=null)ring.enabled=false;if(mark!=null)mark.enabled=false;if(second!=null)second.enabled=false;}
        void OnDestroy(){if(badge!=null)Destroy(badge.gameObject);}
    }
}
