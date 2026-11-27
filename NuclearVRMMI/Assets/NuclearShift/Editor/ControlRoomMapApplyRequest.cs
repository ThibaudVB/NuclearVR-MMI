using System.IO;
using UnityEditor;
namespace NuclearShift.Editor
{
    // Local opt-in bridge for reproducible scene setup during development.
    [InitializeOnLoad]
    public static class ControlRoomMapApplyRequest
    {
        static ControlRoomMapApplyRequest(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string path="Temp/ControlRoomMapApply.request";
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(path))return;
            File.Delete(path);
            ControlRoomMapBuilder.Replace();
            RepairPlayChecks.Run();
        }
    }
}
