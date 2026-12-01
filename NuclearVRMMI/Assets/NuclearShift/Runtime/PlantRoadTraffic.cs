using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Voiture qui roule phares allumés sur la route du site (axe X), d'un bout à l'autre, puis repart du début.
    /// </summary>
    public sealed class PlantRoadTraffic : MonoBehaviour
    {
        public float lane = 31, direction = 1, speed = 10, offset, ground = -.45f, from = -112, to = 112;

        void Update()
        {
            float length = to - from;
            float d = Mathf.Repeat((Time.time + offset) * speed, length);
            float x = direction > 0 ? from + d : to - d;
            transform.SetPositionAndRotation(new Vector3(x, ground, lane), Quaternion.LookRotation(new Vector3(direction, 0, 0)));
        }
    }
}
