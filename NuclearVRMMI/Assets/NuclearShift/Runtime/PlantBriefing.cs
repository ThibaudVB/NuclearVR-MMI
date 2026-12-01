using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace NuclearShift
{
    /// <summary>
    /// CONSIGNES ET ANNONCES DE ROUND.
    /// 1) Dès qu'une partie démarre (JOUER dans le menu, ou PRÊT au pupitre), tout devient noir et
    ///    une courte consigne s'affiche. Le joueur appuie sur A (manette droite) pour commencer,
    ///    sinon la partie démarre toute seule après 30 secondes. Pendant ce temps, le jeu est figé
    ///    (RepairGameController met la partie en pause tant que Showing est vrai).
    /// 2) Au début de chaque round, « ROUND n » apparaît en gros et en blanc devant le joueur, avec un son.
    /// S'installe tout seul au chargement de la scène.
    /// </summary>
    public sealed class PlantBriefing : MonoBehaviour
    {
        /// <summary>Vrai pendant l'écran noir de consignes : la partie reste figée.</summary>
        public static bool Showing { get; private set; }

        const float BriefingLength = 30f;  // au plus 30 s de consignes, puis la partie démarre seule
        const float IgnoreInputFor = 1.5f; // on ignore les boutons au tout début (appui sur PRÊT encore en cours)
        const float FadeLength = .6f;      // fondu à la fin (s)
        const float BannerLength = 2.5f;   // durée d'une annonce de round (s)

        RepairGameController game;
        Camera eyes;
        TMP_FontAsset font;

        // Écran de consignes
        Material blackMaterial;
        GameObject blackScreen;    // carré noir collé devant les yeux
        GameObject briefingText;   // textes posés devant le joueur
        TextMeshPro countdown;
        float briefingTime = -1;   // -1 = pas de consignes à l'écran
        float endAt;               // moment où le noir commence à s'effacer
        bool skipWasDown;
        bool sceneHidden;          // vrai tant que la caméra ne montre que le texte
        int savedMask;
        CameraClearFlags savedClear;
        Color savedBackground;
        const int BriefingLayer = 31; // couche qui ne contient que les textes de consignes
        readonly List<UnityEngine.XR.InputDevice> controllers = new List<UnityEngine.XR.InputDevice>();

        // Annonce de round
        TextMeshPro banner;
        float bannerTime = -1;

        RepairPhase lastPhase = RepairPhase.Ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Showing = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var game = FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            if (game == null || game.GetComponent<PlantBriefing>() != null) return;
            game.gameObject.AddComponent<PlantBriefing>();
        }

        void Start()
        {
            game = GetComponent<RepairGameController>();
            font = game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;        }

        void OnDisable()
        {
            HideScene(false);
            Showing = false;
        }

        void LateUpdate()
        {
            if (game == null) return;
            var round = game.Round;

            // Une partie vient de démarrer (bouton JOUER ou PRÊT) : écran de consignes.
            bool justStarted = round.Running && !round.Training
                && (lastPhase == RepairPhase.Ready || lastPhase == RepairPhase.Complete);
            if (justStarted) StartBriefing();

            // Un nouveau round commence après la pause entre deux rounds : annonce.
            bool newRound = round.Phase == RepairPhase.Active && lastPhase == RepairPhase.Intermission;
            if (newRound) ShowBanner(round.JournalRound);

            // La partie s'arrête (fusion, fin) : on range tout.
            if (!round.Running && (briefingTime >= 0 || bannerTime >= 0)) HideAll();

            lastPhase = round.Phase;

            if (briefingTime >= 0) PlayBriefing();
            if (bannerTime >= 0) PlayBanner();
        }

        // ───────────── Écran de consignes ─────────────

        void StartBriefing()
        {
            FindEyes();
            if (eyes == null)
            {
                Debug.LogWarning("BRIEFING : caméra du joueur introuvable.");
                return;
            }
            HideAll();
            Showing = true;
            briefingTime = 0;
            endAt = BriefingLength;
            skipWasDown = true; // il faudra relâcher puis appuyer

            blackScreen = BlackScreen();
            briefingText = new GameObject("Briefing");
            PlaceInFront(briefingText.transform, 1.6f, 0);

            Text(briefingText.transform, "TA MISSION  ·  6:55 → 7:00", new Vector3(0, .42f, 0), .9f, new Color(.35f, 1, .55f), true);
            Text(briefingText.transform,
                "Garde la centrale en marche jusqu'à <b>7:00</b> : 3 rounds de 3 minutes.\n\n" +
                "Un gyrophare <color=#ff3b2f><b>ROUGE</b></color> = un outil déréglé.\n" +
                "Ouvre sa fiche sur la <b>tablette</b> et remets le bon réglage.\n\n" +
                "Ne laisse jamais le cœur atteindre <color=#ff3b2f><b>800 °C</b></color>.",
                new Vector3(0, .02f, 0), .42f, new Color(.92f, .92f, .9f), false);
            countdown = Text(briefingText.transform, "", new Vector3(0, -.44f, 0), .36f, new Color(.65f, .7f, .75f), false);

            // Environnement totalement noir : la caméra ne montre plus que les textes.
            // (Sinon les écrans du pupitre, plus proches, cachaient une partie du texte.)
            SetLayer(briefingText.transform, BriefingLayer);
            HideScene(true);
            Debug.Log("BRIEFING : consignes affichées.");
        }

        void HideScene(bool hide)
        {
            if (hide == sceneHidden || eyes == null) return;
            sceneHidden = hide;
            if (hide)
            {
                savedMask = eyes.cullingMask;
                savedClear = eyes.clearFlags;
                savedBackground = eyes.backgroundColor;
                eyes.cullingMask = 1 << BriefingLayer;
                eyes.clearFlags = CameraClearFlags.SolidColor;
                eyes.backgroundColor = Color.black;
            }
            else
            {
                eyes.cullingMask = savedMask;
                eyes.clearFlags = savedClear;
                eyes.backgroundColor = savedBackground;
            }
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        void PlayBriefing()
        {
            briefingTime += Time.unscaledDeltaTime;

            // Bouton A : on passe directement à la fin.
            bool waiting = briefingTime < endAt;
            if (waiting && briefingTime > IgnoreInputFor && SkipPressed())
            {
                endAt = briefingTime;
                Debug.Log("BRIEFING : passé par le joueur.");
            }

            if (briefingTime < endAt)
            {
                int secondsLeft = Mathf.Max(1, Mathf.CeilToInt(endAt - briefingTime));
                countdown.SetText("Appuie sur <b>A</b> (manette droite) pour commencer  ·  début automatique dans {0} s", secondsLeft);
                return;
            }

            // Fin : les textes partent, le décor revient derrière le noir, puis le noir s'efface.
            if (briefingText != null)
            {
                Destroy(briefingText);
                briefingText = null;
                HideScene(false);
            }
            float fadeProgress = Mathf.Clamp01((briefingTime - endAt) / FadeLength);
            blackMaterial.SetColor("_BaseColor", new Color(0, 0, 0, 1 - fadeProgress));

            if (fadeProgress < 1) return;
            Destroy(blackScreen);
            briefingTime = -1;
            Showing = false;
            ShowBanner(game.Round.JournalRound); // annonce du round 1
        }

        // Vrai au moment où le joueur appuie (bouton A ou gâchette d'une manette ; Espace au clavier).
        bool SkipPressed()
        {
            bool down = false;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.isPressed) down = true;

            controllers.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, controllers);
            foreach (var controller in controllers)
            {
                if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a) && a) down = true;
                if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool trigger) && trigger) down = true;
            }

            bool pressedNow = down && !skipWasDown;
            skipWasDown = down;
            return pressedNow;
        }

        // Carré noir collé devant les yeux, dessiné par-dessus tout le décor.
        GameObject BlackScreen()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "BriefingBlack";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(eyes.transform, false);
            quad.transform.localPosition = new Vector3(0, 0, Mathf.Max(.06f, eyes.nearClipPlane * 2));
            quad.transform.localScale = Vector3.one * 2;
            if (blackMaterial == null)
            {
                var shader = Resources.Load<Shader>("NuclearShiftScreenFade");
                blackMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "BriefingBlack" };
            }
            blackMaterial.SetColor("_BaseColor", Color.black);
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = blackMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return quad;
        }

        // ───────────── Annonce de round : juste « ROUND n » en gros, en blanc ─────────────

        void ShowBanner(int roundIndex)
        {
            FindEyes();
            if (eyes == null) return;
            if (banner != null) Destroy(banner.gameObject);

            var holder = new GameObject("RoundBanner");
            PlaceInFront(holder.transform, 1.5f, .15f);
            banner = Text(holder.transform, $"ROUND {Mathf.Clamp(roundIndex, 0, 2) + 1}", Vector3.zero, 1.6f, Color.white, true);
            bannerTime = 0;

            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Start, eyes.transform, 1);
        }

        void PlayBanner()
        {
            bannerTime += Time.unscaledDeltaTime;
            // Apparaît en 0,3 s, reste, puis s'efface en 0,3 s.
            banner.alpha = Mathf.Clamp01(Mathf.Min(bannerTime, BannerLength - bannerTime) / .3f);

            if (bannerTime < BannerLength) return;
            Destroy(banner.transform.parent.gameObject);
            banner = null;
            bannerTime = -1;
        }

        // ───────────── Outils ─────────────

        void HideAll()
        {
            HideScene(false);
            if (blackScreen != null) Destroy(blackScreen);
            if (briefingText != null) Destroy(briefingText);
            if (banner != null) Destroy(banner.transform.parent.gameObject);
            banner = null;
            briefingTime = -1;
            bannerTime = -1;
            Showing = false;
        }

        void FindEyes()
        {
            var menu = PlantMenuController.Current;
            if (menu != null && menu.playerCamera != null) eyes = menu.playerCamera;
            else eyes = Camera.main;
        }

        // Pose un objet devant le joueur, à la bonne distance, face à lui (à l'horizontale).
        void PlaceInFront(Transform t, float distance, float height)
        {
            Vector3 forward = eyes.transform.forward;
            forward.y = 0;
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;
            forward.Normalize();
            t.SetPositionAndRotation(eyes.transform.position + forward * distance + Vector3.up * height, Quaternion.LookRotation(forward));
        }

        // Un texte dessiné par-dessus tout (même par-dessus le noir et le décor).
        TextMeshPro Text(Transform parent, string content, Vector3 position, float size, Color color, bool bold)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var text = go.AddComponent<TextMeshPro>();
            if (font != null) text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(2.2f, .8f);
            text.fontMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            text.fontMaterial.renderQueue = 4010;
            return text;
        }
    }
}
