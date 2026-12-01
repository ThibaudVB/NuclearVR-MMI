using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace NuclearShift
{
    /// <summary>
    /// JOUER À LA SOURIS (sans casque, dans la vue Game de Unity).
    /// - Clic sur un bouton, une flèche de la tablette, un fusible, la radio... : comme un appui.
    /// - Clic maintenu sur le levier, la vanne ou le curseur, puis glisser vers le haut / le bas.
    /// - Clic maintenu sur l'écran mobile : on le déplace.
    /// Le cercle d'aide (PlantVisualFeedback) suit aussi la souris.
    /// </summary>
    public sealed class PlantDesktopPointer : MonoBehaviour
    {
        public Camera playerCamera;

        // Combien de pixels de souris pour parcourir toute la course d'une commande.
        const float LeverPixels = 220, ValvePixels = 300, SliderPixels = 220;
        const float MaxReach = 12; // distance maximale du clic (m)

        RepairGameController game;
        PlantLever draggedLever;
        RepairValve turnedValve;
        RepairFlowSlider draggedSlider;
        Transform movedMonitor;
        Plane monitorPlane;
        Vector3 monitorOffset;
        float mouseStartY, valueAtStart;

        PlantVisualFeedback hoveredFeedback;
        PlantMenuControl hoveredMenuButton;

        void Start() => game = FindAnyObjectByType<RepairGameController>();

        void OnDisable()
        {
            if (hoveredFeedback != null) hoveredFeedback.SetDesktopInteraction(false, false);
            hoveredFeedback = null;
            if (hoveredMenuButton != null) hoveredMenuButton.SetDesktopHover(false);
            hoveredMenuButton = null;
        }

        void Update()
        {
            // Dans un vrai casque (hors éditeur), la souris ne sert pas.
            bool headsetBuild = XRSettings.isDeviceActive && !Application.isEditor;
            var mouse = Mouse.current;
            if (headsetBuild || playerCamera == null || mouse == null) return;

            Vector2 mousePosition = mouse.position.ReadValue();
            Ray ray = playerCamera.ScreenPointToRay(mousePosition);

            if (HandleMenu(mouse, ray)) return;

            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out var hit, MaxReach))
                Click(hit, mousePosition.y);

            if (mouse.leftButton.isPressed) Drag(ray, mousePosition.y);

            if (mouse.leftButton.wasReleasedThisFrame) StopDragging();

            UpdateHoverFeedback(mouse, ray);
        }

        // Le menu passe avant tout : s'il est ouvert, on ne touche pas au pupitre.
        bool HandleMenu(Mouse mouse, Ray ray)
        {
            var menuButton = PlantMenuControl.FromRay(ray);
            if (menuButton != hoveredMenuButton)
            {
                if (hoveredMenuButton != null) hoveredMenuButton.SetDesktopHover(false);
                hoveredMenuButton = menuButton;
            }
            if (hoveredMenuButton != null) hoveredMenuButton.SetDesktopHover(true);

            bool menuOpen = PlantMenuController.Current != null && PlantMenuController.Current.Visible;
            if (menuOpen)
            {
                StopDragging();
                if (hoveredFeedback != null) hoveredFeedback.SetDesktopInteraction(false, false);
                hoveredFeedback = null;
            }

            if (mouse.leftButton.wasPressedThisFrame && menuButton != null)
            {
                menuButton.Press();
                return true;
            }
            return menuOpen;
        }

        void Click(RaycastHit hit, float mouseY)
        {
            var target = hit.collider;

            // Emplacement de fusible avec un fusible « tenu » : on le pose.
            if (game != null && game.TryDesktopJournalSlot(target)) return;

            var monitor = target.GetComponentInParent<RepairMovableMonitor>();
            if (monitor != null)
            {
                movedMonitor = monitor.transform;
                monitorPlane = new Plane(-playerCamera.transform.forward, hit.point);
                monitorOffset = movedMonitor.position - hit.point;
            }

            target.GetComponentInParent<RepairNotebookTab>()?.Press();
            target.GetComponentInParent<PlantPushButton>()?.Press();
            target.GetComponentInParent<RepairInputButton>()?.Press();
            target.GetComponentInParent<RepairAuxButton>()?.Press();

            var radio = target.GetComponentInParent<RadioPlayer>();
            if (radio != null) radio.PressButton(target.transform);

            var fuse = target.GetComponentInParent<RepairFuse>();
            if (fuse != null) fuse.game.PickFuse(fuse.color);

            // Commandes qu'on fait glisser : on retient la valeur et la hauteur de la souris au départ.
            mouseStartY = mouseY;
            draggedSlider = target.GetComponentInParent<RepairFlowSlider>();
            if (draggedSlider != null) valueAtStart = draggedSlider.Value;
            turnedValve = target.GetComponentInParent<RepairValve>();
            if (turnedValve != null) valueAtStart = turnedValve.Value;
            draggedLever = target.GetComponentInParent<PlantLever>();
            if (draggedLever != null) valueAtStart = draggedLever.Value;
        }

        void Drag(Ray ray, float mouseY)
        {
            float moved = mouseY - mouseStartY;

            if (movedMonitor != null && monitorPlane.Raycast(ray, out float distance))
                movedMonitor.position = ray.GetPoint(distance) + monitorOffset;
            if (draggedLever != null) draggedLever.SetValue(valueAtStart + moved / LeverPixels);
            if (turnedValve != null) turnedValve.SetValue(valueAtStart + moved / ValvePixels);
            if (draggedSlider != null) draggedSlider.SetValue(valueAtStart + moved / SliderPixels);
        }

        void StopDragging()
        {
            draggedLever = null;
            turnedValve = null;
            draggedSlider = null;
            movedMonitor = null;
        }

        // Cercle d'aide sur la commande visée (ou tenue) par la souris.
        void UpdateHoverFeedback(Mouse mouse, Ray ray)
        {
            Transform target = null;
            if (mouse.leftButton.isPressed)
            {
                if (draggedLever != null) target = draggedLever.transform;
                else if (turnedValve != null) target = turnedValve.transform;
                else if (draggedSlider != null) target = draggedSlider.transform;
                else if (movedMonitor != null) target = movedMonitor;
            }
            if (target == null && Physics.Raycast(ray, out var hit, MaxReach)) target = hit.collider.transform;

            var next = PlantVisualFeedback.Resolve(target);
            if (hoveredFeedback != next && hoveredFeedback != null) hoveredFeedback.SetDesktopInteraction(false, false);
            hoveredFeedback = next;
            if (hoveredFeedback != null) hoveredFeedback.SetDesktopInteraction(true, mouse.leftButton.isPressed);
        }
    }
}
