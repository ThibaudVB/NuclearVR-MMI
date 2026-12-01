using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// LA TABLETTE DU JOUEUR : une fiche par outil (Pompes, Puissance, Fusibles, Capteurs, Pression).
    /// Chaque fiche montre le BON réglage de l'outil pour le round en cours (il change à chaque round).
    /// La tablette ne dit jamais quel outil est en panne : ce sont les gyrophares qui le disent.
    /// En haut de l'écran : l'heure (6:55 → 7:00) et la température du cœur.
    ///
    /// Comment l'écran est fait :
    /// - l'image (papier, schémas, annotations au feutre) est dessinée pixel par pixel par TabletPainter ;
    /// - les textes sont de vrais textes TextMeshPro posés par-dessus (plus nets).
    /// On ne redessine l'image que quand la fiche change ; l'heure et la température, elles,
    /// sont mises à jour chaque seconde sans redessiner.
    /// </summary>
    public sealed class RepairTablet : MonoBehaviour
    {
        // Taille de l'image en pixels « logiques ». Tous les dessins utilisent ces coordonnées.
        public const int Width = 512, Height = 683;
        /// <summary>L'image réelle est 2 fois plus grande (1024 × 1366) pour rester nette dans le casque.</summary>
        public const int ScreenSupersample = 2;
        public static readonly JournalControl[] Pages = RepairRound.IncidentControls;
        public static int PageCount => Pages.Length;
        static readonly string[] Titles = { "POMPES", "PUISSANCE", "FUSIBLES", "CAPTEURS A · B · C", "PRESSION" };
        static readonly string[] Tabs = { "POMPES", "PUISS.", "FUSIB.", "CAPT.", "VANNE" };
        static readonly string[] Gestures =
        {
            "Basculer chaque interrupteur comme sur le schéma",
            "Placer le levier sur le cran indiqué",
            "Ranger chaque fusible dans son emplacement",
            "Appuyer sur A, B, C jusqu'à la bonne valeur",
            "Tourner la roue jusqu'à la zone indiquée",
        };

        const float ShiftStartSeconds = 6 * 3600 + 55 * 60; // 6:55:00 en secondes

        // Le papier va de y = 52 à y = 600 (pixels, origine en haut à gauche).
        // Au-dessus : la barre d'état de la tablette. En dessous : les onglets.
        const float PaperTop = 52, PaperBottom = 600;

        // Couleurs : une fiche papier plastifiée glissée dans une tablette de chantier.
        static readonly Color ChromeTone = new Color(.105f, .11f, .115f); // coque de la tablette
        static readonly Color ChromeLine = new Color(.22f, .23f, .24f);
        static readonly Color PaperTone = new Color(.91f, .89f, .83f);    // papier crème
        static readonly Color GridTone = new Color(.42f, .6f, .74f, .2f); // quadrillage bleu
        static readonly Color Ink = new Color(.1f, .11f, .12f);           // encre noire
        static readonly Color Pencil = new Color(.4f, .41f, .42f);        // crayon gris
        static readonly Color Faint = new Color(.1f, .11f, .12f, .32f);   // hachures
        static readonly Color Marker = new Color(.8f, .12f, .09f);        // feutre rouge
        static readonly Color Highlight = new Color(1f, .85f, .15f, .5f); // surligneur jaune
        static readonly Color OkInk = new Color(.1f, .45f, .2f);          // tampon vert
        static readonly Color Stamped = new Color(.7f, .12f, .1f);        // tampon rouge
        static readonly Color StatusText = new Color(.9f, .9f, .86f);
        static readonly Color Dim = new Color(.58f, .58f, .55f);
        static readonly Color Good = new Color(.45f, .86f, .52f);         // cœur froid
        static readonly Color Warn = new Color(1f, .66f, .2f);            // cœur chaud
        static readonly Color Hot = new Color(1f, .32f, .22f);            // cœur brûlant
        // Couleur de l'intercalaire de chaque fiche (pompes, puissance, fusibles, capteurs, vanne).
        static readonly Color[] TabTones =
            { new Color(.28f, .47f, .74f), new Color(.8f, .28f, .22f), new Color(.92f, .74f, .16f), new Color(.3f, .6f, .36f), new Color(.92f, .52f, .16f) };
        static readonly Color[] FuseColors =
            { new Color(.9f, .12f, .08f), new Color(.12f, .38f, .95f), new Color(.12f, .75f, .3f), new Color(1f, .78f, .08f) };

        public RepairGameController game;
        [Tooltip("Repère de l'écran : centre de la dalle, +Y local = haut de l'image, -Z local = vers le lecteur.")]
        public Transform screenRoot;
        [Tooltip("Taille de la dalle (m). L'image garde ses proportions et est centrée dedans.")]
        public Vector2 screenSize = new Vector2(.18f, .24f);
        public TMP_FontAsset font;

        [Header("Prise en main")]
        [Range(0, 70)] public float readingTilt = 30;
        [Range(0, 40)] public float readingYaw = 14;
        [Min(0)] public float returnHomeAfter = 5;

        public JournalState Reference { get; private set; }
        public int Page { get; private set; }
        public JournalControl CurrentControl => Pages[Page];
        /// <summary>Texte principal visible à l'écran (utilisé par l'aperçu de l'éditeur).</summary>
        public string CurrentText { get; private set; } = string.Empty;

        /// <summary>Taille réellement occupée par l'image (proportions 512 × 683 conservées).</summary>
        public Vector2 DisplaySize
        {
            get
            {
                float imageRatio = Width / (float)Height;
                float screenRatio = screenSize.x / screenSize.y;
                if (screenRatio > imageRatio) return new Vector2(screenSize.y * imageRatio, screenSize.y); // dalle trop large
                return new Vector2(screenSize.x, screenSize.x / imageRatio);                            // dalle trop haute
            }
        }

        TabletPainter painter;
        Texture2D texture;
        Material material;
        Renderer screen;
        RectTransform canvas;
        readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        TextMeshProUGUI clockLabel, heatLabel;
        int usedLabels;
        int shownSignature = int.MinValue, shownSecond = int.MinValue, shownHeat = int.MinValue;
        bool preview;

        void Awake() => ConfigureReadingGrip();

        public void NewShift(JournalState reference)
        {
            Reference = reference;
            Page = 0;
            Redraw(true);
        }

        public void Flip(int direction)
        {
            Page = ((Page + direction) % PageCount + PageCount) % PageCount;
            Redraw(true);
        }

        public void ShowPage(int page)
        {
            Page = Mathf.Clamp(page, 0, PageCount - 1);
            Redraw(true);
        }

        void LateUpdate()
        {
            // Nouveau round : la tablette passe aux nouveaux réglages et revient à la première fiche.
            var round = Round;
            if (!preview && round != null && round.JournalMode && round.Journal != Reference)
            {
                Reference = round.Journal;
                Page = 0;
            }
            Redraw(false);
            RefreshStatus();
        }

        RepairRound Round => game != null ? game.Round : null;

        // Les 4 écrans possibles de la tablette.
        enum View { Welcome, Sheet, End, Intermission }

        View Mode
        {
            get
            {
                if (preview) return View.Sheet;
                if (Reference == null || Round == null || Round.Phase == RepairPhase.Ready) return View.Welcome;
                if (Round.Phase == RepairPhase.Complete && !Round.Training) return View.End;
                if (Round.Intermission) return View.Intermission;
                return View.Sheet;
            }
        }

        // Un nombre qui change dès que ce qu'il faut dessiner change. Même nombre = on ne redessine pas.
        int Signature()
        {
            int key = Page * 131 + (Reference != null ? Reference.GetHashCode() : 0);
            key = key * 3 + (int)Mode;
            if (Round != null) key = key * 7 + (Round.Training ? 1 : 0) + (Round.Won ? 2 : 0) + 4 * Round.JournalRound;
            return key;
        }

        /// <summary>Redessine l'écran si la fiche a changé.</summary>
        public void Redraw(bool force)
        {
            if (!Application.isPlaying && !preview) return;
            int signature = Signature();
            if (!force && signature == shownSignature && texture != null) return;
            shownSignature = signature;
            EnsureScreen();
            if (screen == null) return;

            usedLabels = 0;
            painter.Paper(PaperTone, GridTone, 16);
            switch (Mode)
            {
                case View.Welcome: DrawWelcome(); break;
                case View.End: DrawEnd(); break;
                case View.Intermission: DrawIntermission(); break;
                default: DrawSheet(); break;
            }
            texture.SetPixels32(painter.Pixels);
            texture.Apply(true);
            for (int i = usedLabels; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            shownSecond = shownHeat = int.MinValue;
            RefreshStatus();
        }

        // ---------------------------------------------------------------- heure et cœur

        /// <summary>Heure murale de la partie : 6:55:00 au départ, 7:00:00 à la fin du quart.</summary>
        public static int WallClockSeconds(RepairRound round) =>
            Mathf.FloorToInt(ShiftStartSeconds + (round != null ? round.Elapsed : 0));
        public static string WallClock(int seconds) => $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}";
        /// <summary>Température affichée du cœur : 500 °C (froid) à 800 °C (fusion).</summary>
        public static int CoreCelsius(RepairRound round) => round == null ? 500 : Mathf.RoundToInt(500 + round.Core * 300);

        // Heure et température : seuls ces deux textes changent chaque seconde, l'image n'est pas redessinée.
        void RefreshStatus()
        {
            if (clockLabel == null || heatLabel == null) return;
            var round = Round;
            bool live = round != null && round.Phase != RepairPhase.Ready && !round.Training;

            // Heure en haut à gauche (-1 = pas de partie en cours).
            int second = live ? WallClockSeconds(round) : -1;
            if (second != shownSecond)
            {
                shownSecond = second;
                if (second >= 0) clockLabel.SetText("{0}:{1:00}:{2:00}", second / 3600, second / 60 % 60, second % 60);
                else if (round != null && round.Training) clockLabel.SetText("TUTORIEL");
                else clockLabel.SetText("6:55:00");
            }

            // En haut à droite : la température du cœur, ou le compte à rebours de la pause entre deux rounds.
            // On range tout dans un seul nombre pour savoir si ça a changé :
            //   -1 = pas de partie ; -2, -3, -4... = pause avec 0, 1, 2... secondes restantes ; sinon °C.
            int heat = -1;
            if (live && round.Intermission) heat = -2 - Mathf.CeilToInt(round.IntermissionRemaining);
            else if (live) heat = CoreCelsius(round);
            if (heat == shownHeat) return;
            shownHeat = heat;

            if (heat <= -2) heatLabel.SetText("SUITE DANS {0} s", -2 - heat);
            else if (heat < 0) heatLabel.SetText("FIN 7:00");
            else heatLabel.SetText("{0} °C", heat);

            if (heat < 0) heatLabel.color = Dim;
            else if (heat >= 725) heatLabel.color = Hot;
            else if (heat >= 650) heatLabel.color = Warn;
            else heatLabel.color = Good;
        }

        // ---------------------------------------------------------------- écrans

        // L'écran est une fiche d'exploitation papier, plastifiée, glissée dans une tablette durcie :
        // bandeau d'état de l'appareil en haut, intercalaires de classeur en bas, et entre les deux
        // un document imprimé (schémas à l'encre) annoté par l'équipe (feutre rouge, surligneur, tampon).

        void Chrome()
        {
            var p = painter;
            p.RoundRect(0, 0, Width, PaperTop, 0, ChromeTone);
            p.Line(0, PaperTop - 1, Width, PaperTop - 1, 2, ChromeLine);
            p.Line(0, PaperTop + 1, Width, PaperTop + 1, 3, new Color(0, 0, 0, .25f));
            // Petits repères de l'appareil : batterie et réseau, comme sur une vraie tablette de terrain.
            p.RoundRectOutline(232, 18, 30, 16, 3, 2, Dim);
            p.RoundRect(235, 21, 20, 10, 2, Dim);
            p.RoundRect(263, 22, 3, 8, 1, Dim);
        }

        void Header(string title, string sheet, string sub, int tone)
        {
            var p = painter;
            if (tone >= 0) p.RoundRect(24, 68, 7, 50, 2, TabTones[tone]);
            float left = tone >= 0 ? 42 : 26;
            Label("<b>" + title + "</b>", left, 93, 33, Ink, Align.Left, 320 - left);
            // Cartouche, comme en bas d'un plan.
            p.RoundRectOutline(330, 66, 158, 56, 0, 2, Ink);
            p.Line(330, 94, 488, 94, 1.5f, Ink);
            Label(sheet, 409, 80, 13, Ink, Align.Center, 150);
            Label(sub, 409, 108, 13, Pencil, Align.Center, 150);
            p.Line(24, 132, 488, 132, 3, Ink);
            p.Line(24, 138, 488, 138, 1, Ink);
        }

        void CropMarks(float x0, float y0, float x1, float y1)
        {
            var p = painter;
            const float L = 14;
            foreach (var (x, dx) in new[] { (x0, 1f), (x1, -1f) })
                foreach (var (y, dy) in new[] { (y0, 1f), (y1, -1f) })
                {
                    p.Line(x, y, x + dx * L, y, 1.5f, Pencil);
                    p.Line(x, y, x, y + dy * L, 1.5f, Pencil);
                }
        }

        /// <summary>Coup de tampon encreur légèrement de travers, avec la consigne du geste en dessous.</summary>
        void Stamp(string value, string note, Color ink, float tilt, int seed)
        {
            float cx = 256, cy = 522;
            var faded = new Color(ink.r, ink.g, ink.b, .85f);
            // Deux cadres : un épais à l'extérieur, un fin 7 px à l'intérieur.
            TiltedBox(cx, cy, 214, 31, -tilt, 3.5f, faded, seed);
            TiltedBox(cx, cy, 214 - 7, 31 - 7, -tilt, 1.6f, faded, seed);
            Label("<b>" + value + "</b>", cx, cy + 1, 27, ink, Align.Center, 400, 1, tilt);
            if (!string.IsNullOrEmpty(note)) Label("<i>→ " + note + "</i>", 34, 578, 15, Ink, Align.Left, 440);
        }

        /// <summary>Rectangle tracé « à la main », centré en (cx, cy), demi-largeur hw, demi-hauteur hh, tourné de angle degrés.</summary>
        void TiltedBox(float cx, float cy, float hw, float hh, float angle, float thickness, Color ink, int seed)
        {
            var corners = new[]
            {
                Rotate(cx, cy, -hw, -hh, angle),
                Rotate(cx, cy, hw, -hh, angle),
                Rotate(cx, cy, hw, hh, angle),
                Rotate(cx, cy, -hw, hh, angle),
            };
            for (int i = 0; i < 4; i++)
            {
                var from = corners[i];
                var to = corners[(i + 1) % 4];
                painter.HandLine(from.x, from.y, to.x, to.y, thickness, ink, seed + i);
            }
        }

        // Le point (cx + dx, cy + dy) tourné de « degrees » autour de (cx, cy).
        static Vector2 Rotate(float cx, float cy, float dx, float dy, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(cx + dx * Mathf.Cos(a) - dy * Mathf.Sin(a), cy + dx * Mathf.Sin(a) + dy * Mathf.Cos(a));
        }

        void Check(float x, float y, bool done, Color ink, int seed)
        {
            var p = painter;
            p.RoundRectOutline(x - 11, y - 11, 22, 22, 2, 2, Ink);
            if (!done) return;
            p.HandLine(x - 9, y - 1, x - 2, y + 9, 4, ink, seed);
            p.HandLine(x - 2, y + 9, x + 15, y - 16, 4, ink, seed + 1);
        }

        void DrawWelcome()
        {
            Chrome();
            Header("CONSIGNE DE QUART", "NUIT  ·  POSTE 2", "6:55 → 7:00", -1);
            var p = painter;
            Label("<i>À lire avant la prise de poste</i>", 26, 158, 15, Pencil, Align.Left, 440);
            string[] items =
            {
                "Appuyer sur <b>PRÊT</b> au pupitre.",
                "Tenir jusqu'à <b>7:00</b> : trois rounds d'affilée.",
                "Ne jamais laisser le cœur atteindre <b>800 °C</b>.",
                "Gyrophare <b>rouge</b> = outil déréglé : ouvrir sa fiche et remettre le réglage.",
            };
            for (int i = 0; i < items.Length; i++)
            {
                float y = 204 + i * 64;
                Check(44, y, false, Marker, i);
                Label(items[i], 70, y, 19, Ink, Align.Left, 410, 2);
            }
            p.Highlighter(286, 316, 104, 26, Highlight, 3);
            p.HandCircle(158, 204, 52, 22, 3.2f, Marker, 5);
            p.HandLine(214, 190, 262, 170, 2.5f, Marker, 9);
            Label("<i>c'est parti</i>", 268, 166, 16, Marker, Align.Left, 120, 1, 8);
            Stamp("RÉGLAGES DIFFÉRENTS À CHAQUE ROUND", "Les fiches se mettent à jour toutes seules.", Stamped, 2f, 21);
            Footer(false);
            CurrentText = "PRÊT";
        }

        void DrawEnd()
        {
            var r = Round;
            bool won = r.Won && !r.Meltdown;
            Chrome();
            Header(won ? "FIN DE QUART" : "RAPPORT D'INCIDENT", won ? "RELÈVE 7:00" : "FUSION DU CŒUR", "ROUND " + (r.JournalRound + 1) + " / " + RepairRound.RoundsPerShift, -1);
            var p = painter;
            string[] keys = { "Heure", "Round", "Pannes réparées", "Cœur max." };
            string[] values =
            {
                won ? "7:00:00" : WallClock(WallClockSeconds(r)),
                (r.JournalRound + 1) + " / " + RepairRound.RoundsPerShift,
                r.Repaired.ToString(),
                Mathf.RoundToInt(500 + r.PeakCore * 300) + " °C",
            };
            for (int i = 0; i < keys.Length; i++)
            {
                float y = 196 + i * 46;
                Label(keys[i], 40, y, 18, Pencil, Align.Left, 200);
                p.DashedLine(198, y + 8, 352, y + 8, 1.5f, 4, Pencil);
                Label("<b>" + values[i] + "</b>", 472, y, 21, Ink, Align.Right, 140);
            }
            // Grand tampon en travers du rapport.
            var ink = won ? OkInk : Marker;
            float cx = 256, cy = 410;
            TiltedBox(cx, cy, 170, 36, won ? 5 : -7, 5, new Color(ink.r, ink.g, ink.b, .8f), 40);
            Label("<b>" + (won ? "QUART TENU" : "CENTRALE PERDUE") + "</b>", cx, cy, 36, ink, Align.Center, 330, 1, won ? -5 : 7);
            Stamp("APPUYER SUR PRÊT", "pour reprendre un quart.", Stamped, -1.5f, 50);
            Footer(false);
            CurrentText = won ? "VICTOIRE" : "EXPLOSION";
        }

        void DrawIntermission()
        {
            var r = Round;
            int next = r.JournalRound + 2;
            Chrome();
            Header("ROUND " + (r.JournalRound + 1) + " TENU", "RELÈVE DES RÉGLAGES", "ROUND " + next + " / " + RepairRound.RoundsPerShift, -1);
            var p = painter;
            for (int i = 0; i < RepairRound.RoundsPerShift; i++)
            {
                float y = 200 + i * 58;
                bool done = i <= r.JournalRound;
                Check(48, y, done, OkInk, 60 + i * 3);
                Label((done ? "<b>Round " + (i + 1) + "</b>" : "Round " + (i + 1)) + (done ? "  —  tenu" : ""), 76, y, 21, done ? Ink : Pencil, Align.Left, 360);
                if (i == r.JournalRound + 1) p.HandCircle(124, y, 66, 22, 3, Marker, 70);
            }
            Label("Tous les réglages de référence <b>changent</b>.", 40, 390, 19, Ink, Align.Left, 440);
            p.Highlighter(36, 420, 330, 26, Highlight, 7);
            Label("Relire chaque fiche avant de toucher un outil.", 40, 433, 17, Ink, Align.Left, 440);
            Stamp("PANNES RÉPARÉES : " + r.Repaired, "", Stamped, 2.5f, 80);
            Footer(false);
            CurrentText = "ROUND " + next;
        }

        void DrawSheet()
        {
            var s = Reference;
            Chrome();
            string round = Round != null && Round.Training ? "TUTORIEL" : "ROUND " + ((Round != null ? Round.JournalRound : 0) + 1) + " / " + RepairRound.RoundsPerShift;
            Header(Titles[Page], "FICHE " + s.name.Replace("FICHE", "").Trim() + "  ·  " + (Page + 1) + "/" + PageCount, round, Page);
            Label("<i>Réglage de référence de l'outil</i>", 26, 158, 15, Pencil, Align.Left, 300);
            CropMarks(24, 170, 488, 474);
            string value;
            switch (CurrentControl)
            {
                case JournalControl.Pumps: value = DrawPumps(s); break;
                case JournalControl.Power: value = DrawLever(s); break;
                case JournalControl.Fuses: value = DrawFuses(s); break;
                case JournalControl.Sensors: value = DrawSensors(s); break;
                default: value = DrawPressure(s); break;
            }
            Stamp(value, Gestures[Page], Stamped, Page % 2 == 0 ? 1.8f : -1.4f, 100 + Page * 7);
            Footer(true);
            CurrentText = Titles[Page] + "\n" + value;
        }

        string DrawPumps(JournalState s)
        {
            var p = painter;
            var parts = new string[3];
            for (int i = 0; i < 3; i++)
            {
                float cx = 110 + i * 146;
                bool up = s.pumpsUp[i];
                // Platine vue de face : contour, vis, lumière de guidage.
                p.RoundRectOutline(cx - 44, 182, 88, 196, 4, 2.5f, Ink);
                foreach (float vx in new[] { cx - 32, cx + 32 })
                    foreach (float vy in new[] { 194f, 366f })
                    {
                        p.Ring(vx, vy, 4, 1.5f, Ink);
                        p.Line(vx - 3, vy, vx + 3, vy, 1.2f, Ink);
                    }
                p.RoundRectOutline(cx - 8, 224, 16, 112, 8, 2, Ink);
                p.Hatch(cx - 6, 226, 12, 108, 5, 1, Faint);
                Label(up ? "<b>HAUT</b>" : "HAUT", cx, 206, 14, up ? Ink : Pencil, Align.Center, 80);
                Label(up ? "BAS" : "<b>BAS</b>", cx, 356, 14, up ? Pencil : Ink, Align.Center, 80);
                float tipY = up ? 232 : 328;
                p.Line(cx, 280, cx, tipY, 9, Ink);
                p.Circle(cx, tipY, 13, Ink);
                p.Ring(cx, 280, 10, 2.5f, Ink);
                p.HandCircle(cx, tipY, 24, 24, 3, Marker, 11 + i);
                p.Highlighter(cx - 34, (up ? 206 : 356) - 12, 68, 24, Highlight, i);
                Label("<b>P" + (i + 1) + "</b>", cx, 408, 26, Ink, Align.Center, 120);
                Label(up ? "haut" : "bas", cx, 442, 19, Marker, Align.Center, 120, 1, i % 2 == 0 ? 4 : -3);
                parts[i] = "P" + (i + 1) + " " + (up ? "HAUT" : "BAS");
            }
            return string.Join("  ·  ", parts);
        }

        string DrawLever(JournalState s)
        {
            var p = painter;
            float x = 196, top = 200, bottom = 430;
            p.RoundRectOutline(x - 12, top - 14, 24, bottom - top + 28, 12, 2.5f, Ink);
            p.Hatch(x - 10, top - 12, 20, bottom - top + 24, 6, 1, Faint);
            for (int notch = 1; notch <= 5; notch++)
            {
                float y = Mathf.Lerp(bottom, top, (notch - 1) / 4f);
                bool target = notch == s.leverNotch;
                p.Line(x + 22, y, x + 56, y, target ? 4 : 2.5f, Ink);
                Label(target ? "<b>" + notch + "</b>" : notch.ToString(), x + 80, y, target ? 28 : 21, target ? Ink : Pencil, Align.Center, 40);
                if (target)
                {
                    p.HandCircle(x + 80, y, 22, 20, 3, Marker, 31);
                    p.HandLine(x + 106, y, x + 150, y - 22, 2.5f, Marker, 33);
                }
            }
            float handleY = Mathf.Lerp(bottom, top, (s.leverNotch - 1) / 4f);
            p.Line(x - 70, handleY, x, handleY, 10, Ink);
            p.RoundRectOutline(x - 122, handleY - 20, 56, 40, 10, 2.5f, Ink);
            p.Hatch(x - 120, handleY - 18, 52, 36, 6, 1.2f, new Color(Ink.r, Ink.g, Ink.b, .55f));
            p.Ring(x, handleY, 12, 2.5f, Ink);
            Label("cran", 410, 236, 22, Pencil, Align.Center, 120);
            p.Highlighter(366, 268, 88, 92, Highlight, 32);
            Label("<b>" + s.leverNotch + "</b>", 410, 312, 84, Ink, Align.Center, 120);
            return "LEVIER SUR LE CRAN " + s.leverNotch;
        }

        string DrawFuses(JournalState s)
        {
            var p = painter;
            var parts = new string[4];
            p.RoundRectOutline(44, 196, 424, 214, 6, 2.5f, Ink);
            p.Hatch(46, 198, 420, 14, 6, 1, Faint);
            for (int slot = 0; slot < 4; slot++)
            {
                float cx = 100 + slot * 104;
                int color = System.Array.IndexOf(JournalState.FuseColors, s.fuseOrder[slot]);
                var c = color >= 0 ? FuseColors[color] : Pencil;
                p.RoundRectOutline(cx - 33, 222, 66, 170, 6, 2, Ink);
                p.RoundRect(cx - 19, 248, 38, 118, 8, c);
                p.RoundRectOutline(cx - 19, 248, 38, 118, 8, 2, Ink);
                p.RoundRectOutline(cx - 22, 234, 44, 18, 4, 2, Ink);
                p.RoundRectOutline(cx - 22, 362, 44, 18, 4, 2, Ink);
                // Bulle de repère, comme sur un plan d'ensemble.
                p.Ring(cx, 174, 15, 2, Ink);
                Label("<b>" + (slot + 1) + "</b>", cx, 174, 19, Ink, Align.Center, 40);
                p.Line(cx, 189, cx, 222, 1.5f, Ink);
                string name = s.fuseOrder[slot].ToUpperInvariant();
                Label(name.ToLowerInvariant(), cx, 436, 20, Marker, Align.Center, 100, 1, slot % 2 == 0 ? 3 : -4);
                parts[slot] = (slot + 1) + " " + name;
            }
            return string.Join("  ", parts);
        }

        static float GaugeAngle(int value) => -120 + value * 3f;

        string DrawSensors(JournalState s)
        {
            var p = painter;
            var parts = new string[3];
            for (int i = 0; i < 3; i++)
            {
                float cx = 104 + i * 152, cy = 292, r = 54;
                int value = s.gaugeValues[i];
                p.Ring(cx, cy, r + 8, 3, Ink);
                p.Ring(cx, cy, r + 2, 1.2f, Ink);
                p.Arc(cx, cy, r - 10, 1.5f, -120, 120, Pencil);
                for (int v = 0; v <= 80; v += JournalState.GaugeStep)
                {
                    var a = TabletPainter.Polar(cx, cy, r - 14, GaugeAngle(v));
                    var b = TabletPainter.Polar(cx, cy, r - 2, GaugeAngle(v));
                    p.Line(a.x, a.y, b.x, b.y, v == value ? 4 : 2, Ink);
                }
                var tip = TabletPainter.Polar(cx, cy, r - 8, GaugeAngle(value));
                p.Line(cx, cy, tip.x, tip.y, 5, Ink);
                p.Circle(cx, cy, 8, Ink);
                p.Circle(cx, cy, 3, PaperTone);
                p.HandCircle(tip.x, tip.y, 13, 13, 2.6f, Marker, 41 + i);
                Label("<b>" + (char)('A' + i) + "</b>", cx, 206, 26, Ink, Align.Center, 120);
                p.Highlighter(cx - 34, 380, 68, 40, Highlight, 40 + i);
                Label("<b>" + value + "</b>", cx, 400, 36, Ink, Align.Center, 130);
            }
            for (int i = 0; i < 3; i++) parts[i] = (char)('A' + i) + " " + s.gaugeValues[i];
            Label("graduations : 0 · 20 · 40 · 60 · 80", 256, 452, 14, Pencil, Align.Center, 440);
            return string.Join("  ·  ", parts);
        }

        static float BarAngle(float bar) => -120 + bar * 12f;

        string DrawPressure(JournalState s)
        {
            var p = painter;
            float cx = 256, cy = 330, r = 100;
            p.Ring(cx, cy, r + 16, 3, Ink);
            p.Arc(cx, cy, r, 1.5f, -120, 120, Ink);
            for (int z = 0; z < 3; z++)
            {
                float lo = RepairRound.PressureMin(z) * 20, hi = RepairRound.PressureMax(z) * 20;
                bool target = z == s.pressureZone;
                if (target) p.Arc(cx, cy, r - 14, 22, BarAngle(lo), BarAngle(hi), Highlight);
                p.Arc(cx, cy, r - 14, 1.5f, BarAngle(lo), BarAngle(hi), target ? Ink : Pencil);
                foreach (float edge in new[] { lo, hi })
                {
                    var e0 = TabletPainter.Polar(cx, cy, r - 26, BarAngle(edge));
                    var e1 = TabletPainter.Polar(cx, cy, r - 2, BarAngle(edge));
                    p.Line(e0.x, e0.y, e1.x, e1.y, 1.5f, target ? Ink : Pencil);
                }
                var mid = TabletPainter.Polar(cx, cy, r + 40, BarAngle((lo + hi) * .5f));
                string name = JournalState.PressureZoneNames[z].ToLowerInvariant();
                Label(target ? "<b>" + name + "</b>" : name, mid.x, mid.y, target ? 19 : 14, target ? Marker : Pencil, Align.Center, 110, 1, target ? 4 : 0);
                if (target) p.HandCircle(mid.x, mid.y, 50, 18, 2.6f, Marker, 51);
            }
            for (int bar = 0; bar <= 20; bar += 5)
            {
                var a = TabletPainter.Polar(cx, cy, r + 2, BarAngle(bar));
                var b = TabletPainter.Polar(cx, cy, r + 12, BarAngle(bar));
                p.Line(a.x, a.y, b.x, b.y, 2.5f, Ink);
            }
            var zero = TabletPainter.Polar(cx, cy, r - 40, BarAngle(0));
            var twenty = TabletPainter.Polar(cx, cy, r - 40, BarAngle(20));
            Label("0", zero.x, zero.y, 15, Pencil, Align.Center, 40);
            Label("20", twenty.x, twenty.y, 15, Pencil, Align.Center, 40);
            float center = RepairRound.PressureCenter(s.pressureZone) * 20;
            var tip = TabletPainter.Polar(cx, cy, r - 30, BarAngle(center));
            p.Line(cx, cy, tip.x, tip.y, 6, Ink);
            p.Circle(cx, cy, 10, Ink);
            p.Circle(cx, cy, 4, PaperTone);
            Label("bar", cx, cy + 44, 16, Pencil, Align.Center, 80);
            int low = Mathf.RoundToInt(RepairRound.PressureMin(s.pressureZone) * 20), high = Mathf.RoundToInt(RepairRound.PressureMax(s.pressureZone) * 20);
            return "ZONE " + s.PressureLabel + " · " + low + " à " + high + " bar";
        }

        void Footer(bool tabs)
        {
            var p = painter;
            p.RoundRect(0, PaperBottom, Width, Height - PaperBottom, 0, ChromeTone);
            p.Line(0, PaperBottom + 2, Width, PaperBottom + 2, 4, new Color(0, 0, 0, .3f));
            if (!tabs)
            {
                Label("NUCLEAR SHIFT  ·  EXPLOITATION", 256, 641, 13, Dim, Align.Center, 400);
                return;
            }
            DrawArrow(PreviousArrow.x, -1);
            DrawArrow(NextArrow.x, 1);
            // Intercalaires de classeur : l'onglet de la fiche ouverte prolonge la page.
            for (int i = 0; i < PageCount; i++)
            {
                var rect = TabRect(i);
                bool current = i == Page;
                var tone = TabTones[i];
                float top = current ? PaperBottom - 2 : rect.y + 2, bottom = current ? rect.yMax : rect.yMax - 6;
                var body = current ? PaperTone : Color.Lerp(PaperTone, tone, .6f) * .82f;
                p.RoundRect(rect.x, top, rect.width, bottom - top, 7, body);
                if (current) p.RoundRect(rect.x, top, rect.width, 12, 0, PaperTone);
                p.RoundRect(rect.x + 7, bottom - 9, rect.width - 14, 5, 2, tone);
                Label(current ? "<b>" + Tabs[i] + "</b>" : Tabs[i], rect.center.x, (top + bottom) * .5f - 3, 13, Ink, Align.Center, rect.width - 6);
            }
        }

        // Flèche ronde « fiche précédente » (dir = -1) ou « fiche suivante » (dir = 1).
        void DrawArrow(float x, float dir)
        {
            painter.Ring(x, 638, 22, 2.5f, Dim);
            painter.Triangle(new Vector2(x + dir * 9, 638), new Vector2(x - dir * 7, 627), new Vector2(x - dir * 7, 649), PaperTone);
        }

        /// <summary>Rectangle (pixels écran) de l'onglet tactile d'une fiche.</summary>
        public static Rect TabRect(int index) => new Rect(78 + index * 72, 614, 66, 48);
        public static Vector2 PreviousArrow => new Vector2(40, 638);
        public static Vector2 NextArrow => new Vector2(472, 638);

        // ---------------------------------------------------------------- rendu

        void EnsureScreen()
        {
            if (screen != null) return;
            if (screenRoot == null) return;
            // Image calculée en double résolution : nette même tablette tenue près des yeux dans le casque.
            painter ??= new TabletPainter(Width, Height, ScreenSupersample);
            texture = new Texture2D(painter.W, painter.H, TextureFormat.RGBA32, true)
            {
                name = "TabletScreen",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                mipMapBias = -.5f
            };
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            material = new Material(shader != null ? shader : Shader.Find("Unlit/Texture")) { name = "TabletScreen" };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);

            var size = DisplaySize;
            // Bord noir de la dalle autour de l'image si les proportions diffèrent.
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "TabletGlass";
            DestroyObject(back.GetComponent<Collider>());
            back.transform.SetParent(screenRoot, false);
            back.transform.localPosition = new Vector3(0, 0, .0002f);
            back.transform.localScale = new Vector3(screenSize.x, screenSize.y, 1);
            var glass = back.GetComponent<Renderer>();
            glass.sharedMaterial = new Material(material) { name = "TabletGlass", mainTexture = Texture2D.blackTexture };
            if (glass.sharedMaterial.HasProperty("_BaseMap")) glass.sharedMaterial.SetTexture("_BaseMap", Texture2D.blackTexture);
            glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "TabletDisplay";
            DestroyObject(quad.GetComponent<Collider>());
            quad.transform.SetParent(screenRoot, false);
            quad.transform.localScale = new Vector3(size.x, size.y, 1);
            screen = quad.GetComponent<Renderer>();
            screen.sharedMaterial = material;
            screen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            screen.receiveShadows = false;

            var canvasObject = new GameObject("TabletText", typeof(RectTransform), typeof(Canvas));
            canvas = (RectTransform)canvasObject.transform;
            canvas.SetParent(screenRoot, false);
            canvas.localPosition = new Vector3(0, 0, -.0004f);
            canvas.localRotation = Quaternion.identity;
            canvas.sizeDelta = new Vector2(Width, Height);
            // Même échelle sur les deux axes : le texte n'est jamais déformé.
            canvas.localScale = new Vector3(size.x / Width, size.y / Height, 1);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            clockLabel = CreateLabel("Clock");
            Place(clockLabel, "6:55:00", 22, 27, 24, StatusText, Align.Left, 200, true);
            heatLabel = CreateLabel("CoreHeat");
            Place(heatLabel, "", 490, 27, 22, Good, Align.Right, 200, true);
        }

        enum Align { Left, Center, Right }

        TextMeshProUGUI CreateLabel(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            var f = font != null ? font : TMP_Settings.defaultFontAsset;
            if (f != null) label.font = f;
            label.richText = true;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            return label;
        }

        /// <summary>
        /// Place un texte : (x, y) = point d'ancrage (centre vertical), largeur maximale <paramref name="width"/> ;
        /// la taille réduit toute seule si le texte ne tient pas sur <paramref name="lines"/> ligne(s).
        /// </summary>
        void Place(TextMeshProUGUI label, string text, float x, float y, float size, Color color, Align align, float width, bool bold, int lines = 1)
        {
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(align == Align.Left ? 0 : align == Align.Right ? 1 : .5f, .5f);
            rect.sizeDelta = new Vector2(width, size * 1.25f * lines);
            rect.anchoredPosition = new Vector2(x - Width * .5f, Height * .5f - y);
            label.alignment = align == Align.Left ? TextAlignmentOptions.MidlineLeft : align == Align.Right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
            label.textWrappingMode = lines > 1 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Min(size, 10);
            label.fontSize = size;
            label.lineSpacing = 0;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.text = text;
        }

        /// <param name="tilt">Inclinaison en degrés (sens anti-horaire) : tampon, annotation au feutre.</param>
        void Label(string text, float x, float y, float size, Color color, Align align, float width, int lines = 1, float tilt = 0)
        {
            TextMeshProUGUI label;
            if (usedLabels < labels.Count) label = labels[usedLabels];
            else labels.Add(label = CreateLabel("Label"));
            usedLabels++;
            label.gameObject.SetActive(true);
            Place(label, text, x, y, size, color, align, width, false, lines);
            label.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt);
        }

        static void DestroyObject(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- aperçu (éditeur)

        /// <summary>Dessine une fiche hors partie (aperçus éditeur). Renvoie le texte principal.</summary>
        public string RenderPreview(JournalState reference, int page)
        {
            preview = true;
            Reference = reference;
            Page = Mathf.Clamp(page, 0, PageCount - 1);
            Redraw(true);
            return CurrentText;
        }

        // ---------------------------------------------------------------- prise en main

        // Tenue comme le classeur : à deux mains par les bords, écran incliné vers le visage.
        void ConfigureReadingGrip()
        {
            if (!Application.isPlaying) return;
            if (TryGetComponent<PlantGripPose>(out var pose))
            {
                var tilt = Quaternion.Euler(90 - readingTilt, 0, 0);
                pose.preservePickedPose = false;
                pose.sideGrip = true;
                pose.gripPosition = new Vector3(.108f, .01f, -.035f);
                pose.leftGripPosition = new Vector3(-.108f, .01f, -.035f);
                pose.rightEuler = (tilt * Quaternion.Euler(0, -readingYaw, 0)).eulerAngles;
                pose.leftEuler = (tilt * Quaternion.Euler(0, readingYaw, 0)).eulerAngles;
            }
            if (TryGetComponent<XRGrabInteractable>(out var grab))
            {
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grab.attachEaseInTime = .18f;
                grab.selectEntered.AddListener(OnPicked);
            }
            if (TryGetComponent<PlantPhysicalProp>(out var prop)) prop.returnHomeAfter = returnHomeAfter;
        }

        void OnPicked(SelectEnterEventArgs args) => PlantMechanicalHaptics.Pulse(args.interactorObject, .3f, .05f);

        void OnDestroy()
        {
            DestroyObject(texture);
            DestroyObject(material);
            if (TryGetComponent<XRGrabInteractable>(out var grab)) grab.selectEntered.RemoveListener(OnPicked);
        }
    }
}
