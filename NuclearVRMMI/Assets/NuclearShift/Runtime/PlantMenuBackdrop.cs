using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace NuclearShift
{
    /// <summary>
    /// MENU PRINCIPAL IMMERSIF (en VR comme sur PC).
    /// Quand le menu principal est ouvert (pas de partie en cours), le joueur n'est plus dans la salle :
    /// il est déplacé dans le décor, de point de vue en point de vue (au-dessus de la centrale, au pied
    /// des tours, près du réacteur, dans la salle), avec un fondu au noir à chaque changement de plan.
    /// Le menu flotte devant lui.
    /// Dès qu'il appuie sur JOUER (ou TUTORIEL), fondu au noir et retour à son poste dans la salle.
    ///
    /// Confort VR : pendant un plan, le joueur glisse très lentement en ligne droite, sans tourner ;
    /// les rotations se font seulement pendant le noir.
    /// Le menu de pause (Échap pendant une partie) reste, lui, dans la salle.
    /// S'installe tout seul au chargement de la scène.
    /// </summary>
    public sealed class PlantMenuBackdrop : MonoBehaviour
    {
        public PlantMenuController menu;
        [Tooltip("Durée de chaque plan (s).")]
        public float shotLength = 9f;
        [Tooltip("Durée des fondus au noir entre deux plans (s).")]
        public float fade = .6f;

        // Un plan = où sont les yeux au début et à la fin, et vers où on regarde (seulement à l'horizontale).
        struct Shot
        {
            public string title;
            public Vector3 from, to, lookAt;
        }

        // Le menu vit sur sa propre couche (30). Utile si une autre caméra doit l'ignorer.
        const int MenuLayer = 30;

        Shot[] shots;
        Transform rig;     // le XR Origin : c'est lui qu'on déplace (jamais la caméra suivie par le casque)
        Camera eyes;
        bool immersive, initialized;
        float clock;
        int index;
        Vector3 rigAtCut;  // position du rig au début du plan
        Vector3 homePosition;       // la place du joueur dans la salle
        Quaternion homeRotation;
        TextMeshPro caption;        // titre du plan, sous le menu
        Material fadeMaterial;
        float fadeOutAfterReturn;   // noir restant après le retour dans la salle
        readonly List<Behaviour> frozenMovement = new List<Behaviour>();
        readonly List<CharacterController> frozenBodies = new List<CharacterController>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var menu = FindAnyObjectByType<PlantMenuController>(FindObjectsInactive.Include);
            if (menu == null || menu.window == null || menu.GetComponent<PlantMenuBackdrop>() != null) return;
            menu.gameObject.AddComponent<PlantMenuBackdrop>().menu = menu;
        }

        void Start() => Initialize();

        bool Initialize()
        {
            if (initialized) return true;
            if (menu == null) menu = GetComponent<PlantMenuController>();
            if (menu == null || menu.window == null || menu.playerCamera == null || menu.xrRoot == null)
            {
                enabled = false;
                return false;
            }
            rig = menu.xrRoot;
            eyes = menu.playerCamera;
            BuildShots();
            BuildFade();
            BuildCaption();
            SeeThroughWindow();
            SetLayer(menu.window, MenuLayer);
            eyes.cullingMask |= 1 << MenuLayer;
            ConfigureMenuInteraction();
            initialized = true;
            return true;
        }

        // Préparer le décor et la fenêtre pendant qu'elle est encore cachée.
        public bool PrepareForMenu()
        {
            if (!Initialize() || (menu.game != null && menu.game.Round.Running)) return false;
            if (!immersive)
            {
                SetFade(1);
                Enter();
            }
            return true;
        }

        public void ReturnToGame()
        {
            if (immersive) Leave();
        }

        // Le kit XR filtre les couches physiques ET les graphiques UI avec le même masque.
        // La couche du menu doit donc être ajoutée aux rayons, même pour les clics EventSystem.
        void ConfigureMenuInteraction()
        {
            int menuMask = 1 << MenuLayer;
            // Inclure les manettes inactives : le suivi peut les activer après Start.
            foreach (var interactor in rig.GetComponentsInChildren<NearFarInteractor>(true))
            {
                if (interactor.farInteractionCaster is CurveInteractionCaster far)
                    far.raycastMask |= menuMask;
                if (interactor.nearInteractionCaster is SphereInteractionCaster near)
                    near.physicsLayerMask |= menuMask;
            }
            foreach (var poke in rig.GetComponentsInChildren<XRPokeInteractor>(true))
                poke.physicsLayerMask |= menuMask;
        }

        void BuildShots()
        {
            shots = new[]
            {
                new Shot { title = "CENTRALE NUCLÉAIRE", from = new Vector3(-62, 24, 0), to = new Vector3(-57, 23.5f, -2), lookAt = new Vector3(0, 8, 80) },
                new Shot { title = "TOURS DE REFROIDISSEMENT", from = new Vector3(-40, 2.8f, 90), to = new Vector3(-36, 3, 91), lookAt = new Vector3(20, 25, 130) },
                new Shot { title = "RÉACTEUR 2", from = new Vector3(22, 12, 4), to = new Vector3(25, 12.5f, 6), lookAt = new Vector3(61, 18, 52) },
                new Shot { title = "SALLE DE CONTRÔLE  ·  06:55", from = new Vector3(-.5f, 1.75f, -1f), to = new Vector3(.3f, 1.75f, -1f), lookAt = new Vector3(0, 1.2f, 4) },
            };
        }

        // Fondu au noir : un petit carré noir collé devant les yeux, dessiné par-dessus tout.
        void BuildFade()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "MenuFade";
            Destroy(quad.GetComponent<Collider>());
            quad.layer = MenuLayer;
            quad.transform.SetParent(eyes.transform, false);
            quad.transform.localPosition = new Vector3(0, 0, Mathf.Max(.06f, eyes.nearClipPlane * 2));
            quad.transform.localScale = Vector3.one * 2;
            var shader = Resources.Load<Shader>("NuclearShiftScreenFade");
            fadeMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "MenuFade" };
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = fadeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetFade(0);
        }

        void SetFade(float black)
        {
            fadeMaterial.SetColor("_BaseColor", new Color(0, 0, 0, Mathf.Clamp01(black)));
        }

        // Titre du plan, en petit sous la fenêtre du menu.
        void BuildCaption()
        {
            var label = new GameObject("MenuShotTitle");
            label.transform.SetParent(menu.window, false);
            float s = Mathf.Max(1e-5f, menu.window.lossyScale.x);
            label.transform.localPosition = new Vector3(0, -(menu.window.rect.height * .5f) - .04f / s, 0);
            label.transform.localScale = Vector3.one * (.006f / s);
            caption = label.AddComponent<TextMeshPro>();
            if (menu.game != null && menu.game.clock != null) caption.font = menu.game.clock.font;
            caption.fontSize = 46;
            caption.characterSpacing = 6;
            caption.alignment = TextAlignmentOptions.Center;
            caption.rectTransform.sizeDelta = new Vector2(150, 10);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.color = new Color(.85f, .9f, .88f, .9f);
            caption.gameObject.SetActive(false);
        }

        // Le grand fond de la fenêtre devient translucide : on voit le décor à travers.
        // (Les boutons, eux, restent opaques et lisibles.)
        void SeeThroughWindow()
        {
            Vector2 windowSize = menu.window.rect.size;
            float windowArea = windowSize.x * windowSize.y;
            foreach (var image in menu.window.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                Vector2 size = image.rectTransform.rect.size;
                if (size.x * size.y < windowArea * .5f) continue; // seulement les grands fonds
                // On passe par le CanvasRenderer : la couleur de l'Image, elle, est remise par PlantMenuControl.
                image.canvasRenderer.SetAlpha(.45f);
            }
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        void LateUpdate()
        {
            if (!initialized) return;
            // Menu principal = menu ouvert ET pas de partie en cours (sinon c'est le menu de pause).
            bool gameRunning = menu.game != null && menu.game.Round.Running;
            bool wanted = menu.Visible && !gameRunning;

            if (wanted && !immersive) Enter();
            else if (!wanted && immersive) Leave();

            if (immersive) PlayShots();
            else if (fadeOutAfterReturn > 0)
            {
                fadeOutAfterReturn -= Time.unscaledDeltaTime;
                SetFade(fadeOutAfterReturn / fade);
            }
        }

        void Enter()
        {
            immersive = true;
            homePosition = rig.position;
            homeRotation = rig.rotation;
            FreezeMovement(true);
            caption.gameObject.SetActive(true);
            clock = 0;
            CutTo(index);
        }

        // Retour à la place du joueur dans la salle, dans le noir, puis on rallume.
        void Leave()
        {
            immersive = false;
            rig.SetPositionAndRotation(homePosition, homeRotation);
            FreezeMovement(false);
            caption.gameObject.SetActive(false);
            SetFade(1);
            fadeOutAfterReturn = fade;
        }

        void PlayShots()
        {
            clock += Time.unscaledDeltaTime;
            if (clock >= shotLength)
            {
                clock -= shotLength;
                index = (index + 1) % shots.Length;
                CutTo(index);
            }

            // Glissement lent et régulier pendant le plan ; la fenêtre du menu suit le joueur.
            var shot = shots[index];
            Vector3 drift = Vector3.Lerp(shot.from, shot.to, clock / shotLength) - shot.from;
            Vector3 before = rig.position;
            rig.position = rigAtCut + drift;
            menu.window.position += rig.position - before;

            // Noir au début et à la fin de chaque plan.
            float visible = Mathf.Clamp01(Mathf.Min(clock, shotLength - clock) / Mathf.Max(.01f, fade));
            SetFade(1 - visible);
        }

        // Changement de plan (pendant le noir) : on tourne puis on déplace le joueur pour que
        // ses yeux soient au point de départ du plan, tournés vers ce qu'il faut regarder.
        void CutTo(int shotIndex)
        {
            var shot = shots[shotIndex];

            Vector3 wantedDirection = Flat(shot.lookAt - shot.from);
            Vector3 currentDirection = Flat(eyes.transform.forward);
            float turn = Vector3.SignedAngle(currentDirection, wantedDirection, Vector3.up);
            rig.RotateAround(eyes.transform.position, Vector3.up, turn);
            rig.position += shot.from - eyes.transform.position;
            rigAtCut = rig.position;

            // Le menu se replace devant les yeux : à 60 cm, un peu plus bas.
            menu.PlaceInFrontOfPlayer();
            caption.text = shot.title;
        }

        static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0;
            return direction.sqrMagnitude < .0001f ? Vector3.forward : direction.normalized;
        }

        // Pendant le menu, le joueur ne doit pas tomber ni marcher (il flotte parfois à 50 m de haut).
        void FreezeMovement(bool freeze)
        {
            if (!freeze)
            {
                foreach (var body in frozenBodies) if (body != null) body.enabled = true;
                foreach (var mover in frozenMovement) if (mover != null) mover.enabled = true;
                frozenBodies.Clear();
                frozenMovement.Clear();
                return;
            }

            foreach (var behaviour in rig.GetComponentsInChildren<Behaviour>())
            {
                string type = behaviour.GetType().Name;
                bool moves = type.Contains("Move") || type.Contains("Turn") || type.Contains("Teleport")
                    || type.Contains("Locomot") || type.Contains("Climb") || type.Contains("Gravity") || type.Contains("Jump");
                if (!behaviour.enabled || !moves) continue;
                behaviour.enabled = false;
                frozenMovement.Add(behaviour);
            }
            foreach (var body in rig.GetComponentsInChildren<CharacterController>())
            {
                if (!body.enabled) continue;
                body.enabled = false;
                frozenBodies.Add(body);
            }
        }

        void OnDestroy()
        {
            if (fadeMaterial != null) Destroy(fadeMaterial);
        }
    }
}
