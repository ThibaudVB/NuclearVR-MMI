using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public sealed class RepairInputButton : XRBaseInteractable
    {
        public RepairGameController game;
        public RepairTask task;
        public int index;
        public Transform cap;
        public AudioClip click;
        float last=-10,release;
        Vector3 rest;
        void Start(){if(cap!=null)rest=cap.localPosition;}
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);Press();}
        public void Press()
        {
            if(game==null||Time.unscaledTime-last<.3f)return;
            last=Time.unscaledTime;release=last+.18f;
            if(task==RepairTask.Procedure)game.Round.PressSwitch(index);
            if(task==RepairTask.Sensors)game.Round.SelectSensor(index);
            if(task==RepairTask.Fuse)game.InsertDesktopFuse();
            if(cap!=null)cap.localPosition=rest-Vector3.up*.006f;
            if(click!=null)AudioSource.PlayClipAtPoint(click,transform.position,.25f);
            game.Refresh();
        }
        void Update(){if(cap!=null&&Time.unscaledTime>release)cap.localPosition=rest;}
    }
}
