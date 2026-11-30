using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// Classeur de procédures : six pages illustrées (une par commande) sur lesquelles le jeu écrit
    /// la consigne du quart et l'avancement réel, par ex. « Tourner les 2 clés À PLAT (1/2) ».
    /// </summary>
    public sealed class RepairNotebook : MonoBehaviour
    {
        public const int PageCount = 6;
        public RepairGameController game;
        public TMP_Text page, counter;
        [Tooltip("Pages dessinées sans valeurs : Pompes, Puissance, Fusibles, Capteurs, Pression, Clés.")]
        public Texture2D[] images;
        public Renderer sheet;

        [Header("Prise en main")]
        [Tooltip("Inclinaison de la page vers le visage quand le classeur est tenu (degrés).")]
        [Range(0, 70)] public float readingTilt = 30;
        [Tooltip("Rotation de la page vers le centre du corps pour la main qui tient (degrés).")]
        [Range(0, 40)] public float readingYaw = 14;
        [Tooltip("Tombé au sol ou laissé loin du poste, le classeur revient sur son support après ce délai (0 = jamais).")]
        [Min(0)] public float returnHomeAfter = 5;

        public void SetPageMaterial(Material material) => pageMaterial = material;
        public static int Variant { get; private set; }
        public static JournalState NormalState => JournalState.All[Variant];
        public int Page { get; private set; }
        public bool HasPages => images != null && images.Length >= PageCount && images[0] != null;
        public Texture2D CurrentImage => HasPages ? images[Page] : null;
        public string CurrentText => instructions != null ? instructions.text : string.Empty;

        [SerializeField] Material pageMaterial;
        // Un matériau par page : l'image et le texte d'une page changent toujours ensemble.
        // (Pas de MaterialPropertyBlock : le GPU Resident Drawer d'Unity 6 peut l'ignorer et
        // laisser l'image de la page 1 sous le texte d'une autre page.)
        Material[] pageMaterials;
        Transform leaf;
        TextMeshProUGUI instructions;
        int shownImage = -1, shownSignature = int.MinValue, pumpWatch;
        bool pickedVariant;
        float flipStarted = -1;
        const float FlipDuration = .22f;

        void Awake()
        {
            if (HasPages) NewShift();
            ConfigureReadingGrip();
        }

        public void NewShift()
        {
            Variant = Random.Range(0, JournalState.All.Length);
            pickedVariant = true;
            Page = 0;
            pumpWatch = 0;
            shownSignature = int.MinValue;
            Refresh();
        }

        public void Flip(int direction)
        {
            int next = Mathf.Clamp(Page + direction, 0, PageCount - 1);
            if (next == Page) return;
            Page = next;
            if (!Application.isPlaying || leaf == null) { Refresh(); return; }
            flipStarted = Time.unscaledTime;
            if (counter != null) counter.SetText("{0} / {1}", Page + 1, PageCount);
        }

        void LateUpdate()
        {
            var round = game != null ? game.Round : null;
            if (round != null && round.JournalMode)
            {
                // Mémorise les pompes à remettre pendant la panne pour que leur ligne reste cochée.
                if (!round.HasFault(JournalControl.Pumps)) pumpWatch = 0;
                else for (int i = 0; i < 3; i++)
                    if (round.IsPumpOn(i) != round.Journal.pumpsUp[i]) pumpWatch |= 1 << i;
            }
            AnimateFlip();
            Redraw();
        }

        void AnimateFlip()
        {
            if (flipStarted < 0) return;
            if (leaf == null) { flipStarted = -1; return; }
            float t = (Time.unscaledTime - flipStarted) / FlipDuration;
            if (t >= 1) { EndFlip(); return; }
            // La feuille se soulève sur la reliure et se replie : le contenu change quand elle est sur la tranche.
            float fold = Mathf.Sin(t * Mathf.PI);
            leaf.localScale = new Vector3(1 - .9f * fold, 1, 1);
            leaf.localRotation = Quaternion.Euler(0, 0, 28 * fold);
        }

        void EndFlip()
        {
            flipStarted = -1;
            if (leaf == null) return;
            leaf.localScale = Vector3.one;
            leaf.localRotation = Quaternion.identity;
        }

        bool ShowsPreviousPage => flipStarted >= 0 && Time.unscaledTime - flipStarted < FlipDuration * .5f;

        /// <summary>Termine l'éventuelle animation et réécrit la page tout de suite.</summary>
        public void Refresh()
        {
            EndFlip();
            Redraw();
        }

        void Redraw()
        {
            if (!pickedVariant && Application.isPlaying) return;
            if (page != null) page.enabled = false;
            if (counter != null && flipStarted < 0) counter.SetText("{0} / {1}", Page + 1, PageCount);
            if (ShowsPreviousPage) return;
            var texture = CurrentImage;
            if (texture == null) return;
            if (sheet == null && Application.isPlaying) CreateSheet();
            if (sheet == null) return;
            if (shownImage != Page || sheet.sharedMaterial != PageMaterial(Page))
            {
                sheet.sharedMaterial = PageMaterial(Page);
                shownImage = Page;
            }
            WriteInstructions();
        }

        void WriteInstructions()
        {
            if (instructions == null && Application.isPlaying) CreateInstructions();
            if (instructions == null) return;
            var round = game != null ? game.Round : null;
            var state = round != null && round.JournalMode ? round.Journal : NormalState;
            int signature = JournalPageText.Signature(Page, state, round, pumpWatch);
            if (signature == shownSignature) return;
            shownSignature = signature;
            instructions.text = JournalPageText.Build(Page, state, round, pumpWatch);
        }

        void CreateSheet()
        {
            leaf = new GameObject("JournalLeaf").transform;
            leaf.SetParent(transform, false);
            // Pivot sur la reliure (bord gauche de la feuille) pour l'animation de page.
            leaf.localPosition = new Vector3(-.09f, 0, 0);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "JournalPage";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(leaf, false);
            quad.transform.SetLocalPositionAndRotation(new Vector3(.09f, .056f, .017f), Quaternion.Euler(90, 0, 0));
            quad.transform.localScale = new Vector3(.18f, .249f, 1);
            sheet = quad.GetComponent<Renderer>();
            sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet.receiveShadows = false;
        }

        // Zone libre sous l'illustration (≈ 72 % à 96 % de la hauteur des pages dessinées).
        void CreateInstructions()
        {
            var parent = leaf != null ? leaf : transform;
            var canvasObject = new GameObject("JournalInstructions", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)canvasObject.transform;
            rect.SetParent(parent, false);
            var local = new Vector3(.009f, .0575f, -.0665f);
            rect.localPosition = leaf != null ? local - leaf.localPosition : local;
            rect.localRotation = Quaternion.Euler(90, 0, 0);
            rect.localScale = Vector3.one * .001f;
            rect.sizeDelta = new Vector2(146, 60);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var textObject = new GameObject("Consignes", typeof(RectTransform), typeof(TextMeshProUGUI));
            var textRect = (RectTransform)textObject.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            instructions = textObject.GetComponent<TextMeshProUGUI>();
            var font = counter != null ? counter.font : page != null ? page.font : TMP_Settings.defaultFontAsset;
            if (font != null) instructions.font = font;
            instructions.fontSize = 8.6f;
            instructions.lineSpacing = 6;
            instructions.color = new Color(.12f, .23f, .39f);
            instructions.richText = true;
            instructions.alignment = TextAlignmentOptions.TopLeft;
            instructions.textWrappingMode = TextWrappingModes.Normal;
            instructions.overflowMode = TextOverflowModes.Overflow;
            instructions.raycastTarget = false;
        }

        // Tenu comme un classeur : la main gauche prend le bord gauche, la main droite le bord droit,
        // la page s'incline vers le visage. L'autre main reste libre pour tourner les pages.
        void ConfigureReadingGrip()
        {
            if (!Application.isPlaying) return;
            if (TryGetComponent<PlantGripPose>(out var pose))
            {
                var tilt = Quaternion.Euler(90 - readingTilt, 0, 0);
                pose.preservePickedPose = false;
                pose.sideGrip = true;
                pose.gripPosition = new Vector3(.108f, .025f, -.035f);
                pose.leftGripPosition = new Vector3(-.108f, .025f, -.035f);
                pose.rightEuler = (tilt * Quaternion.Euler(0, -readingYaw, 0)).eulerAngles;
                pose.leftEuler = (tilt * Quaternion.Euler(0, readingYaw, 0)).eulerAngles;
            }
            if (TryGetComponent<XRGrabInteractable>(out var grab))
            {
                // Instantané : le texte reste net et stable dans la main au lieu de suivre la physique.
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grab.attachEaseInTime = .18f;
                grab.selectEntered.AddListener(OnPicked);
                foreach (var c in grab.colliders)
                    if (c is BoxCollider box && box.gameObject == gameObject)
                        box.size = Vector3.Max(box.size, new Vector3(.25f, .06f, .33f)); // plus facile à attraper par la tranche
            }
            if (TryGetComponent<PlantPhysicalProp>(out var prop)) prop.returnHomeAfter = returnHomeAfter;
        }

        void OnPicked(SelectEnterEventArgs args)
        {
            PlantMechanicalHaptics.Pulse(args.interactorObject, .3f, .05f);
        }

        /// <summary>Matériau qui affiche l'illustration de la page donnée.</summary>
        public Material PageMaterial(int index)
        {
            if (!HasPages) return null;
            pageMaterials ??= new Material[PageCount];
            if (pageMaterials[index] != null) return pageMaterials[index];
            var material = pageMaterial != null ? new Material(pageMaterial) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.name = "JournalPage " + (index + 1);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", images[index]);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", images[index]);
            return pageMaterials[index] = material;
        }

        void OnDestroy()
        {
            if (pageMaterials != null) foreach (var m in pageMaterials) if (m != null) Destroy(m);
            if (TryGetComponent<XRGrabInteractable>(out var grab)) grab.selectEntered.RemoveListener(OnPicked);
        }
    }
}
