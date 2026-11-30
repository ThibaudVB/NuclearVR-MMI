using TMPro;
using UnityEngine;
namespace NuclearShift
{
    public sealed class RepairNotebook : MonoBehaviour
    {
        public RepairGameController game;
        public TMP_Text page,counter;
        public int Page {get;private set;}
        static readonly string[] Pages={
            "POMPES\n\n1  RELEVER P2\n\n2  RELEVER P3\n\n3  RELEVER P1\n\nErreur : les trois leviers retombent.",
            "PUISSANCE\n\nRégler le levier\nentre 45 et 60 %.\n\nMaintenir 4 secondes.",
            "ALIMENTATION\n\nPrendre un fusible de la couleur du logement.\n\nL'insérer dans la case vide.",
            "CAPTEURS\n\nComparer les trois cadrans.\n\nToucher celui qui affiche une valeur différente.",
            "PRESSION\n\nTourner la vanne.\nMaintenir dans le vert.\n\nLe curseur règle le débit.",
            "CŒUR\n\nChaque panne ouverte le chauffe.\nUne panne oubliée le fait bondir.\n100 % = EXPLOSION.\n\nSCRAM : tourner les 2 clés.\nUne seule fois par nuit."};
        int shownPage=-1,shownStep=-1;
        public void Flip(int direction){Page=Mathf.Clamp(Page+direction,0,Pages.Length-1);Refresh();}
        void LateUpdate(){Refresh();}
        public void Refresh()
        {
            // Only rebuild the text when it changes: avoids per-frame string garbage on Quest.
            int step=game!=null&&Page==0&&game.Round.Task==RepairTask.Procedure&&game.Round.Playable?game.Round.Step:-1;
            if(Page==shownPage&&step==shownStep)return;
            shownPage=Page;shownStep=step;
            if(page!=null)page.text=step>=0?Pages[Page]+$"\n\n{step} / 3":Pages[Page];
            if(counter!=null)counter.text=$"{Page+1} / {Pages.Length}";
        }
    }
}
