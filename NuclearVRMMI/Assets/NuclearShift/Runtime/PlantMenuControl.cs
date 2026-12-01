using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace NuclearShift
{
    /// <summary>
    /// UN BOUTON DU MENU (Jouer, Paramètres, +, -...).
    /// Il marche avec le doigt, le rayon des manettes ou la souris.
    /// Quand on appuie, il demande au menu (PlantMenuController) d'exécuter sa commande.
    /// Les boutons + et - se répètent si on garde le doigt appuyé.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class PlantMenuControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public PlantMenuController menu;
        [Tooltip("Ce que fait le bouton.")]
        public PlantMenuCommand command;
        [Tooltip("Pour + et - : quel réglage change.")]
        public PlantOption option;
        [Tooltip("Fond du bouton (s'éclaircit au survol).")]
        public Image face;
        public TMP_Text label;

        XRSimpleInteractable interaction;
        PlantButtonStroke stroke;
        Color restColor;
        bool mouseOver;      // survol à la souris (PlantDesktopPointer)
        bool pointerOver;    // survol par le rayon de l'UI
        bool pointerHeld;    // appui maintenu par le rayon de l'UI
        IXRInteractor pointerHand;
        float nextPress, nextRepeat;

        bool Repeats => command == PlantMenuCommand.Increase || command == PlantMenuCommand.Decrease;

        void Awake()
        {
            interaction = GetComponent<XRSimpleInteractable>();
            stroke = GetComponent<PlantButtonStroke>();
            if (face != null) restColor = face.color;
        }

        void OnEnable()
        {
            interaction.selectEntered.AddListener(OnSelect);
            interaction.selectExited.AddListener(OnRelease);
        }

        void OnDisable()
        {
            interaction.selectEntered.RemoveListener(OnSelect);
            interaction.selectExited.RemoveListener(OnRelease);
            mouseOver = false;
            pointerOver = false;
            pointerHeld = false;
            pointerHand = null;
            if (face != null) face.color = restColor;
        }

        // --- Rayon de l'interface (EventSystem) ---
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            pointerHeld = true;
            pointerHand = (data as TrackedDeviceEventData)?.interactor as IXRInteractor;
            Press(pointerHand);
            nextRepeat = Time.unscaledTime + .45f;
        }

        public void OnPointerUp(PointerEventData data)
        {
            pointerHeld = false;
            pointerHand = null;
            menu.settings.SaveNow();
        }

        public void OnPointerEnter(PointerEventData data) => pointerOver = true;

        public void OnPointerExit(PointerEventData data)
        {
            pointerOver = false;
            pointerHeld = false;
            pointerHand = null;
            menu.settings.SaveNow();
        }

        // --- Doigt / manette (kit XR) ---
        void OnSelect(SelectEnterEventArgs args)
        {
            Press(args.interactorObject);
            nextRepeat = Time.unscaledTime + .45f;
        }

        void OnRelease(SelectExitEventArgs args) => menu.settings.SaveNow();

        // --- Souris ---
        public bool Press() => Press(null);

        public void SetDesktopHover(bool hovered) => mouseOver = hovered;

        bool Press(IXRInteractor hand)
        {
            if (command == PlantMenuCommand.None || menu == null) return false;
            if (Time.unscaledTime < nextPress) return false; // anti double-clic
            nextPress = Time.unscaledTime + .11f;
            menu.Enqueue(this, hand);
            return true;
        }

        /// <summary>Appelé par le menu quand la commande a marché : bouton qui descend, clic, vibration.</summary>
        public void Feedback(IXRInteractor hand)
        {
            if (stroke != null) stroke.Pulse();
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Click, transform, .55f);
            if (hand != null) PlantMechanicalHaptics.Pulse(hand, .18f, .015f);
        }

        void Update()
        {
            if (command == PlantMenuCommand.None) return;
            bool held = interaction.isSelected || pointerHeld;
            bool hovered = interaction.isHovered || mouseOver || pointerOver;

            if (face != null)
            {
                if (held) face.color = Color.Lerp(restColor, Color.white, .22f);
                else if (hovered) face.color = Color.Lerp(restColor, Color.white, .12f);
                else face.color = restColor;
            }

            if (pointerHeld && stroke != null) stroke.Pulse();

            // + et - : on répète toutes les 0,12 s tant que c'est appuyé.
            if (Repeats && held && Time.unscaledTime >= nextRepeat)
            {
                nextRepeat = Time.unscaledTime + .12f;
                IXRInteractor hand = null;
                if (pointerHeld) hand = pointerHand;
                else if (interaction.interactorsSelecting.Count > 0) hand = interaction.interactorsSelecting[0];
                Press(hand);
            }
        }

        /// <summary>Le bouton de menu visé par ce rayon (ou null).</summary>
        public static PlantMenuControl FromRay(Ray ray)
        {
            if (!Physics.Raycast(ray, out var hit, 12, ~0, QueryTriggerInteraction.Collide)) return null;
            return hit.collider.GetComponentInParent<PlantMenuControl>();
        }
    }
}
