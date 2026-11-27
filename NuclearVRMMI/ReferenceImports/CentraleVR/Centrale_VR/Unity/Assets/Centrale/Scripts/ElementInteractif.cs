using UnityEngine;
using UnityEngine.Events;

// Un element du tableau de bord que le joueur peut toucher.
// Il se declenche quand une main (objet avec le composant MainJoueur) entre dans son collider.
public class ElementInteractif : MonoBehaviour
{
    public enum TypeElement { Bouton, Interrupteur, Molette, Curseur, Levier, Vanne, Fusible, Cle, Telephone }

    public TypeElement type = TypeElement.Bouton;
    [Tooltip("Si actif, compte comme une manipulation dangereuse pour les incidents.")]
    public bool dangereux = false;
    public bool etat = false;
    [Tooltip("Coche : c'est quand l'element est ETEINT qu'il est dangereux (ex. une pompe coupee).")]
    public bool dangereuxSiEteint = false;
    [Tooltip("Action speciale : 'acquitter' (coupe la sirene), 'arret' (cle d'arret d'urgence).")]
    public string action = "";
    public bool EstDangereux => dangereux && (dangereuxSiEteint ? !etat : etat);

    [Header("Visuel")]
    public Transform partieMobile;     // manche, aiguille, poignee... (optionnel)
    public Renderer voyant;            // lampe qui change de couleur (optionnel)
    public Color couleurOn = new Color(1f, 0.55f, 0.1f);
    public Color couleurOff = new Color(0.1f, 0.6f, 0.25f);

    public UnityEvent<bool> auChangement = new UnityEvent<bool>();

    float dernierAppui = -10f;
    const float delai = 0.4f;
    Vector3 posDepart; Quaternion rotDepart;

    void Start()
    {
        if (partieMobile != null) { posDepart = partieMobile.localPosition; rotDepart = partieMobile.localRotation; }
        MettreAJourVisuel();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<MainJoueur>() == null) return;
        if (Time.time - dernierAppui < delai) return;
        dernierAppui = Time.time;
        Basculer();
    }

    // Peut aussi etre appele depuis un evenement XR Interaction Toolkit (Select Entered)
    public void Basculer()
    {
        etat = !etat;
        MettreAJourVisuel();
        auChangement?.Invoke(etat);
        if (GestionIncidents.Instance != null)
        {
            if (action == "acquitter") GestionIncidents.Instance.Acquitter();
            else if (action == "arret") GestionIncidents.Instance.CleTournee(this);
            else GestionIncidents.Instance.Signaler(this);
        }
    }

    void MettreAJourVisuel()
    {
        if (voyant != null)
        {
            Color c = etat ? couleurOn : couleurOff;
            var m = voyant.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.5f);
        }
        if (partieMobile == null) return;
        switch (type)
        {
            case TypeElement.Interrupteur:
                partieMobile.localRotation = rotDepart * Quaternion.Euler(etat ? -50f : 0f, 0f, 0f); break;
            case TypeElement.Levier:
                partieMobile.localRotation = rotDepart * Quaternion.Euler(etat ? 60f : 0f, 0f, 0f); break;
            case TypeElement.Molette:
            case TypeElement.Cle:
                partieMobile.localRotation = rotDepart * Quaternion.Euler(0f, etat ? 90f : 0f, 0f); break;
            case TypeElement.Vanne:
                partieMobile.localRotation = partieMobile.localRotation * Quaternion.Euler(0f, 120f, 0f); break;
            case TypeElement.Curseur:
                partieMobile.localPosition = posDepart + new Vector3(0f, 0f, etat ? 0.08f : 0f); break;
            case TypeElement.Fusible:
            case TypeElement.Telephone:
                partieMobile.localPosition = posDepart + new Vector3(0f, etat ? 0.06f : 0f, 0f); break;
        }
    }
}
