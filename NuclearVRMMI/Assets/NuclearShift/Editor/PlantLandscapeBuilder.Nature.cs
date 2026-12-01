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
    // PAYSAGE (partie 5/6) : berges du fleuve, forêts, villages éclairés et ciel étoilé.
    public static partial class PlantLandscapeBuilder
    {
        // ───────────────────────── Fleuve, arbres, villages ─────────────────────────

        static void Riverside(Kit k, Rng rng)
        {
            // Station de pompage sur la berge.
            Office(k, rng, 0, 137.5f, 17, 7, 8, 2, Concrete, .5f, Window);
            for (int i = 0; i < 3; i++) k.Lamp(new Vector3(-6 + i * 6, G, 132.5f), 6);
            for (int i = 0; i < 5; i++) Streak(k, -7 + i * 3.5f + R(rng, -.4f, .4f), Sodium, .35f);
            // Pont routier.
            float bx = -122, bz = RiverZ(bx);
            k.Box(new Vector3(bx, G + 1.6f, bz), new Vector3(9, .9f, 34), 0, ConcreteDark, Asphalt);
            foreach (float dz in new[] { -6f, 6f }) k.Box(new Vector3(bx, G - .5f, bz + dz), new Vector3(2.4f, 4, 2.4f), 0, ConcreteDark);
            foreach (float dx in new[] { -4.4f, 4.4f }) k.Beam(new Vector3(bx + dx, G + 2.6f, bz - 17), new Vector3(bx + dx, G + 2.6f, bz + 17), .12f, Steel);
            foreach (float dz in new[] { -10f, 10f })
            {
                k.Lamp(new Vector3(bx + 4.4f, G + 2.05f, bz + dz), 6, false);
                Streak(k, bx + 4.4f + R(rng, -.3f, .3f), Sodium, .35f);
            }
            // Reflet de la lune sur l'eau.
            float mx = 158 * Mathf.Tan(-24 * Mathf.Deg2Rad);
            for (int i = 0; i < 9; i++) Streak(k, mx + R(rng, -3, 3), new Color(.7f, .8f, 1f), .18f, R(rng, 1.5f, 4));
        }

        static void Streak(Kit k, float x, Color c, float emit, float width = .7f)
        {
            float z = RiverZ(x), y = WaterY + .03f, half = width * .5f;
            k.Quad(new Vector3(x - half, y, z - 8), new Vector3(x + half, y, z - 8), new Vector3(x + half, y, z + 6), new Vector3(x - half, y, z + 6), Vector3.up, c, emit);
        }

        static void Trees(Kit k, Rng rng)
        {
            int placed = 0;
            for (int attempt = 0; attempt < 12000 && placed < 950; attempt++)
            {
                float x = R(rng, -380, 380), z = R(rng, 12, 300);
                if (!Visible(x, z, 25)) continue;
                if (Mathf.Abs(x) < 118 && z < 146) continue;
                float dz = Mathf.Abs(z - RiverZ(x));
                if (dz < RiverHalf + 3.5f || OnRoad(x, z, 3)) continue;
                // Bosquets : bruit de densité, plus serré sur les berges et les collines.
                float density = Mathf.PerlinNoise(x * .02f + 7, z * .02f + 3) + (dz < 30 ? .35f : 0) + (z > 180 ? .2f : 0);
                if (rng.NextDouble() > density - .35f) continue;
                float y = Height(x, z) - .2f;
                float h = R(rng, 7, 14) * (z > 200 ? 1.3f : 1), r = h * R(rng, .22f, .3f);
                var o = new Vector3(x, y, z);
                if (rng.NextDouble() < .6)
                {
                    var c = Pine * R(rng, .85f, 1.2f);
                    if (z < 175) k.Lathe(o, new[] { 0, h * .18f, h * .18f, h }, new[] { r * .12f, r * .12f, r, 0 }, 6, i => i < 2 ? Trunk : c);
                    else k.Lathe(o, new[] { 0, h }, new[] { r, 0 }, 6, i => c);
                }
                else
                {
                    var c = Leaf * R(rng, .8f, 1.25f);
                    float cy = h * .55f;
                    k.Lathe(o, new[] { 0, cy - r * .6f, cy - r * .6f, cy + r * .1f, cy + r * .7f, cy + r * .95f },
                        new[] { r * .1f, r * .1f, r * .7f, r * 1.1f, r * .7f, 0 }, 6, i => i < 2 ? Trunk : c);
                }
                placed++;
            }
        }

        static void Villages(Kit k, Rng rng)
        {
            var spots = new[] { (-160f, 222f, 34, 36f), (-62f, 262f, 24, 28f), (112f, 244f, 32, 32f), (212f, 192f, 26, 28f), (36f, 205f, 12, 16f) };
            Color[] walls = { new Color(.62f, .58f, .52f), new Color(.7f, .67f, .6f), new Color(.5f, .48f, .45f) };
            foreach (var (cx, cz, count, spread) in spots)
            {
                for (int i = 0; i < count; i++)
                {
                    float x = cx + R(rng, -1, 1) * spread, z = cz + R(rng, -.6f, .6f) * spread;
                    if (Mathf.Abs(z - RiverZ(x)) < RiverHalf + 5 || !Visible(x, z, 60)) continue;
                    float y = Height(x, z), w = R(rng, 6, 10), d = R(rng, 7, 11), h = R(rng, 4, 7);
                    float yaw = R(rng, -25, 25);
                    k.Box(new Vector3(x, y + h * .5f - .4f, z), new Vector3(w, h, d), yaw, walls[rng.Next(walls.Length)], new Color(.35f, .22f, .18f));
                    if (rng.NextDouble() < .75) k.Dot(new Vector3(x + R(rng, -1.5f, 1.5f), y + h * .45f, z - d * .55f), 1.1f, Window, 1.4f);
                    if (rng.NextDouble() < .35) k.Dot(new Vector3(x + R(rng, -2, 2), y + h * .45f, z - d * .55f), 1, Window, 1.4f);
                }
                for (int i = 0; i < count / 3; i++)
                {
                    float x = cx + R(rng, -1, 1) * spread, z = cz + R(rng, -.5f, .5f) * spread;
                    k.Dot(new Vector3(x, Height(x, z) + 6, z), 1.3f, Sodium, 2.2f);
                }
            }
        }

        // ───────────────────────── Ciel ─────────────────────────

        static void Sky(Kit k, Rng rng)
        {
            const float Rs = 330;
            var center = new Vector3(0, G, 0);
            float[] elev = { -14, -2, 0, 1.5f, 4, 8, 13, 19, 27, 37, 49, 63, 77, 89 };
            // Dôme complet (360°) : depuis les points de vue du menu, on peut se retourner sans voir de vide noir.
            const int Seg = 40;
            const float A0 = -180, A1 = 180;
            Vector3 Dir(float az, float el)
            {
                float a = az * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
            }
            float Horizon(float el) => 1 - Mathf.Clamp01(Mathf.Sin(el * Mathf.Deg2Rad));
            int start = k.Count;
            foreach (float e in elev)
                for (int s = 0; s <= Seg; s++)
                {
                    var d = Dir(Mathf.Lerp(A0, A1, s / (float)Seg), e);
                    k.Vert(center + d * Rs, -d, new Color(Horizon(e), 0, 0));
                }
            for (int i = 0; i + 1 < elev.Length; i++)
                for (int s = 0; s < Seg; s++)
                {
                    int a = start + i * (Seg + 1) + s, b = a + 1, c = a + Seg + 1, d = c + 1;
                    k.Tri(a, b, d);
                    k.Tri(a, d, c);
                }
            // Étoiles (réparties uniformément sur la sphère), lune et halo.
            for (int i = 0; i < 560; i++)
            {
                float az = R(rng, A0 + 4, A1 - 4);
                float el = Mathf.Asin(Mathf.Lerp(Mathf.Sin(5 * Mathf.Deg2Rad), .995f, (float)rng.NextDouble())) * Mathf.Rad2Deg;
                float size = .5f + .7f * (float)(rng.NextDouble() * rng.NextDouble());
                float bright = .2f + .8f * (float)(rng.NextDouble() * rng.NextDouble());
                SkyDisc(k, center + Dir(az, el) * (Rs - 4), size, new Color(Horizon(el), bright, 0), new Color(Horizon(el), bright, 0), 4);
            }
            var moon = Dir(-24, 23);
            SkyDisc(k, center + moon * (Rs - 8), 26, new Color(Horizon(23), .16f, 0), new Color(Horizon(23), 0, 0), 16);
            SkyDisc(k, center + moon * (Rs - 10), 6.5f, new Color(Horizon(23), 1, 0), new Color(Horizon(23), .9f, 0), 16);
        }

        static void SkyDisc(Kit k, Vector3 p, float radius, Color middle, Color rim, int seg)
        {
            var inward = (new Vector3(0, G, 0) - p).normalized;
            var right = Vector3.Cross(Vector3.up, inward).normalized;
            var up = Vector3.Cross(inward, right).normalized;
            int c = k.Vert(p, inward, middle);
            int first = k.Count;
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2 / seg + Mathf.PI * .25f;
                k.Vert(p + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius, inward, rim);
            }
            for (int s = 0; s < seg; s++) k.Tri(c, first + s, first + s + 1);
        }

        static float R(Rng rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    }
}
