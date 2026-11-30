using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace NuclearShift
{
    /// <summary>
    /// Fuse socket (Unity XRSocketInteractor). Any fuse can be placed; the fuse instrument is good only when the
    /// colour matches the tablet. When the game makes the fuse blow (or starts a game) the socket follows the round:
    /// it ejects the fuse to its tray, or snaps the expected fuse in.
    /// </summary>
    public sealed class RepairFuseSocket : XRSocketInteractor
    {
        public RepairGameController game;
        int appliedVersion=-1;
        bool syncing;
        public override bool CanSelect(IXRSelectInteractable target)
        {
            var fuse=target.transform.GetComponent<RepairFuse>();
            return base.CanSelect(target)&&fuse!=null&&game!=null;
        }
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            var fuse=args.interactableObject.transform.GetComponent<RepairFuse>();
            if(fuse==null||game==null||syncing)return;
            game.Round.InsertFuse(fuse.color);PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Insert,transform);
        }
        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if(game!=null&&!syncing&&args.interactableObject.transform.GetComponent<RepairFuse>()!=null)game.Round.RemoveFuse();
        }
        void LateUpdate()
        {
            if(game==null||interactionManager==null)return;
            var r=game.Round;
            if(appliedVersion==r.FuseVersion)return;
            appliedVersion=r.FuseVersion;
            syncing=true;
            int inSocket=hasSelection?ColorOf(firstInteractableSelected):-1;
            if(inSocket!=r.FuseInSocket)
            {
                // Blown or replaced fuse: back to the tray.
                if(hasSelection){var held=firstInteractableSelected;interactionManager.SelectExit(this,held);var f=held.transform.GetComponent<RepairFuse>();if(f!=null)f.ResetToTray();}
                // Expected fuse (start of a game, desktop fallback): snapped into the socket.
                if(r.FuseInSocket>=0&&game.fuses!=null)foreach(var f in game.fuses)
                {
                    if(f==null||f.color!=r.FuseInSocket)continue;
                    var grab=f.GetComponent<XRGrabInteractable>();
                    if(grab==null||grab.isSelected)break;
                    f.transform.SetPositionAndRotation(attachTransform.position,attachTransform.rotation);
                    interactionManager.SelectEnter(this,(IXRSelectInteractable)grab);
                    break;
                }
            }
            syncing=false;
        }
        static int ColorOf(IXRSelectInteractable target){var f=target.transform.GetComponent<RepairFuse>();return f!=null?f.color:-1;}
    }
}
