#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// Menu : Centrale > Construire la salle de controle
// Construit une "greybox" jouable : salle, bureau en U, boutons, interrupteurs,
// molettes, curseurs, levier, vanne, cadrans, ecrans, fusibles, cles d'urgence,
// telephone, classeur, post-it, schema lumineux, lumieres et alarme.
public static class ConstructeurSalle
{
    const string DossierMat = "Assets/Centrale/Materiaux";
    static Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static GestionIncidents gestion;
    static MiniJeux mj;
    static List<Renderer> lignes = new List<Renderer>();

    [MenuItem("Centrale/Construire la salle de controle")]
    public static void Construire()
    {
        var ancien = GameObject.Find("SalleDeControle");
        if (ancien != null && !EditorUtility.DisplayDialog("Salle deja presente", "Remplacer la salle existante ?", "Oui", "Non")) return;
        if (ancien != null) Object.DestroyImmediate(ancien);

        mats.Clear(); lignes.Clear();
        var racine = new GameObject("SalleDeControle");
        Undo.RegisterCreatedObjectUndo(racine, "Construire la salle");

        var g = new GameObject("GestionIncidents"); g.transform.SetParent(racine.transform);
        gestion = g.AddComponent<GestionIncidents>();
        var gm = new GameObject("MiniJeux"); gm.transform.SetParent(racine.transform);
        mj = gm.AddComponent<MiniJeux>();

        ConstruirePiece(racine.transform);
        ConstruireJoueur(racine.transform);

        // Bureau en U : centre + deux ailes tournees vers le joueur
        var centre = Pupitre(racine.transform, "Pupitre_Centre", new Vector3(0f, 0f, 0.75f), 0f, 1.8f, out var faceC);
        var gauche = Pupitre(racine.transform, "Pupitre_Gauche", new Vector3(-1.25f, 0f, 0.3f), -60f, 1.2f, out var faceG);
        var droite = Pupitre(racine.transform, "Pupitre_Droite", new Vector3(1.25f, 0f, 0.3f), 60f, 1.2f, out var faceD);

        RemplirCentre(centre, faceC);
        RemplirGauche(gauche, faceG);
        RemplirDroite(droite, faceD);

        SchemaLumineux(racine.transform);
        Lumieres(racine.transform);

        gestion.lignesSchema = lignes.ToArray();
        Selection.activeGameObject = racine;
        Debug.Log("Salle de controle construite. Ajoute ton XR Origin sur 'PositionJoueur' et le composant MainJoueur sur les mains.");
    }

    // ---------- Materiaux ----------
    static Material Mat(string nom, Color c, bool emissif = false)
    {
        if (mats.TryGetValue(nom, out var m)) return m;
        if (!AssetDatabase.IsValidFolder("Assets/Centrale")) AssetDatabase.CreateFolder("Assets", "Centrale");
        if (!AssetDatabase.IsValidFolder(DossierMat)) AssetDatabase.CreateFolder("Assets/Centrale", "Materiaux");
        string chemin = DossierMat + "/" + nom + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            m = new Material(s);
            AssetDatabase.CreateAsset(m, chemin);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
        if (emissif)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.5f);
        }
        EditorUtility.SetDirty(m);
        mats[nom] = m;
        return m;
    }
    static Material Teal => Mat("Bureau_Vert", new Color(0.16f, 0.36f, 0.38f));
    static Material Beige => Mat("Beige", new Color(0.85f, 0.80f, 0.68f));
    static Material Sombre => Mat("Gris_Sombre", new Color(0.18f, 0.19f, 0.2f));
    static Material Blanc => Mat("Blanc_Cadran", new Color(0.95f, 0.94f, 0.9f));
    static Material Noir => Mat("Noir", new Color(0.05f, 0.05f, 0.05f));
    static Material Rouge => Mat("Rouge", new Color(0.8f, 0.12f, 0.1f));
    static Material Jaune => Mat("Jaune", new Color(0.95f, 0.8f, 0.15f));
    static Material Mur => Mat("Mur", new Color(0.55f, 0.58f, 0.57f));
    static Material Sol => Mat("Sol", new Color(0.3f, 0.32f, 0.33f));
    static Material Metal => Mat("Metal", new Color(0.6f, 0.62f, 0.63f));
    static Material Ecran => Mat("Ecran_Vert", new Color(0.15f, 0.9f, 0.4f), true);
    static Material Voyant(string nom, Color c) => Mat("Voyant_" + nom, c, true);
    static Material VoyantVert => Voyant("Vert", new Color(0.1f, 0.75f, 0.3f));
    static Material VoyantOrange => Voyant("Orange", new Color(1f, 0.55f, 0.1f));
    static Material VoyantRouge => Voyant("Rouge", new Color(0.95f, 0.1f, 0.1f));

    // ---------- Outils ----------
    static GameObject Prim(PrimitiveType t, string nom, Transform parent, Vector3 pos, Vector3 echelle, Material m, Vector3? rot = null)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = nom;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = echelle;
        go.transform.localRotation = Quaternion.Euler(rot ?? Vector3.zero);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }
    static Transform Vide(string nom, Transform parent, Vector3 pos, Vector3 rot)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(rot);
        return go.transform;
    }
    static ElementInteractif Interactif(GameObject go, ElementInteractif.TypeElement type, bool dangereux, Transform mobile = null, Renderer voyant = null)
    {
        var col = go.GetComponent<Collider>();
        if (col == null) col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        var e = go.AddComponent<ElementInteractif>();
        e.type = type; e.dangereux = dangereux; e.partieMobile = mobile; e.voyant = voyant;
        return e;
    }

    // ---------- Piece ----------
    static void ConstruirePiece(Transform racine)
    {
        // Salle compacte 5 x 4,4 x 2,9 m, grande baie vitree juste derriere le pupitre
        const float L = 5f, P = 4.4f, H = 2.9f, Z = P / 2f, y0 = 1.15f, y1 = 2.78f;
        var piece = Vide("Piece", racine, Vector3.zero, Vector3.zero);
        Prim(PrimitiveType.Cube, "Sol", piece, new Vector3(0, -0.05f, 0), new Vector3(L, 0.1f, P), Sol);
        Prim(PrimitiveType.Cube, "Plafond", piece, new Vector3(0, H + 0.05f, 0), new Vector3(L, 0.1f, P), Mur);
        Prim(PrimitiveType.Cube, "Mur_Arriere", piece, new Vector3(0, H / 2, -Z), new Vector3(L, H, 0.1f), Mur);
        Prim(PrimitiveType.Cube, "Mur_Gauche", piece, new Vector3(-L / 2, H / 2, 0), new Vector3(0.1f, H, P), Mur);
        Prim(PrimitiveType.Cube, "Mur_Droit", piece, new Vector3(L / 2, H / 2, 0), new Vector3(0.1f, H, P), Mur);
        Prim(PrimitiveType.Cube, "Mur_Avant_Bas", piece, new Vector3(0, y0 / 2, Z), new Vector3(L, y0, 0.1f), Teal);
        Prim(PrimitiveType.Cube, "Mur_Avant_Haut", piece, new Vector3(0, (H + y1) / 2, Z), new Vector3(L, H - y1, 0.1f), Mur);
        Prim(PrimitiveType.Cube, "Mur_Avant_G", piece, new Vector3(-L / 2 + 0.15f, (y0 + y1) / 2, Z), new Vector3(0.3f, y1 - y0, 0.1f), Mur);
        Prim(PrimitiveType.Cube, "Mur_Avant_D", piece, new Vector3(L / 2 - 0.15f, (y0 + y1) / 2, Z), new Vector3(0.3f, y1 - y0, 0.1f), Mur);
        for (int i = 0; i < 4; i++)
            Prim(PrimitiveType.Cube, "Montant_Vitre", piece, new Vector3(-2.2f + i * (4.4f / 3f), (y0 + y1) / 2, Z), new Vector3(0.06f, y1 - y0, 0.14f), Sombre);
        Prim(PrimitiveType.Cube, "Porte_Sortie", piece, new Vector3(-1.85f, 1.05f, -Z + 0.06f), new Vector3(1f, 2.1f, 0.05f), Metal);
        Prim(PrimitiveType.Cube, "Panneau_Sortie", piece, new Vector3(-1.85f, 2.3f, -Z + 0.07f), new Vector3(0.5f, 0.15f, 0.03f), VoyantVert);
        // Exterieur : deux grosses tours bien visibles par la vitre
        var dehors = Vide("Exterieur", racine, Vector3.zero, Vector3.zero);
        Prim(PrimitiveType.Cube, "Sol_Exterieur", dehors, new Vector3(0, -0.6f, 45), new Vector3(120, 0.2f, 85), Sol);
        var tours = new List<Light>();
        Vector3[] pos = { new Vector3(-8.5f, 0, 30), new Vector3(9.5f, 0, 34) };
        foreach (var t in pos)
        {
            Prim(PrimitiveType.Cylinder, "Tour_Base", dehors, t + new Vector3(0, 6f, 0), new Vector3(20f, 6f, 20f), Beige);
            Prim(PrimitiveType.Cylinder, "Tour_Haut", dehors, t + new Vector3(0, 19f, 0), new Vector3(16f, 8f, 16f), Beige);
            foreach (float dx in new[] { -5f, 5f })
            {
                var sp = new GameObject("Projecteur_Tour").AddComponent<Light>();
                sp.transform.SetParent(dehors, false);
                sp.transform.localPosition = t + new Vector3(dx, 0.5f, -11f);
                sp.transform.LookAt(t + new Vector3(0, 13f, 0));
                sp.type = LightType.Spot; sp.spotAngle = 55; sp.range = 40; sp.intensity = 6f; sp.color = new Color(0.85f, 0.9f, 1f);
                tours.Add(sp);
            }
            var feu = Prim(PrimitiveType.Sphere, "Feu_Balisage", dehors, t + new Vector3(0, 27.5f, 0), Vector3.one * 0.6f, VoyantRouge);
            Object.DestroyImmediate(feu.GetComponent<Collider>());
        }
        gestion.projecteursTours = tours.ToArray();
    }

    static void ConstruireJoueur(Transform racine)
    {
        var j = Vide("PositionJoueur", racine, Vector3.zero, Vector3.zero);
        Prim(PrimitiveType.Cube, "Chaise_Assise", j, new Vector3(0, 0.45f, -0.25f), new Vector3(0.5f, 0.08f, 0.5f), Sombre);
        Prim(PrimitiveType.Cube, "Chaise_Dos", j, new Vector3(0, 0.8f, -0.5f), new Vector3(0.5f, 0.6f, 0.06f), Sombre);
        Prim(PrimitiveType.Cylinder, "Chaise_Pied", j, new Vector3(0, 0.22f, -0.25f), new Vector3(0.08f, 0.22f, 0.08f), Metal);
    }

    // Pupitre : corps + plateau incline vers le joueur + panneau vertical
    static Transform Pupitre(Transform racine, string nom, Vector3 pos, float lacet, float largeur, out Transform faceVerticale)
    {
        var p = Vide(nom, racine, pos, new Vector3(0, lacet, 0));
        Prim(PrimitiveType.Cube, "Corps", p, new Vector3(0, 0.375f, 0), new Vector3(largeur, 0.75f, 0.6f), Teal);
        var plateau = Vide("Plateau", p, new Vector3(0, 0.75f, 0), new Vector3(-20, 0, 0));
        Prim(PrimitiveType.Cube, "Dalle", plateau, new Vector3(0, 0.015f, 0), new Vector3(largeur, 0.03f, 0.62f), Teal);
        Prim(PrimitiveType.Cube, "Panneau_Haut", p, new Vector3(0, 1.1f, 0.32f), new Vector3(largeur, 0.6f, 0.06f), Teal);
        faceVerticale = Vide("Face", p, new Vector3(0, 1.1f, 0.287f), new Vector3(-90, 0, 0));
        // surface du plateau = y 0.03
        return Vide("Surface", plateau, new Vector3(0, 0.03f, 0), Vector3.zero);
    }

    // ---------- Commandes ----------
    static void Interrupteur(Transform s, string nom, Vector3 pos, bool dangereux)
    {
        var socle = Prim(PrimitiveType.Cube, nom, s, pos + new Vector3(0, 0.006f, 0), new Vector3(0.035f, 0.012f, 0.05f), Sombre);
        var pivot = Vide("Pivot", socle.transform, new Vector3(0, 0.5f, 0), Vector3.zero);
        pivot.localScale = new Vector3(1 / 0.035f, 1 / 0.012f, 1 / 0.05f);
        var manche = Prim(PrimitiveType.Cube, "Manche", pivot, new Vector3(0, 0.018f, 0), new Vector3(0.008f, 0.036f, 0.008f), Metal, new Vector3(25, 0, 0));
        Object.DestroyImmediate(manche.GetComponent<Collider>());
        var lampe = Prim(PrimitiveType.Sphere, "Lampe", s, pos + new Vector3(0, 0.008f, 0.045f), Vector3.one * 0.012f, VoyantVert);
        Object.DestroyImmediate(lampe.GetComponent<Collider>());
        Interactif(socle, ElementInteractif.TypeElement.Interrupteur, dangereux, pivot, lampe.GetComponent<Renderer>());
        socle.GetComponent<BoxCollider>().size = new Vector3(1.2f, 6f, 1.2f);
    }
    static void Bouton(Transform s, string nom, Vector3 pos, Material m, bool dangereux)
    {
        var b = Prim(PrimitiveType.Cylinder, nom, s, pos + new Vector3(0, 0.006f, 0), new Vector3(0.035f, 0.006f, 0.035f), m);
        Interactif(b, ElementInteractif.TypeElement.Bouton, dangereux, null, b.GetComponent<Renderer>());
    }
    static void Molette(Transform s, string nom, Vector3 pos, bool dangereux)
    {
        var m = Prim(PrimitiveType.Cylinder, nom, s, pos + new Vector3(0, 0.012f, 0), new Vector3(0.045f, 0.012f, 0.045f), Noir);
        var repere = Prim(PrimitiveType.Cube, "Repere", m.transform, new Vector3(0, 1.05f, 0.3f), new Vector3(0.15f, 0.1f, 0.4f), Blanc);
        Object.DestroyImmediate(repere.GetComponent<Collider>());
        Interactif(m, ElementInteractif.TypeElement.Molette, dangereux, m.transform);
    }
    static void Curseur(Transform s, string nom, Vector3 pos, bool dangereux)
    {
        var rail = Prim(PrimitiveType.Cube, nom, s, pos + new Vector3(0, 0.003f, 0), new Vector3(0.015f, 0.006f, 0.14f), Noir);
        var poignee = Prim(PrimitiveType.Cube, "Poignee", s, pos + new Vector3(0, 0.015f, -0.04f), new Vector3(0.035f, 0.022f, 0.022f), Metal);
        Object.DestroyImmediate(poignee.GetComponent<Collider>());
        Interactif(rail, ElementInteractif.TypeElement.Curseur, dangereux, poignee.transform);
        rail.GetComponent<BoxCollider>().size = new Vector3(3f, 6f, 1f);
    }
    static Transform Cadran(Transform f, string nom, Vector3 pos, float taille)
    {
        var c = Prim(PrimitiveType.Cylinder, nom, f, pos + new Vector3(0, 0.004f, 0), new Vector3(taille, 0.004f, taille), Blanc);
        Prim(PrimitiveType.Cylinder, "Bord", f, pos + new Vector3(0, 0.002f, 0), new Vector3(taille * 1.12f, 0.003f, taille * 1.12f), Noir);
        var aiguille = Prim(PrimitiveType.Cube, "Aiguille", f, pos + new Vector3(0, 0.01f, 0.012f), new Vector3(0.004f, 0.002f, taille * 0.4f), Rouge, new Vector3(0, Random.Range(-60f, 60f), 0));
        Object.DestroyImmediate(aiguille.GetComponent<Collider>());
        var pivotA = Vide(nom + "_Pivot", f, pos + new Vector3(0, 0.01f, 0), Vector3.zero);
        aiguille.transform.SetParent(pivotA, true);
        return pivotA;
    }
    // Jauge lumineuse de 12 segments (puissance ou pression)
    static Renderer[] Bargraphe(Transform s, string nom, Vector3 pos, Vector3 rot)
    {
        var b = Vide(nom, s, pos, rot);
        Prim(PrimitiveType.Cube, "Fond", b, new Vector3(0, 0.006f, 0), new Vector3(0.07f, 0.012f, 0.27f), Sombre);
        var r = new Renderer[12];
        for (int i = 0; i < 12; i++)
        {
            var seg = Prim(PrimitiveType.Cube, "Segment_" + i, b, new Vector3(0, 0.014f, -0.115f + i * 0.021f), new Vector3(0.045f, 0.006f, 0.014f), Sombre);
            Object.DestroyImmediate(seg.GetComponent<Collider>()); r[i] = seg.GetComponent<Renderer>();
        }
        return r;
    }
    static void EcranCRT(Transform f, string nom, Vector3 pos)
    {
        Prim(PrimitiveType.Cube, nom + "_Cadre", f, pos + new Vector3(0, 0.01f, 0), new Vector3(0.2f, 0.02f, 0.14f), Sombre);
        Prim(PrimitiveType.Cube, nom, f, pos + new Vector3(0, 0.021f, 0), new Vector3(0.17f, 0.002f, 0.11f), Ecran);
    }
    static void PostIt(Transform s, Vector3 pos, float angle)
    {
        var p = Prim(PrimitiveType.Cube, "PostIt", s, pos + new Vector3(0, 0.001f, 0), new Vector3(0.06f, 0.002f, 0.06f), Jaune, new Vector3(0, angle, 0));
        Object.DestroyImmediate(p.GetComponent<Collider>());
    }

    // ===== Commandes reduites : chacune a une vraie fonction =====
    static ElementInteractif Dernier(Transform parent) { var l = parent.GetComponentsInChildren<ElementInteractif>(); return l[l.Length - 1]; }

    static void RemplirCentre(Transform s, Transform f)
    {
        // Indicateurs : puissance, temperature, pression + ecran
        for (int i = 0; i < 3; i++) Cadran(f, new[] { "Cadran_Puissance", "Cadran_Temperature", "Cadran_Pression" }[i], new Vector3(-0.55f + i * 0.55f, 0, 0.04f), 0.17f);
        EcranCRT(f, "Ecran_Central", new Vector3(0, 0, -0.18f));
        // Debit d'eau (curseur)
        Curseur(s, "Curseur_Debit_Eau", new Vector3(-0.73f, 0, 0.04f), false);
        // Pompes P1 P2 P3 : allumees au depart, dangereuses si on les coupe
        for (int i = 0; i < 3; i++)
        {
            Interrupteur(s, "Interrupteur_Pompe_" + (i + 1), new Vector3(-0.56f + i * 0.1f, 0, 0.06f), true);
            var e = Dernier(s); e.dangereuxSiEteint = true; e.etat = true;
            if (i == 0) { mj.pompe1 = e; mj.voyantPompe1 = e.voyant; }
        }
        // Levier de puissance : le pousser trop = surchauffe
        var socle = Prim(PrimitiveType.Cube, "Levier_Puissance", s, new Vector3(0, 0.024f, 0.02f), new Vector3(0.13f, 0.05f, 0.24f), Sombre);
        var pivot = Vide("Pivot", s, new Vector3(0, 0.05f, 0.02f), Vector3.zero);
        var bras = Prim(PrimitiveType.Cube, "Bras", pivot, new Vector3(0, 0.14f, 0), new Vector3(0.028f, 0.28f, 0.028f), Metal);
        var boule = Prim(PrimitiveType.Sphere, "Poignee", pivot, new Vector3(0, 0.3f, 0), Vector3.one * 0.085f, Rouge);
        Object.DestroyImmediate(bras.GetComponent<Collider>()); Object.DestroyImmediate(boule.GetComponent<Collider>());
        mj.levier = Interactif(socle, ElementInteractif.TypeElement.Levier, false, pivot);
        mj.pivotLevier = pivot;
        socle.GetComponent<BoxCollider>().size = new Vector3(1.5f, 8f, 1.5f); socle.GetComponent<BoxCollider>().center = new Vector3(0, 3.5f, 0);
        mj.jaugePuissance = Bargraphe(s, "Jauge_Puissance", new Vector3(0.13f, 0, 0.03f), Vector3.zero);
        // Boutons : pompe de secours (vert) et acquitter l'alarme (orange)
        Bouton(s, "Bouton_Pompe_Secours", new Vector3(0.43f, 0, 0.06f), VoyantVert, false);
        mj.boutonSecours = Dernier(s);
        Bouton(s, "Bouton_Acquitter_Alarme", new Vector3(0.61f, 0, 0.06f), VoyantOrange, false);
        Dernier(s).action = "acquitter";
        foreach (Transform t in s) if (t.name.StartsWith("Bouton_")) t.localScale *= 1.7f;
        PostIt(s, new Vector3(0.82f, 0, -0.17f), 12);
    }

    static void RemplirGauche(Transform s, Transform f)
    {
        // Telephone de la direction (decrocher)
        var tel = Prim(PrimitiveType.Cube, "Telephone", s, new Vector3(-0.25f, 0.04f, 0.03f), new Vector3(0.2f, 0.08f, 0.18f), Beige);
        var combine = Prim(PrimitiveType.Cube, "Combine", s, new Vector3(-0.25f, 0.095f, 0.03f), new Vector3(0.22f, 0.03f, 0.05f), Beige);
        var lampeTel = Prim(PrimitiveType.Sphere, "Voyant_Direction", s, new Vector3(-0.17f, 0.085f, -0.05f), Vector3.one * 0.02f, Noir);
        Object.DestroyImmediate(combine.GetComponent<Collider>()); Object.DestroyImmediate(lampeTel.GetComponent<Collider>());
        mj.telephone = Interactif(tel, ElementInteractif.TypeElement.Telephone, false, combine.transform);
        gestion.voyantTelephone = lampeTel.GetComponent<Renderer>();
        // Boite a fusibles : 3 fusibles, en retirer un = panne
        Prim(PrimitiveType.Cube, "Boite_Fusibles", f, new Vector3(-0.05f, 0.02f, 0), new Vector3(0.42f, 0.04f, 0.32f), Metal);
        Color[] cf = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.9f), new Color(0.95f, 0.8f, 0.15f) };
        mj.fusiblesBoite = new ElementInteractif[3]; mj.fusiblesRechange = new ElementInteractif[3];
        Prim(PrimitiveType.Cube, "Bac_Rechanges", s, new Vector3(0.25f, 0.015f, 0.02f), new Vector3(0.26f, 0.03f, 0.12f), Sombre);
        for (int i = 0; i < 3; i++)
        {
            var fus = Prim(PrimitiveType.Cylinder, "Fusible_" + (i + 1), f, new Vector3(-0.17f + i * 0.12f, 0.06f, 0), new Vector3(0.04f, 0.035f, 0.04f), Mat("Fusible_" + i, cf[i]), new Vector3(90, 0, 0));
            mj.fusiblesBoite[i] = Interactif(fus, ElementInteractif.TypeElement.Fusible, false, fus.transform);
            var rech = Prim(PrimitiveType.Cylinder, "Fusible_Rechange_" + (i + 1), s, new Vector3(0.17f + i * 0.08f, 0.05f, 0.02f), new Vector3(0.035f, 0.03f, 0.035f), Mat("Fusible_" + i, cf[i]), new Vector3(0, 0, 90));
            mj.fusiblesRechange[i] = Interactif(rech, ElementInteractif.TypeElement.Bouton, false);
        }
        // Jauges T1 / T2 / SECOURS : l'une d'elles va mentir
        mj.jauges = new ElementInteractif[3]; mj.aiguilles = new Transform[3];
        string[] nj = { "Cadran_T1", "Cadran_T2", "Cadran_Secours" };
        for (int i = 0; i < 3; i++)
        {
            mj.aiguilles[i] = Cadran(f, nj[i], new Vector3(0.3f + i * 0.14f, 0, 0.1f), 0.11f);
            mj.jauges[i] = Interactif(f.Find(nj[i]).gameObject, ElementInteractif.TypeElement.Bouton, false);
        }
        PostIt(s, new Vector3(0.3f, 0, -0.12f), -10);
    }

    static void RemplirDroite(Transform s, Transform f)
    {
        // Arret d'urgence : tourner les 2 cles
        Prim(PrimitiveType.Cube, "Panneau_Urgence", s, new Vector3(-0.18f, 0.006f, 0.02f), new Vector3(0.4f, 0.012f, 0.3f), Jaune);
        Prim(PrimitiveType.Cube, "Chrono", s, new Vector3(-0.18f, 0.03f, 0.12f), new Vector3(0.17f, 0.04f, 0.055f), Noir);
        for (int i = 0; i < 2; i++)
        {
            var serrure = Prim(PrimitiveType.Cylinder, "Cle_Urgence_" + (i + 1), s, new Vector3(-0.27f + i * 0.18f, 0.018f, -0.02f), new Vector3(0.05f, 0.012f, 0.05f), Metal);
            var cle = Prim(PrimitiveType.Cube, "Tete", serrure.transform, new Vector3(0, 2.5f, 0), new Vector3(0.3f, 3f, 1f), Rouge);
            Object.DestroyImmediate(cle.GetComponent<Collider>());
            Interactif(serrure, ElementInteractif.TypeElement.Cle, false, serrure.transform).action = "arret";
        }
        Prim(PrimitiveType.Cube, "Classeur", s, new Vector3(0.33f, 0.025f, -0.03f), new Vector3(0.24f, 0.05f, 0.32f), Mur, new Vector3(0, -15, 0));
        // Vanne de la fuite
        var vanne = Vide("Vanne", f, new Vector3(0.2f, 0.05f, -0.02f), Vector3.zero);
        var moyeu = Prim(PrimitiveType.Cylinder, "Moyeu", vanne, Vector3.zero, new Vector3(0.06f, 0.03f, 0.06f), Rouge);
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            var seg = Prim(PrimitiveType.Cylinder, "Anneau", vanne, new Vector3(Mathf.Cos(a) * 0.15f, 0, Mathf.Sin(a) * 0.15f), new Vector3(0.028f, 0.03f, 0.028f), Rouge, new Vector3(0, -a * Mathf.Rad2Deg - 90f, 90));
            Object.DestroyImmediate(seg.GetComponent<Collider>());
        }
        for (int i = 0; i < 4; i++) { var r = Prim(PrimitiveType.Cube, "Rayon", vanne, Vector3.zero, new Vector3(0.014f, 0.014f, 0.3f), Rouge, new Vector3(0, i * 45, 0)); Object.DestroyImmediate(r.GetComponent<Collider>()); }
        Object.DestroyImmediate(moyeu.GetComponent<Collider>());
        var colV = vanne.gameObject.AddComponent<BoxCollider>(); colV.size = new Vector3(0.34f, 0.08f, 0.34f);
        mj.vanne = Interactif(vanne.gameObject, ElementInteractif.TypeElement.Vanne, false, vanne);
        mj.jaugePression = Bargraphe(f, "Jauge_Pression", new Vector3(0.2f, 0, 0.2f), new Vector3(0, 90, 0));
        Cadran(f, "Cadran_Pression_Fuite", new Vector3(-0.32f, 0, 0.06f), 0.16f);
    }

    // ---------- Schema lumineux au mur ----------
    static void SchemaLumineux(Transform racine)
    {
        var tab = Vide("Schema_Lumineux", racine, new Vector3(-2.42f, 1.8f, 0.3f), new Vector3(-90, -90, 0));
        Prim(PrimitiveType.Cube, "Panneau", tab, new Vector3(0, 0.02f, 0), new Vector3(3.2f, 0.04f, 1.2f), Sombre);
        Prim(PrimitiveType.Cylinder, "Reacteur", tab, new Vector3(-1f, 0.05f, 0), new Vector3(0.35f, 0.01f, 0.35f), Metal);
        for (int i = 0; i < 3; i++) Prim(PrimitiveType.Cylinder, "Pompe_" + (i + 1), tab, new Vector3(0f + i * 0.5f, 0.05f, -0.25f), new Vector3(0.18f, 0.01f, 0.18f), Metal);
        Prim(PrimitiveType.Cube, "Turbine", tab, new Vector3(1.3f, 0.05f, 0.2f), new Vector3(0.35f, 0.01f, 0.25f), Metal);
        Ligne(tab, new Vector3(-0.8f, 0, 0), new Vector3(0.0f, 0, 0));
        Ligne(tab, new Vector3(0.0f, 0, 0), new Vector3(0.0f, 0, -0.25f));
        Ligne(tab, new Vector3(0.0f, 0, -0.25f), new Vector3(1.0f, 0, -0.25f));
        Ligne(tab, new Vector3(1.0f, 0, -0.25f), new Vector3(1.0f, 0, 0.2f));
        Ligne(tab, new Vector3(1.0f, 0, 0.2f), new Vector3(1.15f, 0, 0.2f));
        for (int i = 0; i < 10; i++)
        {
            var v = Prim(PrimitiveType.Sphere, "Voyant", tab, new Vector3(-1.4f + i * 0.3f, 0.05f, 0.48f), Vector3.one * 0.05f, i % 4 == 0 ? VoyantOrange : VoyantVert);
            Object.DestroyImmediate(v.GetComponent<Collider>());
        }
    }

    static void Ligne(Transform tab, Vector3 a, Vector3 b)
    {
        Vector3 milieu = (a + b) / 2f; Vector3 d = b - a;
        var l = Prim(PrimitiveType.Cube, "Ligne", tab, milieu + new Vector3(0, 0.05f, 0), new Vector3(Mathf.Max(Mathf.Abs(d.x), 0.02f), 0.01f, Mathf.Max(Mathf.Abs(d.z), 0.02f)), VoyantVert);
        Object.DestroyImmediate(l.GetComponent<Collider>());
        lignes.Add(l.GetComponent<Renderer>());
    }

    // ---------- Lumieres ----------
    static void Lumieres(Transform racine)
    {
        var l = Vide("Lumieres", racine, Vector3.zero, Vector3.zero);
        // Ambiance de nuit (comme les rendus) : ambiant bleu sombre, neons froids moderes, lumiere chaude sur le pupitre
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.12f, 0.17f);
        var pupitre = new GameObject("Lumiere_Pupitre").AddComponent<Light>();
        pupitre.transform.SetParent(l, false); pupitre.transform.localPosition = new Vector3(0, 1.7f, 0.1f);
        pupitre.type = LightType.Point; pupitre.range = 3f; pupitre.intensity = 0.8f; pupitre.color = new Color(1f, 0.82f, 0.6f);
        var lune = new GameObject("Lune").AddComponent<Light>();
        lune.transform.SetParent(l, false); lune.type = LightType.Directional; lune.intensity = 0.2f;
        lune.color = new Color(0.6f, 0.7f, 1f); lune.transform.rotation = Quaternion.Euler(30, -60, 0);
        var cycle = l.gameObject.AddComponent<CycleJourNuit>(); cycle.soleil = lune;
        for (int i = 0; i < 2; i++)
        {
            var neon = Prim(PrimitiveType.Cube, "Neon_" + (i + 1), l, new Vector3(-1f + i * 2f, 2.85f, 0.2f), new Vector3(1.2f, 0.05f, 0.15f), Voyant("Neon", new Color(1f, 0.97f, 0.9f)));
            Object.DestroyImmediate(neon.GetComponent<Collider>());
            var pl = new GameObject("Lumiere_" + (i + 1)).AddComponent<Light>();
            pl.transform.SetParent(l, false); pl.transform.localPosition = new Vector3(-1f + i * 2f, 2.7f, 0.2f);
            pl.type = LightType.Point; pl.range = 5f; pl.intensity = 0.9f; pl.color = new Color(0.9f, 0.95f, 1f); pl.shadows = LightShadows.Soft;
        }
        var gyro = Prim(PrimitiveType.Cylinder, "Gyrophare", l, new Vector3(0, 2.8f, 0f), new Vector3(0.15f, 0.08f, 0.15f), VoyantRouge);
        Object.DestroyImmediate(gyro.GetComponent<Collider>());
        var alarme = new GameObject("Lumiere_Alarme").AddComponent<Light>();
        alarme.transform.SetParent(gyro.transform, false);
        alarme.type = LightType.Spot; alarme.spotAngle = 70; alarme.range = 8; alarme.intensity = 4; alarme.color = Color.red;
        alarme.transform.localRotation = Quaternion.Euler(60, 0, 0);
        alarme.enabled = false;
        gestion.lumiereAlarme = alarme;
    }
}
#endif
