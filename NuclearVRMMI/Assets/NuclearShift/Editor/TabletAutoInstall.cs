using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Dès qu'une scène ouverte contient encore le classeur (RepairNotebook) sans tablette, ou une tablette
    /// posée avec une ancienne disposition, la tablette est (ré)installée (TabletInstaller). La scène est
    /// enregistrée si elle n'avait pas d'autres modifications en attente. Écrit aussi des aperçus des fiches
    /// dans Temp/TabletPreview.
    /// </summary>
    [InitializeOnLoad]
    static class TabletAutoInstall
    {
        static TabletAutoInstall()
        {
            EditorApplication.delayCall += Check;
            EditorSceneManager.sceneOpened += (_, __) => EditorApplication.delayCall += Check;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!EditorApplication.isPlaying) EditorApplication.delayCall += Check;
                return;
            }
            if (!TabletInstaller.Available) return;
            foreach (var game in Object.FindObjectsByType<RepairGameController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var existing = game.GetComponentInChildren<RepairTablet>(true);
                if (existing != null && existing.layout >= RepairTablet.CurrentLayout) continue;
                if (existing == null && game.GetComponentInChildren<RepairNotebook>(true) == null) continue;
                var scene = game.gameObject.scene;
                bool wasDirty = scene.isDirty;
                try
                {
                    TabletInstaller.Install(game);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!wasDirty) EditorSceneManager.SaveScene(scene);
                    Debug.Log("TABLET_INSTALLED: tablette (disposition " + RepairTablet.CurrentLayout + ") dans « " + scene.name + " »." +
                        (wasDirty ? " Pense à enregistrer la scène." : ""));
                }
                catch (System.Exception error)
                {
                    Debug.LogError("Tablet auto-install failed: " + error);
                }
            }
            try { TabletPreview.Export(); }
            catch (System.Exception error) { Debug.LogWarning("Tablet preview export failed: " + error.Message); }
        }
    }
}
