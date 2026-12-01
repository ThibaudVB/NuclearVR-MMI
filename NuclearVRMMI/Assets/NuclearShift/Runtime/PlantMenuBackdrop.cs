using TMPro;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Fond animé du menu principal : un grand écran derrière la fenêtre du menu, sur lequel passe en boucle
    /// une suite de plans filmés en direct dans la scène par une caméra de cinéma (pupitre, baie vitrée,
    /// tablette, survol de la centrale, pied des tours, réacteur), avec fondus et carton de titre.
    /// La caméra du joueur ne bouge jamais (confort en VR). S'installe tout seul au chargement de la scène.
    /// </summary>
    public sealed class PlantMenuBackdrop : MonoBehaviour
    {
        public PlantMenuController menu;
        [Tooltip("Durée de chaque plan (s).")]
        public float shotLength = 7.5f;
        [Tooltip("Durée des fondus au noir entre deux plans (s).")]
        public float fade = .9f;
        [Tooltip("Luminosité de l'image (les plans de nuit sont sombres).")]
        public float brightness = 1.35f;
        [Tooltip("Distance de l'écran derrière la fenêtre du menu (m) et largeur de l'écran (m).")]
        public float depth = .06f, width = 1.6f;

        struct Shot
        {
            public string title;
            public Vector3 fromPos, toPos, fromLook, toLook;
            public float fov;
        }

        Shot[] shots;
        Camera cam;
        RenderTexture target;
        Material screenMat;
        Transform screen;
        TextMeshPro caption;
        float clock;
        int index, shownIndex = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var menu = FindAnyObjectByType<PlantMenuController>(FindObjectsInactive.Include);
            if (menu == null || menu.window == null || menu.GetComponent<PlantMenuBackdrop>() != null) return;
            menu.gameObject.AddComponent<PlantMenuBackdrop>().menu = menu;
        }

        void Start()
        {
            if (menu == null) menu = GetComponent<PlantMenuController>();
            if (menu == null || menu.window == null) { enabled = false; return; }
            BuildShots();
            BuildCamera();
            BuildScreen();
            SeeThroughWindow();
        }

        // Le fond de la fenêtre du menu devient translucide : on voit les plans animés à travers.
        // (Les boutons, eux, restent opaques et lisibles.)
        void SeeThroughWindow()
        {
            Vector2 windowSize = menu.window.rect.size;
            float windowArea = windowSize.x * windowSize.y;
            foreach (var image in menu.window.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                // Seulement les grands fonds (au moins la moitié de la fenêtre), pas les boutons.
                Vector2 size = image.rectTransform.rect.size;
                if (size.x * size.y < windowArea * .5f) continue;
                // On passe par le CanvasRenderer : la couleur de l'Image, elle, est remise par PlantMenuControl.
                image.canvasRenderer.SetAlpha(.45f);
            }
        }

        void BuildShots()
        {
            const float G = -.5f;
            var list = new System.Collections.Generic.List<Shot>
            {
                // Travelling latéral par-dessus l'épaule : tout le pupitre, les écrans et la baie vitrée.
                new Shot { title = "SALLE DE CONTRÔLE", fromPos = new Vector3(-.85f, 1.95f, -1.4f), toPos = new Vector3(.85f, 1.95f, -1.4f), fromLook = new Vector3(0, 1, .7f), toLook = new Vector3(0, 1, .7f), fov = 52 },
                // Vue d'ensemble de la salle, puis on glisse vers la baie et la centrale de nuit.
                new Shot { title = "BAIE VITRÉE  ·  06:55", fromPos = new Vector3(0, 2.2f, -1.5f), toPos = new Vector3(.1f, 1.85f, 1.6f), fromLook = new Vector3(0, 1.1f, 1.2f), toLook = new Vector3(4, 10, 90), fov = 58 },
            };
            var tablet = FindAnyObjectByType<RepairTablet>(FindObjectsInactive.Exclude);
            if (tablet != null)
            {
                var t = tablet.transform.position;
                list.Add(new Shot { title = "FICHES D'EXPLOITATION", fromPos = t + new Vector3(-.45f, .35f, -.35f), toPos = t + new Vector3(.3f, .3f, -.45f), fromLook = t, toLook = t + Vector3.up * .02f, fov = 40 });
            }
            list.Add(new Shot { title = "CENTRALE NUCLÉAIRE  ·  2 RÉACTEURS", fromPos = new Vector3(-120, 55, -10), toPos = new Vector3(-60, 48, -40), fromLook = new Vector3(0, 10, 80), toLook = new Vector3(10, 12, 90), fov = 50 });
            list.Add(new Shot { title = "TOURS DE REFROIDISSEMENT", fromPos = new Vector3(-45, G + 3, 88), toPos = new Vector3(-8, G + 4, 96), fromLook = new Vector3(20, 30, 130), toLook = new Vector3(30, 26, 128), fov = 62 });
            list.Add(new Shot { title = "RÉACTEUR 2", fromPos = new Vector3(30, G + 5, 18), toPos = new Vector3(48, G + 9, 26), fromLook = new Vector3(61, 18, 52), toLook = new Vector3(61, 22, 52), fov = 50 });
            shots = list.ToArray();
        }

        void BuildCamera()
        {
            bool mobile = Application.isMobilePlatform;
            target = new RenderTexture(mobile ? 960 : 1280, mobile ? 540 : 720, 24, RenderTextureFormat.ARGB32) { name = "MenuBackdrop", antiAliasing = mobile ? 2 : 4 };
            var go = new GameObject("MenuCinemaCamera");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.008f, .015f, .04f);
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 420;
            cam.allowHDR = false;
            cam.depth = -10;
            // Le menu partage sa couche avec le décor : la caméra filme tout, et le menu + l'écran sont masqués
            // uniquement pendant son rendu (sinon ils apparaîtraient dans les plans de la salle).
            cam.cullingMask = ~(1 << 31);
            cam.enabled = false;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += HideForCinema;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += ShowAfterCinema;
        }

        Canvas menuCanvas;
        Renderer[] backdropRenderers;
        bool canvasWasEnabled;

        void HideForCinema(UnityEngine.Rendering.ScriptableRenderContext context, Camera c)
        {
            if (c != cam) return;
            if (menuCanvas == null) menuCanvas = menu.window.GetComponentInParent<Canvas>();
            if (menuCanvas != null) { canvasWasEnabled = menuCanvas.enabled; menuCanvas.enabled = false; }
            if (backdropRenderers != null) foreach (var r in backdropRenderers) if (r != null) r.enabled = false;
        }

        void ShowAfterCinema(UnityEngine.Rendering.ScriptableRenderContext context, Camera c)
        {
            if (c != cam) return;
            if (menuCanvas != null) menuCanvas.enabled = canvasWasEnabled;
            if (backdropRenderers != null) foreach (var r in backdropRenderers) if (r != null) r.enabled = true;
        }

        void BuildScreen()
        {
            var window = menu.window;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "MenuBackdropScreen";
            Destroy(go.GetComponent<Collider>());
            go.layer = window.gameObject.layer;
            screen = go.transform;
            screen.SetParent(window, false);
            float s = Mathf.Max(1e-5f, window.lossyScale.x);
            screen.localPosition = new Vector3(0, 0, depth / s);
            screen.localRotation = Quaternion.identity;
            screen.localScale = new Vector3(width / s, width * 9 / 16 / s, 1);
            // Shader maison (Resources/NuclearShiftMenuBackdrop) : l'écran est dessiné par-dessus le décor,
            // sinon le pupitre de la salle, plus proche que l'écran, en cache toute la moitié basse.
            var shader = Resources.Load<Shader>("NuclearShiftMenuBackdrop");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            screenMat = new Material(shader) { name = "MenuBackdrop" };
            if (screenMat.HasProperty("_BaseMap")) screenMat.SetTexture("_BaseMap", target);
            screenMat.mainTexture = target;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = screenMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            // Cadre sombre autour de l'image.
            var frame = GameObject.CreatePrimitive(PrimitiveType.Quad);
            frame.name = "MenuBackdropFrame";
            Destroy(frame.GetComponent<Collider>());
            frame.layer = go.layer;
            frame.transform.SetParent(window, false);
            frame.transform.localPosition = new Vector3(0, 0, (depth + .01f) / s);
            frame.transform.localScale = new Vector3((width + .06f) / s, (width * 9 / 16 + .06f) / s, 1);
            var frameMat = new Material(screenMat) { name = "MenuBackdropFrame" };
            if (frameMat.HasProperty("_BaseMap")) frameMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            frameMat.mainTexture = Texture2D.whiteTexture;
            if (frameMat.HasProperty("_BaseColor")) frameMat.SetColor("_BaseColor", new Color(.03f, .04f, .05f));
            frameMat.renderQueue = screenMat.renderQueue - 1; // le cadre d'abord, l'image par-dessus
            frame.GetComponent<Renderer>().sharedMaterial = frameMat;

            // Carton de titre du plan, en bas à gauche de l'écran.
            var label = new GameObject("MenuBackdropCaption");
            label.layer = go.layer;
            label.transform.SetParent(window, false);
            float k = width / 2.3f; // le titre suit la taille de l'écran
            label.transform.localPosition = new Vector3(-width * .5f / s + .06f * k / s, -width * 9 / 32 / s + .07f * k / s, (depth - .005f) / s);
            label.transform.localScale = Vector3.one * (.01f * k / s);
            caption = label.AddComponent<TextMeshPro>();
            if (menu.game != null && menu.game.clock != null) caption.font = menu.game.clock.font;
            caption.fontSize = 46;
            caption.characterSpacing = 6;
            caption.alignment = TextAlignmentOptions.BottomLeft;
            caption.rectTransform.pivot = new Vector2(0, 0);
            caption.rectTransform.sizeDelta = new Vector2(150, 10);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.color = new Color(.85f, .9f, .88f, .9f);
            // Le titre aussi passe par-dessus le pupitre, et après l'image.
            caption.fontMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            caption.fontMaterial.renderQueue = screenMat.renderQueue + 1;
            backdropRenderers = new[] { go.GetComponent<Renderer>(), frame.GetComponent<Renderer>(), label.GetComponent<Renderer>() };
        }

        void LateUpdate()
        {
            if (cam == null) return;
            bool on = menu.Visible;
            // Une image sur deux suffit pour un fond : moitié moins de coût de rendu.
            cam.enabled = on && (Time.frameCount & 1) == 0;
            if (!on) return;

            clock += Time.deltaTime;
            if (clock >= shotLength) { clock -= shotLength; index = (index + 1) % shots.Length; }
            var shot = shots[index];
            float k = Mathf.SmoothStep(0, 1, clock / shotLength);
            var pos = Vector3.Lerp(shot.fromPos, shot.toPos, k);
            var look = Vector3.Lerp(shot.fromLook, shot.toLook, k);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            cam.fieldOfView = shot.fov;

            float f = Mathf.Clamp01(Mathf.Min(clock, shotLength - clock) / Mathf.Max(.01f, fade));
            var tint = Color.white * (brightness * f);
            tint.a = 1;
            if (screenMat.HasProperty("_BaseColor")) screenMat.SetColor("_BaseColor", tint);
            else screenMat.color = tint;
            if (shownIndex != index) { shownIndex = index; caption.text = shot.title; }
            caption.alpha = .9f * f;
        }

        void OnDestroy()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= HideForCinema;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= ShowAfterCinema;
            if (target != null) { target.Release(); Destroy(target); }
        }
    }
}
