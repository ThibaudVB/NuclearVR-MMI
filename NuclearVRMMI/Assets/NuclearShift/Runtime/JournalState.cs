namespace NuclearShift
{
    // L'état normal de la console pour chaque version du journal (A à E).
    // Le jeu tire une version au hasard : le journal et les commandes doivent utiliser les mêmes valeurs.
    [System.Serializable]
    public sealed class JournalState
    {
        public string name;
        public bool[] pumpsUp;      // P1 P2 P3 : true = en haut
        public int leverNotch;      // cran du levier (1 à 5)
        public string[] fuseOrder;  // couleurs des fusibles de 1 à 4 : jaune, rouge, bleu, vert
        public int gaugeValue;      // valeur normale des cadrans A B C
        public int sliderNotch;     // cran du curseur (1 à 5)
        public bool keysFlat;       // clés à plat (true) ou debout (false)

        public static readonly JournalState[] All={
            new JournalState{name="A",pumpsUp=new[]{true,true,false},leverNotch=5,fuseOrder=new[]{"jaune","rouge","vert","bleu"},gaugeValue=20,sliderNotch=1,keysFlat=true},
            new JournalState{name="B",pumpsUp=new[]{true,true,true},leverNotch=1,fuseOrder=new[]{"rouge","bleu","jaune","vert"},gaugeValue=20,sliderNotch=2,keysFlat=true},
            new JournalState{name="C",pumpsUp=new[]{false,true,true},leverNotch=3,fuseOrder=new[]{"rouge","jaune","bleu","vert"},gaugeValue=20,sliderNotch=5,keysFlat=false},
            new JournalState{name="D",pumpsUp=new[]{true,false,true},leverNotch=3,fuseOrder=new[]{"vert","bleu","rouge","jaune"},gaugeValue=40,sliderNotch=2,keysFlat=false},
            new JournalState{name="E",pumpsUp=new[]{false,true,true},leverNotch=3,fuseOrder=new[]{"vert","rouge","jaune","bleu"},gaugeValue=60,sliderNotch=4,keysFlat=true},
        };
    }
}
