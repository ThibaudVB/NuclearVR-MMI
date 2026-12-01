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
    // PAYSAGE (partie 2/6) : relief du sol, fleuve et routes.
    public static partial class PlantLandscapeBuilder
    {
        // ───────────────────────── Terrain ─────────────────────────

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        static float RiverZ(float x) => 158 + 5 * Mathf.Sin(x * .013f + .6f);
        static bool InSite(float x, float z) => Mathf.Abs(x) < 112 && z > -95 && z < 141;
        // Dans le champ de la baie vitrée (avec marge pour se pencher) et à l'intérieur du dôme de ciel.
        static bool Visible(float x, float z, float margin = 30) => Mathf.Abs(x) < z * 1.35f + margin && x * x + z * z < 316 * 316;

        static float Height(float x, float z)
        {
            if (InSite(x, z)) return G;
            float h = .6f * Mathf.PerlinNoise(x * .05f + 20, z * .05f + 20);
            h += Smooth(Mathf.InverseLerp(176, 245, z)) *
                 (6 + 32 * Mathf.PerlinNoise(x * .009f + 4.2f, z * .011f + 1.3f) + 8 * Mathf.PerlinNoise(x * .035f + 9, z * .035f));
            h += Smooth(Mathf.InverseLerp(140, 260, Mathf.Abs(x))) * Smooth(Mathf.InverseLerp(30, 110, z)) *
                 (10 + 22 * Mathf.PerlinNoise(x * .012f + 2, z * .012f + 5));
            float dz = Mathf.Abs(z - RiverZ(x));
            h = Mathf.Lerp(h, -1.7f, Smooth(Mathf.InverseLerp(RiverHalf + 4, RiverHalf - 1, dz)));
            return G + h;
        }

        static bool OnRoad(float x, float z, float margin)
        {
            var p = new Vector2(x, z);
            foreach (var (a, b, w) in roads)
            {
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < w * .5f + margin) return true;
            }
            foreach (var r in pads) if (r.Contains(p)) return true;
            return false;
        }

        static Color GroundColor(float x, float z)
        {
            float n = Mathf.PerlinNoise(x * .07f + 11, z * .07f + 3) - .5f;
            if (InSite(x, z)) return Gravel * (1 + n * .06f);
            if (Mathf.Abs(z - RiverZ(x)) < RiverHalf + 5) return Mud * (1 + n * .2f);
            return Color.Lerp(Grass, GrassFar, Mathf.InverseLerp(170, 320, z)) * (1 + n * .45f);
        }

        static Color SurfaceColor(float x, float z)
        {
            if (OnRoad(x, z, 0)) return Asphalt;
            return GroundColor(x, z);
        }

        static void Terrain(Kit k)
        {
            var xs = new List<float>();
            for (float x = -420; x <= 420; x += 10) xs.Add(x);
            var zs = new List<float>();
            // Le sol fait tout le tour (cercle de 316 m) : il est visible quand le joueur est projeté
            // dans les airs pendant la fusion, et depuis les points de vue du menu principal.
            for (float z = -317; z < 143; z += 10) zs.Add(z);
            for (float z = 143; z < 180; z += 3) zs.Add(z);
            for (float z = 180; z <= 340; z += 8) zs.Add(z);
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < zs.Count; j++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f;
                    if (cx * cx + cz * cz > 316 * 316) continue;
                    var p00 = new Vector3(x0, Height(x0, z0), z0);
                    var p10 = new Vector3(x1, Height(x1, z0), z0);
                    var p11 = new Vector3(x1, Height(x1, z1), z1);
                    var p01 = new Vector3(x0, Height(x0, z1), z1);
                    var n = Vector3.Cross((p01 - p00) + (p11 - p10), (p10 - p00) + (p11 - p01));
                    k.Quad(p00, p10, p11, p01, n, GroundColor((x0 + x1) * .5f, (z0 + z1) * .5f));
                }
            // Fleuve : bande d'eau qui suit le méandre.
            for (float x = -420; x < 420; x += 10)
            {
                if (!Visible(x + 5, 158, 60)) continue;
                float za = RiverZ(x), zb = RiverZ(x + 10), w = RiverHalf + 2.5f;
                k.Quad(new Vector3(x, WaterY, za - w), new Vector3(x + 10, WaterY, zb - w), new Vector3(x + 10, WaterY, zb + w),
                    new Vector3(x, WaterY, za + w), Vector3.up, Water);
            }
        }

        static Vector3 At(Vector2 p, float lift) => new Vector3(p.x, Height(p.x, p.y) + (InSite(p.x, p.y) ? lift : lift + .3f), p.y);

        static void Road(Kit k, Vector2 a, Vector2 b, float width, bool center, bool edges = true)
        {
            roads.Add((a, b, width));
            var dir = b - a;
            float len = dir.magnitude;
            dir /= len;
            var side = new Vector2(-dir.y, dir.x);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / 6));
            for (int i = 0; i < steps; i++)
            {
                var p0 = a + dir * (len * i / steps);
                var p1 = a + dir * (len * (i + 1) / steps);
                k.Quad(At(p0 + side * width * .5f, .04f), At(p1 + side * width * .5f, .04f), At(p1 - side * width * .5f, .04f),
                    At(p0 - side * width * .5f, .04f), Vector3.up, Asphalt);
                if (center && i % 2 == 0) Stripe(k, p0, p1, Vector2.zero, side, .14f);
                if (edges)
                {
                    Stripe(k, p0, p1, side * (width * .5f - .35f), side, .12f);
                    Stripe(k, p0, p1, -side * (width * .5f - .35f), side, .12f);
                }
            }
        }

        static void Stripe(Kit k, Vector2 p0, Vector2 p1, Vector2 offset, Vector2 side, float w)
        {
            var s = side * (w * .5f);
            k.Quad(At(p0 + offset + s, .055f), At(p1 + offset + s, .055f), At(p1 + offset - s, .055f), At(p0 + offset - s, .055f), Vector3.up, Paint);
        }

        static void Roads(Kit near, Kit plant, Kit far)
        {
            Road(near, new Vector2(-112, 32.5f), new Vector2(112, 32.5f), 6.5f, true);
            Road(near, new Vector2(0, 35.5f), new Vector2(0, 38.5f), 6, false, false);
            Road(near, new Vector2(12.5f, 28), new Vector2(12.5f, 29.5f), 5, false, false);
            Road(plant, new Vector2(-112, 102.5f), new Vector2(112, 102.5f), 6, true);
            Road(plant, new Vector2(-88, 35.5f), new Vector2(-88, 99.5f), 6, true);
            Road(plant, new Vector2(88, 35.5f), new Vector2(88, 50), 6, true);
            Road(far, new Vector2(-110, 105.5f), new Vector2(-122, 138), 6, true);
            Road(far, new Vector2(-122, 176), new Vector2(-140, 230), 6, true);
            Road(far, new Vector2(-140, 230), new Vector2(-175, 262), 6, true);
            // Parking du personnel et aire du poste électrique.
            pads.Add(new Rect(4, 14, 22, 14));
            pads.Add(new Rect(76, 64, 40, 35));
            pads.Add(new Rect(-11, 19, 16, 8));
            near.Quad(new Vector3(4, G + .035f, 14), new Vector3(26, G + .035f, 14), new Vector3(26, G + .035f, 28), new Vector3(4, G + .035f, 28), Vector3.up, Asphalt);
            plant.Quad(new Vector3(76, G + .03f, 64), new Vector3(116, G + .03f, 64), new Vector3(116, G + .03f, 99), new Vector3(76, G + .03f, 99), Vector3.up, Yard);
        }

    }
}
