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
        const float HeaderBottom = 104, PanelTop = 144, PanelBottom = 474, ValueTop = 486, ValueBottom = 576, FooterTop = 592;
        const float PanelLeft = 24, PanelRight = 488;
        const float ShiftStartSeconds = 6 * 3600 + 55 * 60;

        // Palette de l'écran.
        static readonly Color Bg0 = new Color(.035f, .06f, .085f), Bg1 = new Color(.02f, .035f, .05f), Bar = new Color(.05f, .09f, .12f);
        static readonly Color Panel = new Color(.075f, .12f, .16f), PanelLine = new Color(.16f, .26f, .33f);
        static readonly Color Accent = new Color(.25f, .82f, 1f), Good = new Color(.28f, .9f, .48f), Warn = new Color(1f, .62f, .15f);
        static readonly Color Dim = new Color(.45f, .55f, .62f), Ink = new Color(.92f, .96f, 1f), Hot = new Color(1f, .22f, .14f);
        static readonly Color Metal = new Color(.75f, .8f, .85f), Plate = new Color(.13f, .17f, .2f), Hole = new Color(.02f, .03f, .04f);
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
            painter.Gradient(Bg0, Bg1);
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

        void Header(string title)
        {
            var p = painter;
            p.RoundRect(0, 0, Width, HeaderBottom, 0, Bar);
            p.Line(0, HeaderBottom, Width, HeaderBottom, 2, Accent * .6f);
            Label("<b>" + title + "</b>", 256, 78, 30, Ink, Align.Center, 470);
        }

        void DrawWelcome()
        {
            Header("NUCLEAR SHIFT");
            var p = painter;
            p.RoundRect(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, Panel);
            p.Ring(256, 230, 52, 8, Good);
            p.Circle(256, 230, 24, Good);
            Label("Appuyer sur <b>PRÊT</b>", 256, 322, 30, Ink, Align.Center, 430);
            Label("Tenir de <b>6:55</b> à <b>7:00</b> sans que le cœur atteigne <b>800 °C</b>.", 256, 372, 19, Dim, Align.Center, 420, 2);
            Label("Gyrophare <color=#FF3A2A><b>ROUGE</b></color> : ouvrir la fiche de l'outil\net le remettre au réglage affiché.", 256, 428, 19, Dim, Align.Center, 420, 2);
            p.RoundRect(PanelLeft, ValueTop, PanelRight - PanelLeft, ValueBottom - ValueTop, 16, new Color(.05f, .12f, .16f));
            Label("Les réglages changent à chaque partie.", 256, 531, 21, Accent, Align.Center, 430);
            Footer(false);
            CurrentText = "PRÊT";
        }

        void DrawEnd()
        {
            var r = Round;
            bool won = r.Won && !r.Meltdown;
            Header(won ? "7:00 — QUART TERMINÉ" : "FUSION DU CŒUR");
            var p = painter;
            p.RoundRect(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, Panel);
            p.RoundRectOutline(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, 3, won ? Good : Hot);
            if (won)
            {
                p.Ring(256, 236, 56, 10, Good);
                p.Line(228, 238, 250, 260, 12, Good);
                p.Line(250, 260, 288, 214, 12, Good);
            }
            else
            {
                p.Ring(256, 236, 56, 10, Hot);
                p.Line(232, 212, 280, 260, 12, Hot);
                p.Line(280, 212, 232, 260, 12, Hot);
            }
            Label(won ? "<b>LA CENTRALE A TENU</b>" : "<b>LA CENTRALE A EXPLOSÉ</b>", 256, 330, 30, won ? Good : Hot, Align.Center, 440);
            Label(won ? "Les 3 rounds sont tenus : le relais arrive à 7:00." : "à " + WallClock(WallClockSeconds(r)) + "  —  round " + (r.JournalRound + 1) + " / " + RepairRound.RoundsPerShift, 256, 374, 21, Ink, Align.Center, 440);
            Label("Pannes réparées : <b>" + r.Repaired + "</b>     Cœur max : <b>" + Mathf.RoundToInt(500 + r.PeakCore * 300) + " °C</b>",
                256, 420, 19, Dim, Align.Center, 440);
            p.RoundRect(PanelLeft, ValueTop, PanelRight - PanelLeft, ValueBottom - ValueTop, 16, new Color(.05f, .12f, .16f));
            Label("Appuyer sur <b>PRÊT</b> pour rejouer", 256, 531, 24, Accent, Align.Center, 430);
            Footer(false);
            CurrentText = won ? "VICTOIRE" : "EXPLOSION";
        }

        void DrawIntermission()
        {
            var r = Round;
            int next = r.JournalRound + 2;
            Header("ROUND " + (r.JournalRound + 1) + " TENU");
            var p = painter;
            p.RoundRect(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, Panel);
            p.RoundRectOutline(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, 3, Accent);
            // Trois pastilles : rounds tenus, round à venir.
            for (int i = 0; i < RepairRound.RoundsPerShift; i++)
            {
                float cx = 256 + (i - 1) * 90;
                if (i <= r.JournalRound) p.Circle(cx, 236, 30, Good);
                else p.Ring(cx, 236, 28, 6, i == r.JournalRound + 1 ? Accent : Dim);
                Label("<b>" + (i + 1) + "</b>", cx, 236, 26, i <= r.JournalRound ? Bg1 : Ink, Align.Center, 50);
            }
            Label("<b>ROUND " + next + " / " + RepairRound.RoundsPerShift + "</b>", 256, 320, 34, Accent, Align.Center, 440);
            Label("Tous les réglages de référence changent.", 256, 372, 21, Ink, Align.Center, 440);
            Label("Relire chaque fiche avant de corriger un outil.", 256, 410, 19, Dim, Align.Center, 440);
            p.RoundRect(PanelLeft, ValueTop, PanelRight - PanelLeft, ValueBottom - ValueTop, 16, new Color(.05f, .12f, .16f));
            Label("Pannes réparées : <b>" + r.Repaired + "</b>", 256, 531, 22, Good, Align.Center, 430);
            Footer(false);
            CurrentText = "ROUND " + next;
        }

        void DrawSheet()
        {
            var s = Reference;
            Header(Titles[Page]);
            var p = painter;
            Label((Round != null && Round.Training ? "TUTORIEL" : "ROUND " + ((Round != null ? Round.JournalRound : 0) + 1) + "/" + RepairRound.RoundsPerShift + "  ·  RÉGLAGE DE RÉFÉRENCE") + "  ·  " + s.name + "  ·  " + (Page + 1) + " / " + PageCount,
                256, 124, 14, Dim, Align.Center, 470);
            p.RoundRect(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, Panel);
            p.RoundRectOutline(PanelLeft, PanelTop, PanelRight - PanelLeft, PanelBottom - PanelTop, 20, 2, PanelLine);
            string value;
            switch (CurrentControl)
            {
                case JournalControl.Pumps: value = DrawPumps(s); break;
                case JournalControl.Power: value = DrawLever(s); break;
                case JournalControl.Fuses: value = DrawFuses(s); break;
                case JournalControl.Sensors: value = DrawSensors(s); break;
                default: value = DrawPressure(s); break;
            }
            p.RoundRect(PanelLeft, ValueTop, PanelRight - PanelLeft, ValueBottom - ValueTop, 16, new Color(.05f, .16f, .11f));
            p.RoundRectOutline(PanelLeft, ValueTop, PanelRight - PanelLeft, ValueBottom - ValueTop, 16, 2, Good * .8f);
            Label("<b>" + value + "</b>", 256, 518, 30, Ink, Align.Center, 440);
            Label(Gestures[Page], 256, 556, 15, Dim, Align.Center, 440);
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
                p.RoundRect(cx - 46, 164, 92, 204, 14, Plate);
                p.RoundRectOutline(cx - 46, 164, 92, 204, 14, 2, PanelLine);
                p.RoundRect(cx - 8, 212, 16, 116, 8, Hole);
                Label("HAUT", cx, 186, 14, up ? Good : Dim, Align.Center, 80);
                Label("BAS", cx, 350, 14, up ? Dim : Good, Align.Center, 80);
                float tipY = up ? 220 : 320;
                p.Line(cx, 270, cx, tipY, 12, Metal);
                p.Circle(cx, tipY, 16, up ? Good : Accent);
                p.Circle(cx, 270, 11, new Color(.35f, .4f, .45f));
                Label("<b>P" + (i + 1) + "</b>", cx, 400, 28, Ink, Align.Center, 120);
                Label("<b>" + (up ? "HAUT" : "BAS") + "</b>", cx, 440, 22, up ? Good : Accent, Align.Center, 120);
                parts[i] = "P" + (i + 1) + " " + (up ? "HAUT" : "BAS");
            }
            return string.Join("  ·  ", parts);
        }

        string DrawLever(JournalState s)
        {
            var p = painter;
            float x = 200, top = 184, bottom = 434;
            p.RoundRect(x - 13, top - 14, 26, bottom - top + 28, 13, Hole);
            for (int notch = 1; notch <= 5; notch++)
            {
                float y = Mathf.Lerp(bottom, top, (notch - 1) / 4f);
                bool target = notch == s.leverNotch;
                p.Line(x + 24, y, x + 62, y, target ? 6 : 3, target ? Good : Dim);
                Label(target ? "<b>" + notch + "</b>" : notch.ToString(), x + 88, y, target ? 30 : 22, target ? Good : Dim, Align.Center, 40);
            }
            float handleY = Mathf.Lerp(bottom, top, (s.leverNotch - 1) / 4f);
            p.Line(x - 66, handleY, x, handleY, 14, Metal);
            p.RoundRect(x - 118, handleY - 22, 58, 44, 14, new Color(.85f, .2f, .12f));
            p.Circle(x, handleY, 15, new Color(.35f, .4f, .45f));
            p.Line(340, PanelTop + 30, 340, PanelBottom - 30, 2, PanelLine);
            Label("CRAN", 414, 250, 22, Dim, Align.Center, 120);
            Label("<b>" + s.leverNotch + "</b>", 414, 318, 84, Good, Align.Center, 120);
            return "LEVIER SUR LE CRAN " + s.leverNotch;
        }

        string DrawFuses(JournalState s)
        {
            var p = painter;
            var parts = new string[4];
            p.RoundRect(44, 186, 424, 222, 16, new Color(.1f, .13f, .15f));
            for (int slot = 0; slot < 4; slot++)
            {
                float cx = 100 + slot * 104;
                int color = System.Array.IndexOf(JournalState.FuseColors, s.fuseOrder[slot]);
                var c = color >= 0 ? FuseColors[color] : Dim;
                p.RoundRect(cx - 34, 202, 68, 190, 10, Hole);
                p.RoundRect(cx - 21, 236, 42, 122, 12, c);
                p.RoundRect(cx - 24, 222, 48, 22, 6, Metal);
                p.RoundRect(cx - 24, 350, 48, 22, 6, Metal);
                Label("<b>" + (slot + 1) + "</b>", cx, 166, 26, Ink, Align.Center, 90);
                string name = s.fuseOrder[slot].ToUpperInvariant();
                Label("<b>" + name + "</b>", cx, 438, 19, c, Align.Center, 100);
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
                float cx = 104 + i * 152, cy = 284, r = 52;
                int value = s.gaugeValues[i];
                p.Circle(cx, cy, r + 14, Plate);
                p.Circle(cx, cy, r + 6, new Color(.9f, .92f, .88f));
                p.Arc(cx, cy, r - 6, 4, -120, 120, new Color(.55f, .6f, .62f));
                for (int v = 0; v <= 80; v += JournalState.GaugeStep)
                {
                    var a = TabletPainter.Polar(cx, cy, r - 12, GaugeAngle(v));
                    var b = TabletPainter.Polar(cx, cy, r + 2, GaugeAngle(v));
                    p.Line(a.x, a.y, b.x, b.y, v == value ? 6 : 3, v == value ? new Color(.05f, .55f, .2f) : new Color(.2f, .22f, .25f));
                }
                p.Needle(cx, cy, r - 8, GaugeAngle(value), new Color(.85f, .12f, .08f), 6);
                Label("<b>" + (char)('A' + i) + "</b>", cx, 190, 28, Ink, Align.Center, 120);
                Label("<b>" + value + "</b>", cx, 386, 40, Good, Align.Center, 130);
                parts[i] = (char)('A' + i) + " " + value;
            }
            Label("graduations : 0 · 20 · 40 · 60 · 80", 256, 446, 15, Dim, Align.Center, 440);
            return string.Join("  ·  ", parts);
        }

        static float BarAngle(float bar) => -120 + bar * 12f;

        string DrawPressure(JournalState s)
        {
            var p = painter;
            float cx = 256, cy = 322, r = 104;
            p.Circle(cx, cy, r + 20, Plate);
            p.Circle(cx, cy, r + 12, new Color(.06f, .09f, .11f));
            p.Arc(cx, cy, r, 3, -120, 120, Dim);
            for (int z = 0; z < 3; z++)
            {
                float lo = RepairRound.PressureMin(z) * 20, hi = RepairRound.PressureMax(z) * 20;
                bool target = z == s.pressureZone;
                p.Arc(cx, cy, r - 14, target ? 22 : 12, BarAngle(lo), BarAngle(hi), target ? Good : new Color(.2f, .27f, .32f));
                var mid = TabletPainter.Polar(cx, cy, r + 42, BarAngle((lo + hi) * .5f));
                Label(target ? "<b>" + JournalState.PressureZoneNames[z] + "</b>" : JournalState.PressureZoneNames[z],
                    mid.x, mid.y, target ? 18 : 13, target ? Good : Dim, Align.Center, 110);
            }
            for (int bar = 0; bar <= 20; bar += 5)
            {
                var a = TabletPainter.Polar(cx, cy, r + 2, BarAngle(bar));
                var b = TabletPainter.Polar(cx, cy, r + 10, BarAngle(bar));
                p.Line(a.x, a.y, b.x, b.y, 3, Ink);
            }
            var zero = TabletPainter.Polar(cx, cy, r - 30, BarAngle(0));
            var twenty = TabletPainter.Polar(cx, cy, r - 30, BarAngle(20));
            Label("0", zero.x, zero.y, 15, Dim, Align.Center, 40);
            Label("20", twenty.x, twenty.y, 15, Dim, Align.Center, 40);
            float center = RepairRound.PressureCenter(s.pressureZone) * 20;
            p.Needle(cx, cy, r - 28, BarAngle(center), Ink, 7);
            Label("bar", cx, cy + 46, 16, Dim, Align.Center, 80);
            int low = Mathf.RoundToInt(RepairRound.PressureMin(s.pressureZone) * 20), high = Mathf.RoundToInt(RepairRound.PressureMax(s.pressureZone) * 20);
            return "ZONE " + s.PressureLabel + " · " + low + " à " + high + " bar";
        }

        void Footer(bool tabs)
        {
            var p = painter;
            p.RoundRect(0, FooterTop, Width, Height - FooterTop, 0, Bar);
            p.Line(0, FooterTop, Width, FooterTop, 2, Accent * .4f);
            if (!tabs) return;
            p.Circle(40, 638, 27, Panel);
            p.Triangle(new Vector2(29, 638), new Vector2(50, 623), new Vector2(50, 653), Accent);
            p.Circle(472, 638, 27, Panel);
            p.Triangle(new Vector2(483, 638), new Vector2(462, 623), new Vector2(462, 653), Accent);
            for (int i = 0; i < PageCount; i++)
            {
                var rect = TabRect(i);
                bool current = i == Page;
                p.RoundRect(rect.x, rect.y, rect.width, rect.height, 10, current ? new Color(.12f, .3f, .4f) : Panel);
                if (current) p.RoundRectOutline(rect.x, rect.y, rect.width, rect.height, 10, 2, Accent);
                Label(current ? "<b>" + Tabs[i] + "</b>" : Tabs[i], rect.center.x, rect.center.y, 13, current ? Ink : Dim, Align.Center, rect.width - 6);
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
            painter ??= new TabletPainter(Width, Height);
            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
            {
                name = "TabletScreen",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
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
            Place(clockLabel, "6:55:00", 24, 32, 28, Ink, Align.Left, 240, true);
            heatLabel = CreateLabel("CoreHeat");
            Place(heatLabel, "", 488, 32, 26, Good, Align.Right, 220, true);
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

        void Label(string text, float x, float y, float size, Color color, Align align, float width, int lines = 1)
        {
            TextMeshProUGUI label;
            if (usedLabels < labels.Count) label = labels[usedLabels];
            else labels.Add(label = CreateLabel("Label"));
            usedLabels++;
            label.gameObject.SetActive(true);
            Place(label, text, x, y, size, color, align, width, false, lines);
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
