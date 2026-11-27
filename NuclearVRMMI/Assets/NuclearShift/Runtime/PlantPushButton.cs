using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    public sealed class PlantPushButton : XRBaseInteractable
    {
        public PlantGameController game;
        public PlantAction action;
        public Transform cap;
        public AudioClip clickSound;
        public float travel=.018f;
        Vector3 rest;
        float releaseAt, lastPress = -10;
        void Start() { if (cap != null) rest = cap.localPosition; }
        protected override void OnSelectEntered(SelectEnterEventArgs args) { base.OnSelectEntered(args); Press(); }
        public void Press()
        {
            if (Time.unscaledTime - lastPress < .3f || game == null) return;
            lastPress = Time.unscaledTime;
            bool accepted = game.Execute(action);
            releaseAt = Time.unscaledTime + .18f;
            if (cap != null) cap.localPosition = rest - Vector3.up * travel;
            if (accepted && clickSound != null) AudioSource.PlayClipAtPoint(clickSound, transform.position, .4f);
        }
        void Update()
        {
            bool latched = action == PlantAction.Scram && game != null && game.Simulation.Scrammed;
            if (cap != null && Time.unscaledTime >= releaseAt && !isSelected)
                cap.localPosition = rest - (latched ? Vector3.up * travel : Vector3.zero);
        }
    }
}
