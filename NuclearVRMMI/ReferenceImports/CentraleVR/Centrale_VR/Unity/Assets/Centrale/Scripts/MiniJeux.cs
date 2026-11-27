using UnityEngine;
using System.Collections.Generic;

// Les 5 mini-jeux du Figma, joues directement sur le pupitre.
// Le deroulement : la partie lance des incidents les uns apres les autres, le joueur les regle avec ses mains.
public class MiniJeux : MonoBehaviour
{
    [Header("1. Levier : garder la puissance dans la zone verte")]
    public ElementInteractif levier;
    public Transform pivotLevier;
    public Renderer[] jaugePuissance = new Renderer[12];   // du bas vers le haut
    public int cranVertMin = 5, cranVertMax = 7, cranDanger = 10;
    int cran = 3;

    [Header("2. Procedure : pompe de secours AVANT de couper la pompe 1")]
    public ElementInteractif boutonSecours;
    public ElementInteractif pompe1;
    public Renderer voyantPompe1;
    bool surchauffe, secoursOn;

    [Header("3. Fusibles : remettre le fusible de la bonne couleur")]
    public ElementInteractif[] fusiblesBoite;     // dans la boite
    public ElementInteractif[] fusiblesRechange;  // dans le bac, meme ordre de couleurs
    int fusibleGrille = -1;

    [Header("4. Jauge qui ment : toucher la jauge fausse")]
    public ElementInteractif[] jauges;            // T1, T2, SECOURS
    public Transform[] aiguilles;
    int jaugeFausse = -1;

    [Header("5. Vanne : faire baisser la pression, sans tourner trop vite")]
    public ElementInteractif vanne;
    public Renderer[] jaugePression = new Renderer[12];
    float pression = 0.3f, dernierTour = -10f;
    bool fuite;

    [Header("Deroulement (secondes)")]
    public float tFusible = 45f, tSurchauffe = 120f, tJauge = 200f, tFuite = 300f;
    public ElementInteractif telephone;
    public float tTelephone = 160f;

    float t;
    readonly HashSet<string> faits = new HashSet<string>();

    static readonly Color Vert = new Color(0.1f, 0.85f, 0.3f), Orange = new Color(1f, 0.55f, 0.1f), Rouge = new Color(1f, 0.1f, 0.08f), Eteint = new Color(0.15f, 0.15f, 0.15f);

    void Start()
    {
        if (levier != null) levier.auChangement.AddListener(_ => { cran = (cran + 1) % 12; MajLevier(); });
        if (boutonSecours != null) boutonSecours.auChangement.AddListener(on => secoursOn = on);
        if (pompe1 != null) pompe1.auChangement.AddListener(on => { if (!on && surchauffe) FinProcedure(); });
        for (int i = 0; fusiblesRechange != null && i < fusiblesRechange.Length; i++) { int k = i; if (fusiblesRechange[k] != null) fusiblesRechange[k].auChangement.AddListener(_ => EssaiFusible(k)); }
        for (int i = 0; jauges != null && i < jauges.Length; i++) { int k = i; if (jauges[k] != null) jauges[k].auChangement.AddListener(_ => EssaiJauge(k)); }
        if (vanne != null) vanne.auChangement.AddListener(_ => TourVanne());
        MajLevier(); MajPression();
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t > tFusible && fusiblesBoite != null && fusiblesBoite.Length > 0 && Une("fusible")) { fusibleGrille = Random.Range(0, fusiblesBoite.Length); fusiblesBoite[fusibleGrille].gameObject.SetActive(false); Danger("fusible", true); }
        if (t > tSurchauffe && pompe1 != null && Une("surchauffe")) { surchauffe = true; Colorer(voyantPompe1, Orange); Danger("surchauffe", true); }
        if (t > tTelephone && Une("telephone") && telephone != null) Debug.Log("Le telephone de la direction sonne...");
        if (t > tJauge && Une("jauge")) jaugeFausse = 1;
        if (t > tFuite && Une("fuite")) { fuite = true; Debug.Log("FUITE ! Fermer la vanne puis tourner les 2 cles."); }

        // aiguilles : la jauge fausse s'affole
        for (int i = 0; aiguilles != null && i < aiguilles.Length; i++)
        {
            if (aiguilles[i] == null) continue;
            float angle = i == jaugeFausse ? Mathf.Sin(Time.time * 9f) * 70f : Mathf.Sin(Time.time * 0.3f + i) * 5f;
            aiguilles[i].localRotation = Quaternion.Euler(0, angle, 0);
        }
        // pression qui monte pendant la fuite
        if (fuite) { pression = Mathf.Min(1f, pression + Time.deltaTime * 0.02f); MajPression(); }
    }

    bool Une(string cle) { if (faits.Contains(cle)) return false; faits.Add(cle); return true; }
    void Danger(string cle, bool actif) { if (GestionIncidents.Instance != null) GestionIncidents.Instance.Danger(cle, actif); }

    void MajLevier()
    {
        if (pivotLevier != null) pivotLevier.localRotation = Quaternion.Euler(-40f + cran * 7f, 0, 0);
        for (int i = 0; i < jaugePuissance.Length; i++)
            Colorer(jaugePuissance[i], i > cran ? Eteint : (i >= cranDanger ? Rouge : (i > cranVertMax ? Orange : Vert)));
        Danger("puissance", cran >= cranDanger);
    }

    void FinProcedure()
    {
        surchauffe = false;
        bool bonOrdre = secoursOn;
        Colorer(voyantPompe1, bonOrdre ? Eteint : Rouge);
        Danger("surchauffe", false);
        Danger("procedure", !bonOrdre);   // couper la pompe 1 sans secours = danger qui reste
        Debug.Log(bonOrdre ? "Procedure respectee." : "Mauvais ordre : il fallait lancer la pompe de secours d'abord !");
    }

    void EssaiFusible(int k)
    {
        if (fusibleGrille < 0) return;
        if (k == fusibleGrille)
        {
            fusiblesBoite[fusibleGrille].gameObject.SetActive(true);
            fusiblesRechange[k].gameObject.SetActive(false);
            Danger("fusible", false); fusibleGrille = -1;
            Debug.Log("Fusible remplace.");
        }
        else Debug.Log("Mauvaise couleur de fusible.");
    }

    void EssaiJauge(int k)
    {
        if (jaugeFausse < 0) return;
        if (k == jaugeFausse) { jaugeFausse = -1; Debug.Log("Bien vu : la jauge T2 etait fausse."); }
        else Debug.Log("Cette jauge est correcte, compare avec la jauge de secours.");
    }

    void TourVanne()
    {
        bool tropVite = Time.time - dernierTour < 0.8f;
        dernierTour = Time.time;
        pression = Mathf.Clamp01(pression + (tropVite ? 0.1f : -0.15f));
        if (fuite && pression < 0.35f) { fuite = false; Debug.Log("Fuite fermee. Tournez maintenant les 2 cles d'arret d'urgence."); }
        MajPression();
    }

    void MajPression()
    {
        int n = Mathf.RoundToInt(pression * 11f);
        for (int i = 0; i < jaugePression.Length; i++)
            Colorer(jaugePression[i], i > n ? Eteint : (i >= 10 ? Rouge : (i >= 8 ? Orange : Vert)));
        Danger("pression", pression > 0.8f);
    }

    static void Colorer(Renderer r, Color c)
    {
        if (r == null) return;
        var m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.6f);
    }
}
