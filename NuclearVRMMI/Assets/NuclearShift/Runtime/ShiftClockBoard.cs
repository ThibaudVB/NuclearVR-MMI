using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NuclearShift
{
    /// <summary>
    /// Grande horloge de quart, posée au-dessus de l'écran PUISSANCE (en face du joueur) :
    /// heure 6:55:00 → 7:00:00 (coupée sur les 3 rounds), round en cours et fin du round.
    /// Créée au lancement par RepairGameController en partie tablette.
    /// </summary>
    public sealed class ShiftClockBoard : MonoBehaviour
    {
        public RepairGameController game;
        TextMeshProUGUI clock, info;
        Image frame;
        int shownKey = int.MinValue;

        /// <summary>Échelle de l'afficheur (440 × 150 unités → 22 × 7,5 cm) et hauteur au-dessus du libellé PUISSANCE.</summary>
        const float BoardScale = .0006f, AboveDial = .058f, AboveReadout = .215f;

        static readonly Color Calm = new Color(.35f, 1f, .55f), Hurry = new Color(1f, .62f, .15f), Danger = new Color(1f, .2f, .12f), Dim = new Color(.6f, .72f, .8f);

        /// <summary>Crée l'horloge au-dessus de l'écran « PUISSANCE » (ou devant la caméra à défaut).</summary>
        public static ShiftClockBoard Create(RepairGameController game, TMP_FontAsset font)
        {
            var root = new GameObject("ShiftClockBoard", typeof(RectTransform), typeof(Canvas));
            var board = root.AddComponent<ShiftClockBoard>();
            board.game = game;
            var rect = (RectTransform)root.transform;
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            rect.sizeDelta = new Vector2(440, 150);
            rect.localScale = Vector3.one * .001f;
            Place(rect, game);

            board.frame = Panel(rect, "Frame", Vector2.zero, new Vector2(440, 150), new Color(.25f, .82f, 1f, .55f));
            Panel(rect, "Back", Vector2.zero, new Vector2(432, 142), new Color(.02f, .035f, .05f, .96f));
            board.clock = Text(rect, "Clock", font, new Vector2(0, 18), new Vector2(420, 96), 88, true);
            board.info = Text(rect, "Info", font, new Vector2(0, -50), new Vector2(420, 36), 24, false);
            board.Refresh();
            return board;
        }

        static void Place(RectTransform rect, RepairGameController game)
        {
            TMP_Text anchor = null;
            var cam = Camera.main;
            // 1) L'afficheur de valeur du cadran PUISSANCE (« CRAN n ») : l'horloge se pose sur le haut du cadran.
            var readout = game != null && game.gaugeReadouts != null && game.gaugeReadouts.Length > 0 ? game.gaugeReadouts[0] : null;
            if (readout != null && readout.gameObject.activeInHierarchy)
            {
                var a = readout.transform;
                readout.ForceMeshUpdate();
                var center = a.TransformPoint(readout.textBounds.center);
                rect.localScale = Vector3.one * BoardScale;
                rect.SetPositionAndRotation(center + a.up * AboveReadout - a.forward * .006f, a.rotation);
                Debug.Log($"ShiftClockBoard: posé sur le cadran PUISSANCE ({center}).");
                return;
            }
            float best = float.NegativeInfinity;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.GetComponentInParent<ShiftClockBoard>() != null) continue;
                string label = (t.text ?? "").Trim().ToUpperInvariant();
                if (label != "PUISSANCE" && !(label.StartsWith("PUISSANCE") && label.Length < 14)) continue;
                // L'écran le plus en face de la caméra.
                float score = cam != null ? Vector3.Dot(cam.transform.forward, (t.transform.position - cam.transform.position).normalized) : 0;
                if (score > best) { best = score; anchor = t; }
            }
            if (anchor != null)
            {
                // Petit afficheur posé juste au-dessus du cadran PUISSANCE, dans le même plan incliné.
                // Le pivot du libellé n'est pas forcément sur le texte : on se cale sur le texte affiché.
                var a = anchor.transform;
                anchor.ForceMeshUpdate();
                var b = anchor.textBounds;
                var top = a.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
                rect.localScale = Vector3.one * BoardScale;
                rect.SetPositionAndRotation(top + a.up * AboveDial - a.forward * .006f, a.rotation);
                Debug.Log($"ShiftClockBoard: posé au-dessus de « {anchor.name} » ({top}).");
                return;
            }
            // À défaut : devant le joueur, un peu au-dessus des yeux.
            var origin = cam != null ? cam.transform : null;
            Vector3 forward = origin != null ? Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Vector3 eye = origin != null ? origin.position : new Vector3(0, 1.6f, 0);
            rect.SetPositionAndRotation(eye + forward * 1.4f + Vector3.up * .25f, Quaternion.LookRotation(forward));
        }

        static Image Panel(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = position;
            r.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Text(RectTransform parent, string name, TMP_FontAsset font, Vector2 position, Vector2 size, float fontSize, bool bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = position;
            r.sizeDelta = size;
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = fontSize;
            t.fontSizeMin = 10;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            return t;
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            var r = game != null ? game.Round : null;
            if (r == null || clock == null) return;
            int seconds = RepairTablet.WallClockSeconds(r);
            int left = Mathf.CeilToInt(r.Intermission ? r.IntermissionRemaining : r.ShiftRemaining);
            int state = r.Phase == RepairPhase.Ready ? 0 : r.Training ? 1 : r.Phase == RepairPhase.Complete ? (r.Won ? 2 : 3) : r.Intermission ? 4 : 5;
            bool blink = state == 5 && left <= 15 && Mathf.Repeat(Time.time * 2, 1) < .5f;
            int key = ((seconds * 8 + state) * 400 + left) * 4 + r.JournalRound * 2 + (blink ? 1 : 0);
            if (key == shownKey) return;
            shownKey = key;
            int round = r.JournalRound + 1;
            switch (state)
            {
                case 0:
                    clock.SetText("6:55:00"); clock.color = Dim;
                    info.SetText("PRÊT ?  •  3 ROUNDS JUSQU'À 7:00"); info.color = Dim;
                    break;
                case 1:
                    clock.SetText("TUTORIEL"); clock.color = Dim;
                    info.SetText("sans chrono"); info.color = Dim;
                    break;
                case 2:
                    clock.SetText("7:00:00"); clock.color = Calm;
                    info.SetText("QUART TENU  •  LES 3 ROUNDS"); info.color = Calm;
                    break;
                case 3:
                    clock.SetText("{0}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60); clock.color = Danger;
                    info.SetText("FUSION DU CŒUR  •  ROUND {0} / 3", round); info.color = Danger;
                    break;
                case 4:
                    clock.SetText("{0}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60); clock.color = Calm;
                    info.SetText("ROUND {0} TENU  •  ROUND {1} DANS {2} s", round, round + 1, left); info.color = Hurry;
                    break;
                default:
                    clock.SetText("{0}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
                    clock.color = blink ? Danger : left <= 15 ? Hurry : Calm;
                    info.SetText("ROUND {0} / 3  •  FIN DU ROUND DANS {1}:{2:00}", round, left / 60, left % 60); info.color = Dim;
                    break;
            }
            if (frame != null) frame.color = state == 3 ? new Color(1f, .2f, .12f, .7f) : new Color(.25f, .82f, 1f, .55f);
        }
    }
}
