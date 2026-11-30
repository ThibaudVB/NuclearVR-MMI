using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    public enum PlantMenuCommand { None,Home,Settings,Back,Close,Play,Tutorial,Quit,ConfirmQuit,CancelQuit,Reset,Decrease,Increase }
    public sealed class PlantMenuController : MonoBehaviour
    {
        public PlantPlayerSettings settings;
        public PlantGameController plant;
        public RepairGameController game;
        public Camera playerCamera;
        public Transform xrRoot;
        public RectTransform window;
        public GameObject homePage,settingsPage,quitPage;
        public GameObject accessDock;
        public TMP_Text subtitle,playLabel,settingsFootnote;
        public GameObject tutorialButton;
        public TMP_Text[] percentages;
        public RectTransform[] fills;
        public static PlantMenuController Current {get;private set;}
        public bool Visible=>window!=null&&window.gameObject.activeInHierarchy;
        public string Page {get;private set;}="closed";
        bool returnToGame,wasRunning;
        struct Request {public PlantMenuControl control;public IXRInteractor actor;}
        readonly Queue<Request> requests=new Queue<Request>();
        public void Enqueue(PlantMenuControl control,IXRInteractor actor){if(requests.Count<16)requests.Enqueue(new Request{control=control,actor=actor});}
        void LateUpdate()
        {
            // Page changes happen after XRI's selection callbacks have finished.
            while(requests.Count>0)
            {
                var request=requests.Dequeue();var control=request.control;
                if(control!=null&&control.isActiveAndEnabled&&Execute(control.command,control.option))control.Feedback(request.actor);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){Current=null;}
        void Awake(){Current=this;}
        void OnEnable(){if(settings!=null)settings.Changed+=Refresh;}
        void OnDisable(){if(settings!=null)settings.Changed-=Refresh;}
        IEnumerator Start(){yield return null;yield return null;OpenHome();}
        void PositionWindow()
        {
            Vector3 forward=Vector3.ProjectOnPlane(playerCamera.transform.forward,Vector3.up);
            if(forward.sqrMagnitude<.01f)forward=xrRoot!=null?xrRoot.forward:Vector3.forward;
            forward.y=0;forward.Normalize();Vector3 eye=playerCamera.transform.position;
            if(xrRoot!=null&&eye.y<xrRoot.position.y+.75f)eye.y=xrRoot.position.y+1.65f;
            window.position=eye+forward*.60f-Vector3.up*.12f;window.rotation=Quaternion.LookRotation(forward,Vector3.up);
        }
        void Show(string page)
        {
            if(!Visible)PositionWindow();
            window.gameObject.SetActive(true);Page=page;
            if(accessDock!=null)accessDock.SetActive(false);
            homePage.SetActive(page=="home");settingsPage.SetActive(page=="settings");quitPage.SetActive(page=="quit");Refresh();
        }
        public void OpenHome(){returnToGame=false;Show("home");}
        public void OpenSettings(){returnToGame=!Visible&&game.Round.Running;Show("settings");}
        public void Close(){settings.SaveNow();window.gameObject.SetActive(false);Page="closed";if(accessDock!=null)accessDock.SetActive(true);}
        public bool Execute(PlantMenuCommand command,PlantOption option=PlantOption.Master)
        {
            switch(command)
            {
                case PlantMenuCommand.None:return false;
                case PlantMenuCommand.Home:OpenHome();break;
                case PlantMenuCommand.Settings:OpenSettings();break;
                case PlantMenuCommand.Back:settings.SaveNow();if(returnToGame)Close();else OpenHome();break;
                case PlantMenuCommand.Close:Close();break;
                case PlantMenuCommand.Play:
                    if(game.Round.Running&&!game.Round.Training){Close();break;}
                    if(!plant.Execute(PlantAction.BeginShift))return false;Close();break;
                case PlantMenuCommand.Tutorial:if(!plant.Execute(PlantAction.BeginTutorial))return false;Close();break;
                case PlantMenuCommand.Decrease:if(settings.Get(option)<=0)return false;settings.Set(option,settings.Get(option)-.05f);break;
                case PlantMenuCommand.Increase:if(settings.Get(option)>=1)return false;settings.Set(option,settings.Get(option)+.05f);break;
                case PlantMenuCommand.Reset:settings.ResetDefaults();break;
                case PlantMenuCommand.Quit:Show("quit");break;
                case PlantMenuCommand.CancelQuit:OpenHome();break;
                case PlantMenuCommand.ConfirmQuit:
                    settings.SaveNow();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying=false;
#else
                    Application.Quit();
#endif
                    break;
            }
            return true;
        }
        void Refresh()
        {
            bool running=game!=null&&game.Round.Running;
            if(playLabel!=null)playLabel.text=running&&!game.Round.Training?"REPRENDRE":"JOUER";
            if(tutorialButton!=null)tutorialButton.SetActive(!running);
            if(subtitle!=null)subtitle.text=Page=="settings"?"PARAMÈTRES":Page=="quit"?"QUITTER LE JEU ?":"NUCLEAR SHIFT";
            if(settingsFootnote!=null){settingsFootnote.text="";settingsFootnote.gameObject.SetActive(false);}
            if(settings==null||settings.Values==null)return;
            for(int i=0;i<percentages.Length;i++)
            {
                float value=settings.Get((PlantOption)i);
                if(percentages[i]!=null)percentages[i].text=Mathf.RoundToInt(value*100)+" %";
                if(i<fills.Length&&fills[i]!=null){var fill=fills[i];fill.anchorMax=new Vector2(value,1);}
            }
        }
        void Update()
        {
            bool running=game.Round.Running;
            if(running&&!wasRunning&&Visible)Close();wasRunning=running;
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
            {if(!Visible)OpenHome();else if(Page=="quit")Execute(PlantMenuCommand.CancelQuit);else if(Page=="settings")Execute(PlantMenuCommand.Back);else Close();}
        }
        void OnDestroy(){if(Current==this)Current=null;}
    }
}
