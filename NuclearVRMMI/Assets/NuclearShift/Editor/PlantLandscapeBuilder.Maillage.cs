using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Rng = System.Random;

namespace NuclearShift.Editor
{
    // PAYSAGE (partie 6/6) : la « boîte à outils » Kit qui fabrique les formes (boîtes, cylindres...)
    // et les assemble en un seul gros maillage (moins de draw calls = plus fluide sur le Quest).
    public static partial class PlantLandscapeBuilder
    {
        // ───────────────────────── Maillage ─────────────────────────

        sealed class Kit
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();
            readonly List<Vector2> u = new List<Vector2>();
            readonly List<int> t = new List<int>();
            public bool Linear = true;
            public int Count => v.Count;
            public int Triangles => t.Count / 3;

            public int Vert(Vector3 p, Vector3 normal, Color col, float emit = 0, float blink = 0)
            {
                v.Add(p);
                n.Add(normal);
                c.Add(Linear ? col.linear : col);
                u.Add(new Vector2(emit, blink));
                return v.Count - 1;
            }

            /// <summary>Triangle orienté automatiquement du côté des normales de ses sommets.</summary>
            public void Tri(int a, int b, int d)
            {
                var face = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
                if (Vector3.Dot(face, n[a] + n[b] + n[d]) < 0) { t.Add(a); t.Add(d); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(d); }
            }

            public void TriFlat(Vector3 a, Vector3 b, Vector3 d, Vector3 normal, Color col)
            {
                normal.Normalize();
                int i = Vert(a, normal, col);
                Vert(b, normal, col);
                Vert(d, normal, col);
                Tri(i, i + 1, i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 normal, Color col, float emit = 0, float blink = 0)
            {
                normal.Normalize();
                int i = Vert(a, normal, col, emit, blink);
                Vert(b, normal, col, emit, blink);
                Vert(cc, normal, col, emit, blink);
                Vert(d, normal, col, emit, blink);
                Tri(i, i + 1, i + 2);
                Tri(i, i + 2, i + 3);
            }

            void Face(Vector3 center, Vector3 half, Vector3 a, Vector3 b, Color col, float emit, float blink)
            {
                var o = center + half;
                Quad(o - a - b, o + a - b, o + a + b, o - a + b, half, col, emit, blink);
            }

            public void Box(Vector3 center, Vector3 size, float yaw, Color side, Color? top = null, float emit = 0, float blink = 0)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 x = q * new Vector3(size.x * .5f, 0, 0), y = new Vector3(0, size.y * .5f, 0), z = q * new Vector3(0, 0, size.z * .5f);
                Face(center, x, y, z, side, emit, blink);
                Face(center, -x, y, z, side, emit, blink);
                Face(center, z, x, y, side, emit, blink);
                Face(center, -z, x, y, side, emit, blink);
                Face(center, y, x, z, top ?? side, emit, blink);
            }

            public void Block(float x, float z, float w, float d, float h, Color side, Color? top = null, float y0 = G)
                => Box(new Vector3(x, y0 + h * .5f, z), new Vector3(w, h, d), 0, side, top);

            public void Beam(Vector3 a, Vector3 b, float w, Color col, float emit = 0, float blink = 0)
            {
                var dir = b - a;
                if (dir.sqrMagnitude < 1e-6f) return;
                dir.Normalize();
                var s = Vector3.Cross(dir, Mathf.Abs(dir.y) < .95f ? Vector3.up : Vector3.right).normalized * (w * .5f);
                var r = Vector3.Cross(dir, s).normalized * (w * .5f);
                Quad(a + s + r, b + s + r, b + s - r, a + s - r, s, col, emit, blink);
                Quad(a - s + r, b - s + r, b - s - r, a - s - r, -s, col, emit, blink);
                Quad(a + r + s, b + r + s, b + r - s, a + r - s, r, col, emit, blink);
                Quad(a - r + s, b - r + s, b - r - s, a - r - s, -r, col, emit, blink);
            }

            public void Catenary(Vector3 a, Vector3 b, float sag, Color col)
            {
                const int Seg = 10;
                var prev = a;
                for (int i = 1; i <= Seg; i++)
                {
                    float f = i / (float)Seg;
                    var p = Vector3.Lerp(a, b, f) + Vector3.down * (sag * 4 * f * (1 - f));
                    Beam(prev, p, .07f * Mathf.Max(1, Vector3.Distance(p, Eye) / 35), col);
                    prev = p;
                }
            }

            public void Lathe(Vector3 o, float[] h, float[] r, int seg, Func<int, Color> ring, float emit = 0, Func<int, float> ringEmit = null)
            {
                int rings = h.Length, start = v.Count;
                for (int i = 0; i < rings; i++)
                {
                    int p = Mathf.Max(0, i - 1), q = Mathf.Min(rings - 1, i + 1);
                    float dy = h[q] - h[p], dr = r[q] - r[p];
                    var col = ring(i);
                    float e = ringEmit != null ? ringEmit(i) : emit;
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * Mathf.PI * 2 / seg;
                        var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                        var normal = radial * dy - Vector3.up * dr;
                        if (normal.sqrMagnitude < 1e-8f) normal = Vector3.up;
                        Vert(o + radial * r[i] + Vector3.up * h[i], normal.normalized, col, e);
                    }
                }
                for (int i = 0; i + 1 < rings; i++)
                {
                    if (r[i] <= 0 && r[i + 1] <= 0) continue;
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * (seg + 1) + s, b = a + 1, cc = a + seg + 1, d = cc + 1;
                        Tri(a, b, d);
                        Tri(a, d, cc);
                    }
                }
            }

            /// <summary>Halo lumineux au sol : centre émissif, bord de la couleur du sol (dégradé par sommet).</summary>
            public void Pool(Vector3 center, float radius, Color glow, float emit, Func<float, float, Color> rim, int seg = 12)
            {
                int ci = Vert(center, Vector3.up, glow, emit);
                int first = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2 / seg;
                    var p = center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
                    Vert(p, Vector3.up, rim(p.x, p.z));
                }
                for (int s = 0; s < seg; s++) Tri(ci, first + s, first + s + 1);
            }

            /// <summary>Point lumineux tourné vers le joueur (fenêtres lointaines, éclairage de village).</summary>
            public void Dot(Vector3 p, float size, Color col, float emit, float blink = 0)
            {
                var f = Eye - p;
                f.y = 0;
                f.Normalize();
                var right = Vector3.Cross(Vector3.up, f).normalized * (size * .5f);
                var up = Vector3.up * (size * .5f);
                Quad(p - right - up, p + right - up, p + right + up, p - right + up, f, col, emit, blink);
            }

            /// <summary>
            /// Profil latéral (x = longueur vers l'avant, y = hauteur) extrudé en largeur, demi-largeur par point
            /// (habitacle qui se resserre vers le toit). Flancs en éventail, pourtour en bandes de couleur par arête.
            /// </summary>
            public void Prism(Vector3 o, Quaternion q, Vector2[] prof, float[] hw, Color side, Func<int, Color> edge)
            {
                int n = prof.Length;
                var c = Vector2.zero;
                foreach (var p in prof) c += p;
                c /= n;
                float avg = 0;
                foreach (var h in hw) avg += h;
                avg /= n;
                Vector3 W(float x, Vector2 p) => o + q * new Vector3(x, p.y, p.x);
                foreach (float s in new[] { -1f, 1f })
                {
                    var nrm = q * new Vector3(s, 0, 0);
                    int ci = Vert(W(s * avg, c), nrm, side);
                    int first = v.Count;
                    for (int i = 0; i <= n; i++) Vert(W(s * hw[i % n], prof[i % n]), nrm, side);
                    for (int i = 0; i < n; i++) Tri(ci, first + i, first + i + 1);
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var d = prof[j] - prof[i];
                    var n2 = new Vector2(d.y, -d.x);
                    if (Vector2.Dot(n2, (prof[i] + prof[j]) * .5f - c) < 0) n2 = -n2;
                    Quad(W(-hw[i], prof[i]), W(-hw[j], prof[j]), W(hw[j], prof[j]), W(hw[i], prof[i]), q * new Vector3(0, n2.y, n2.x), edge(i));
                }
            }

            /// <summary>Roue : pneu à pans, flanc extérieur, jante claire. <paramref name="axis"/> pointe vers l'extérieur.</summary>
            public void Wheel(Vector3 c, Vector3 axis, float r, float width, int seg = 10)
            {
                axis.Normalize();
                var u = Vector3.up;
                var w = Vector3.Cross(axis, u).normalized;
                var tire = new Color(.045f, .045f, .05f);
                var rim = new Color(.6f, .62f, .65f);
                float ho = width * .5f;
                Vector3 Ring(float a, float rad, float off) => c + axis * off + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * rad;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg, am = (a0 + a1) * .5f;
                    Quad(Ring(a0, r, -ho), Ring(a1, r, -ho), Ring(a1, r, ho), Ring(a0, r, ho), u * Mathf.Cos(am) + w * Mathf.Sin(am), tire);
                    Quad(Ring(a0, r, ho), Ring(a1, r, ho), Ring(a1, r * .62f, ho), Ring(a0, r * .62f, ho), axis, tire);
                    TriFlat(c + axis * (ho + .015f), Ring(a0, r * .62f, ho + .01f), Ring(a1, r * .62f, ho + .01f), axis, rim);
                }
            }

            /// <summary>Corps de révolution le long de Z (fuselage, nacelle) : rayon et hauteur du centre par station.</summary>
            public void LoftZ(float[] z, float[] r, float[] y, int seg, Func<int, Color> ring, float x = 0)
            {
                int n = z.Length, start = v.Count;
                for (int i = 0; i < n; i++)
                {
                    int p = Mathf.Max(0, i - 1), q = Mathf.Min(n - 1, i + 1);
                    float dz = z[q] - z[p], dr = r[q] - r[p];
                    var col = ring(i);
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * Mathf.PI * 2 / seg;
                        var radial = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                        var normal = radial * dz - Vector3.forward * dr;
                        Vert(new Vector3(x, y[i], z[i]) + radial * r[i], normal.sqrMagnitude > 1e-8f ? normal.normalized : radial, col);
                    }
                }
                for (int i = 0; i + 1 < n; i++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a = start + i * (seg + 1) + s, b = a + 1, cc = a + seg + 1, d = cc + 1;
                        Tri(a, b, d);
                        Tri(a, d, cc);
                    }
                // Bouchons aux deux bouts.
                foreach (var (i, dir) in new[] { (0, -1f), (n - 1, 1f) })
                {
                    var center = new Vector3(x, y[i], z[i] + dir * r[i] * .4f);
                    for (int s = 0; s < seg; s++)
                    {
                        float a0 = s * Mathf.PI * 2 / seg, a1 = (s + 1) * Mathf.PI * 2 / seg;
                        TriFlat(center, new Vector3(x, y[i], z[i]) + new Vector3(Mathf.Sin(a0), Mathf.Cos(a0), 0) * r[i],
                            new Vector3(x, y[i], z[i]) + new Vector3(Mathf.Sin(a1), Mathf.Cos(a1), 0) * r[i], Vector3.forward * dir, ring(i));
                    }
                }
            }

            /// <summary>
            /// Surface portante effilée (aile, stabilisateur, dérive, mât) : emplanture et saumon donnés par leurs bords
            /// d'attaque et de fuite, épaisseur selon <paramref name="axis"/>, bord de fuite aminci.
            /// </summary>
            public void Fin(Vector3 rootLE, Vector3 rootTE, Vector3 tipLE, Vector3 tipTE, float rootThick, float tipThick, Vector3 axis, Color col)
            {
                axis.Normalize();
                Vector3 A(Vector3 p, float t, float s) => p + axis * (t * .5f * s);
                var rlT = A(rootLE, rootThick, 1); var rtT = A(rootTE, rootThick * .3f, 1); var tlT = A(tipLE, tipThick, 1); var ttT = A(tipTE, tipThick * .3f, 1);
                var rlB = A(rootLE, rootThick, -1); var rtB = A(rootTE, rootThick * .3f, -1); var tlB = A(tipLE, tipThick, -1); var ttB = A(tipTE, tipThick * .3f, -1);
                var lead = ((rootLE + tipLE) - (rootTE + tipTE)).normalized;
                var tip = ((tipLE + tipTE) - (rootLE + rootTE)).normalized;
                Quad(rlT, tlT, ttT, rtT, axis, col);
                Quad(rlB, tlB, ttB, rtB, -axis, col * .85f);
                Quad(rlT, tlT, tlB, rlB, lead, col);
                Quad(rtT, ttT, ttB, rtB, -lead, col * .9f);
                Quad(tlT, ttT, ttB, tlB, tip, col);
            }

            /// <summary>Disque lumineux rond tourné vers le joueur (feux d'obstacle, avion).</summary>
            public void Disc(Vector3 p, float radius, Color col, float emit, float blink = 0, int seg = 10)
            {
                var f = (Eye - p).normalized;
                var right = Vector3.Cross(Vector3.up, f).normalized * radius;
                var up = Vector3.Cross(f, right).normalized * radius;
                int c0 = Vert(p, f, col, emit, blink);
                int first = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2 / seg;
                    Vert(p + right * Mathf.Cos(a) + up * Mathf.Sin(a), f, col, emit, blink);
                }
                for (int s = 0; s < seg; s++) Tri(c0, first + s, first + s + 1);
            }

            /// <summary>Petit lampadaire générique (mât + tête au sodium + halo).</summary>
            public void Lamp(Vector3 b, float h = 8, bool onGround = true)
            {
                if (onGround) b.y = Height(b.x, b.z);
                var head = b + Vector3.up * h;
                Beam(b, head, .14f, SteelDark);
                Box(head, new Vector3(.4f, .14f, .4f), 0, Sodium, null, 2.4f);
                if (onGround) Pool(new Vector3(b.x, b.y + .05f, b.z), 5, Sodium, .18f, SurfaceColor);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetColors(c);
                m.SetUVs(0, u);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
