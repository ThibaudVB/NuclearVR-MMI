using UnityEngine;
using System.Collections.Generic;

// Compte les manipulations dangereuses actives. Au-dela du seuil : alarme.
public class GestionIncidents : MonoBehaviour
{
    public static GestionIncidents Instance { get; private set; }

    public int seuilAlarme = 2;
    public Light lumiereAlarme;
    public Renderer[] lignesSchema;      // lignes du schema lumineux qui passent au rouge
    public Renderer voyantTelephone;
    public AudioSource sirene;           // optionnel
    [Tooltip("Projecteurs exterieurs sur les tours : ils passent au rouge pendant un incident.")]
    public Light[] projecteursTours;
    public ParticleSystem[] vapeurTours; // optionnel : vapeur qui s'emballe

    readonly HashSet<ElementInteractif> actifs = new HashSet<ElementInteractif>();
    bool alarme;

    void Awake() { Instance = this; }

    readonly HashSet<ElementInteractif> cles = new HashSet<ElementInteractif>();
    readonly HashSet<string> dangers = new HashSet<string>();
    // Dangers venant des mini-jeux (puissance trop haute, fusible grille, pression...)
    public void Danger(string cle, bool actif) { if (arretUrgence) return; if (actif) dangers.Add(cle); else dangers.Remove(cle); Signaler(null); }
    public bool arretUrgence { get; private set; }

    void Start()
    {
        // prend en compte l'etat de depart (ex. pompes allumees)
        foreach (var e in FindObjectsOfType<ElementInteractif>()) if (e.EstDangereux) actifs.Add(e);
        Signaler(null);
    }

    public void Acquitter() { if (sirene != null) sirene.Stop(); }

    public void CleTournee(ElementInteractif cle)
    {
        if (cle.etat) cles.Add(cle); else cles.Remove(cle);
        if (cles.Count >= 2 && !arretUrgence)
        {
            arretUrgence = true; actifs.Clear(); dangers.Clear(); alarme = true; Signaler(null);
            Debug.Log("ARRET D'URGENCE : reacteur arrete, la centrale est sauvee.");
        }
    }

    public void Signaler(ElementInteractif e)
    {
        if (e != null && e.dangereux) { if (e.EstDangereux) actifs.Add(e); else actifs.Remove(e); }
        bool doitSonner = actifs.Count + dangers.Count >= seuilAlarme;
        if (doitSonner != alarme) { alarme = doitSonner; Appliquer(); }
    }

    void Appliquer()
    {
        if (lumiereAlarme != null) lumiereAlarme.enabled = alarme;
        Color c = alarme ? Color.red : new Color(0.1f, 0.8f, 0.3f);
        foreach (var r in lignesSchema) Colorer(r, c);
        if (sirene != null) { if (alarme) sirene.Play(); else sirene.Stop(); }
        if (projecteursTours != null)
            foreach (var p in projecteursTours) if (p != null) { p.color = alarme ? new Color(1f, 0.25f, 0.08f) : new Color(0.85f, 0.9f, 1f); p.intensity = alarme ? 9f : 6f; }
        if (vapeurTours != null)
            foreach (var v in vapeurTours) if (v != null) { var e = v.emission; e.rateOverTimeMultiplier = alarme ? 3f : 1f; }
        Debug.Log(alarme ? "INCIDENT : trop de manipulations dangereuses !" : "Situation stable.");
    }

    void Update()
    {
        if (lumiereAlarme != null && alarme)
            lumiereAlarme.transform.Rotate(0f, 360f * Time.deltaTime, 0f);
        if (voyantTelephone != null)
            Colorer(voyantTelephone, alarme && Mathf.Repeat(Time.time, 0.6f) < 0.3f ? Color.red : Color.black);
    }

    static void Colorer(Renderer r, Color c)
    {
        if (r == null) return;
        var m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 2f);
    }
}
