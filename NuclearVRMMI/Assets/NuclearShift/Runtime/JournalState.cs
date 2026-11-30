namespace NuclearShift
{
    // Le réglage de référence (« bon état ») de chaque outil pour une partie.
    // La tablette l'affiche ; les commandes sont jugées dessus. Un nouveau réglage est tiré
    // à chaque partie (Random) et chaque outil y change par rapport à la partie précédente.
    [System.Serializable]
    public sealed class JournalState
    {
        public static readonly string[] FuseColors = { "rouge", "bleu", "vert", "jaune" };
        public static readonly string[] PressureZoneNames = { "BASSE", "MOYENNE", "HAUTE" };
        public const int GaugeStep = 20;

        public string name;
        public bool[] pumpsUp;      // P1 P2 P3 : true = en haut
        public int leverNotch;      // cran du levier (1 à 5)
        public string[] fuseOrder;  // couleurs des fusibles de 1 à 4 : jaune, rouge, bleu, vert
        public int[] gaugeValues;   // valeur de référence de chaque cadran A B C (0, 20, 40, 60 ou 80)
        public int sliderNotch;     // cran du curseur (1 à 5)
        public int pressureZone = 1;// zone de pression : 0 BASSE, 1 MOYENNE, 2 HAUTE
        public bool keysFlat;       // clés à plat (true) ou debout (false)

        public static readonly JournalState[] All={
            new JournalState{name="A",pumpsUp=new[]{true,true,false},leverNotch=5,fuseOrder=new[]{"jaune","rouge","vert","bleu"},gaugeValues=new[]{20,20,20},sliderNotch=1,keysFlat=true},
            new JournalState{name="B",pumpsUp=new[]{true,true,true},leverNotch=1,fuseOrder=new[]{"rouge","bleu","jaune","vert"},gaugeValues=new[]{20,20,20},sliderNotch=2,keysFlat=true},
            new JournalState{name="C",pumpsUp=new[]{false,true,true},leverNotch=3,fuseOrder=new[]{"rouge","jaune","bleu","vert"},gaugeValues=new[]{20,20,20},sliderNotch=5,keysFlat=false},
            new JournalState{name="D",pumpsUp=new[]{true,false,true},leverNotch=3,fuseOrder=new[]{"vert","bleu","rouge","jaune"},gaugeValues=new[]{40,40,40},sliderNotch=2,keysFlat=false},
            new JournalState{name="E",pumpsUp=new[]{false,true,true},leverNotch=3,fuseOrder=new[]{"vert","rouge","jaune","bleu"},gaugeValues=new[]{60,60,60},sliderNotch=4,keysFlat=true},
        };

        /// <summary>
        /// Tire le réglage de référence d'une nouvelle partie. Si <paramref name="previous"/> est donné,
        /// chaque outil (pompes, levier, fusibles, cadrans, pression) prend une valeur différente.
        /// 7 × 5 × 24 × 125 × 3 combinaisons : la tablette ne se joue jamais de mémoire.
        /// </summary>
        public static JournalState Random(System.Random rng, JournalState previous = null)
        {
            var s = new JournalState { name = "FICHE " + rng.Next(1000, 10000), sliderNotch = 1 + rng.Next(5) };

            int mask;
            do mask = rng.Next(1, 8);
            while (previous != null && mask == Mask(previous.pumpsUp));
            s.pumpsUp = new[] { (mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0 };

            do s.leverNotch = 1 + rng.Next(5);
            while (previous != null && s.leverNotch == previous.leverNotch);

            s.fuseOrder = (string[])FuseColors.Clone();
            do
                for (int i = 3; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (s.fuseOrder[i], s.fuseOrder[j]) = (s.fuseOrder[j], s.fuseOrder[i]);
                }
            while (previous != null && SameOrder(s.fuseOrder, previous.fuseOrder));

            s.gaugeValues = new int[3];
            do for (int i = 0; i < 3; i++) s.gaugeValues[i] = GaugeStep * rng.Next(5);
            while (previous != null && previous.gaugeValues != null &&
                s.gaugeValues[0] == previous.gaugeValues[0] && s.gaugeValues[1] == previous.gaugeValues[1] && s.gaugeValues[2] == previous.gaugeValues[2]);

            do s.pressureZone = rng.Next(3);
            while (previous != null && s.pressureZone == previous.pressureZone);

            s.keysFlat = rng.Next(2) == 0;
            return s;
        }

        static int Mask(bool[] up) => (up[0] ? 1 : 0) | (up[1] ? 2 : 0) | (up[2] ? 4 : 0);

        static bool SameOrder(string[] a, string[] b)
        {
            for (int i = 0; i < 4; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public string PressureLabel => PressureZoneNames[pressureZone];
    }
}
