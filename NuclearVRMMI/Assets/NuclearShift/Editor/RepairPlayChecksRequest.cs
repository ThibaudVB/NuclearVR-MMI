using System.IO;
using UnityEditor;
namespace NuclearShift.Editor
{
    // Local opt-in bridge: creating Temp/RepairPlayChecks.request runs the play checks on the open scene
    // (without rebuilding it, unlike ControlRoomMapApply.request). Results go to the Console / Editor.log.
    [InitializeOnLoad]
    public static class RepairPlayChecksRequest
    {
        static RepairPlayChecksRequest(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string path="Temp/RepairPlayChecks.request";
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(path))return;
            File.Delete(path);
            RepairPlayChecks.Run();
        }
    }
}
