using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public enum RepairAuxAction { Acknowledge, KeyOne, KeyTwo, Phone }
    public sealed class RepairAuxButton : XRBaseInteractable
    {
        public RepairMapSystems systems;
        public RepairAuxAction action;
        float last=-10;
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);Press();}
        public void Press(){if(systems==null||Time.unscaledTime-last<.4f)return;last=Time.unscaledTime;switch(action){case RepairAuxAction.Acknowledge:systems.Acknowledge();break;case RepairAuxAction.KeyOne:systems.TurnKey(0);break;case RepairAuxAction.KeyTwo:systems.TurnKey(1);break;case RepairAuxAction.Phone:systems.AnswerPhone();break;}}
    }
}
