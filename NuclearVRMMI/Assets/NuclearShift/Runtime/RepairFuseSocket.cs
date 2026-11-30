using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace NuclearShift
{
    public sealed class RepairFuseSocket : XRSocketInteractor
    {
        public RepairGameController game;
        int ejectedForRound=-1;
        float nextReject;
        protected override void OnHoverEntered(HoverEnterEventArgs args)
        {
            base.OnHoverEntered(args);
            var fuse=args.interactableObject.transform.GetComponent<RepairFuse>();
            if(fuse!=null&&game!=null&&game.Round.Playable&&game.Round.Task==RepairTask.Fuse&&fuse.color!=game.Round.FuseColor&&UnityEngine.Time.unscaledTime>=nextReject)
            {nextReject=UnityEngine.Time.unscaledTime+.6f;PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Reject,transform,.65f);}
        }
        public override bool CanSelect(IXRSelectInteractable target)
        {
            var fuse=target.transform.GetComponent<RepairFuse>();
            return base.CanSelect(target)&&fuse!=null&&game!=null&&game.Round.Playable&&game.Round.Task==RepairTask.Fuse&&fuse.color==game.Round.FuseColor;
        }
        protected override void OnSelectEntered(SelectEnterEventArgs args){base.OnSelectEntered(args);var fuse=args.interactableObject.transform.GetComponent<RepairFuse>();if(fuse!=null&&game!=null){game.Round.InsertFuse(fuse.color);PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Insert,transform);} }
        // A fuse inserted earlier used to stay locked in the socket: the next fuse round (or a replay) could not be solved.
        void LateUpdate()
        {
            if(game==null)return;
            var r=game.Round;
            if(r.Phase!=RepairPhase.Briefing&&r.Phase!=RepairPhase.Ready&&r.Phase!=RepairPhase.Complete)return;
            if(ejectedForRound==r.Round&&r.Phase==RepairPhase.Briefing)return;
            ejectedForRound=r.Phase==RepairPhase.Briefing?r.Round:-1;
            if(!hasSelection||interactionManager==null)return;
            var held=firstInteractableSelected;
            interactionManager.SelectExit(this,held);
            var fuse=held.transform.GetComponent<RepairFuse>();
            if(fuse!=null)fuse.ResetToTray();
        }
    }
}
