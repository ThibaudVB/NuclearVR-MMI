using System.Collections.Generic;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// LES PETITS SONS D'INTERACTION (clic, cran, fusible, page de tablette, début de partie...).
    /// N'importe quel script appelle PlantFeedbackAudio.Play(Cue.Click, transform) : le son part
    /// de l'endroit de l'objet. Les sons sont dans Resources/NuclearShiftFeedback (un fichier par Cue).
    /// L'objet qui joue les sons se crée tout seul la première fois.
    /// Les alarmes, l'ambiance et la radio ont leurs propres scripts.
    /// </summary>
    public sealed class PlantFeedbackAudio : MonoBehaviour
    {
        public enum Cue { Click, Switch, Detent, Insert, Page, Confirm, Reject, Radio, Pickup, Return, Start, Complete, Fault, Failure }

        [Range(0, 1)] public float volume = .65f;

        const int Voices = 8; // jusqu'à 8 sons en même temps
        static PlantFeedbackAudio instance;

        readonly Dictionary<Cue, AudioClip> clips = new Dictionary<Cue, AudioClip>();
        readonly Dictionary<(Transform, Cue), float> lastPlayed = new Dictionary<(Transform, Cue), float>();
        AudioSource[] voices;
        int nextVoice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            LoadClips();
            CreateVoices();
        }

        void LoadClips()
        {
            foreach (Cue cue in System.Enum.GetValues(typeof(Cue)))
            {
                var clip = Resources.Load<AudioClip>("NuclearShiftFeedback/" + cue);
                if (clip != null) clips[cue] = clip;
                else Debug.LogWarning("Son d'interaction manquant : " + cue, this);
            }
        }

        void CreateVoices()
        {
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("InteractionVoice_" + i);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1; // son placé dans l'espace
                source.dopplerLevel = 0;
                source.minDistance = .5f;
                source.maxDistance = 7;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.reverbZoneMix = .15f;
                source.priority = 160;
                voices[i] = source;
            }
        }

        static PlantFeedbackAudio Get()
        {
            if (instance == null) new GameObject("InteractionAudio").AddComponent<PlantFeedbackAudio>();
            return instance;
        }

        /// <summary>Joue un son d'interaction à l'endroit de <paramref name="at"/>.</summary>
        public static void Play(Cue cue, Transform at, float gain = 1)
        {
            if (!Application.isPlaying || at == null) return;
            var audio = Get();

            // Le même son sur le même objet pas plus d'une fois toutes les 75 ms
            // (plusieurs doigts ou collisions ne doivent pas empiler 3 clics).
            var key = (at, cue);
            if (audio.lastPlayed.TryGetValue(key, out float last) && Time.unscaledTime - last < .075f) return;
            if (audio.lastPlayed.Count > 512) audio.lastPlayed.Clear();
            audio.lastPlayed[key] = Time.unscaledTime;

            if (!audio.clips.TryGetValue(cue, out var clip)) return;
            // Les sons « d'annonce » s'entendent partout de la même façon (pas placés dans l'espace).
            bool announcement = cue == Cue.Start || cue == Cue.Complete || cue == Cue.Fault || cue == Cue.Failure;
            audio.Emit(clip, at.position, gain, announcement);
        }

        /// <summary>Joue un son particulier (par exemple le clic propre à un bouton).</summary>
        public static void Custom(AudioClip clip, Transform at, float gain)
        {
            if (Application.isPlaying && clip != null && at != null) Get().Emit(clip, at.position, gain, false);
        }

        void Emit(AudioClip clip, Vector3 position, float gain, bool announcement)
        {
            if (!isActiveAndEnabled || volume <= 0) return;

            // On prend une voix libre ; si toutes jouent, on coupe la plus ancienne.
            AudioSource voice = null;
            for (int i = 0; i < Voices; i++)
            {
                var candidate = voices[(nextVoice + i) % Voices];
                if (!candidate.isPlaying)
                {
                    voice = candidate;
                    break;
                }
            }
            if (voice == null) voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;

            if (PlantPlayerSettings.Current != null) PlantPlayerSettings.Current.Route(voice);
            voice.Stop();
            voice.transform.position = position;
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(gain) * volume * (announcement ? .45f : .3f);
            voice.spatialBlend = announcement ? 0 : 1;
            // Une hauteur très légèrement différente à chaque fois : les clics répétés sonnent moins « robot ».
            voice.pitch = announcement ? 1 : 1 + ((nextVoice % 3) - 1) * .015f;
            voice.Play();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }

    /// <summary>
    /// Petit clic quand une commande sans crans bouge assez (5,5 % de sa course), au plus toutes les 90 ms.
    /// Utilisé par le levier, la vanne et le curseur quand ils n'ont pas de PlantMechanicalFeel.
    /// </summary>
    public struct PlantControlDetents
    {
        float travel, nextClick;

        public void Tick(Transform at, float before, float after)
        {
            if (float.IsNaN(before) || float.IsNaN(after) || float.IsInfinity(before) || float.IsInfinity(after)) return;
            float moved = Mathf.Abs(after - before);
            if (moved < .0001f) return;

            travel += moved;
            if (travel < .055f || Time.unscaledTime < nextClick) return;
            travel = 0;
            nextClick = Time.unscaledTime + .09f;
            PlantFeedbackAudio.Play(PlantFeedbackAudio.Cue.Detent, at, .65f);
        }
    }
}
