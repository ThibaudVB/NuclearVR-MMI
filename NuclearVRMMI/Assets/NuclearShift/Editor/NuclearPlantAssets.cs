using UnityEngine;

namespace NuclearShift.Editor
{
    // Editor-only catalog: no gameplay or runtime dependency.
    [CreateAssetMenu(menuName = "Nuclear Shift/Environment asset catalog")]
    public sealed class NuclearPlantAssets : ScriptableObject
    {
        [Tooltip("Visual-only prefab or model. Local -Z is the front. Models are fitted uniformly within the reserved dimensions.")]
        public GameObject console, electricalCabinet, reactor, generator, shelf, workbench;
        public GameObject industrialDoor, lightFixture, toolRack, wallClock;
        public GameObject button, lever, toggle, potentiometer, monitor;
    }
}
