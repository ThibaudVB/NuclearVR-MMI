using UnityEngine;

namespace NuclearShift
{
    // Lecteur de la radio : plusieurs pistes, piste précédente / suivante, sourdine.
    // Le son passe par l'AudioSource Unity du même objet. Les boutons sont des XRSimpleInteractable
    // (+ XRPokeFilter) dont l'événement "Select Entered" appelle Previous / ToggleMute / Next.
    [RequireComponent(typeof(AudioSource))]
    public sealed class RadioPlayer : MonoBehaviour
    {
        [Tooltip("Pistes jouées dans l'ordre. À la fin de la dernière, on revient à la première.")]
        public AudioClip[] tracks;
        public int startTrack;
        public bool startMuted;

        [Header("Visuel (optionnel)")]
        public Transform previousButton;
        public Transform muteButton;
        public Transform nextButton;
        [Tooltip("Direction d'enfoncement des boutons, dans le repère local de la radio.")]
        public Vector3 pressDirection = Vector3.forward;
        public float buttonTravel = .005f;
        public Transform needle;
        [Tooltip("Positions locales (dans le parent de l'aiguille) pour la première et la dernière piste.")]
        public Vector3 needleFirst, needleLast;
        public Renderer led;

        AudioSource source;
        int index;
        bool muted, started;
        float lastPress = -10;
        Transform pressed; float releaseAt; Vector3 pressedRest;

        public int Track => index;
        public bool Muted => muted;
        public float Volume => source!=null?source.volume:GetComponent<AudioSource>().volume;
        public void SetVolume(float value)
        {
            if(float.IsNaN(value)||float.IsInfinity(value))return;
            if(source==null)source=GetComponent<AudioSource>();
            source.volume=Mathf.Clamp01(value);
        }

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            AttachButtonIcons(previousButton);
            AttachButtonIcons(muteButton);
            AttachButtonIcons(nextButton);
        }

        static void AttachButtonIcons(Transform button)
        {
            if (button == null || !button.TryGetComponent<PlantButtonStroke>(out var stroke) ||
                stroke.cap == null || stroke.cap == button)
                return;

            string iconPrefix = button.name + "_Icon";
            for (int i = button.childCount - 1; i >= 0; i--)
            {
                var child = button.GetChild(i);
                if (child.name.StartsWith(iconPrefix, System.StringComparison.Ordinal))
                    child.SetParent(stroke.cap, true);
            }
        }

        void Start()
        {
            muted = startMuted;
            source.mute = muted;
            Play(Mathf.Clamp(startTrack, 0, Count - 1));
        }

        int Count => tracks != null ? tracks.Length : 0;

        public void Next() { if (Accept(nextButton)) Play((index + 1) % Count); }
        public void Previous() { if (Accept(previousButton)) Play((index - 1 + Count) % Count); }
        public void ToggleMute()
        {
            if (!Accept(muteButton)) return;
            muted = !muted;
            source.mute = muted;
            Refresh();
        }

        // Pour la souris en mode PC (PlantDesktopPointer).
        public void PressButton(Transform hit)
        {
            if (hit == null) return;
            if (previousButton != null && hit.IsChildOf(previousButton)) Previous();
            else if (muteButton != null && hit.IsChildOf(muteButton)) ToggleMute();
            else if (nextButton != null && hit.IsChildOf(nextButton)) Next();
        }

        bool Accept(Transform button)
        {
            if (Count == 0 || Time.unscaledTime - lastPress < .3f) return false;
            lastPress = Time.unscaledTime;
            Animate(button);
            PlantVisualFeedback.Report(button!=null?button:transform,PlantFeedbackResult.Accepted);
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Radio,button!=null?button:transform,.8f);
            return true;
        }

        void Play(int track)
        {
            if (Count == 0) return;
            index = track;
            source.clip = tracks[index];
            source.time = 0;
            source.Play();
            started = true;
            Refresh();
        }

        void Refresh()
        {
            if (needle != null && Count > 0)
                needle.localPosition = Vector3.Lerp(needleFirst, needleLast, Count == 1 ? 0 : (float)index / (Count - 1));
            if (led != null) led.enabled = !muted;
        }

        void Animate(Transform button)
        {
            if (button == null) return;
            var stroke=button.GetComponent<PlantButtonStroke>();
            if(stroke!=null){stroke.Pulse();return;}
            Release();
            pressed = button;
            pressedRest = button.localPosition;
            Vector3 world = transform.TransformDirection(pressDirection.normalized) * buttonTravel;
            button.localPosition += button.parent != null ? button.parent.InverseTransformVector(world) : world;
            releaseAt = Time.unscaledTime + .15f;
        }

        void Release()
        {
            if (pressed != null) pressed.localPosition = pressedRest;
            pressed = null;
        }

        void Update()
        {
            if (pressed != null && Time.unscaledTime >= releaseAt) Release();
            // Fin de piste : on enchaîne sur la suivante (la sourdine ne coupe pas la lecture).
            if (started && Count > 0 && !source.isPlaying && Application.isFocused && !AudioListener.pause)
                Play((index + 1) % Count);
        }
    }
}
