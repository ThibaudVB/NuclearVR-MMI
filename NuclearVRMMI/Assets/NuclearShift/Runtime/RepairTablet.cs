using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// Tablette qui remplace le classeur : une fiche par outil surveillé par un gyrophare
    /// (Pompes, Puissance, Fusibles, Capteurs, Pression). Chaque fiche dessine le bon réglage
    /// de la partie en cours (tiré au hasard à chaque partie). La tablette ne dit jamais quel
    /// outil est en panne : ce sont les gyrophares. En haut : l'heure (6:55 → 7:00) et le cœur en °C.
    /// </summary>
    public sealed class RepairTablet : MonoBehaviour
    {
        public const int Width = 512, Height = 683;
        /// <summary>L'image de l'écran fait Width×Height × ce facteur (1024×1366).</summary>
        public const int ScreenSupersample = 2;
        /// <summary>Version de la disposition (zones tactiles) : l'installeur la repose si elle a changé.</summary>
        public const int CurrentLayout = 2;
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

        // Disposition (pixels, origine en haut à gauche).
        const float ShiftStartSeconds = 6 * 3600 + 55 * 60;

        // Palette : fiche papier plastifiée dans une tablette de terrain.
        const float PaperTop = 52, PaperBottom = 600;
        static readonly Color ChromeTone = new Color(.105f, .11f, .115f), ChromeLine = new Color(.22f, .23f, .24f);
        static readonly Color PaperTone = new Color(.91f, .89f, .83f), GridTone = new Color(.42f, .6f, .74f, .2f);
        static readonly Color Ink = new Color(.1f, .11f, .12f), Pencil = new Color(.4f, .41f, .42f), Faint = new Color(.1f, .11f, .12f, .32f);
        static readonly Color Marker = new Color(.8f, .12f, .09f), Highlight = new Color(1f, .85f, .15f, .5f);
        static readonly Color OkInk = new Color(.1f, .45f, .2f), Stamped = new Color(.7f, .12f, .1f);
        static readonly Color StatusText = new Color(.9f, .9f, .86f), Dim = new Color(.58f, .58f, .55f);
        static readonly Color Good = new Color(.45f, .86f, .52f), Warn = new Color(1f, .66f, .2f), Hot = new Color(1f, .32f, .22f);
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
        [HideInInspector] public int layout;

        [Header("Prise en main")]
        [Range(0, 70)] public float readingTilt = 30;
        [Range(0, 40)] public float readingYaw = 14;
        [Min(0)] public float returnHomeAfter = 5;

        public JournalState Reference { get; private set; }
        public int Page { get; private set; }
        public JournalControl CurrentControl => Pages[Page];
        /// <summary>Texte principal visible à l'écran, pour les tests.</summary>
        public string CurrentText { get; private set; } = string.Empty;
        public Texture2D ScreenTexture => texture;

        /// <summary>Taille réellement occupée par l'image (proportions 512 × 683 conservées).</summary>
        public Vector2 DisplaySize
        {
            get
            {
                float aspect = Width / (float)Height;
                return screenSize.x / screenSize.y > aspect
                    ? new Vector2(screenSize.y * aspect, screenSize.y)
                    : new Vector2(screenSize.x, screenSize.x / aspect);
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
            var r = Round;
            if (!preview && r != null && r.JournalMode && r.Journal != Reference) { Reference = r.Journal; Page = 0; }
            Redraw(false);
            RefreshStatus();
        }

        RepairRound Round => game != null ? game.Round : null;
        bool Running => Round != null && Round.Running;
        enum View { Welcome, Sheet, End, Intermission }
        View Mode => preview ? View.Sheet
            : Reference == null || Round == null || Round.Phase == RepairPhase.Ready ? View.Welcome
            : Round.Phase == RepairPhase.Complete && !Round.Training ? View.End
            : Round.Intermission ? View.Intermission : View.Sheet;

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
            var r = Round;
            bool live = r != null && r.Phase != RepairPhase.Ready && !r.Training;
            int second = live ? WallClockSeconds(r) : -1;
            int heat = live ? (r.Intermission ? -2 - Mathf.CeilToInt(r.IntermissionRemaining) : CoreCelsius(r)) : -1;
            if (second != shownSecond)
            {
                shownSecond = second;
                if (second < 0) clockLabel.SetText(r != null && r.Training ? "TUTORIEL" : "6:55:00");
                else clockLabel.SetText("{0}:{1:00}:{2:00}", second / 3600, second / 60 % 60, second % 60);
            }
            if (heat != shownHeat)
            {
                shownHeat = heat;
                if (heat <= -2) heatLabel.SetText("SUITE DANS {0} s", -2 - heat);
                else if (heat < 0) heatLabel.SetText("FIN 7:00");
                else heatLabel.SetText("{0} °C", heat);
                heatLabel.color = heat < 0 ? Dim : heat >= 725 ? Hot : heat >= 650 ? Warn : Good;
            }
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
            var p = painter;
            float cx = 256, cy = 522, hw = 214, hh = 31;
            float a = -tilt * Mathf.Deg2Rad;
            Vector2 R(float dx, float dy) => new Vector2(cx + dx * Mathf.Cos(a) - dy * Mathf.Sin(a), cy + dx * Mathf.Sin(a) + dy * Mathf.Cos(a));
            var faded = new Color(ink.r, ink.g, ink.b, .85f);
            foreach (float inset in new[] { 0f, 7f })
            {
                var c = new[] { R(-hw + inset, -hh + inset), R(hw - inset, -hh + inset), R(hw - inset, hh - inset), R(-hw + inset, hh - inset) };
                for (int i = 0; i < 4; i++)
                    p.HandLine(c[i].x, c[i].y, c[(i + 1) % 4].x, c[(i + 1) % 4].y, inset == 0 ? 3.5f : 1.6f, faded, seed + i);
            }
            Label("<b>" + value + "</b>", cx, cy + 1, 27, ink, Align.Center, 400, 1, tilt);
            if (!string.IsNullOrEmpty(note)) Label("<i>→ " + note + "</i>", 34, 578, 15, Ink, Align.Left, 440);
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
            float cx = 256, cy = 410, a = (won ? 5 : -7) * Mathf.Deg2Rad;
            Vector2 R(float dx, float dy) => new Vector2(cx + dx * Mathf.Cos(a) - dy * Mathf.Sin(a), cy + dx * Mathf.Sin(a) + dy * Mathf.Cos(a));
            var corners = new[] { R(-170, -36), R(170, -36), R(170, 36), R(-170, 36) };
            for (int i = 0; i < 4; i++) p.HandLine(corners[i].x, corners[i].y, corners[(i + 1) % 4].x, corners[(i + 1) % 4].y, 5, new Color(ink.r, ink.g, ink.b, .8f), 40 + i);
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
            foreach (var (x, dir) in new[] { (PreviousArrow.x, -1f), (NextArrow.x, 1f) })
            {
                p.Ring(x, 638, 22, 2.5f, Dim);
                p.Triangle(new Vector2(x + dir * 9, 638), new Vector2(x - dir * 7, 627), new Vector2(x - dir * 7, 649), PaperTone);
            }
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

        /// <summary>Rectangle (pixels écran) de l'onglet tactile d'une fiche.</summary>
        public static Rect TabRect(int index) => new Rect(78 + index * 72, 614, 66, 48);
        public static Vector2 PreviousArrow => new Vector2(40, 638);
        public static Vector2 NextArrow => new Vector2(472, 638);

        /// <summary>Position locale (repère de l'objet tablette) d'un pixel de l'écran.</summary>
        public Vector3 ScreenToLocal(Vector2 pixel)
        {
            if (screenRoot == null) return Vector3.zero;
            var size = DisplaySize;
            var onScreen = new Vector3((pixel.x / Width - .5f) * size.x, (.5f - pixel.y / Height) * size.y, 0);
            return transform.InverseTransformPoint(screenRoot.TransformPoint(onScreen));
        }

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
