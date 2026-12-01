using TMPro;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// LE CHEF D'ORCHESTRE DE LA PARTIE (posé sur l'objet « SalleDeControle »).
    ///
    /// - Il garde la partie en cours (Round = toute la logique, voir RepairRound.cs).
    /// - Quand on appuie sur PRÊT ou TUTORIEL, il tire un nouveau réglage de référence et lance la partie.
    /// - À chaque image, il fait avancer la partie puis met la salle à jour : position des manettes
    ///   de pompes, aiguilles des cadrans, textes des écrans, gyrophares, fusibles rangés...
    ///
    /// Les champs publics sont remplis dans la scène (Inspector) : ne pas les renommer,
    /// sinon Unity perd le lien avec les objets de la salle.
    /// </summary>
    public sealed class RepairGameController : MonoBehaviour
    {
        // ─────────────── Objets de la salle (remplis dans l'Inspector) ───────────────

        [Header("Écrans")]
        [Tooltip("Petit texte d'état sous le panneau PRÊT (« 6:55:00 • PRÊT ? »...). Sa police sert aussi aux autres textes créés par le jeu.")]
        public TMP_Text clock;
        [Tooltip("Valeurs affichées sous les cadrans : 0 = levier, 1 à 3 = cadrans A B C, 4 = pression.")]
        public TMP_Text[] gaugeReadouts;

        [Header("Commandes du pupitre")]
        [Tooltip("Aiguilles des cadrans : 0 = levier, 1 à 3 = cadrans A B C, 4 = pression.")]
        public Transform[] needles;
        [Tooltip("Manettes des trois pompes P1, P2, P3.")]
        public Transform[] switchHandles;
        [Tooltip("Les quatre fusibles qu'on peut attraper.")]
        public RepairFuse[] fuses;

        [Header("Sons et effets")]
        public AudioSource pump;
        public AudioSource ambience;
        [Tooltip("Traces de brûlé qui apparaissent quand le cœur devient très chaud.")]
        public GameObject scorch;

        [Header("Anciens affichages (cachés au démarrage, ils ne servent plus)")]
        public TMP_Text objective;
        public TMP_Text summary;
        public TMP_Text binder;
        public TMP_Text localHint;
        public Renderer[] stationLamps;

        // ─────────────── État ───────────────

        /// <summary>La partie en cours (toute la logique du jeu).</summary>
        public RepairRound Round { get; private set; } = new RepairRound();

        /// <summary>La tablette posée sur le pupitre (trouvée tout seul au démarrage).</summary>
        public RepairTablet Tablet { get; private set; }
        public bool UsesTablet => Tablet != null;
        public bool UsesJournal => Tablet != null;

        /// <summary>Angle de la manette d'une pompe en haut. En bas, c'est l'angle opposé.</summary>
        public const float PumpUpAngle = 35;

        /// <summary>Couleurs des fusibles : rouge, bleu, vert, jaune (dans cet ordre partout dans le jeu).</summary>
        public static readonly Color[] FuseColors =
        {
            new Color(.85f, .08f, .055f),
            new Color(.05f, .25f, .85f),
            new Color(.06f, .65f, .2f),
            new Color(.98f, .74f, .035f),
        };

        /// <summary>Jeu à la souris : couleur du fusible « tenu » par le pointeur (-1 = aucun).</summary>
        public int DesktopFuse { get; private set; } = -1;

        PlantLever powerLever;
        JournalFuseRack fuseRack;
        JournalState lastReference;                 // réglage précédent : le suivant sera différent
        readonly System.Random referenceRandom = new System.Random();

        // Pour ne mettre à jour un texte ou un fusible que quand quelque chose a changé.
        int shownSecond = -1, shownCore = -1, shownState = -1;
        int lastFaultCount = -1, lastRoundIndex = -1;
        readonly int[] shownGauges = { -1, -1, -1 };

        // ─────────────── Démarrage ───────────────

        void Start()
        {
            Tablet = GetComponentInChildren<RepairTablet>();
            if (Tablet != null && Tablet.game == null) Tablet.game = this;

            HideOldDisplays();
            HideTutorialButton();
            SetupControls();
            SetupFuseBox();
            MoveStatusTextUnderReadyPanel();

            if (Tablet != null && FindAnyObjectByType<ShiftClockBoard>() == null)
                ShiftClockBoard.Create(this, clock != null ? clock.font : TMP_Settings.defaultFontAsset);

            Refresh();
        }

        // Les écrans et lampes de l'ancienne version du jeu sont cachés.
        void HideOldDisplays()
        {
            foreach (var lamp in stationLamps)
                if (lamp != null) lamp.enabled = false;
            if (objective != null) objective.enabled = false;
            if (summary != null) summary.enabled = false;
            if (binder != null) binder.enabled = false;
            if (localHint != null) localHint.enabled = false;

            var oldMonitor = transform.Find("IntegratedMissionMonitor");
            bool clockLivesThere = clock != null && oldMonitor != null && clock.transform.IsChildOf(oldMonitor);
            if (oldMonitor != null && !clockLivesThere) oldMonitor.gameObject.SetActive(false);
        }

        // Le tutoriel est retiré du jeu : on cache son bouton sur le pupitre (le bouton PRÊT reste).
        void HideTutorialButton()
        {
            foreach (var button in GetComponentsInChildren<PlantPushButton>(true))
                if (button.action == PlantAction.BeginTutorial) button.gameObject.SetActive(false);
        }

        void SetupControls()
        {
            // Le levier et le curseur s'arrêtent sur 5 crans (4 intervalles).
            powerLever = GetComponentInChildren<PlantLever>();
            SetFiveNotches(powerLever);
            SetFiveNotches(GetComponentInChildren<RepairFlowSlider>());

            // Les interrupteurs des pompes basculent entre +35° (haut) et -35° (bas).
            foreach (var input in GetComponentsInChildren<RepairInputButton>(true))
            {
                if (input.task != RepairTask.Procedure) continue;
                if (input.TryGetComponent<PlantMechanicalSwitch>(out var toggle))
                {
                    toggle.onAngle = PumpUpAngle;
                    toggle.offAngle = -PumpUpAngle;
                }
            }
        }

        static void SetFiveNotches(Component control)
        {
            if (control != null && control.TryGetComponent<PlantMechanicalFeel>(out var feel))
                feel.divisions = 4;
        }

        void SetupFuseBox()
        {
            var box = transform.Find("Control_Boite_Fusibles_01");
            if (box == null || fuses.Length != 4) return;

            fuseRack = new JournalFuseRack(this, box);

            // L'ancien emplacement unique de fusible n'est plus utilisé.
            var oldSocket = GetComponentInChildren<RepairFuseSocket>();
            if (oldSocket != null) oldSocket.gameObject.SetActive(false);
        }

        // Le petit texte d'état passe sous le panneau PRÊT / TUTORIEL.
        void MoveStatusTextUnderReadyPanel()
        {
            var readyPanel = transform.Find("IntegratedReadyAndTutorialPanel");
            if (clock == null || readyPanel == null) return;

            var display = (RectTransform)clock.transform.parent;
            display.SetParent(readyPanel, false);
            display.SetLocalPositionAndRotation(new Vector3(0, .016f, .088f), Quaternion.Euler(90, 0, 0));
            display.localScale = Vector3.one * .001f;
            display.sizeDelta = new Vector2(300, 33);
            clock.rectTransform.sizeDelta = display.sizeDelta;
            clock.fontSize = 19;
            clock.alignment = TextAlignmentOptions.Center;
        }

        // ─────────────── Lancer une partie ───────────────

        /// <summary>Appelé par le bouton PRÊT (et JOUER du menu). Renvoie false si l'action n'est pas possible maintenant.</summary>
        public bool Execute(PlantAction action)
        {
            if (action != PlantAction.BeginShift) return false; // le tutoriel a été retiré du jeu

            // On peut lancer depuis l'accueil ou depuis l'écran de fin.
            bool canStart = Round.Phase == RepairPhase.Ready || Round.Phase == RepairPhase.Complete;
            if (!canStart || Tablet == null) return false;

            // Nouveau réglage de référence, différent du précédent pour chaque outil.
            var reference = Round.Deterministic ? JournalState.All[0] : JournalState.Random(referenceRandom, lastReference);
            lastReference = reference;
            Round.StartJournal(reference, false);
            Tablet.NewShift(reference);

            DesktopFuse = -1;
            lastFaultCount = -1;
            lastRoundIndex = -1;
            shownState = -1;

            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Start, transform);
            Refresh();
            return true;
        }

        // ─────────────── À chaque image ───────────────

        void Update()
        {
            // Menu ouvert en pleine partie = pause (sauf pendant la fusion : la séquence finale continue).
            var menu = PlantMenuController.Current;
            Round.Paused = menu != null && menu.Visible && Round.Running && !Round.Meltdown;
            PlantToolBeacon.Paused = Round.Paused;
            Round.Tick(Time.deltaTime);
            Refresh();
        }

        void LateUpdate()
        {
            fuseRack?.ApplyPendingDock();
        }

        /// <summary>Met toute la salle à jour d'après l'état de la partie.</summary>
        public void Refresh()
        {
            if (Round.JournalMode)
            {
                UpdateFuses();
                if (Round.Journal != lastReference && !Round.Training) lastReference = Round.Journal;
                if (powerLever != null) powerLever.RefreshJournalPose();
                UpdatePumpHandles();
                UpdateGauges();
                UpdateReadouts();
                UpdateCoreEffects();
            }
            UpdateBeacons();
            UpdateStatusText();
        }

        // Nouvelle panne, réparation ou nouveau round : les fusibles se replacent dans leurs emplacements.
        void UpdateFuses()
        {
            // Un seul nombre qui change dès qu'il y a une panne, une réparation ou un nouveau round.
            int changeKey = Round.JournalRound * 10000 + Round.Repaired;
            if (lastFaultCount == Round.IntroducedFaults && lastRoundIndex == changeKey) return;

            lastFaultCount = Round.IntroducedFaults;
            lastRoundIndex = changeKey;
            fuseRack?.Sync();
        }

        void UpdatePumpHandles()
        {
            for (int i = 0; i < switchHandles.Length; i++)
            {
                if (switchHandles[i] == null) continue;
                float angle = Round.IsPumpOn(i) ? PumpUpAngle : -PumpUpAngle;
                switchHandles[i].localRotation = Quaternion.Euler(angle, 0, 0);
            }
        }

        // Cadrans A, B, C : l'aiguille tourne de 3° par unité (0 à -120°, 80 à +120°).
        void UpdateGauges()
        {
            string[] letters = { "A", "B", "C" };
            for (int i = 0; i < 3; i++)
            {
                int value = Round.GaugeAt(i);
                if (value == shownGauges[i]) continue;
                shownGauges[i] = value;

                if (needles[i + 1] != null) needles[i + 1].localRotation = Quaternion.Euler(0, -120 + value * 3f, 0);
                if (gaugeReadouts[i + 1] != null) gaugeReadouts[i + 1].SetText(letters[i] + "  {0}", value);
            }
        }

        void UpdateReadouts()
        {
            if (gaugeReadouts.Length > 4 && gaugeReadouts[4] != null)
                gaugeReadouts[4].SetText("{0:0.0} bar", Round.ValveValue * 20);
            if (gaugeReadouts.Length > 0 && gaugeReadouts[0] != null)
                gaugeReadouts[0].SetText("CRAN {0}", Round.LeverNotch);
        }

        // Plus le cœur est chaud, plus la pompe ronfle fort et aigu ; au-delà de 680 °C, des traces de brûlé.
        void UpdateCoreEffects()
        {
            if (scorch != null) scorch.SetActive(Round.Core > .6f || Round.Meltdown);
            if (pump != null)
            {
                pump.volume = Mathf.Lerp(.06f, .16f, Round.Core);
                pump.pitch = Mathf.Lerp(1, 1.25f, Round.Core);
            }
        }

        // Gyrophare de chaque outil : vert quand il est bien réglé, rouge + bip quand il est en panne.
        void UpdateBeacons()
        {
            if (!Round.JournalMode) return;
            foreach (var control in RepairRound.IncidentControls)
            {
                var beacon = PlantToolBeacon.For(control);
                if (beacon != null) beacon.SetAlert(Round.Running && Round.HasFault(control));
            }
        }

        // Petit texte sous le panneau PRÊT : heure de la partie et température du cœur.
        void UpdateStatusText()
        {
            if (clock == null) return;

            int seconds = RepairTablet.WallClockSeconds(Round);
            int core = RepairTablet.CoreCelsius(Round);
            int state = StatusState();
            if (state == 5) core = Mathf.CeilToInt(Round.IntermissionRemaining);
            state += 10 * Round.JournalRound;

            if (state == shownState && seconds == shownSecond && core == shownCore) return;
            shownState = state;
            shownSecond = seconds;
            shownCore = core;

            int round = Round.JournalRound + 1;
            switch (state % 10)
            {
                case 0: clock.SetText("6:55:00   •   PRÊT ?   •   3 ROUNDS JUSQU'À 7:00"); break;
                case 1: clock.SetText("ROUND {0}/3   •   {1}:{2:00}:{3:00}   •   CŒUR {4} °C", round, seconds / 3600, seconds / 60 % 60, seconds % 60, core); break;
                case 2: clock.SetText("TUTORIEL"); break;
                case 3: clock.SetText("7:00:00   •   QUART TERMINÉ"); break;
                case 4: clock.SetText("{0}:{1:00}:{2:00}   •   FUSION DU CŒUR", seconds / 3600, seconds / 60 % 60, seconds % 60); break;
                case 5: clock.SetText("ROUND {0} / 3 DANS {1} s   •   NOUVEAUX RÉGLAGES", round + 1, core); break;
            }
        }

        // 0 accueil, 1 en jeu, 2 tutoriel, 3 gagné, 4 explosion, 5 pause entre deux rounds.
        int StatusState()
        {
            if (Round.Phase == RepairPhase.Ready) return 0;
            if (Round.Phase == RepairPhase.Complete) return Round.Won ? 3 : 4;
            if (Round.Training) return 2;
            if (Round.Intermission) return 5;
            return 1;
        }

        // ─────────────── Jeu à la souris (sans casque) ───────────────

        /// <summary>Clic sur un fusible : on le « tient ». Clic sur un autre fusible déjà rangé : on les échange.</summary>
        public void PickFuse(int color)
        {
            if (fuseRack != null && DesktopFuse >= 0 && color != DesktopFuse)
            {
                fuseRack.SwapDesktop(DesktopFuse, color);
                DesktopFuse = -1;
                return;
            }
            DesktopFuse = color;
        }

        /// <summary>Clic sur un emplacement de fusible avec un fusible « tenu ».</summary>
        public bool TryDesktopJournalSlot(Collider hit)
        {
            if (fuseRack == null || !fuseRack.UseDesktopSlot(hit, DesktopFuse)) return false;
            DesktopFuse = -1;
            return true;
        }
    }
}
