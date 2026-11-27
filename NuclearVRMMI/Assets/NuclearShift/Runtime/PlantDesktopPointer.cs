using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace NuclearShift
{
    public sealed class PlantDesktopPointer : MonoBehaviour
    {
        public Camera playerCamera;
        PlantLever dragging;
        RepairValve turning;
        RepairFlowSlider sliding;
        float initialY, initialValue; Transform movingMonitor; Plane monitorPlane; Vector3 monitorOffset;
        void Update()
        {
            // Keep the PC fallback usable in the Unity Game view even with Quest Link connected.
            if ((XRSettings.isDeviceActive && !Application.isEditor) || playerCamera == null || Mouse.current == null) return;
            var mouse = Mouse.current;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Ray ray = playerCamera.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 12))
                {
                    var monitor=hit.collider.GetComponentInParent<RepairMovableMonitor>();if(monitor!=null){movingMonitor=monitor.transform;monitorPlane=new Plane(-playerCamera.transform.forward,hit.point);monitorOffset=movingMonitor.position-hit.point;}
                    var tab=hit.collider.GetComponentInParent<RepairNotebookTab>();if(tab!=null)tab.Press();
                    var button = hit.collider.GetComponentInParent<PlantPushButton>();
                    if (button != null) button.Press();
                    var input = hit.collider.GetComponentInParent<RepairInputButton>();
                    if(input!=null)input.Press();
                    var auxiliary=hit.collider.GetComponentInParent<RepairAuxButton>();if(auxiliary!=null)auxiliary.Press();
                    var radio=hit.collider.GetComponentInParent<RadioPlayer>();if(radio!=null)radio.PressButton(hit.collider.transform);
                    var phone=hit.collider.GetComponentInParent<RepairPhoneReceiver>();if(phone!=null)phone.systems.AnswerPhone();
                    sliding=hit.collider.GetComponentInParent<RepairFlowSlider>();if(sliding!=null){initialY=mouse.position.ReadValue().y;initialValue=sliding.Value;}
                    var fuse=hit.collider.GetComponentInParent<RepairFuse>();
                    if(fuse!=null)fuse.game.PickFuse(fuse.color);
                    turning=hit.collider.GetComponentInParent<RepairValve>();
                    if(turning!=null){initialY=mouse.position.ReadValue().y;initialValue=turning.Value;}
                    dragging = hit.collider.GetComponentInParent<PlantLever>();
                    if (dragging != null) { initialY = mouse.position.ReadValue().y; initialValue = dragging.Value; }
                }
            }
            if(movingMonitor!=null&&mouse.leftButton.isPressed){var ray=playerCamera.ScreenPointToRay(mouse.position.ReadValue());if(monitorPlane.Raycast(ray,out float distance))movingMonitor.position=ray.GetPoint(distance)+monitorOffset;}
            if (dragging != null && mouse.leftButton.isPressed)
                dragging.SetValue(initialValue + (mouse.position.ReadValue().y - initialY) / 220f);
            if(turning!=null&&mouse.leftButton.isPressed)turning.SetValue(initialValue+(mouse.position.ReadValue().y-initialY)/300f);
            if(sliding!=null&&mouse.leftButton.isPressed)sliding.SetValue(initialValue+(mouse.position.ReadValue().y-initialY)/220f);
            if (mouse.leftButton.wasReleasedThisFrame) {dragging = null;turning=null;sliding=null;movingMonitor=null;}
        }
    }
}


