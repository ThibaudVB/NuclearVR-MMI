using TMPro;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// CONSIGNES ET ANNONCES DE ROUND.
    /// 1) Dès qu'une partie démarre (JOUER dans le menu, ou PRÊT au pupitre), tout devient noir et
    ///    une courte consigne s'affiche pendant quelques secondes. Pendant ce temps, le jeu est figé
    ///    (RepairGameController met la partie en pause tant que Showing est vrai).
    /// 2) Au début de chaque round, une bannière « ROUND n / 3 » apparaît quelques secondes, avec un son.
    /// S'installe tout seul au chargement de la scène.
    /// </summary>
    public sealed class PlantBriefing : MonoBehaviour
    {
        /// <summary>Vrai pendant l'écran noir de consignes : la partie reste figée.</summary>
        public static bool Showing { get; private set; }

        const float BriefingLength = 9f;   // durée de l'écran de consignes (s)
        const float FadeLength = .6f;      // fondu au début et à la fin (s)
        const float BannerLength = 3f;     // durée d'une annonce de round (s)

        RepairGameController game;
        Camera eyes;
        TMP_FontAsset font;

        // Écran de consignes
        Material blackMaterial;
        GameObject blackScreen;    // carré noir collé devant les yeux
        GameObject briefingText;   // textes posés devant le joueur
        TextMeshPro countdown;
        float briefingTime = -1;   // -1 = pas de consignes à l'écran

        // Annonce de round
        GameObject banner;
        Material bannerBackMaterial;
        TextMeshPro bannerTitle, bannerInfo;
        float bannerTime = -1;

        // Pour repérer les changements dans la partie.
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
            font = game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;
        }

        void OnDisable() => Showing = false;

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

            // La partie s'arrête (fusion, fin, retour au menu) : on range tout.
            if (!round.Running && (briefingTime >= 0 || bannerTime >= 0)) HideAll();

            lastPhase = round.Phase;

            if (briefingTime >= 0) PlayBriefing();
            if (bannerTime >= 0) PlayBanner();
        }

        // ───────────── Écran de consignes ─────────────

        void StartBriefing()
        {
            FindEyes();
            if (eyes == null) return;
            HideAll();
            Showing = true;
            briefingTime = 0;

            blackScreen = BlackScreen();
            briefingText = new GameObject("Briefing");
            PlaceInFront(briefingText.transform, 1.6f, 0);

            Text(briefingText.transform, "QUART DE NUIT  ·  6:55 → 7:00", new Vector3(0, .42f, 0), .9f, new Color(.35f, 1, .55f), true);
            Text(briefingText.transform,
                "Tiens la centrale jusqu'à <b>7:00</b> : 3 rounds de 3 minutes.\n\n" +
                "Un gyrophare <color=#ff3b2f><b>ROUGE</b></color> = un outil déréglé.\n" +
                "Ouvre sa fiche sur la <b>tablette</b> et remets le bon réglage.\n\n" +
                "Ne laisse jamais le cœur atteindre <color=#ff3b2f><b>800 °C</b></color>.",
                new Vector3(0, .02f, 0), .42f, new Color(.92f, .92f, .9f), false);
            countdown = Text(briefingText.transform, "", new Vector3(0, -.42f, 0), .38f, new Color(.6f, .65f, .7f), false);
        }

        void PlayBriefing()
        {
            briefingTime += Time.unscaledDeltaTime;

            int secondsLeft = Mathf.CeilToInt(BriefingLength - briefingTime);
            countdown.SetText("Le quart commence dans {0}…", Mathf.Max(1, secondsLeft));

            // Les textes apparaissent puis disparaissent en fondu ; le noir reste jusqu'au bout.
            float textAlpha = Mathf.Clamp01(Mathf.Min(briefingTime, BriefingLength - FadeLength - briefingTime) / FadeLength);
            foreach (var text in briefingText.GetComponentsInChildren<TextMeshPro>()) text.alpha = textAlpha;

            // À la fin, le noir s'efface et le jeu repart.
            float blackAlpha = Mathf.Clamp01((BriefingLength - briefingTime) / FadeLength);
            blackMaterial.SetColor("_BaseColor", new Color(0, 0, 0, blackAlpha));

            if (briefingTime < BriefingLength) return;
            Destroy(blackScreen);
            Destroy(briefingText);
            briefingTime = -1;
            Showing = false;
            ShowBanner(game.Round.JournalRound); // annonce du round 1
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
            if (blackMaterial == null) blackMaterial = FadeMaterial("BriefingBlack");
            blackMaterial.SetColor("_BaseColor", Color.black);
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = blackMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return quad;
        }

        // ───────────── Annonce de round ─────────────

        void ShowBanner(int roundIndex)
        {
            FindEyes();
            if (eyes == null) return;
            if (banner != null) Destroy(banner);

            banner = new GameObject("RoundBanner");
            PlaceInFront(banner.transform, 1.5f, .18f);

            // Bande sombre derrière le texte.
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Back";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(banner.transform, false);
            back.transform.localPosition = new Vector3(0, -.03f, .01f);
            back.transform.localScale = new Vector3(1.3f, .36f, 1);
            if (bannerBackMaterial == null) bannerBackMaterial = FadeMaterial("RoundBannerBack");
            back.GetComponent<Renderer>().sharedMaterial = bannerBackMaterial;

            string[] infos =
            {
                "Premier round  ·  tiens jusqu'à 6:56:40",
                "Nouveaux réglages  ·  relis la tablette",
                "Dernier round  ·  tiens jusqu'à 7:00",
            };
            int number = Mathf.Clamp(roundIndex, 0, 2);
            bannerTitle = Text(banner.transform, $"ROUND {number + 1} / 3", new Vector3(0, .04f, 0), .85f, new Color(.35f, 1, .55f), true);
            bannerInfo = Text(banner.transform, infos[number], new Vector3(0, -.11f, 0), .34f, new Color(.92f, .92f, .9f), false);
            bannerTime = 0;

            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Start, eyes.transform, 1);
        }

        void PlayBanner()
        {
            bannerTime += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01(Mathf.Min(bannerTime, BannerLength - bannerTime) / .35f);
            bannerTitle.alpha = alpha;
            bannerInfo.alpha = alpha;
            bannerBackMaterial.SetColor("_BaseColor", new Color(0, 0, 0, .65f * alpha));

            if (bannerTime < BannerLength) return;
            Destroy(banner);
            banner = null;
            bannerTime = -1;
        }

        // ───────────── Outils ─────────────

        void HideAll()
        {
            if (blackScreen != null) Destroy(blackScreen);
            if (briefingText != null) Destroy(briefingText);
            if (banner != null) Destroy(banner);
            briefingTime = -1;
            bannerTime = -1;
            banner = null;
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

        // Matériau transparent dessiné par-dessus tout (Resources/NuclearShiftScreenFade).
        static Material FadeMaterial(string name)
        {
            var shader = Resources.Load<Shader>("NuclearShiftScreenFade");
            return new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        }

        // Un texte, dessiné lui aussi par-dessus tout (même par-dessus le noir).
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
