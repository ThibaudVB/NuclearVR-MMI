using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace NuclearShift
{
    public sealed class RepairNotebookTab : XRBaseInteractable
    {
        public RepairNotebook book;
        public int direction;
        float last=-1;
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);Press();}
        public void Press(){if(Time.unscaledTime-last<.25f)return;last=Time.unscaledTime;book.Flip(direction);}
    }
}
