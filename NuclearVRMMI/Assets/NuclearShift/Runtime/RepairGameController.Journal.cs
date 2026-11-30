using TMPro;
using UnityEngine;

namespace NuclearShift
{
    public sealed partial class RepairGameController
    {
        RepairNotebook notebook;
        RepairTablet tablet;
        PlantLever journalLever;
        JournalFuseRack fuseRack;
        int displayedSeconds = -1, displayedCore = -1, displayedMode = -1;
        int lastIntroduced = -1, lastJournalRound = -1;
        readonly int[] shownGaugeValues = { -1, -1, -1 };
        // Réglage de la partie précédente : le suivant change pour chaque outil.
        JournalState lastReference;
        readonly System.Random referenceRandom = new System.Random();
        public RepairTablet Tablet => tablet;
        public bool UsesTablet => tablet != null;
        public bool UsesJournal => tablet != null || notebook != null && notebook.HasPages;
        /// <summary>Angle de la manette d'une pompe en position HAUTE (bout du manche plus haut). BAS = -PumpUpAngle.</summary>
        public const float PumpUpAngle = 35;

        void ConfigureJournal()
        {
            tablet = GetComponentInChildren<RepairTablet>();
            notebook = tablet != null ? null : GetComponentInChildren<RepairNotebook>();
            if (tablet != null && tablet.game == null) tablet.game = this;
            if (!UsesJournal) return;
            // Grande horloge en face du joueur (au-dessus de l'écran PUISSANCE).
            if (tablet != null && Application.isPlaying && FindAnyObjectByType<ShiftClockBoard>() == null)
                ShiftClockBoard.Create(this, clock != null ? clock.font : TMP_Settings.defaultFontAsset);
            journalLever = GetComponentInChildren<PlantLever>();
            var slider = GetComponentInChildren<RepairFlowSlider>();
            SetDetents(journalLever);
            // Le geste et l'affichage des pompes suivent le journal : manette haute = pompe « HAUT »
            // (vérifié par RepairPlayChecks : le bout du manche est plus haut à PumpUpAngle).
            foreach (var input in GetComponentsInChildren<RepairInputButton>(true))
                if (input.task == RepairTask.Procedure && input.TryGetComponent<PlantMechanicalSwitch>(out var toggle))
                {
                    toggle.onAngle = PumpUpAngle;
                    toggle.offAngle = -PumpUpAngle;
                }
            SetDetents(slider);
            var box = transform.Find("Control_Boite_Fusibles_01");
            if (box != null && fuses.Length == 4)
            {
                fuseRack = new JournalFuseRack(this, box);
                var socket = GetComponentInChildren<RepairFuseSocket>();
                if (socket != null) socket.gameObject.SetActive(false);
            }
            foreach (var lamp in stationLamps) if (lamp != null) lamp.enabled = false;
            if (binder != null) binder.enabled = false;
            if (objective != null) objective.enabled = false;
            if (localHint != null) localHint.enabled = false;
            if (summary != null) summary.enabled = false;
            var launch = transform.Find("IntegratedReadyAndTutorialPanel");
            if (clock != null && launch != null)
            {
                var display = (RectTransform)clock.transform.parent;
                display.SetParent(launch, false);
                display.SetLocalPositionAndRotation(new Vector3(0, .016f, .088f), Quaternion.Euler(90, 0, 0));
                display.localScale = Vector3.one * .001f;
                display.sizeDelta = new Vector2(300, 33);
                clock.rectTransform.sizeDelta = display.sizeDelta;
                clock.fontSize = 19;
                clock.alignment = TextAlignmentOptions.Center;
            }
            var monitor = transform.Find("IntegratedMissionMonitor");
            if (monitor != null && (clock == null || !clock.transform.IsChildOf(monitor))) monitor.gameObject.SetActive(false);
        }

        static void SetDetents(Component control)
        {
            if (control != null && control.TryGetComponent<PlantMechanicalFeel>(out var feel)) feel.divisions = 4;
        }

        void BeginJournal(bool training)
        {
            if (tablet != null)
            {
                // Nouveau réglage de référence à chaque partie, différent pour chaque outil.
                var reference = Round.Deterministic ? JournalState.All[0] : JournalState.Random(referenceRandom, lastReference);
                lastReference = reference;
                Round.StartJournal(reference, training);
                tablet.NewShift(reference);
            }
            else
            {
                notebook.NewShift();
                Round.StartJournal(RepairNotebook.NormalState, training);
            }
            DesktopFuse = -1;
            lastIntroduced = lastJournalRound = -1;
            displayedMode = -1;
            RefreshJournal();
        }

        void RefreshJournal()
        {
            if (Round.JournalMode)
            {
                // Nouvelle panne, réparation ou nouveau round (réglages changés) : les fusibles se recalent.
                int roundKey = Round.Round * 8 + Round.JournalRound;
                if (lastIntroduced != Round.IntroducedFaults || lastJournalRound != roundKey)
                {
                    lastIntroduced = Round.IntroducedFaults;
                    lastJournalRound = roundKey;
                    fuseRack?.Sync();
                }
                if (Round.Journal != lastReference && !Round.Training) lastReference = Round.Journal;
                if (journalLever != null) journalLever.RefreshJournalPose();
                for (int i = 0; i < switchHandles.Length; i++)
                    if (switchHandles[i] != null) switchHandles[i].localRotation = Quaternion.Euler(Round.IsPumpOn(i) ? PumpUpAngle : -PumpUpAngle, 0, 0);
                for (int i = 0; i < 3; i++)
                {
                    int value = Round.GaugeAt(i);
                    if (value == shownGaugeValues[i]) continue;
                    shownGaugeValues[i] = value;
                    if (needles[i + 1] != null) needles[i + 1].localRotation = Quaternion.Euler(0, -120 + value * 3f, 0);
                    if (gaugeReadouts[i + 1] != null) gaugeReadouts[i + 1].SetText(i == 0 ? "A  {0}" : i == 1 ? "B  {0}" : "C  {0}", value);
                }
                if (gaugeReadouts.Length > 4 && gaugeReadouts[4] != null)
                    gaugeReadouts[4].SetText("{0:0.0} bar", Round.ValveValue * 20);
                if (gaugeReadouts.Length > 0 && gaugeReadouts[0] != null)
                    gaugeReadouts[0].SetText("CRAN {0}", Round.LeverNotch);
                if (scorch != null) scorch.SetActive(Round.Core > .6f || Round.Meltdown);
                if (pump != null) { pump.volume = Mathf.Lerp(.06f, .16f, Round.Core); pump.pitch = Mathf.Lerp(1, 1.25f, Round.Core); }
            }
            RefreshBeacons();

            if (clock == null) return;
            // Heure murale 6:55:00 → 7:00:00 et cœur en °C (500 → 800), comme sur la tablette.
            int seconds = RepairTablet.WallClockSeconds(Round);
            int mode = Round.Phase == RepairPhase.Ready ? 0 : Round.Phase == RepairPhase.Complete ? (Round.Won ? 3 : 4) : Round.Training ? 2 : Round.Intermission ? 5 : 1;
            int core = RepairTablet.CoreCelsius(Round);
            if (mode == 5) core = Mathf.CeilToInt(Round.IntermissionRemaining);
            mode += 10 * Round.JournalRound;
            if (mode == displayedMode && seconds == displayedSeconds && core == displayedCore) return;
            displayedSeconds = seconds;
            displayedCore = core;
            displayedMode = mode;
            int roundNumber = Round.JournalRound + 1;
            mode %= 10;
            if (mode == 0) clock.SetText("6:55:00   •   PRÊT ?   •   3 ROUNDS JUSQU'À 7:00");
            else if (mode == 5) clock.SetText("ROUND {0} / 3 DANS {1} s   •   NOUVEAUX RÉGLAGES", roundNumber + 1, core);
            else if (mode == 1) clock.SetText("ROUND {0}/3   •   {1}:{2:00}:{3:00}   •   CŒUR {4} °C", roundNumber, seconds / 3600, seconds / 60 % 60, seconds % 60, core);
            else if (mode == 2) clock.SetText("TUTORIEL");
            else if (mode == 3) clock.SetText("7:00:00   •   QUART TERMINÉ");
            else if (mode == 4 && !Round.Meltdown) clock.SetText("QUART PERDU");
            else if (mode == 4 && Round.Meltdown) clock.SetText("{0}:{1:00}:{2:00}   •   FUSION DU CŒUR", seconds / 3600, seconds / 60 % 60, seconds % 60);
            else clock.SetText("{0}:{1:00}:{2:00}   •   CŒUR {3} °C", seconds / 3600, seconds / 60 % 60, seconds % 60, core);
        }

        // Gyrophare de chaque outil : vert tant qu'il est conforme, rouge + bip quand il est déréglé.
        void RefreshBeacons()
        {
            if (!Round.JournalMode) return;
            foreach (var control in RepairRound.IncidentControls)
            {
                var beacon = PlantToolBeacon.For(control);
                if (beacon != null) beacon.SetAlert(Round.Running && Round.HasFault(control));
            }
        }

        void LateUpdate() => fuseRack?.ApplyPendingDock();

        public bool TryDesktopJournalSlot(Collider hit)
        {
            if (fuseRack == null || !fuseRack.UseDesktopSlot(hit, DesktopFuse)) return false;
            DesktopFuse = -1;
            return true;
        }
    }
}
