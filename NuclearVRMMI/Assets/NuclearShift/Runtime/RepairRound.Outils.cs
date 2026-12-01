using System;

namespace NuclearShift
{
    /// <summary>
    /// LES OUTILS DU PUPITRE ET LES GESTES DU JOUEUR (suite de RepairRound.cs).
    ///
    /// Pour chaque outil on garde sa position actuelle : pompes haut/bas, cran du levier, fusibles dans les
    /// emplacements, valeur des 3 cadrans, pression de la vanne, clés. On compare avec le bon réglage
    /// (Journal) pour savoir si l'outil est bien réglé. Quand le joueur remet un outil en panne sur le bon
    /// réglage, la panne disparaît et le cœur refroidit un peu.
    /// </summary>
    public sealed partial class RepairRound
    {
        // ─────────────── Position actuelle de chaque outil ───────────────

        readonly bool[] pumpsUp = new bool[3];   // P1, P2, P3 : true = manette en haut
        readonly int[] fusesInSlots = new int[4]; // couleur (0 rouge, 1 bleu, 2 vert, 3 jaune) dans chaque emplacement
        readonly int[] normalFuses = new int[4];  // la bonne couleur pour chaque emplacement
        readonly int[] gauges = new int[3];       // valeur affichée par les cadrans A, B, C
        readonly bool[] keysFlat = new bool[2];   // les deux clés : true = à plat

        /// <summary>Levier de puissance, de 0 (cran 1) à 1 (cran 5).</summary>
        public float LeverValue { get; private set; } = .5f;
        /// <summary>Roue de la vanne, de 0 (0 bar) à 1 (20 bar).</summary>
        public float ValveValue { get; private set; } = .5f;
        /// <summary>Cran du curseur de débit (1 à 5). Il bouge, mais ne compte pas dans le réglage.</summary>
        public int SliderNotch { get; private set; }

        public int LeverNotch => Notch(LeverValue);
        public bool IsPumpOn(int index) => pumpsUp[index];
        public int FuseAt(int slot) => fusesInSlots[slot];
        public int TargetFuseAt(int slot) => normalFuses[slot];
        public int GaugeAt(int index) => gauges[index];
        public bool KeyFlat(int index) => keysFlat[index];

        // ─────────────── Crans et zones de pression ───────────────

        /// <summary>Transforme une position 0..1 en cran 1..5.</summary>
        public static int Notch(float value) => 1 + (int)Math.Round(Clamp01(value) * 4, MidpointRounding.AwayFromZero);
        /// <summary>Transforme un cran 1..5 en position 0..1.</summary>
        public static float NotchValue(int notch) => (notch - 1) * .25f;

        // Les 3 zones de la vanne (0..1 = 0..20 bar) : BASSE 3–7 bar, MOYENNE 8–13 bar, HAUTE 14–18 bar.
        public static float PressureMin(int zone) => zone == 0 ? .15f : zone == 2 ? .7f : .4f;
        public static float PressureMax(int zone) => zone == 0 ? .35f : zone == 2 ? .9f : .65f;
        public static float PressureCenter(int zone) => (PressureMin(zone) + PressureMax(zone)) * .5f;
        public static bool PressureNormal(float value, int zone) => value >= PressureMin(zone) && value <= PressureMax(zone);
        int PressureZone => Journal != null ? Journal.pressureZone : 1;

        // ─────────────── Bon réglage / mauvais réglage ───────────────

        /// <summary>Vrai si l'outil est exactement sur le bon réglage de la tablette.</summary>
        public bool Matches(JournalControl control)
        {
            if (Journal == null) return true;

            switch (control)
            {
                case JournalControl.Pumps:
                    return pumpsUp[0] == Journal.pumpsUp[0]
                        && pumpsUp[1] == Journal.pumpsUp[1]
                        && pumpsUp[2] == Journal.pumpsUp[2];

                case JournalControl.Power:
                    return LeverNotch == Journal.leverNotch;

                case JournalControl.Fuses:
                    return AllFusesInPlace();

                case JournalControl.Sensors:
                    return gauges[0] == Journal.gaugeValues[0]
                        && gauges[1] == Journal.gaugeValues[1]
                        && gauges[2] == Journal.gaugeValues[2];

                case JournalControl.Pressure:
                    return PressureNormal(ValveValue, PressureZone);

                case JournalControl.Keys:
                    return keysFlat[0] == Journal.keysFlat && keysFlat[1] == Journal.keysFlat;

                default:
                    return false;
            }
        }

        bool AllFusesInPlace()
        {
            for (int slot = 0; slot < 4; slot++)
                if (fusesInSlots[slot] != normalFuses[slot]) return false;
            return true;
        }

        bool AnyFuseInPlace()
        {
            for (int slot = 0; slot < 4; slot++)
                if (fusesInSlots[slot] == normalFuses[slot]) return true;
            return false;
        }

        /// <summary>Remet un outil exactement sur le bon réglage.</summary>
        void Restore(JournalControl control)
        {
            switch (control)
            {
                case JournalControl.Pumps:
                    Array.Copy(Journal.pumpsUp, pumpsUp, 3);
                    break;
                case JournalControl.Power:
                    LeverValue = NotchValue(Journal.leverNotch);
                    break;
                case JournalControl.Fuses:
                    Array.Copy(normalFuses, fusesInSlots, 4);
                    break;
                case JournalControl.Sensors:
                    for (int i = 0; i < 3; i++) gauges[i] = Journal.gaugeValues[i];
                    break;
                case JournalControl.Pressure:
                    ValveValue = PressureCenter(PressureZone);
                    SliderNotch = Journal.sliderNotch;
                    break;
                case JournalControl.Keys:
                    keysFlat[0] = Journal.keysFlat;
                    keysFlat[1] = Journal.keysFlat;
                    break;
            }
        }

        /// <summary>
        /// Dérègle un outil.
        /// En partie (incident = true) : une panne ciblée (une pompe, deux fusibles inversés, un ou deux cadrans...).
        /// Dans le tutoriel (incident = false) : tout l'outil est faux.
        /// </summary>
        void Scramble(JournalControl control, bool incident)
        {
            Restore(control);

            switch (control)
            {
                case JournalControl.Pumps:
                    ScramblePumps(incident);
                    break;

                case JournalControl.Power:
                    LeverValue = NotchValue(OtherNotch(Journal.leverNotch));
                    break;

                case JournalControl.Fuses:
                    if (incident) SwapTwoFuses();
                    else ShuffleAllFuses();
                    break;

                case JournalControl.Sensors:
                    ScrambleGauges(incident);
                    break;

                case JournalControl.Pressure:
                    int wrongZone = (PressureZone + rng.Next(1, 3)) % 3;
                    ValveValue = PressureCenter(wrongZone) + (float)(rng.NextDouble() - .5) * .08f;
                    if (!incident) SliderNotch = 1 + rng.Next(5);
                    break;

                case JournalControl.Keys:
                    keysFlat[0] = !Journal.keysFlat;
                    keysFlat[1] = !Journal.keysFlat;
                    break;
            }

            MarkFaulty(control);
        }

        void ScramblePumps(bool incident)
        {
            // Chaque bit de "flip" dit quelle pompe on retourne (bit 0 = P1, bit 1 = P2, bit 2 = P3).
            int flip;
            if (incident)
            {
                flip = 1 << rng.Next(3);                         // une pompe...
                if (rng.Next(3) == 0) flip |= 1 << rng.Next(3);  // ...et parfois une deuxième
            }
            else
            {
                flip = rng.Next(1, 8); // tutoriel : au moins une pompe, au hasard
            }

            for (int i = 0; i < 3; i++)
                if ((flip & (1 << i)) != 0) pumpsUp[i] = !pumpsUp[i];
        }

        void SwapTwoFuses()
        {
            int a = rng.Next(4);
            int b = (a + rng.Next(1, 4)) % 4;
            (fusesInSlots[a], fusesInSlots[b]) = (fusesInSlots[b], fusesInSlots[a]);
        }

        // Tutoriel : on mélange jusqu'à ce qu'aucun fusible ne soit à sa place.
        void ShuffleAllFuses()
        {
            do
            {
                for (int i = 3; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (fusesInSlots[i], fusesInSlots[j]) = (fusesInSlots[j], fusesInSlots[i]);
                }
            }
            while (AnyFuseInPlace());
        }

        void ScrambleGauges(bool incident)
        {
            if (!incident)
            {
                for (int i = 0; i < 3; i++) gauges[i] = OtherGauge(Journal.gaugeValues[i]);
                return;
            }

            // Un cadran faux, et une fois sur deux un deuxième.
            int first = rng.Next(3);
            gauges[first] = OtherGauge(Journal.gaugeValues[first]);
            if (rng.Next(2) == 0)
            {
                int second = (first + rng.Next(1, 3)) % 3;
                gauges[second] = OtherGauge(Journal.gaugeValues[second]);
            }
        }

        int OtherNotch(int correct) => 1 + (correct - 1 + rng.Next(1, 5)) % 5;
        int OtherGauge(int correct) => (correct + JournalState.GaugeStep * rng.Next(1, 5)) % 100;

        // ─────────────── Quand le joueur touche un outil ───────────────

        // Dans le tutoriel, on ne peut toucher que les outils encore à réparer.
        bool CanAdjust(JournalControl control) => Playable && (!Training || HasFault(control));

        /// <summary>
        /// Appelé après chaque geste du joueur sur un outil.
        /// - Il dérègle un outil qui allait bien : petit coup de chaleur.
        /// - Il remet en place un outil en panne : la panne disparaît et le cœur refroidit un peu.
        /// </summary>
        void AfterPlayerChanged(JournalControl control, bool wasCorrect, bool isCorrect)
        {
            // En partie, les clés n'ont pas de gyrophare : elles ne comptent pas.
            if (!Training && control == JournalControl.Keys) return;

            if (wasCorrect && !isCorrect && !Training && !HasFault(control))
                Heat(.035f);

            bool repaired = HasFault(control) && Matches(control) && Running;
            if (!repaired) return;

            int i = (int)control;
            faulty[i] = false;
            faultAge[i] = 0;
            strayTime[i] = 0;
            ActiveFaults--;
            Repaired++;

            if (Training)
            {
                if (Repaired == JournalInterventions) FinishGame(true);
                return;
            }
            Core = Math.Max(0, Core - .04f);
        }

        /// <summary>Bascule la pompe P1, P2 ou P3 (index 0, 1, 2).</summary>
        public void PressSwitch(int index)
        {
            if (!CanAdjust(JournalControl.Pumps) || index < 0 || index >= 3) return;

            bool wasCorrect = Matches(JournalControl.Pumps);
            pumpsUp[index] = !pumpsUp[index];
            AfterPlayerChanged(JournalControl.Pumps, wasCorrect, Matches(JournalControl.Pumps));
        }

        /// <summary>Le joueur bouge le levier de puissance (0..1). Le levier s'arrête sur des crans.</summary>
        public void SetLever(float value)
        {
            if (float.IsNaN(value)) return;
            int oldNotch = LeverNotch;
            int newNotch = Notch(value);
            if (!CanAdjust(JournalControl.Power) || oldNotch == newNotch) return;

            LeverValue = NotchValue(newNotch);
            AfterPlayerChanged(JournalControl.Power, oldNotch == Journal.leverNotch, newNotch == Journal.leverNotch);
        }

        /// <summary>Le joueur tourne la roue de la vanne (0..1 = 0..20 bar).</summary>
        public void SetValve(float value)
        {
            if (float.IsNaN(value) || !CanAdjust(JournalControl.Pressure)) return;

            bool wasCorrect = PressureNormal(ValveValue, PressureZone);
            ValveValue = Clamp01(value);
            AfterPlayerChanged(JournalControl.Pressure, wasCorrect, PressureNormal(ValveValue, PressureZone));
        }

        /// <summary>Curseur de débit : il bouge, mais ne fait pas partie du réglage à respecter.</summary>
        public void SetSlider(float value)
        {
            if (!JournalMode || float.IsNaN(value) || !CanAdjust(JournalControl.Pressure)) return;
            SliderNotch = Notch(value);
        }

        /// <summary>Appui sur le bouton du cadran A, B ou C : l'aiguille avance d'une graduation (0, 20, 40, 60, 80).</summary>
        public void SelectSensor(int index)
        {
            if (!CanAdjust(JournalControl.Sensors) || index < 0 || index >= 3) return;

            bool wasCorrect = Matches(JournalControl.Sensors);
            gauges[index] = (gauges[index] + JournalState.GaugeStep) % 100;
            AfterPlayerChanged(JournalControl.Sensors, wasCorrect, Matches(JournalControl.Sensors));
        }

        /// <summary>Tourne une des deux clés.</summary>
        public void ToggleJournalKey(int index)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Keys) || index < 0 || index >= 2) return;

            bool wasCorrect = Matches(JournalControl.Keys);
            keysFlat[index] = !keysFlat[index];
            AfterPlayerChanged(JournalControl.Keys, wasCorrect, Matches(JournalControl.Keys));
        }

        /// <summary>
        /// Le joueur pose le fusible de couleur <paramref name="color"/> dans l'emplacement <paramref name="slot"/>.
        /// Le fusible qui s'y trouvait prend la place laissée libre (on échange les deux).
        /// </summary>
        public bool MoveJournalFuse(int color, int slot)
        {
            if (!JournalMode || !CanAdjust(JournalControl.Fuses) || slot < 0 || slot >= 4) return false;

            int from = Array.IndexOf(fusesInSlots, color);
            if (from < 0 || from == slot) return false;

            bool wasCorrect = AllFusesInPlace();
            (fusesInSlots[from], fusesInSlots[slot]) = (fusesInSlots[slot], fusesInSlots[from]);
            AfterPlayerChanged(JournalControl.Fuses, wasCorrect, AllFusesInPlace());
            return true;
        }
    }
}
