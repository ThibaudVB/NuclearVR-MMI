using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    public enum PlantFeedbackResult { Accepted, Rejected, Unavailable }

    /// <summary>
    /// PETIT CERCLE D'AIDE AU-DESSUS D'UNE COMMANDE.
    /// Quand le joueur vise ou touche une commande du pupitre, un cercle apparaît au-dessus
    /// et la commande se teinte légèrement. Après une action, un symbole s'affiche un instant :
    ///   ✓ vert = action acceptée, ✗ rouge = refusée, — orange = rien à faire ici.
    /// Ce script est ajouté tout seul au lancement sur chaque commande du pupitre (voir Install).
    /// Il ne fait QUE de l'affichage : il ne déclenche jamais d'action dans le jeu.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PlantVisualFeedback : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly Color AcceptedColor = new Color(.25f, 1, .48f);
        static readonly Color RejectedColor = new Color(1, .22f, .1f);
        static readonly Color NeutralColor = new Color(1, .68f, .2f);
        static readonly Color HeldColor = new Color(.9f, 1, 1);
        static readonly Color AvailableColor = new Color(.25f, .85f, 1);
        static readonly Color UnavailableColor = new Color(.6f, .64f, .68f);
        const int CirclePoints = 28;

        static Material ink; // matériau partagé par tous les cercles

        public PlantFeedbackResult LastResult => result;
        public bool IsShowingResult => Time.unscaledTime < resultUntil;
        public float Progress { get; private set; }

        XRBaseInteractable interaction;
        RepairGameController game;
        PlantPushButton pushButton;   // PRÊT / TUTORIEL : utiles seulement hors partie

        Renderer[] surfaces;          // les pièces de la commande qu'on teinte
        MaterialPropertyBlock[] savedLook, tintedLook;
        Color[] baseColors, baseEmissions;
        bool tinted;

        Transform badge;              // le support du cercle, toujours tourné vers le joueur
        LineRenderer ring, mark, secondMark;
        MaterialPropertyBlock inkColor;
        readonly Vector3[] circle = new Vector3[CirclePoints + 1];
        Camera viewer;
        float radius;

        bool hovered, held;           // main ou rayon
        bool desktopHovered, desktopHeld; // souris
        float releaseAt, resultUntil;
        PlantFeedbackResult result;
        bool initialized;

        // ─────────────── Installation automatique ───────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            ink = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

        // Ajoute ce script à toutes les commandes du pupitre (pas aux boutons du menu).
        static void Install()
        {
            foreach (var control in FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (control.GetComponent<PlantMenuControl>() != null) continue;
                if (control.GetComponent<PlantVisualFeedback>() != null) continue;
                bool onConsole = control.GetComponentInParent<PlantGameController>(true) != null
                    || control.GetComponentInParent<RepairGameController>(true) != null;
                if (onConsole) control.gameObject.AddComponent<PlantVisualFeedback>();
            }
        }

        /// <summary>Affiche le résultat d'une action (✓, ✗ ou —) au-dessus de la commande.</summary>
        public static void Report(Transform target, PlantFeedbackResult value)
        {
            if (!Application.isPlaying || target == null) return;
            var feedback = Resolve(target);
            if (feedback != null && feedback.isActiveAndEnabled) feedback.Show(value);
        }

        public static PlantVisualFeedback Resolve(Transform target)
        {
            if (target == null) return null;
            var existing = target.GetComponentInParent<PlantVisualFeedback>();
            if (existing != null) return existing;

            var owner = target.GetComponentInParent<XRBaseInteractable>();
            if (owner == null || owner.GetComponent<PlantMenuControl>() != null) return null;
            bool onConsole = owner.GetComponentInParent<RepairGameController>(true) != null
                || owner.GetComponentInParent<PlantGameController>(true) != null;
            return onConsole ? owner.gameObject.AddComponent<PlantVisualFeedback>() : null;
        }

        /// <summary>Appelé par le pointeur souris (jeu sans casque).</summary>
        public void SetDesktopInteraction(bool pointing, bool pressing)
        {
            if (desktopHeld && !pressing) releaseAt = Time.unscaledTime + .16f;
            desktopHovered = pointing;
            desktopHeld = pressing;
        }

        public void Show(PlantFeedbackResult value)
        {
            Initialize();
            result = value;
            resultUntil = Time.unscaledTime + (value == PlantFeedbackResult.Rejected ? .85f : .65f);
        }

        // ─────────────── Préparation ───────────────

        void Awake() => Initialize();

        void Initialize()
        {
            if (initialized) return;
            initialized = true;

            interaction = GetComponent<XRBaseInteractable>();
            pushButton = GetComponent<PlantPushButton>();
            game = FindGame();
            surfaces = FindSurfaces();

            savedLook = new MaterialPropertyBlock[surfaces.Length];
            tintedLook = new MaterialPropertyBlock[surfaces.Length];
            baseColors = new Color[surfaces.Length];
            baseEmissions = new Color[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++)
            {
                savedLook[i] = new MaterialPropertyBlock();
                tintedLook[i] = new MaterialPropertyBlock();
            }

            viewer = Camera.main;
            inkColor = new MaterialPropertyBlock();
            if (ink == null) ink = LoadInk();
            if (ink == null)
            {
                Debug.LogError("Retour visuel : matériau introuvable.", this);
                enabled = false;
                return;
            }

            badge = new GameObject("Feedback_" + name).transform;
            ring = CreateLine("ContextRing", true);
            mark = CreateLine("ResultSymbol", false);
            secondMark = CreateLine("ResultSymbolSecond", false);
            Hide();
        }

        RepairGameController FindGame()
        {
            var input = GetComponent<RepairInputButton>();
            if (input != null) return input.game;
            var valve = GetComponent<RepairValve>();
            if (valve != null) return valve.game;
            var lever = GetComponent<PlantLever>();
            if (lever != null && lever.game != null) return lever.game.repairs;
            return GetComponentInParent<RepairGameController>();
        }

        // La pièce qui bouge (capuchon, roue, manche...) est celle qu'on teinte.
        Renderer[] FindSurfaces()
        {
            Transform visual = transform;
            var push = GetComponent<PlantPushButton>();
            var input = GetComponent<RepairInputButton>();
            var aux = GetComponent<RepairAuxButton>();
            var valve = GetComponent<RepairValve>();
            var lever = GetComponent<PlantLever>();
            var slider = GetComponent<RepairFlowSlider>();
            if (push != null && push.cap != null) visual = push.cap;
            else if (input != null && input.cap != null) visual = input.cap;
            else if (aux != null && aux.cap != null) visual = aux.cap;
            else if (valve != null && valve.wheel != null) visual = valve.wheel;
            else if (lever != null && lever.handle != null) visual = lever.handle;
            else if (slider != null && slider.grip != null) visual = slider.grip;

            // On évite les textes, les lumières (voyants, LED) et les matériaux transparents.
            var list = new List<Renderer>();
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                var material = r.sharedMaterial;
                if (r.sharedMaterials.Length != 1 || material == null) continue;
                if (material.renderQueue >= 3000 || material.shader.name.Contains("TextMeshPro")) continue;
                if (r.name.Contains("Lamp") || r.name.Contains("Voyant") || r.name.Contains("LED")) continue;
                list.Add(r);
            }
            return list.ToArray();
        }

        static Material LoadInk()
        {
            var material = Resources.Load<Material>("NuclearShiftFeedback/VisualFeedbackInk");
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            return new Material(shader) { name = "SharedInteractionFeedback", enableInstancing = true };
        }

        LineRenderer CreateLine(string lineName, bool loop)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(badge, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ink;
            line.useWorldSpace = false;
            line.loop = loop;
            line.widthMultiplier = .0022f;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return line;
        }

        void OnEnable()
        {
            Initialize();
            if (interaction == null) return;
            interaction.hoverEntered.AddListener(OnHoverEntered);
            interaction.hoverExited.AddListener(OnHoverExited);
            interaction.selectEntered.AddListener(OnSelectEntered);
            interaction.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (interaction != null)
            {
                interaction.hoverEntered.RemoveListener(OnHoverEntered);
                interaction.hoverExited.RemoveListener(OnHoverExited);
                interaction.selectEntered.RemoveListener(OnSelectEntered);
                interaction.selectExited.RemoveListener(OnSelectExited);
            }
            hovered = held = desktopHovered = desktopHeld = false;
            resultUntil = 0;
            Hide();
        }

        void OnHoverEntered(HoverEnterEventArgs args) => hovered = true;
        void OnHoverExited(HoverExitEventArgs args) => hovered = interaction != null && interaction.isHovered;
        void OnSelectEntered(SelectEnterEventArgs args) => held = true;

        void OnSelectExited(SelectExitEventArgs args)
        {
            held = interaction != null && interaction.isSelected;
            releaseAt = Time.unscaledTime + .16f;
        }

        // ─────────────── Affichage ───────────────

        // La commande sert-elle à quelque chose maintenant ? (sinon le cercle est gris)
        bool IsUseful()
        {
            if (game == null) return true;
            var round = game.Round;
            if (pushButton != null) return round.Phase == RepairPhase.Ready || round.Phase == RepairPhase.Complete || round.Training;
            return round.Playable;
        }

        void LateUpdate()
        {
            if (badge == null) return;

            bool showingResult = IsShowingResult;
            bool selected = held || desktopHeld;
            bool pointed = hovered || desktopHovered;

            // Rien à montrer : ni visé, ni tenu, ni résultat récent.
            if (!showingResult && !pointed && !selected && Time.unscaledTime >= releaseAt)
            {
                Hide();
                return;
            }

            if (viewer == null) viewer = Camera.main;
            if (viewer == null)
            {
                Hide();
                return;
            }

            PlaceBadge();

            Color color;
            if (showingResult) color = result == PlantFeedbackResult.Accepted ? AcceptedColor : result == PlantFeedbackResult.Rejected ? RejectedColor : NeutralColor;
            else if (selected) color = HeldColor;
            else if (IsUseful()) color = AvailableColor;
            else color = UnavailableColor;

            Tint(color);
            Progress = 0;
            DrawRing(color, selected);
            DrawSymbol(color, showingResult, selected);
        }

        // Le cercle flotte juste au-dessus de la commande, face au joueur.
        void PlaceBadge()
        {
            var bounds = ControlBounds();
            Vector3 above = bounds.center + Vector3.up * (bounds.extents.y + .035f);
            badge.position = above + (viewer.transform.position - above).normalized * .018f;
            badge.rotation = viewer.transform.rotation;

            float size = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * .22f, .018f, .034f);
            float bounce = IsShowingResult ? 1 + Mathf.Clamp01((resultUntil - Time.unscaledTime - .4f) * 4) * .12f : 1;
            radius = size * bounce;
        }

        void DrawRing(Color color, bool selected)
        {
            for (int i = 0; i <= CirclePoints; i++)
            {
                float angle = (90 - 360f * i / CirclePoints) * Mathf.Deg2Rad;
                circle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            }
            ring.loop = true;
            ring.positionCount = circle.Length;
            ring.SetPositions(circle);
            ring.enabled = true;
            ring.widthMultiplier = selected ? .003f : .002f;
            SetLineColor(ring, color);
        }

        void DrawSymbol(Color color, bool showingResult, bool selected)
        {
            mark.enabled = false;
            secondMark.enabled = false;

            if (showingResult && result == PlantFeedbackResult.Accepted)
            {
                // ✓
                SetLine(mark, color, new Vector3(-.5f, 0), new Vector3(-.12f, -.38f), new Vector3(.58f, .45f));
            }
            else if (showingResult && result == PlantFeedbackResult.Rejected)
            {
                // ✗
                SetLine(mark, color, new Vector3(-.4f, -.4f), new Vector3(.4f, .4f));
                SetLine(secondMark, color, new Vector3(-.4f, .4f), new Vector3(.4f, -.4f));
            }
            else if (showingResult)
            {
                // —
                SetLine(mark, color, new Vector3(-.45f, 0), new Vector3(.45f, 0));
            }
            else if (selected)
            {
                // | : la commande est tenue
                SetLine(mark, color, new Vector3(0, -.35f), new Vector3(0, .35f));
            }
        }

        void SetLine(LineRenderer line, Color color, params Vector3[] points)
        {
            line.positionCount = points.Length;
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i] * radius);
            line.widthMultiplier = .0028f;
            line.enabled = true;
            SetLineColor(line, color);
        }

        void SetLineColor(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
            inkColor.SetColor(BaseColorId, color);
            line.SetPropertyBlock(inkColor);
        }

        // Teinte légèrement la commande dans la couleur du cercle (sans toucher au matériau partagé).
        void Tint(Color color)
        {
            if (!tinted)
            {
                for (int i = 0; i < surfaces.Length; i++)
                {
                    if (surfaces[i] == null) continue;
                    surfaces[i].GetPropertyBlock(savedLook[i]);
                    surfaces[i].GetPropertyBlock(tintedLook[i]);
                    var material = surfaces[i].sharedMaterial;
                    baseColors[i] = ReadColor(savedLook[i], material, BaseColorId, Color.gray);
                    baseEmissions[i] = ReadColor(savedLook[i], material, EmissionId, Color.black);
                }
                tinted = true;
            }

            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] == null) continue;
                tintedLook[i].SetColor(BaseColorId, Color.Lerp(baseColors[i], color, .22f));
                tintedLook[i].SetColor(EmissionId, baseEmissions[i] + color * .25f);
                surfaces[i].SetPropertyBlock(tintedLook[i]);
            }
        }

        static Color ReadColor(MaterialPropertyBlock block, Material material, int id, Color fallback)
        {
            if (block.HasColor(id)) return block.GetColor(id);
            if (material != null && material.HasProperty(id)) return material.GetColor(id);
            return fallback;
        }

        void RestoreTint()
        {
            if (!tinted) return;
            for (int i = 0; i < surfaces.Length; i++)
                if (surfaces[i] != null) surfaces[i].SetPropertyBlock(savedLook[i]);
            tinted = false;
        }

        Bounds ControlBounds()
        {
            if (interaction != null && interaction.colliders.Count > 0 && interaction.colliders[0] != null)
            {
                var bounds = interaction.colliders[0].bounds;
                foreach (var c in interaction.colliders)
                    if (c != null) bounds.Encapsulate(c.bounds);
                return bounds;
            }
            if (surfaces.Length > 0 && surfaces[0] != null)
            {
                var bounds = surfaces[0].bounds;
                foreach (var r in surfaces)
                    if (r != null) bounds.Encapsulate(r.bounds);
                return bounds;
            }
            return new Bounds(transform.position, Vector3.one * .04f);
        }

        void Hide()
        {
            RestoreTint();
            if (ring != null) ring.enabled = false;
            if (mark != null) mark.enabled = false;
            if (secondMark != null) secondMark.enabled = false;
        }

        void OnDestroy()
        {
            if (badge != null) Destroy(badge.gameObject);
        }
    }
}
