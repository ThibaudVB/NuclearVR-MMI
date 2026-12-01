using System;

namespace NuclearShift
{
    // Les 5 postes de travail du pupitre. Gardé tel quel : les gyrophares et les boutons de la scène
    // enregistrent ce numéro pour savoir à quel poste ils appartiennent.
    public enum RepairTask { Lever, Procedure, Fuse, Sensors, Valve }

    // Les étapes d'une partie.
    public enum RepairPhase
    {
        Ready,        // écran d'accueil, on attend PRÊT
        Tutorial,     // tutoriel : tout est déréglé, pas de chrono
        Active,       // un round est en cours
        Intermission, // petite pause entre deux rounds
        Complete,     // partie finie (gagnée ou explosion)
    }

    // Les outils que le joueur doit garder réglés. Chacun a une fiche sur la tablette.
    public enum JournalControl { Pumps, Power, Fuses, Sensors, Pressure, Keys }

    /// <summary>
    /// TOUTE LA LOGIQUE D'UNE PARTIE (sans rien d'affiché à l'écran).
    ///
    /// Une partie = 3 rounds de 3 minutes. L'horloge du jeu va de 6:55 à 7:00 sur les 3 rounds.
    /// Au début d'un round, tous les outils sont bien réglés (gyrophares verts).
    /// Puis, de temps en temps, un outil se dérègle tout seul : son gyrophare passe au rouge.
    /// Tant qu'un outil est déréglé, le cœur chauffe. À 800 °C (Core = 1), c'est l'explosion.
    /// Le joueur lit le bon réglage sur la tablette et remet l'outil comme il faut.
    ///
    /// Ce fichier : état de la partie, rounds, horloge, chaleur, arrivée des pannes.
    /// L'autre moitié (RepairRound.Outils.cs) : ce que fait chaque geste du joueur sur un outil.
    /// </summary>
    public sealed partial class RepairRound
    {
        // ─────────────── Réglages du jeu (l'équilibrage) ───────────────

        public const int RoundsPerShift = 3;          // nombre de rounds dans une partie
        public const float RoundDuration = 180f;      // durée d'un round, en secondes réelles
        public const float IntermissionDuration = 6f; // pause entre deux rounds

        public const float FirstIncidentDelay = 8f;   // calme au début d'un round avant la 1re panne
        public const float BreakIntervalStart = 25f;  // temps moyen entre deux pannes au début...
        public const float BreakIntervalEnd = 14f;    // ...et à la fin de la partie (ça s'accélère)
        public const float MinBreakInterval = 4f;     // jamais deux pannes à moins de 4 s

        public const float CascadeDelayStart = 35f;   // un outil oublié trop longtemps dérègle son voisin...
        public const float CascadeDelayEnd = 25f;     // ...et ce délai raccourcit vers la fin

        public const float HeatPerFaultStart = .0035f; // chaleur ajoutée par seconde et par outil déréglé
        public const float HeatPerFaultEnd = .008f;
        public const float CoolingRate = .008f;        // refroidissement par seconde quand tout va bien
        public const float StrayGrace = 2.5f;          // un outil mal réglé à la main a 2,5 s avant l'alarme

        public const int JournalInterventions = 6;     // nombre d'outils (pompes, levier, fusibles, cadrans, vanne, clés)

        // Les outils qui peuvent tomber en panne pendant une partie (les clés n'ont pas de gyrophare).
        public static readonly JournalControl[] IncidentControls =
        {
            JournalControl.Pumps, JournalControl.Power, JournalControl.Fuses, JournalControl.Sensors, JournalControl.Pressure,
        };

        // Effet domino : si un outil reste en panne trop longtemps, il dérègle celui-ci.
        // Puissance → Pompes → Vanne → Puissance, et Fusibles ↔ Capteurs.
        static JournalControl? CascadeTarget(JournalControl control)
        {
            switch (control)
            {
                case JournalControl.Pumps: return JournalControl.Pressure;
                case JournalControl.Power: return JournalControl.Pumps;
                case JournalControl.Fuses: return JournalControl.Sensors;
                case JournalControl.Sensors: return JournalControl.Fuses;
                case JournalControl.Pressure: return JournalControl.Power;
                default: return null;
            }
        }

        // ─────────────── État de la partie ───────────────

        public RepairPhase Phase { get; private set; } = RepairPhase.Ready;
        public bool Training { get; private set; }    // vrai pendant le tutoriel
        public bool Won { get; private set; }
        public bool Meltdown { get; private set; }    // vrai si le cœur a fondu (800 °C)

        /// <summary>Chaleur du cœur : 0 = 500 °C (froid), 1 = 800 °C (explosion).</summary>
        public float Core { get; private set; }
        /// <summary>La chaleur la plus haute atteinte pendant la partie (pour l'écran de fin).</summary>
        public float PeakCore { get; private set; }

        /// <summary>Le bon réglage de chaque outil pour ce round (affiché sur la tablette).</summary>
        public JournalState Journal { get; private set; }
        public bool JournalMode => Journal != null;

        public int JournalRound { get; private set; }            // round en cours : 0, 1 ou 2
        public float ShiftRemaining { get; private set; } = RoundDuration; // temps restant dans le round
        public float IntermissionRemaining { get; private set; } // temps restant de la pause

        public int Repaired { get; private set; }         // outils réparés depuis le début de la partie
        public int IntroducedFaults { get; private set; } // pannes apparues depuis le début de la partie
        public int ActiveFaults { get; private set; }     // outils en panne en ce moment

        /// <summary>Pour les tests automatiques : toujours le même hasard.</summary>
        public bool Deterministic { get; set; }

        /// <summary>
        /// Pause : vrai quand le menu est ouvert en pleine partie (réglé par RepairGameController).
        /// Le chrono, les pannes et la chaleur s'arrêtent, et on ne peut plus toucher aux outils.
        /// </summary>
        public bool Paused { get; set; }

        public bool Running => Phase != RepairPhase.Ready && Phase != RepairPhase.Complete;
        public bool Playable => (Phase == RepairPhase.Active || Phase == RepairPhase.Tutorial) && !Paused;
        public bool Intermission => Phase == RepairPhase.Intermission;

        /// <summary>Avancement de toute la partie : 0 à 6:55, 1 à 7:00. Sert à accélérer les pannes.</summary>
        public float ShiftProgress
        {
            get
            {
                float secondsPlayed = JournalRound * RoundDuration + (RoundDuration - ShiftRemaining);
                return Clamp01(secondsPlayed / (RoundsPerShift * RoundDuration));
            }
        }

        /// <summary>Secondes d'horloge depuis 6:55:00 (0 → 300 sur toute la partie).</summary>
        public float GameClock => ShiftProgress * 300f;
        public float Elapsed => GameClock;
        public float Intensity => Training ? 0 : ShiftProgress;

        // Les valeurs qui changent pendant la partie (elles glissent du début à la fin).
        float BreakInterval => Lerp(BreakIntervalStart, BreakIntervalEnd, ShiftProgress);
        float CascadeDelay => Lerp(CascadeDelayStart, CascadeDelayEnd, ShiftProgress);
        float HeatPerFault => Lerp(HeatPerFaultStart, HeatPerFaultEnd, ShiftProgress);

        // Pour chaque outil : est-il en panne ? depuis combien de temps ?
        readonly bool[] faulty = new bool[JournalInterventions];
        readonly float[] faultAge = new float[JournalInterventions];
        readonly float[] strayTime = new float[JournalInterventions]; // temps passé « mal réglé à la main »

        float nextIncident;            // secondes avant la prochaine panne
        Random rng = new Random();

        public bool HasFault(JournalControl control) => faulty[(int)control];

        // ─────────────── Démarrer une partie ───────────────

        /// <summary>Lance une partie (ou le tutoriel) avec ce réglage de référence.</summary>
        public void StartJournal(JournalState reference, bool training)
        {
            if (reference == null) throw new ArgumentNullException(nameof(reference));

            Training = training;
            Won = false;
            Meltdown = false;
            Core = 0;
            PeakCore = 0;
            JournalRound = 0;
            IntermissionRemaining = 0;
            Repaired = 0;
            IntroducedFaults = 0;
            rng = Deterministic ? new Random(1234) : new Random();

            if (training)
            {
                // Tutoriel : on dérègle les 6 outils d'un coup, le joueur les remet un par un, sans chrono.
                SetReference(reference);
                ShiftRemaining = RoundDuration;
                for (int i = 0; i < JournalInterventions; i++)
                    Scramble((JournalControl)i, false);
                Phase = RepairPhase.Tutorial;
            }
            else
            {
                BeginRound(reference);
            }
        }

        void SetReference(JournalState reference)
        {
            Journal = reference;
            Array.Clear(faulty, 0, faulty.Length);
            Array.Clear(faultAge, 0, faultAge.Length);
            Array.Clear(strayTime, 0, strayTime.Length);
            ActiveFaults = 0;
            for (int slot = 0; slot < 4; slot++)
                normalFuses[slot] = Array.IndexOf(JournalState.FuseColors, reference.fuseOrder[slot]);
        }

        // Début d'un round : tous les outils sur le bon réglage, cœur à 500 °C, puis les pannes arrivent.
        void BeginRound(JournalState reference)
        {
            SetReference(reference);
            for (int i = 0; i < JournalInterventions; i++)
                Restore((JournalControl)i);
            ShiftRemaining = RoundDuration;
            Core = 0;
            nextIncident = FirstIncidentDelay;
            Phase = RepairPhase.Active;
        }

        void EndRound()
        {
            bool lastRound = JournalRound + 1 >= RoundsPerShift;
            if (lastRound)
            {
                FinishGame(!Meltdown);
                return;
            }

            // Pause : on éteint toutes les pannes, la tablette annonce le round suivant.
            Array.Clear(faulty, 0, faulty.Length);
            ActiveFaults = 0;
            IntermissionRemaining = IntermissionDuration;
            Phase = RepairPhase.Intermission;
        }

        /// <summary>
        /// Abandon (retour au menu principal pendant une partie) : plus de partie en cours,
        /// toutes les pannes disparaissent et les outils reviennent sur le bon réglage.
        /// </summary>
        public void Abandon()
        {
            if (Journal != null)
                for (int i = 0; i < JournalInterventions; i++)
                    Restore((JournalControl)i);
            Array.Clear(faulty, 0, faulty.Length);
            ActiveFaults = 0;
            Won = false;
            Meltdown = false;
            Core = 0;
            JournalRound = 0;
            ShiftRemaining = RoundDuration;
            IntermissionRemaining = 0;
            Paused = false;
            Phase = RepairPhase.Ready;
        }

        void FinishGame(bool won)
        {
            Won = won;
            Phase = RepairPhase.Complete;
        }

        // ─────────────── À chaque image du jeu ───────────────

        /// <summary>Fait avancer la partie de <paramref name="dt"/> secondes. Appelé à chaque image.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            if (Paused) return; // menu ouvert : le temps du jeu est figé
            dt = Math.Min(dt, .1f); // une grosse saccade ne doit pas faire sauter plusieurs secondes

            // Rien ne bouge avant la partie, après la partie, ni pendant le tutoriel.
            if (!Running || Training) return;

            if (Phase == RepairPhase.Intermission)
            {
                TickIntermission(dt);
                return;
            }

            ShiftRemaining = Math.Max(0, ShiftRemaining - dt);
            if (ShiftRemaining <= 0)
            {
                EndRound();
                return;
            }

            TickIncidents(dt);
            TickEachTool(dt);
            TickCoreHeat(dt);
        }

        void TickIntermission(float dt)
        {
            IntermissionRemaining = Math.Max(0, IntermissionRemaining - dt);
            if (IntermissionRemaining > 0) return;

            // Round suivant : nouveau réglage de référence, différent pour chaque outil.
            JournalRound++;
            BeginRound(JournalState.Random(rng, Journal));
        }

        // De temps en temps, un outil tombe en panne.
        void TickIncidents(float dt)
        {
            nextIncident -= dt;
            if (nextIncident > 0) return;

            BreakRandomControl();

            // Le délai avant la panne suivante est tiré au hasard autour de la moyenne (loi exponentielle),
            // mais jamais moins de MinBreakInterval secondes.
            float randomDelay = -BreakInterval * (float)Math.Log(1 - rng.NextDouble());
            nextIncident = Math.Max(MinBreakInterval, randomDelay);
        }

        void TickEachTool(float dt)
        {
            foreach (var control in IncidentControls)
            {
                int i = (int)control;

                if (faulty[i])
                {
                    // Outil en panne depuis trop longtemps : il dérègle son voisin (effet domino).
                    faultAge[i] += dt;
                    if (faultAge[i] >= CascadeDelay)
                    {
                        faultAge[i] = 0;
                        var neighbour = CascadeTarget(control);
                        if (neighbour.HasValue && !faulty[(int)neighbour.Value])
                            Scramble(neighbour.Value, true);
                    }
                }
                else if (!Matches(control))
                {
                    // Le joueur a mal réglé un outil qui allait bien : après un petit délai, alarme.
                    strayTime[i] += dt;
                    if (strayTime[i] >= StrayGrace) MarkFaulty(control);
                }
                else
                {
                    strayTime[i] = 0;
                }
            }
        }

        // Le cœur chauffe tant qu'au moins un outil est en panne, et refroidit quand tout va bien.
        void TickCoreHeat(float dt)
        {
            if (ActiveFaults > 0) Heat(dt * HeatPerFault * ActiveFaults);
            else Core = Math.Max(0, Core - dt * CoolingRate);
        }

        void Heat(float amount)
        {
            if (Training || Meltdown) return;

            Core = Math.Min(1, Core + amount);
            PeakCore = Math.Max(PeakCore, Core);

            if (Core >= 1)
            {
                Meltdown = true;
                FinishGame(false);
            }
        }

        // ─────────────── Pannes ───────────────

        /// <summary>Met en panne un outil qui marchait, tiré au hasard. Renvoie false si tout est déjà en panne.</summary>
        public bool BreakRandomControl()
        {
            if (!JournalMode || !Running) return false;

            int working = 0;
            foreach (var control in IncidentControls)
                if (!faulty[(int)control]) working++;
            if (working == 0) return false;

            int pick = rng.Next(working);
            foreach (var control in IncidentControls)
            {
                if (faulty[(int)control]) continue;
                if (pick == 0)
                {
                    Scramble(control, true);
                    return true;
                }
                pick--;
            }
            return false;
        }

        /// <summary>Pour les tests : met cet outil en panne tout de suite.</summary>
        public void BreakControl(JournalControl control)
        {
            if (JournalMode && Running && !faulty[(int)control]) Scramble(control, true);
        }

        /// <summary>Touche de test (M dans l'éditeur) : le cœur passe directement à 800 °C.</summary>
        public void ForceMeltdown()
        {
            if (Running && !Training) Heat(1);
        }

        void MarkFaulty(JournalControl control)
        {
            int i = (int)control;
            if (faulty[i]) return;

            faulty[i] = true;
            faultAge[i] = 0;
            strayTime[i] = 0;
            IntroducedFaults++;
            ActiveFaults++;
        }

        // ─────────────── Petits outils de calcul ───────────────

        static float Clamp01(float value) => Math.Max(0, Math.Min(1, value));
        static float Lerp(float from, float to, float t) => from + (to - from) * Clamp01(t);
    }
}
