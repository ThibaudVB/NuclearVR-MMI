namespace NuclearShift
{
    /// <summary>
    /// LE BON RÉGLAGE DE CHAQUE OUTIL pour un round (c'est ce que dessine la tablette).
    ///
    /// Un nouveau réglage est tiré au hasard à chaque round avec Random(), et chaque outil y prend
    /// une valeur différente du round précédent : impossible de jouer de mémoire.
    /// </summary>
    [System.Serializable]
    public sealed class JournalState
    {
        public static readonly string[] FuseColors = { "rouge", "bleu", "vert", "jaune" };
        public static readonly string[] PressureZoneNames = { "BASSE", "MOYENNE", "HAUTE" };
        public const int GaugeStep = 20; // les cadrans avancent de 20 en 20 : 0, 20, 40, 60, 80

        public string name;         // numéro de fiche affiché sur la tablette, ex. « FICHE 7012 »
        public bool[] pumpsUp;      // P1, P2, P3 : true = manette en haut
        public int leverNotch;      // cran du levier de puissance (1 à 5)
        public string[] fuseOrder;  // couleur attendue dans chaque emplacement de fusible (1 à 4)
        public int[] gaugeValues;   // valeur attendue sur les cadrans A, B, C
        public int sliderNotch;     // cran du curseur de débit (1 à 5), ne compte pas dans le réglage
        public int pressureZone = 1; // zone de pression : 0 BASSE, 1 MOYENNE, 2 HAUTE
        public bool keysFlat;       // les deux clés à plat (true) ou debout (false)

        public string PressureLabel => PressureZoneNames[pressureZone];

        /// <summary>Quelques réglages fixes, utilisés par les tests automatiques.</summary>
        public static readonly JournalState[] All =
        {
            new JournalState { name = "A", pumpsUp = new[] { true, true, false }, leverNotch = 5, fuseOrder = new[] { "jaune", "rouge", "vert", "bleu" }, gaugeValues = new[] { 20, 20, 20 }, sliderNotch = 1, keysFlat = true },
            new JournalState { name = "B", pumpsUp = new[] { true, true, true }, leverNotch = 1, fuseOrder = new[] { "rouge", "bleu", "jaune", "vert" }, gaugeValues = new[] { 20, 20, 20 }, sliderNotch = 2, keysFlat = true },
            new JournalState { name = "C", pumpsUp = new[] { false, true, true }, leverNotch = 3, fuseOrder = new[] { "rouge", "jaune", "bleu", "vert" }, gaugeValues = new[] { 20, 20, 20 }, sliderNotch = 5, keysFlat = false },
            new JournalState { name = "D", pumpsUp = new[] { true, false, true }, leverNotch = 3, fuseOrder = new[] { "vert", "bleu", "rouge", "jaune" }, gaugeValues = new[] { 40, 40, 40 }, sliderNotch = 2, keysFlat = false },
            new JournalState { name = "E", pumpsUp = new[] { false, true, true }, leverNotch = 3, fuseOrder = new[] { "vert", "rouge", "jaune", "bleu" }, gaugeValues = new[] { 60, 60, 60 }, sliderNotch = 4, keysFlat = true },
        };

        /// <summary>
        /// Tire un nouveau réglage au hasard. Si <paramref name="previous"/> est donné, chaque outil
        /// (pompes, levier, fusibles, cadrans, pression) prend une valeur différente de celle d'avant.
        /// </summary>
        public static JournalState Random(System.Random rng, JournalState previous = null)
        {
            var s = new JournalState();
            s.name = "FICHE " + rng.Next(1000, 10000);
            s.sliderNotch = 1 + rng.Next(5);

            // Pompes : un nombre de 1 à 7 dont chaque bit dit si une pompe est en haut (jamais toutes en bas).
            int pumpBits;
            do pumpBits = rng.Next(1, 8);
            while (previous != null && pumpBits == PumpBits(previous.pumpsUp));
            s.pumpsUp = new[] { (pumpBits & 1) != 0, (pumpBits & 2) != 0, (pumpBits & 4) != 0 };

            do s.leverNotch = 1 + rng.Next(5);
            while (previous != null && s.leverNotch == previous.leverNotch);

            // Fusibles : on mélange les 4 couleurs.
            s.fuseOrder = (string[])FuseColors.Clone();
            do Shuffle(s.fuseOrder, rng);
            while (previous != null && SameOrder(s.fuseOrder, previous.fuseOrder));

            s.gaugeValues = new int[3];
            do
            {
                for (int i = 0; i < 3; i++) s.gaugeValues[i] = GaugeStep * rng.Next(5);
            }
            while (previous != null && previous.gaugeValues != null && SameGauges(s.gaugeValues, previous.gaugeValues));

            do s.pressureZone = rng.Next(3);
            while (previous != null && s.pressureZone == previous.pressureZone);

            s.keysFlat = rng.Next(2) == 0;
            return s;
        }

        static int PumpBits(bool[] up) => (up[0] ? 1 : 0) | (up[1] ? 2 : 0) | (up[2] ? 4 : 0);

        static void Shuffle(string[] items, System.Random rng)
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        static bool SameOrder(string[] a, string[] b)
        {
            for (int i = 0; i < 4; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        static bool SameGauges(int[] a, int[] b) => a[0] == b[0] && a[1] == b[1] && a[2] == b[2];
    }
}
