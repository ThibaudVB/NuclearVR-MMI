using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Avion qui passe au loin dans le ciel de nuit, devant la baie vitrée, en arc de cercle à altitude fixe
    /// (à l'intérieur du dôme de ciel du paysage). Aller, puis retour en sens inverse, en boucle.
    /// </summary>
    public sealed class PlantSkyTraffic : MonoBehaviour
    {
        public float radius = 285, altitude = 95, period = 75, arc = 150, offset = 20;

        void Update()
        {
            float cycle = (Time.time + offset) / period;
            int lap = Mathf.FloorToInt(cycle);
            float k = cycle - lap;
            bool back = (lap & 1) == 1;
            float az = Mathf.Lerp(-arc * .5f, arc * .5f, back ? 1 - k : k) * Mathf.Deg2Rad;
            float height = altitude + (back ? -12 : 6) + Mathf.Sin(k * Mathf.PI) * 6;
            var position = new Vector3(Mathf.Sin(az) * radius, height, Mathf.Cos(az) * radius);
            var tangent = new Vector3(Mathf.Cos(az), 0, -Mathf.Sin(az)) * (back ? -1 : 1);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0, 0, back ? 4 : -4));
        }
    }
}
