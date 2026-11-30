using TMPro;
using UnityEngine;
namespace NuclearShift
{
    /// <summary>
    /// The tablet: one card per instrument showing its good state for this game (drawn at random at start).
    /// Only one card is visible at a time, so checking the five means scrolling. It never shows which instrument
    /// is broken, nor how many: only the temperature tells that something is wrong.
    /// </summary>
    public sealed class RepairNotebook : MonoBehaviour
    {
        public RepairGameController game;
        public TMP_Text page,counter;
        public int Page {get;private set;}
        const int Cards=RepairRound.Instruments;
        static readonly string[] Gestures={"Tirer le levier","Basculer les interrupteurs","Poser le fusible dans le logement","Appuyer sur la référence","Tourner la roue"};
        static readonly string[][] ShortNames={new[]{"BAS","MILIEU","HAUT"},new[]{"P1","P2","P3"},new[]{"ROUGE","BLEU","VERT"},new[]{"T1","T2","SECOURS"},new[]{"BASSE","MOYENNE","HAUTE"}};
        int shownPage=-1,shownGame=-1;bool shownRunning;
        /// <summary>Next / previous card (arrows or swipe). The list loops so the five can be checked in a row.</summary>
        public void Flip(int direction){Page=((Page+direction)%Cards+Cards)%Cards;Refresh();}
        void LateUpdate(){Refresh();}
        public void Refresh()
        {
            bool running=game!=null&&game.Round.Running;
            int gameId=game!=null?game.Round.GameNumber:0;
            if(gameId!=shownGame&&running)Page=0;
            // Only rebuild the text when it changes: avoids per-frame string garbage on Quest.
            if(Page==shownPage&&running==shownRunning&&gameId==shownGame)return;
            shownPage=Page;shownRunning=running;shownGame=gameId;
            if(page!=null)page.text=running?Card(game.Round,Page):"TABLETTE\n\n<size=140%><b>PRÊT  /  TUTORIEL</b></size>\n\nLancer une partie pour\nafficher les consignes.";
            if(counter!=null)counter.text=running?$"{Page+1} / {Cards}":"";
        }
        static string Card(RepairRound r,int i)
        {
            // Name, a small "drawing" of the three positions with the good one marked, and the value in big.
            var options=new System.Text.StringBuilder();
            for(int s=0;s<RepairRound.States;s++)
            {
                if(s>0)options.Append("   ");
                string name=ShortNames[i][s];
                options.Append(s==r.GoodState[i]?$"<b>[ {name} ]</b>":$"<alpha=#66>{name}<alpha=#FF>");
            }
            return $"{RepairRound.InstrumentNames[i]}\n\n<size=150%><b>{r.GoodStateName(i)}</b></size>\n\n{options}\n\n<size=80%>{Gestures[i]}</size>";
        }
    }
}
