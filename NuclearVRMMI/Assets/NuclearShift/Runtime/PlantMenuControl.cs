using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace NuclearShift
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMenuControl : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerEnterHandler,IPointerExitHandler
    {
        public PlantMenuController menu;
        public PlantMenuCommand command;
        public PlantOption option;
        public Image face;
        public TMP_Text label;
        XRSimpleInteractable interaction;
        PlantButtonStroke stroke;
        Color rest;
        bool desktopHover;
        bool uiHover,uiHeld;
        IXRInteractor uiActor;
        float nextPress,nextRepeat;
        bool Repeat=>command==PlantMenuCommand.Increase||command==PlantMenuCommand.Decrease;
        void Awake(){interaction=GetComponent<XRSimpleInteractable>();stroke=GetComponent<PlantButtonStroke>();if(face!=null)rest=face.color;}
        void OnEnable(){interaction.selectEntered.AddListener(Select);interaction.selectExited.AddListener(Release);}
        void OnDisable(){interaction.selectEntered.RemoveListener(Select);interaction.selectExited.RemoveListener(Release);desktopHover=uiHover=uiHeld=false;uiActor=null;if(face!=null)face.color=rest;}
        public void OnPointerDown(PointerEventData data)
        {
            if(data.button!=PointerEventData.InputButton.Left)return;
            uiHeld=true;uiActor=(data as TrackedDeviceEventData)?.interactor as IXRInteractor;
            Press(uiActor);nextRepeat=Time.unscaledTime+.45f;
        }
        public void OnPointerUp(PointerEventData data){uiHeld=false;uiActor=null;menu.settings.SaveNow();}
        public void OnPointerEnter(PointerEventData data){uiHover=true;}
        public void OnPointerExit(PointerEventData data){uiHover=false;uiHeld=false;uiActor=null;menu.settings.SaveNow();}
        void Select(SelectEnterEventArgs args)
        {
            Press(args.interactorObject);
            nextRepeat=Time.unscaledTime+.45f;
        }
        void Release(SelectExitEventArgs args){menu.settings.SaveNow();}
        public bool Press()=>Press(null);
        bool Press(IXRInteractor actor)
        {
            if(command==PlantMenuCommand.None||menu==null||Time.unscaledTime<nextPress)return false;
            nextPress=Time.unscaledTime+.11f;
            menu.Enqueue(this,actor);return true;
        }
        public void Feedback(IXRInteractor actor){if(stroke!=null)stroke.Pulse();PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click,transform,.55f);if(actor!=null)PlantMechanicalHaptics.Pulse(actor,.18f,.015f);}
        public void SetDesktopHover(bool hovered){desktopHover=hovered;}
        void Update()
        {
            if(command==PlantMenuCommand.None)return;
            if(face!=null)face.color=interaction.isSelected||uiHeld?Color.Lerp(rest,Color.white,.22f):interaction.isHovered||desktopHover||uiHover?Color.Lerp(rest,Color.white,.12f):rest;
            if(uiHeld&&stroke!=null)stroke.Pulse();
            if(Repeat&&(interaction.isSelected||uiHeld)&&Time.unscaledTime>=nextRepeat)
            {
                nextRepeat=Time.unscaledTime+.12f;
                Press(uiHeld?uiActor:interaction.interactorsSelecting.Count>0?interaction.interactorsSelecting[0]:null);
            }
        }
        public static PlantMenuControl FromRay(Ray ray)
        {
            if(!Physics.Raycast(ray,out var hit,12,~0,QueryTriggerInteraction.Collide))return null;
            return hit.collider.GetComponentInParent<PlantMenuControl>();
        }
    }
}
