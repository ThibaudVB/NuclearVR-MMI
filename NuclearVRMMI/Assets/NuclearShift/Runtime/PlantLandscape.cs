using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Marqueur du paysage extérieur généré (Editor/PlantLandscapeBuilder). Le numéro de version permet
    /// à l'éditeur de régénérer automatiquement le paysage quand le générateur évolue.
    /// </summary>
    public sealed class PlantLandscape : MonoBehaviour
    {
        public const int CurrentVersion = 8; // 8 : ciel et sol sur 360°
        public int version;
        public int triangles;
    }
}
