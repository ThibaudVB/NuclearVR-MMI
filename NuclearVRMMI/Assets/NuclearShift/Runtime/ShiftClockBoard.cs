using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NuclearShift
{
    /// <summary>
    /// GRANDE HORLOGE DU QUART, au-dessus de l'écran PUISSANCE (en face du joueur).
    /// Ligne 1 : l'heure, de 6:55:00 à 7:00:00 sur l'ensemble des 3 rounds.
    /// Ligne 2 : le round en cours et le temps qu'il reste.
    /// Créée au lancement par RepairGameController.
    /// </summary>
    public sealed class ShiftClockBoard : MonoBehaviour
    {
        public RepairGameController game;

        // Le panneau fait 440 × 150 unités ; à cette échelle ça donne 26 × 9 cm.
        const float BoardScale = .0006f;
        const float AboveReadout = .215f; // hauteur au-dessus du chiffre du cadran (m)

        static readonly Color Calm = new Color(.35f, 1f, .55f);
        static readonly Color Hurry = new Color(1f, .62f, .15f);
        static readonly Color Danger = new Color(1f, .2f, .12f);
        static readonly Color Dim = new Color(.6f, .72f, .8f);
        static readonly Color FrameBlue = new Color(.25f, .82f, 1f, .55f);
        static readonly Color FrameRed = new Color(1f, .2f, .12f, .7f);

        enum Display { Ready, Tutorial, Won, Lost, Pause, Playing }

        TextMeshProUGUI clock, info;
        Image frame;
        int shownKey = int.MinValue;

        public static ShiftClockBoard Create(RepairGameController game, TMP_FontAsset font)
        {
            var root = new GameObject("ShiftClockBoard", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var board = root.AddComponent<ShiftClockBoard>();
            board.game = game;

            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(440, 150);
            Place(rect, game);

            board.frame = Panel(rect, "Frame", new Vector2(440, 150), FrameBlue);
            Panel(rect, "Back", new Vector2(432, 142), new Color(.02f, .035f, .05f, .96f));
            board.clock = Text(rect, "Clock", font, new Vector2(0, 18), new Vector2(420, 96), 88, true);
            board.info = Text(rect, "Info", font, new Vector2(0, -50), new Vector2(420, 36), 24, false);
            board.Refresh();
            return board;
        }

        // On se pose au-dessus du chiffre du cadran PUISSANCE (« CRAN 3 »), dans le même plan incliné.
        // S'il n'existe pas : devant le joueur, un peu au-dessus des yeux.
        static void Place(RectTransform rect, RepairGameController game)
        {
            rect.localScale = Vector3.one * BoardScale;

            TMP_Text readout = null;
            if (game != null && game.gaugeReadouts != null && game.gaugeReadouts.Length > 0) readout = game.gaugeReadouts[0];

            if (readout != null && readout.gameObject.activeInHierarchy)
            {
                var dial = readout.transform;
                readout.ForceMeshUpdate();
                Vector3 center = dial.TransformPoint(readout.textBounds.center);
                rect.SetPositionAndRotation(center + dial.up * AboveReadout - dial.forward * .006f, dial.rotation);
                return;
            }

            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : new Vector3(0, 1.6f, 0);
            Vector3 forward = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            rect.localScale = Vector3.one * .001f;
            rect.SetPositionAndRotation(eye + forward * 1.4f + Vector3.up * .25f, Quaternion.LookRotation(forward));
        }

        static Image Panel(RectTransform parent, string name, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Text(RectTransform parent, string name, TMP_FontAsset font, Vector2 position, Vector2 size, float fontSize, bool bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = 10;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.raycastTarget = false;
            return text;
        }

        void LateUpdate() => Refresh();

        static Display CurrentDisplay(RepairRound round)
        {
            if (round.Phase == RepairPhase.Ready) return Display.Ready;
            if (round.Training) return Display.Tutorial;
            if (round.Phase == RepairPhase.Complete) return round.Won ? Display.Won : Display.Lost;
            if (round.Intermission) return Display.Pause;
            return Display.Playing;
        }

        void Refresh()
        {
            var round = game != null ? game.Round : null;
            if (round == null || clock == null) return;

            int seconds = RepairTablet.WallClockSeconds(round);
            int left = Mathf.CeilToInt(round.Intermission ? round.IntermissionRemaining : round.ShiftRemaining);
            var display = CurrentDisplay(round);
            // Les 15 dernières secondes, l'heure clignote en rouge.
            bool blink = display == Display.Playing && left <= 15 && Mathf.Repeat(Time.time * 2, 1) < .5f;

            // On ne réécrit les textes que si quelque chose a changé (TextMeshPro coûte cher).
            int key = ((seconds * 8 + (int)display) * 400 + left) * 4 + round.JournalRound * 2 + (blink ? 1 : 0);
            if (key == shownKey) return;
            shownKey = key;

            int roundNumber = round.JournalRound + 1;
            int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
            switch (display)
            {
                case Display.Ready:
                    clock.SetText("6:55:00");
                    clock.color = Dim;
                    info.SetText("PRÊT ?  •  3 ROUNDS JUSQU'À 7:00");
                    info.color = Dim;
                    break;

                case Display.Tutorial:
                    clock.SetText("TUTORIEL");
                    clock.color = Dim;
                    info.SetText("sans chrono");
                    info.color = Dim;
                    break;

                case Display.Won:
                    clock.SetText("7:00:00");
                    clock.color = Calm;
                    info.SetText("CENTRALE SAUVÉE  •  LES 3 ROUNDS");
                    info.color = Calm;
                    break;

                case Display.Lost:
                    clock.SetText("{0}:{1:00}:{2:00}", h, m, s);
                    clock.color = Danger;
                    info.SetText("FUSION DU CŒUR  •  ROUND {0} / 3", roundNumber);
                    info.color = Danger;
                    break;

                case Display.Pause:
                    clock.SetText("{0}:{1:00}:{2:00}", h, m, s);
                    clock.color = Calm;
                    info.SetText("ROUND {0} TENU  •  ROUND {1} DANS {2} s", roundNumber, roundNumber + 1, left);
                    info.color = Hurry;
                    break;

                default:
                    clock.SetText("{0}:{1:00}:{2:00}", h, m, s);
                    if (blink) clock.color = Danger;
                    else if (left <= 15) clock.color = Hurry;
                    else clock.color = Calm;
                    info.SetText("ROUND {0} / 3  •  FIN DU ROUND DANS {1}:{2:00}", roundNumber, left / 60, left % 60);
                    info.color = Dim;
                    break;
            }

            if (frame != null) frame.color = display == Display.Lost ? FrameRed : FrameBlue;
        }
    }
}
