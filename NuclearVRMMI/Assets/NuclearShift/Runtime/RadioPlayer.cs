using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// LA RADIO DU POSTE : plusieurs musiques, piste précédente / suivante, sourdine, volume.
    /// Les trois boutons (XRSimpleInteractable) appellent Previous / ToggleMute / Next
    /// via leur événement « Select Entered » réglé dans la scène.
    /// À la fin d'une piste, on passe à la suivante (et après la dernière, on revient à la première).
    /// </summary>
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
        [Tooltip("Aiguille du cadran : sa position montre la piste en cours.")]
        public Transform needle;
        [Tooltip("Positions locales (dans le parent de l'aiguille) pour la première et la dernière piste.")]
        public Vector3 needleFirst, needleLast;
        [Tooltip("Voyant allumé quand le son n'est pas coupé.")]
        public Renderer led;

        [Header("Entre deux pistes")]
        [Tooltip("Silence (s) entre la fin d'une piste et le début de la suivante.")]
        public float gapBetweenTracks = 20;

        AudioSource source;
        int index;
        bool muted, started;
        float lastPress = -10;

        // Pas de radio dans le menu principal : elle attend en pause que le joueur soit à son poste.
        bool heldForMenu;
        bool gameStartedOnce;
        float nextTrackAt = -1; // moment où la piste suivante démarre (-1 = pas d'attente en cours)

        // Le bouton stop clignote doucement tant que la musique joue : le joueur voit qu'il peut couper la radio.
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        Renderer[] stopParts;
        Color[] stopColors;
        MaterialPropertyBlock block;
        bool stopLit;

        // Bouton sans PlantButtonStroke : on l'enfonce nous-mêmes un court instant.
        Transform pressedButton;
        Vector3 pressedButtonRest;
        float releaseAt;

        int Count => tracks != null ? tracks.Length : 0;

        public float Volume => source != null ? source.volume : GetComponent<AudioSource>().volume;

        public void SetVolume(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            if (source == null) source = GetComponent<AudioSource>();
            source.volume = Mathf.Clamp01(value);
        }

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            MoveIconsOntoCap(previousButton);
            MoveIconsOntoCap(muteButton);
            MoveIconsOntoCap(nextButton);
            FindStopParts();
        }

        // On retient les pièces du bouton stop et leur couleur d'origine.
        void FindStopParts()
        {
            block = new MaterialPropertyBlock();
            stopParts = muteButton != null ? muteButton.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            stopColors = new Color[stopParts.Length];
            for (int i = 0; i < stopParts.Length; i++)
            {
                var material = stopParts[i].sharedMaterial;
                bool hasColor = material != null && material.HasProperty(BaseColorId);
                stopColors[i] = hasColor ? material.GetColor(BaseColorId) : Color.white;
            }
        }

        void BlinkStopButton()
        {
            bool playing = source.isPlaying && !muted;
            if (!playing && !stopLit) return; // déjà éteint : rien à faire

            // De la couleur normale jusqu'à 30 % vers le blanc, une fois toutes les 2 secondes environ
            // (vers le blanc plutôt que « plus clair » : ça se voit aussi sur un bouton noir).
            float glow = playing ? (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3)) * .3f : 0;
            for (int i = 0; i < stopParts.Length; i++)
            {
                if (stopParts[i] == null) continue;
                stopParts[i].GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(stopColors[i], Color.white, glow));
                stopParts[i].SetPropertyBlock(block);
            }
            stopLit = playing;
        }

        // Les petits pictos (▶, ◀...) doivent descendre avec le capuchon du bouton.
        static void MoveIconsOntoCap(Transform button)
        {
            if (button == null) return;
            if (!button.TryGetComponent<PlantButtonStroke>(out var stroke)) return;
            if (stroke.cap == null || stroke.cap == button) return;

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
            if (InMainMenu()) Hold(true);
        }

        /// <summary>
        /// Vrai quand le joueur est dans le menu principal : au lancement du jeu (avant la première partie),
        /// ou quand il rouvre le menu hors partie. Le menu de pause, lui, n'arrête pas la radio.
        /// </summary>
        bool InMainMenu()
        {
            var menu = PlantMenuController.Current;
            if (menu == null || menu.game == null) return false;
            if (menu.game.Round.Running)
            {
                gameStartedOnce = true;
                return false;
            }
            return !gameStartedOnce || menu.Visible;
        }

        // Met la radio en pause (sans perdre l'endroit de la musique) ou la relance.
        void Hold(bool hold)
        {
            heldForMenu = hold;
            if (hold) source.Pause();
            else source.UnPause();
        }

        public void Next()
        {
            if (Accept(nextButton)) Play((index + 1) % Count);
        }

        public void Previous()
        {
            if (Accept(previousButton)) Play((index - 1 + Count) % Count);
        }

        public void ToggleMute()
        {
            if (!Accept(muteButton)) return;
            muted = !muted;
            source.mute = muted;
            Refresh();
        }

        /// <summary>Clic souris (PlantDesktopPointer) : on cherche quel bouton a été touché.</summary>
        public void PressButton(Transform hit)
        {
            if (hit == null) return;
            if (previousButton != null && hit.IsChildOf(previousButton)) Previous();
            else if (muteButton != null && hit.IsChildOf(muteButton)) ToggleMute();
            else if (nextButton != null && hit.IsChildOf(nextButton)) Next();
        }

        // Un appui toutes les 0,3 s au maximum. Joue le clic et l'animation du bouton.
        bool Accept(Transform button)
        {
            if (Count == 0) return false;
            if (Time.unscaledTime - lastPress < .3f) return false;
            lastPress = Time.unscaledTime;

            AnimateButton(button);
            var where = button != null ? button : transform;
            PlantVisualFeedback.Report(where, PlantFeedbackResult.Accepted);
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Radio, where, .8f);
            return true;
        }

        void Play(int track)
        {
            if (Count == 0) return;
            index = track;
            nextTrackAt = -1; // piste choisie à la main pendant le silence : elle démarre tout de suite
            source.clip = tracks[index];
            source.time = 0;
            source.Play();
            if (heldForMenu) source.Pause(); // dans le menu principal : prête, mais silencieuse
            started = true;
            Refresh();
        }

        // Aiguille du cadran + voyant.
        void Refresh()
        {
            if (needle != null && Count > 0)
            {
                float progress = Count == 1 ? 0 : (float)index / (Count - 1);
                needle.localPosition = Vector3.Lerp(needleFirst, needleLast, progress);
            }
            if (led != null) led.enabled = !muted;
        }

        void AnimateButton(Transform button)
        {
            if (button == null) return;

            var stroke = button.GetComponent<PlantButtonStroke>();
            if (stroke != null)
            {
                stroke.Pulse();
                return;
            }

            ReleaseButton();
            pressedButton = button;
            pressedButtonRest = button.localPosition;
            Vector3 push = transform.TransformDirection(pressDirection.normalized) * buttonTravel;
            button.localPosition += button.parent != null ? button.parent.InverseTransformVector(push) : push;
            releaseAt = Time.unscaledTime + .15f;
        }

        void ReleaseButton()
        {
            if (pressedButton != null) pressedButton.localPosition = pressedButtonRest;
            pressedButton = null;
        }

        void Update()
        {
            if (pressedButton != null && Time.unscaledTime >= releaseAt) ReleaseButton();

            bool inMenu = InMainMenu();
            if (inMenu != heldForMenu) Hold(inMenu);

            BlinkStopButton();
            if (heldForMenu) return; // en pause : pas de piste suivante

            // Fin de piste : 20 s de silence, puis la piste suivante (la sourdine ne coupe pas la lecture).
            bool trackEnded = started && Count > 0 && !source.isPlaying;
            if (!trackEnded || !Application.isFocused || AudioListener.pause) return;
            if (nextTrackAt < 0) nextTrackAt = Time.unscaledTime + gapBetweenTracks;
            else if (Time.unscaledTime >= nextTrackAt) Play((index + 1) % Count);
        }
    }
}
