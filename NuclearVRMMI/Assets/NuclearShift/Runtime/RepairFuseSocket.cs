using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    /// <summary>
    /// ANCIEN EMPLACEMENT UNIQUE DE FUSIBLE (première version du jeu).
    /// Il est désactivé au démarrage par RepairGameController : les fusibles se rangent maintenant
    /// dans les 4 emplacements de la boîte (voir JournalFuseRack). On garde ce script car l'objet
    /// existe encore dans la scène ; il n'accepte plus aucun fusible.
    /// </summary>
    public sealed class RepairFuseSocket : XRSocketInteractor
    {
        public RepairGameController game;

        public override bool CanSelect(IXRSelectInteractable target) => false;
    }
}
