using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;
using CommonUsages = UnityEngine.XR.CommonUsages;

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

        // Pendant une partie, QUITTER devient MENU PRINCIPAL : on abandonne la partie au lieu de fermer le jeu.
        bool abandonMode;
        TMP_Text quitLabel, confirmLabel, quitQuestion, quitNote;
        string quitLabelText, confirmLabelText, quitQuestionText, quitNoteText;
        bool startupComplete, openOnNextLateUpdate;

        struct Request
        {
            public PlantMenuControl control;
            public IXRInteractor hand;
        }
        readonly Queue<Request> requests = new Queue<Request>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        void Awake()
        {
            Current = this;
            // Aucun affichage à la position enregistrée dans la scène avant le suivi du casque.
            if (window != null) window.gameObject.SetActive(false);
            if (accessDock != null) accessDock.SetActive(false);
            RemoveTutorialButton();
            FindQuitTexts();

            // Menu principal immersif (le joueur est placé dans le décor).
            if (GetComponent<PlantMenuBackdrop>() == null) gameObject.AddComponent<PlantMenuBackdrop>().menu = this;
        }

        // On retient les textes du bouton QUITTER et de la page de confirmation, pour pouvoir
        // les changer en « MENU PRINCIPAL » pendant une partie, puis les remettre.
        void FindQuitTexts()
        {
            if (window == null) return;
            foreach (var control in window.GetComponentsInChildren<PlantMenuControl>(true))
            {
                if (control.command == PlantMenuCommand.Quit) quitLabel = control.label;
                if (control.command == PlantMenuCommand.ConfirmQuit) confirmLabel = control.label;
            }
            if (quitPage != null)
            {
                foreach (var text in quitPage.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.name == "Question") quitQuestion = text;
                    if (text.name == "Note") quitNote = text;
                }
            }
            if (quitLabel != null) quitLabelText = quitLabel.text;
            if (confirmLabel != null) confirmLabelText = confirmLabel.text;
            if (quitQuestion != null) quitQuestionText = quitQuestion.text;
            if (quitNote != null) quitNoteText = quitNote.text;
        }

        static void SetText(TMP_Text text, string value)
        {
            if (text != null && value != null) text.text = value;
        }

        // Le tutoriel a été retiré du jeu : on cache son bouton et on remonte les boutons du dessous
        // (PARAMÈTRES, QUITTER) pour ne pas laisser de trou.
        void RemoveTutorialButton()
        {
            if (tutorialButton == null) return;
            var removed = tutorialButton.transform as RectTransform;
            tutorialButton.SetActive(false);
            if (removed == null || removed.parent == null) return;

            // Le bouton juste en dessous donne l'écart à rattraper.
            float removedY = removed.anchoredPosition.y;
            float nextY = float.NegativeInfinity;
            foreach (RectTransform sibling in removed.parent)
                if (sibling != removed && sibling.anchoredPosition.y < removedY && sibling.anchoredPosition.y > nextY)
                    nextY = sibling.anchoredPosition.y;
            if (float.IsNegativeInfinity(nextY)) return;

            float gap = removedY - nextY;
            foreach (RectTransform sibling in removed.parent)
                if (sibling != removed && sibling.anchoredPosition.y < removedY)
                    sibling.anchoredPosition += Vector2.up * gap;
        }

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

        // Deux poses suivies consécutives, pas simplement deux images depuis le chargement.
        // Sans casque/chargeur XR, le menu PC s'ouvre normalement.
        IEnumerator Start()
        {
            int trackedFrames = 0;
            while (trackedFrames < 2)
            {
                yield return null;
                trackedFrames = HeadPoseReady() ? trackedFrames + 1 : 0;
            }
            openOnNextLateUpdate = true;
        }

        static bool HeadPoseReady()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (!XRSettings.isDeviceActive && (manager == null || manager.activeLoader == null)) return true;

            var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid || !head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked) return false;
            return !head.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state)
                || (state & InputTrackingState.Position) != 0;
        }

        public void Enqueue(PlantMenuControl control, IXRInteractor hand)
        {
            if (requests.Count < 16) requests.Enqueue(new Request { control = control, hand = hand });
        }

        void LateUpdate()
        {
            if (openOnNextLateUpdate)
            {
                openOnNextLateUpdate = false;
                startupComplete = true;
                // Après les mises à jour de la caméra suivie, avant le premier rendu du menu.
                OpenHome();
            }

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
            if (!startupComplete) return;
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
        internal void PlaceInFrontOfPlayer()
        {
            Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = xrRoot != null ? xrRoot.forward : Vector3.forward;
            forward.y = 0;
            forward.Normalize();

            Vector3 eye = playerCamera.transform.position;
            window.position = eye + forward * .60f - Vector3.up * .12f;
            window.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        void Show(string page)
        {
            if (!Visible)
            {
                var backdrop = GetComponent<PlantMenuBackdrop>();
                if (backdrop == null || !backdrop.PrepareForMenu()) PlaceInFrontOfPlayer();
            }
            Page = page;
            if (accessDock != null) accessDock.SetActive(false);
            homePage.SetActive(page == "home");
            settingsPage.SetActive(page == "settings");
            quitPage.SetActive(page == "quit");
            Refresh();
            window.gameObject.SetActive(true);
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
            // Le retour dans la salle a lieu dans le noir, sans attendre un autre LateUpdate.
            GetComponent<PlantMenuBackdrop>()?.ReturnToGame();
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
                    return false; // le tutoriel a été retiré du jeu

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
                    // Pendant une partie, ce bouton ramène au menu principal (après confirmation).
                    abandonMode = game != null && game.Round.Running;
                    Show("quit");
                    break;

                case PlantMenuCommand.CancelQuit:
                    abandonMode = false;
                    OpenHome();
                    break;

                case PlantMenuCommand.ConfirmQuit:
                    if (abandonMode)
                    {
                        // Retour au menu principal : la partie s'arrête, le jeu reste ouvert.
                        abandonMode = false;
                        game.AbandonGame();
                        OpenHome();
                        break;
                    }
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
            if (tutorialButton != null) tutorialButton.SetActive(false); // le tutoriel a été retiré du jeu

            if (subtitle != null)
            {
                if (Page == "settings") subtitle.text = "PARAMÈTRES";
                else if (Page == "quit") subtitle.text = abandonMode ? "RETOUR AU MENU ?" : "QUITTER LE JEU ?";
                else if (running) subtitle.text = "PAUSE"; // menu ouvert en pleine partie : le jeu est figé
                else subtitle.text = "Paf le Réacteur";
            }

            // En partie : QUITTER → MENU PRINCIPAL, et la page de confirmation parle de la partie.
            SetText(quitLabel, running ? "MENU PRINCIPAL" : quitLabelText);
            SetText(confirmLabel, abandonMode ? "MENU PRINCIPAL" : confirmLabelText);
            SetText(quitQuestion, abandonMode ? "Revenir au menu principal ?" : quitQuestionText);
            SetText(quitNote, abandonMode ? "La partie en cours sera perdue." : quitNoteText);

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
