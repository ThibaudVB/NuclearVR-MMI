using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Menu « Nuclear Shift/Nettoyer la plaque PRÊT » : applique dans la scène elle-même
    /// (visible sans lancer le jeu) ce que RepairGameController fait au démarrage :
    ///  - cache le bouton et le texte TUTORIEL ;
    ///  - met le bouton PRÊT et son texte au milieu de la plaque ;
    ///  - cache l'ancien texte de secours (« 05:00 • 3 CHANCES »).
    /// </summary>
    public static class ReadyPlateCleanup
    {
        [MenuItem("Nuclear Shift/Nettoyer la plaque PRÊT")]
        public static void Run()
        {
            var game = Object.FindAnyObjectByType<RepairGameController>(FindObjectsInactive.Include);
            var plate = game != null ? game.transform.Find("IntegratedReadyAndTutorialPanel") : null;
            if (plate == null)
            {
                Debug.LogError("Plaque PRÊT introuvable : ouvre la scène NuclearPlant.");
                return;
            }

            var scene = plate.gameObject.scene;
            bool hadOtherChanges = scene.isDirty;

            Hide(plate.Find("TutorialButton"));
            Hide(plate.Find("StartLabel_1"));
            Hide(plate.Find("ShiftAndFaultTimer"));
            Center(plate.Find("ReadyButton"));
            Center(plate.Find("StartLabel_0"));

            EditorSceneManager.MarkSceneDirty(scene);
            // On n'enregistre tout seul que si la scène n'avait pas d'autres modifications en cours.
            if (!hadOtherChanges) EditorSceneManager.SaveScene(scene);
            Debug.Log("READY_PLATE_CLEANED" + (hadOtherChanges ? " : pense à enregistrer la scène (Ctrl+S)." : " et scène enregistrée."));
        }

        static void Hide(Transform part)
        {
            if (part == null || !part.gameObject.activeSelf) return;
            Undo.RecordObject(part.gameObject, "Nettoyer la plaque PRÊT");
            part.gameObject.SetActive(false);
        }

        static void Center(Transform part)
        {
            if (part == null) return;
            Undo.RecordObject(part, "Nettoyer la plaque PRÊT");
            var position = part.localPosition;
            position.x = 0;
            part.localPosition = position;
        }
    }
}
