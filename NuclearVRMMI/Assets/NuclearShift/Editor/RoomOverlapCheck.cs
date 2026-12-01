using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NuclearShift.Editor
{
    /// <summary>
    /// Menu « Nuclear Shift/Trouver les modèles superposés » : liste dans la console les objets de la salle
    /// posés exactement l'un sur l'autre. Deux surfaces au même endroit « clignotent » à l'écran
    /// (z-fighting) : la carte graphique n'arrive pas à décider laquelle est devant.
    /// On cherche :
    ///  - les doublons : même modèle, même position, même taille ;
    ///  - les boîtes identiques : modèles différents mais qui occupent exactement le même volume.
    /// </summary>
    public static class RoomOverlapCheck
    {
        const float Tolerance = .002f; // 2 mm

        [MenuItem("Nuclear Shift/Trouver les modèles superposés")]
        public static void Run()
        {
            var renderers = new List<MeshRenderer>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r.GetComponentInParent<PlantLandscape>() != null) continue;
                // Seulement la salle : à moins de 12 m du centre, sous 8 m de haut.
                var c = r.bounds.center;
                if (new Vector2(c.x, c.z).magnitude > 12 || c.y > 8) continue;
                renderers.Add(r);
            }

            int found = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                for (int j = i + 1; j < renderers.Count; j++)
                {
                    var a = renderers[i];
                    var b = renderers[j];
                    if (a.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue; // manettes : faux positif

                    string kind = null;
                    if (SameBox(a.bounds, b.bounds))
                    {
                        var meshA = a.GetComponent<MeshFilter>()?.sharedMesh;
                        var meshB = b.GetComponent<MeshFilter>()?.sharedMesh;
                        kind = meshA != null && meshA == meshB ? "DOUBLON" : "MÊME VOLUME";
                    }
                    else if (FlatOnFace(a.bounds, b.bounds) || FlatOnFace(b.bounds, a.bounds))
                    {
                        kind = "COLLÉ À PLAT";
                    }
                    if (kind == null) continue;
                    Debug.Log($"OVERLAP {kind} : « {Path(a.transform)} » [{Materials(a)}]  ↔  « {Path(b.transform)} » [{Materials(b)}]", a);
                    found++;
                }
            }
            Debug.Log($"OVERLAP_DONE : {found} paire(s) trouvée(s) sur {renderers.Count} objets de la salle.");
        }

        static bool SameBox(Bounds a, Bounds b)
        {
            return (a.center - b.center).magnitude < Tolerance && (a.size - b.size).magnitude < Tolerance && a.size.magnitude > .01f;
        }

        // Un objet plat (moins de 1 mm d'épaisseur) posé pile sur une face d'un autre objet :
        // les deux surfaces sont au même endroit et clignotent.
        static bool FlatOnFace(Bounds flat, Bounds other)
        {
            if (!flat.Intersects(other)) return false;
            for (int axis = 0; axis < 3; axis++)
            {
                if (flat.size[axis] > .001f) continue; // pas plat sur cet axe
                // La surface plate doit couvrir une vraie zone de l'autre objet (pas juste un coin).
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                if (flat.size[u] < .02f || flat.size[v] < .02f || other.size[u] < .02f || other.size[v] < .02f) continue;
                float level = flat.center[axis];
                if (Mathf.Abs(level - other.min[axis]) < .0005f || Mathf.Abs(level - other.max[axis]) < .0005f) return true;
            }
            return false;
        }

        static string Materials(Renderer r)
        {
            var names = new List<string>();
            foreach (var m in r.sharedMaterials) names.Add(m != null ? m.name : "aucun");
            var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
            return string.Join(", ", names) + (mesh != null ? $" | {mesh.vertexCount} sommets" : "");
        }

        static string Path(Transform t)
        {
            string path = t.name;
            for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
