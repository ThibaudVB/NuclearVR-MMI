using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace NuclearShift
{
    // Ce que peut faire un bouton du menu. (Ne pas changer l'ordre : la scène l'enregistre en nombre.)
    public enum PlantMenuCommand { None, Home, Settings, Back, Close, Play, Tutorial, Quit, ConfirmQuit, CancelQuit, Reset, Decrease, Increase }

    /// <summary>
    /// LE MENU FLOTTANT : trois pages (accueil, paramètres, quitter).
    /// - Il s'ouvre devant le joueur au lancement, et avec Échap.
    /// - Il se ferme tout seul quand une partie commence.
    /// - Les boutons (PlantMenuControl) déposent leur commande ici ; on les exécute
    ///   en fin d'image, une fois que le kit XR a fini son travail.
    /// </summary>
    public sealed class PlantMenuController : MonoBehaviour
    {
        public PlantPlayerSettings settings;
        public PlantGameController plant;
        public RepairGameController game;
        public Camera playerCamera;
        public Transform xrRoot;
        [Tooltip("La fenêtre du menu.")]
        public RectTransform window;
        public GameObject homePage, settingsPage, quitPage;
        [Tooltip("Petit bouton « menu » visible quand le menu est fermé.")]
        public GameObject accessDock;
        public TMP_Text subtitle, playLabel, settingsFootnote;
        public GameObject tutorialButton;
        [Tooltip("Textes « 75 % » des réglages, dans l'ordre de PlantOption.")]
        public TMP_Text[] percentages;
        [Tooltip("Barres de remplissage des réglages, dans l'ordre de PlantOption.")]
        public RectTransform[] fills;

        public static PlantMenuController Current { get; private set; }
        public bool Visible => window != null && window.gameObject.activeInHierarchy;
        public string Page { get; private set; } = "closed";

        bool returnToGame; // paramètres ouverts pendant une partie : « Retour » referme le menu
        bool wasRunning;

        struct Request
        {
            public PlantMenuControl control;
            public IXRInteractor hand;
        }
        readonly Queue<Request> requests = new Queue<Request>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void OnEnable()
        {
            if (settings != null) settings.Changed += Refresh;
        }

        void OnDisable()
        {
            if (settings != null) settings.Changed -= Refresh;
        }

        // On attend deux images que la caméra du casque soit en place, puis on ouvre l'accueil.
        IEnumerator Start()
        {
            yield return null;
            yield return null;
            OpenHome();
        }

        public void Enqueue(PlantMenuControl control, IXRInteractor hand)
        {
            if (requests.Count < 16) requests.Enqueue(new Request { control = control, hand = hand });
        }

        void LateUpdate()
        {
            while (requests.Count > 0)
            {
                var request = requests.Dequeue();
                var control = request.control;
                if (control == null || !control.isActiveAndEnabled) continue;
                if (Execute(control.command, control.option)) control.Feedback(request.hand);
            }
        }

        void Update()
        {
            bool running = game.Round.Running;
            if (running && !wasRunning && Visible) Close(); // une partie démarre : on range le menu
            wasRunning = running;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) OnEscape();
        }

        void OnEscape()
        {
            if (!Visible) OpenHome();
            else if (Page == "quit") Execute(PlantMenuCommand.CancelQuit);
            else if (Page == "settings") Execute(PlantMenuCommand.Back);
            else Close();
        }

        // Place la fenêtre à 60 cm devant les yeux, un peu plus bas, face au joueur.
        void PlaceInFrontOfPlayer()
        {
            Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = xrRoot != null ? xrRoot.forward : Vector3.forward;
            forward.y = 0;
            forward.Normalize();

            Vector3 eye = playerCamera.transform.position;
            // Casque pas encore suivi (caméra au sol) : on prend une hauteur d'yeux normale.
            if (xrRoot != null && eye.y < xrRoot.position.y + .75f) eye.y = xrRoot.position.y + 1.65f;

            window.position = eye + forward * .60f - Vector3.up * .12f;
            window.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        void Show(string page)
        {
            if (!Visible) PlaceInFrontOfPlayer();
            window.gameObject.SetActive(true);
            Page = page;
            if (accessDock != null) accessDock.SetActive(false);
            homePage.SetActive(page == "home");
            settingsPage.SetActive(page == "settings");
            quitPage.SetActive(page == "quit");
            Refresh();
        }

        public void OpenHome()
        {
            returnToGame = false;
            Show("home");
        }

        public void OpenSettings()
        {
            returnToGame = !Visible && game.Round.Running;
            Show("settings");
        }

        public void Close()
        {
            settings.SaveNow();
            window.gameObject.SetActive(false);
            Page = "closed";
            if (accessDock != null) accessDock.SetActive(true);
        }

        /// <summary>Exécute une commande. Renvoie false si elle n'a rien fait (pas de clic sonore).</summary>
        public bool Execute(PlantMenuCommand command, PlantOption option = PlantOption.Master)
        {
            switch (command)
            {
                case PlantMenuCommand.None:
                    return false;

                case PlantMenuCommand.Home:
                    OpenHome();
                    break;

                case PlantMenuCommand.Settings:
                    OpenSettings();
                    break;

                case PlantMenuCommand.Back:
                    settings.SaveNow();
                    if (returnToGame) Close();
                    else OpenHome();
                    break;

                case PlantMenuCommand.Close:
                    Close();
                    break;

                case PlantMenuCommand.Play:
                    // Partie en cours : « Reprendre » ferme juste le menu.
                    if (game.Round.Running && !game.Round.Training)
                    {
                        Close();
                        break;
                    }
                    if (!plant.Execute(PlantAction.BeginShift)) return false;
                    Close();
                    break;

                case PlantMenuCommand.Tutorial:
                    if (!plant.Execute(PlantAction.BeginTutorial)) return false;
                    Close();
                    break;

                case PlantMenuCommand.Decrease:
                    if (settings.Get(option) <= 0) return false;
                    settings.Set(option, settings.Get(option) - .05f);
                    break;

                case PlantMenuCommand.Increase:
                    if (settings.Get(option) >= 1) return false;
                    settings.Set(option, settings.Get(option) + .05f);
                    break;

                case PlantMenuCommand.Reset:
                    settings.ResetDefaults();
                    break;

                case PlantMenuCommand.Quit:
                    Show("quit");
                    break;

                case PlantMenuCommand.CancelQuit:
                    OpenHome();
                    break;

                case PlantMenuCommand.ConfirmQuit:
                    settings.SaveNow();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
            return true;
        }

        // Met à jour les textes et les barres de réglage.
        void Refresh()
        {
            bool running = game != null && game.Round.Running;
            if (playLabel != null) playLabel.text = running && !game.Round.Training ? "REPRENDRE" : "JOUER";
            if (tutorialButton != null) tutorialButton.SetActive(!running);

            if (subtitle != null)
            {
                if (Page == "settings") subtitle.text = "PARAMÈTRES";
                else if (Page == "quit") subtitle.text = "QUITTER LE JEU ?";
                else if (running) subtitle.text = "PAUSE"; // menu ouvert en pleine partie : le jeu est figé
                else subtitle.text = "NUCLEAR SHIFT";
            }

            if (settingsFootnote != null)
            {
                settingsFootnote.text = "";
                settingsFootnote.gameObject.SetActive(false);
            }

            if (settings == null || settings.Values == null) return;
            for (int i = 0; i < percentages.Length; i++)
            {
                float value = settings.Get((PlantOption)i);
                if (percentages[i] != null) percentages[i].text = Mathf.RoundToInt(value * 100) + " %";
                if (i < fills.Length && fills[i] != null) fills[i].anchorMax = new Vector2(value, 1);
            }
        }
    }
}
