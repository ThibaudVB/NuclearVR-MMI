using UnityEngine;

// La partie commence de nuit (23h) et se termine au lever du jour (6h30).
public class CycleJourNuit : MonoBehaviour
{
    public Light soleil;                  // lumiere directionnelle
    public float dureePartie = 600f;      // secondes pour aller de la nuit au jour
    public Transform aiguilleHeures, aiguilleMinutes;   // horloge murale (optionnel)
    [Range(0, 1)] public float avancement;

    public Gradient couleurCiel;          // regle dans l'inspecteur (sinon valeurs par defaut)
    float t;

    void Reset() { soleil = FindObjectOfType<Light>(); }

    void Awake()
    {
        if (couleurCiel == null || couleurCiel.colorKeys.Length < 2)
        {
            couleurCiel = new Gradient();
            couleurCiel.SetKeys(
                new[] { new GradientColorKey(new Color(0.02f, 0.03f, 0.08f), 0f), new GradientColorKey(new Color(0.05f, 0.06f, 0.16f), 0.6f),
                        new GradientColorKey(new Color(0.9f, 0.45f, 0.25f), 0.85f), new GradientColorKey(new Color(0.55f, 0.7f, 0.95f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }
    }

    void Update()
    {
        t += Time.deltaTime;
        avancement = Mathf.Clamp01(t / dureePartie);
        Color ciel = couleurCiel.Evaluate(avancement);
        RenderSettings.ambientLight = Color.Lerp(new Color(0.08f, 0.1f, 0.16f), ciel * 0.6f + new Color(0.1f, 0.1f, 0.1f), avancement);
        var cam = Camera.main;
        if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor) cam.backgroundColor = ciel;
        if (soleil != null)
        {
            float elevation = Mathf.Lerp(-15f, 18f, Mathf.SmoothStep(0.55f, 1f, avancement));
            soleil.transform.rotation = Quaternion.Euler(elevation, 160f, 0f);
            soleil.color = Color.Lerp(new Color(0.55f, 0.65f, 1f), new Color(1f, 0.65f, 0.4f), Mathf.SmoothStep(0.6f, 0.9f, avancement));
            soleil.intensity = Mathf.Lerp(0.15f, 1.3f, Mathf.SmoothStep(0.6f, 1f, avancement));
        }
        // 23h00 -> 6h30 (7,5 heures)
        float heures = 23f + avancement * 7.5f;
        if (aiguilleHeures != null) aiguilleHeures.localRotation = Quaternion.Euler(0, (heures % 12f) * 30f, 0);
        if (aiguilleMinutes != null) aiguilleMinutes.localRotation = Quaternion.Euler(0, (heures % 1f) * 360f, 0);
    }
}
