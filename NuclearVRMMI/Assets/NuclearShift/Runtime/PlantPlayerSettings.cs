using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace NuclearShift
{
    // Les réglages du menu PARAMÈTRES.
    public enum PlantOption { Master, Radio, Machines, Alerts, Effects, Haptics }

    /// <summary>Les valeurs des réglages (0 à 1), enregistrées sur l'appareil au format JSON.</summary>
    [Serializable]
    public sealed class PlantOptionValues
    {
        public int version = 1;
        public float master = 1, radio = .9f, machines = 1, alerts = 1, effects = 1, haptics = 1;

        /// <summary>Relit les réglages sauvegardés. Si le texte est abîmé ou trop récent : réglages par défaut.</summary>
        public static PlantOptionValues Decode(string json)
        {
            var values = new PlantOptionValues();
            if (!string.IsNullOrWhiteSpace(json))
            {
                try { JsonUtility.FromJsonOverwrite(json, values); }
                catch (ArgumentException) { values = new PlantOptionValues(); }
            }
            if (values.version > 1) values = new PlantOptionValues();
            values.Sanitize();
            return values;
        }

        // Toute valeur bizarre (pas un nombre, hors de 0..1) est corrigée.
        public void Sanitize()
        {
            version = 1;
            master = Safe(master, 1);
            radio = Safe(radio, .9f);
            machines = Safe(machines, 1);
            alerts = Safe(alerts, 1);
            effects = Safe(effects, 1);
            haptics = Safe(haptics, 1);
        }

        static float Safe(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp01(value);
        }

        public float Get(PlantOption option)
        {
            switch (option)
            {
                case PlantOption.Master: return master;
                case PlantOption.Radio: return radio;
                case PlantOption.Machines: return machines;
                case PlantOption.Alerts: return alerts;
                case PlantOption.Effects: return effects;
                default: return haptics;
            }
        }

        public void Set(PlantOption option, float value)
        {
            value = Safe(value, Get(option));
            switch (option)
            {
                case PlantOption.Master: master = value; break;
                case PlantOption.Radio: radio = value; break;
                case PlantOption.Machines: machines = value; break;
                case PlantOption.Alerts: alerts = value; break;
                case PlantOption.Effects: effects = value; break;
                case PlantOption.Haptics: haptics = value; break;
            }
        }
    }

    /// <summary>
    /// APPLIQUE LES RÉGLAGES DU JOUEUR (volumes et vibrations) et les sauvegarde.
    /// - Volume général, radio, machines, alertes, effets : via le mixeur audio du jeu.
    /// - Vibrations des manettes : on multiplie la force de chaque vibreur.
    /// - Sauvegarde dans PlayerPrefs (mémoire de l'appareil), un peu après chaque changement.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlantPlayerSettings : MonoBehaviour
    {
        public string storageKey = "NuclearShift.Options.v1";
        public AudioMixer mixer;
        public AudioMixerGroup machinesGroup, alertsGroup, effectsGroup;
        public RepairGameController game;
        public RepairMapSystems systems;
        public RadioPlayer radio;
        public Transform xrRoot;

        public event Action Changed;
        public PlantOptionValues Values { get; private set; }
        public static PlantPlayerSettings Current { get; private set; }
        /// <summary>Force des vibrations choisie par le joueur (1 = normal).</summary>
        public static float HapticGain => Current != null && Current.Values != null ? Current.Values.haptics : 1;

        // Pour chaque son et chaque vibreur, on garde la valeur d'origine pour pouvoir la remettre.
        readonly Dictionary<AudioSource, AudioMixerGroup> originalGroups = new Dictionary<AudioSource, AudioMixerGroup>();
        readonly Dictionary<HapticImpulsePlayer, float> originalHaptics = new Dictionary<HapticImpulsePlayer, float>();
        readonly List<HapticImpulsePlayer> hapticPlayers = new List<HapticImpulsePlayer>();
        float originalListenerVolume;
        float nextScan, nextRadioCheck, saveAt;
        bool started, unsaved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        void Awake()
        {
            Current = this;
            originalListenerVolume = AudioListener.volume;
            Values = PlantOptionValues.Decode(PlayerPrefs.GetString(storageKey, ""));
        }

        void Start()
        {
            started = true;
            Apply(true);
            ScanSoundsAndVibrations();
        }

        public float Get(PlantOption option) => Values.Get(option);

        public void Set(PlantOption option, float value)
        {
            if (Values == null) return;
            float before = Values.Get(option);
            Values.Set(option, value);
            if (Mathf.Abs(before - Values.Get(option)) < .00001f) return;

            Apply(option == PlantOption.Radio);
            SaveSoon();
            Changed?.Invoke();
        }

        public void ResetDefaults()
        {
            Values = new PlantOptionValues();
            Apply(true);
            SaveSoon();
            Changed?.Invoke();
        }

        // On attend 0,7 s avant d'écrire, pour ne pas sauvegarder à chaque cran d'un curseur.
        void SaveSoon()
        {
            unsaved = true;
            saveAt = Time.unscaledTime + .7f;
        }

        public void SaveNow()
        {
            if (!started || Values == null) return;
            if (radio != null && Mathf.Abs(radio.Volume - Values.radio) > .0001f)
            {
                Values.radio = radio.Volume;
                unsaved = true;
            }
            if (!unsaved) return;
            PlayerPrefs.SetString(storageKey, JsonUtility.ToJson(Values));
            PlayerPrefs.Save();
            unsaved = false;
        }

        /// <summary>Volume 0..1 → décibels pour le mixeur (0 = silence total, -80 dB).</summary>
        public static float GainToDb(float gain) => gain <= 0 ? -80 : 20 * Mathf.Log10(Mathf.Clamp(gain, .0001f, 1));

        void Apply(bool applyRadio)
        {
            if (!started) return;
            AudioListener.volume = Values.master;
            if (applyRadio && radio != null) radio.SetVolume(Values.radio);
            if (mixer != null)
            {
                mixer.SetFloat("MachinesGain", GainToDb(Values.machines));
                mixer.SetFloat("AlertsGain", GainToDb(Values.alerts));
                mixer.SetFloat("EffectsGain", GainToDb(Values.effects));
            }
            ApplyAllVibrations();
        }

        void ApplyAllVibrations()
        {
            if (xrRoot == null) return;
            hapticPlayers.Clear();
            xrRoot.GetComponentsInChildren(true, hapticPlayers);
            foreach (var player in hapticPlayers) ApplyHapticPlayer(player);
        }

        public void ApplyHapticPlayer(HapticImpulsePlayer player)
        {
            if (player == null) return;
            if (!originalHaptics.TryGetValue(player, out float original))
            {
                original = player.amplitudeMultiplier;
                originalHaptics.Add(player, original);
            }
            player.amplitudeMultiplier = original * Values.haptics;
        }

        /// <summary>Range un son dans la bonne catégorie du mixeur (machines, alertes ou effets).</summary>
        public void Route(AudioSource source)
        {
            if (source == null || source.outputAudioMixerGroup != null || originalGroups.ContainsKey(source)) return;
            if (radio != null && source.gameObject == radio.gameObject) return; // la radio a son propre réglage

            AudioMixerGroup group = effectsGroup;
            bool isMachine = (game != null && (source == game.ambience || source == game.pump)) || source.name == "ConsoleVentilation";
            bool isAlert = systems != null && source == systems.phoneRing;
            if (isMachine) group = machinesGroup;
            else if (isAlert) group = alertsGroup;
            if (group == null) return;

            originalGroups.Add(source, source.outputAudioMixerGroup);
            source.outputAudioMixerGroup = group;
        }

        // Les sons et vibreurs peuvent apparaître pendant la partie : on revérifie chaque seconde.
        void ScanSoundsAndVibrations()
        {
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Route(source);
            ApplyAllVibrations();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= nextScan)
            {
                nextScan = now + 1;
                ScanSoundsAndVibrations();
            }

            // Si le joueur tourne le bouton de la radio, on garde ce volume dans les réglages.
            if (now >= nextRadioCheck)
            {
                nextRadioCheck = now + .15f;
                if (radio != null && Mathf.Abs(radio.Volume - Values.radio) > .0001f)
                {
                    Values.radio = Mathf.Clamp01(radio.Volume);
                    SaveSoon();
                    Changed?.Invoke();
                }
            }

            if (unsaved && now >= saveAt) SaveNow();
        }

        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationFocus(bool focused) { if (!focused) SaveNow(); }
        void OnApplicationQuit() => SaveNow();

        void OnDestroy()
        {
            SaveNow();
            foreach (var entry in originalGroups)
                if (entry.Key != null) entry.Key.outputAudioMixerGroup = entry.Value;
            foreach (var entry in originalHaptics)
                if (entry.Key != null) entry.Key.amplitudeMultiplier = entry.Value;
            if (Current == this)
            {
                AudioListener.volume = originalListenerVolume;
                Current = null;
            }
        }
    }
}
