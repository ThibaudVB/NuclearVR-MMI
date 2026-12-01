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
    // PAYSAGE (partie 4/6) : bâtiments de la centrale : réacteurs, salles des machines, tours, grue, poste électrique, lignes THT.
    public static partial class PlantLandscapeBuilder
    {
        // ───────────────────────── Bâtiments ─────────────────────────

        static void Windows(Kit k, Rng rng, Vector3 face, Vector3 normal, Vector3 along, float width, float y0, int floors, float floorH,
            float spacing, float w, float h, float lit, Color light, float emit = 1.1f)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt(width / spacing));
            var hu = along * (w * .5f);
            var hv = Vector3.up * (h * .5f);
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < cols; c++)
                {
                    var p = face + along * ((c - (cols - 1) * .5f) * spacing) + Vector3.up * (y0 + f * floorH) + normal * .06f;
                    bool on = rng.NextDouble() < lit;
                    k.Quad(p - hu - hv, p + hu - hv, p + hu + hv, p - hu + hv, normal, on ? light : Glass, on ? emit : 0);
                }
        }

        static void Office(Kit k, Rng rng, float x, float z, float w, float d, float h, int floors, Color wall, float lit, Color light)
        {
            k.Block(x, z, w, d, h, wall, Roof);
            k.Block(x, z, w + .3f, d + .3f, .45f, ConcreteDark, Roof, G + h);
            float fh = h / floors;
            Windows(k, rng, new Vector3(x, G, z - d * .5f), Vector3.back, Vector3.right, w - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            Windows(k, rng, new Vector3(x + w * .5f, G, z), Vector3.right, Vector3.forward, d - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            Windows(k, rng, new Vector3(x - w * .5f, G, z), Vector3.left, Vector3.forward, d - 1.5f, fh * .55f, floors, fh, 2.4f, 1.5f, 1.25f, lit, light);
            for (int i = 0; i < 3; i++)
                k.Block(x + R(rng, -.35f, .35f) * w, z + R(rng, -.3f, .3f) * d, R(rng, 1.5f, 3), R(rng, 1.5f, 3), R(rng, .8f, 1.6f), SteelDark, Steel, G + h + .45f);
        }

        static void Gable(Kit k, float x, float z, float w, float d, float y, float rise, Color roof, Color wall)
        {
            Vector3 fl = new Vector3(x - w * .5f, y, z - d * .5f), fr = new Vector3(x + w * .5f, y, z - d * .5f),
                bl = new Vector3(x - w * .5f, y, z + d * .5f), br = new Vector3(x + w * .5f, y, z + d * .5f),
                rl = new Vector3(x - w * .5f, y + rise, z), rr = new Vector3(x + w * .5f, y + rise, z);
            k.Quad(fl, fr, rr, rl, new Vector3(0, d * .5f, -rise), roof);
            k.Quad(bl, br, rr, rl, new Vector3(0, d * .5f, rise), roof);
            k.TriFlat(fl, bl, rl, Vector3.left, wall);
            k.TriFlat(fr, br, rr, Vector3.right, wall);
        }

        static void Warehouse(Kit k, Rng rng, float x, float z, float w, float d, float h)
        {
            var wall = rng.NextDouble() < .5 ? new Color(.55f, .52f, .46f) : new Color(.42f, .48f, .5f);
            k.Block(x, z, w, d, h, wall, Roof);
            Gable(k, x, z, w, d, G + h, 2, Roof, wall);
            for (float px = x - w * .5f + 2; px <= x + w * .5f - 2; px += 2)
                k.Box(new Vector3(px, G + h * .5f, z - d * .5f - .05f), new Vector3(.12f, h, .1f), 0, wall * .8f);
            k.Quad(new Vector3(x - 2.5f, G, z - d * .5f - .1f), new Vector3(x + 2.5f, G, z - d * .5f - .1f),
                new Vector3(x + 2.5f, G + 4.5f, z - d * .5f - .1f), new Vector3(x - 2.5f, G + 4.5f, z - d * .5f - .1f), Vector3.back, Window, .55f);
            k.Box(new Vector3(x, G + 5.2f, z - d * .5f - .4f), new Vector3(.6f, .15f, .4f), 0, Sodium, null, 2.2f);
            k.Pool(new Vector3(x, G + .045f, z - d * .5f - 2.5f), 4.5f, Sodium, .2f, SurfaceColor);
        }

        static void Units(Kit k, Rng rng)
        {
            // Les deux tranches encadrent la baie : l'axe central reste ouvert sur les tours et l'horizon.
            foreach (int side in new[] { -1, 1 })
            {
                Reactor(k, side * 61, 52);
                TurbineHall(k, rng, side * 36, 48, 18, 20, 16);
                Office(k, rng, side * 79, 34, 10, 9, 13, 4, Concrete, .3f, WindowCool);
                Stack(k, side * 52, 70, 48, side == 1 ? .2f : .6f);
                // Galerie de tuyauteries entre réacteur et salle des machines.
                k.Box(new Vector3(side * 45.8f, G + 9, 50), new Vector3(3, 2.2f, 4), 0, ConcreteDark, Roof);
            }
            // Petit bâtiment électrique bas au centre, sans boucher la vue.
            Office(k, rng, 0, 52, 14, 8, 5, 1, Beige, .5f, Window);
        }

        static void Reactor(Kit k, float x, float z)
        {
            const float Rr = 11, H = 20;
            var hs = new List<float> { 0, H - 1.4f, H - 1.4f, H };
            var rs = new List<float> { Rr, Rr, Rr + .25f, Rr + .25f };
            for (int i = 1; i <= 9; i++)
            {
                float a = i / 9f * Mathf.PI * .5f;
                hs.Add(H + Rr * Mathf.Sin(a));
                rs.Add(Rr * Mathf.Cos(a));
            }
            var o = new Vector3(x, G, z);
            k.Lathe(o, hs.ToArray(), rs.ToArray(), 36, i => i == 2 || i == 3 ? ConcreteDark : Color.Lerp(Concrete, Concrete * .93f, i / 12f));
            // Bâtiment annulaire autour du pied de l'enceinte.
            k.Lathe(o, new[] { 0f, 7, 7 }, new[] { Rr + 3.5f, Rr + 3.5f, Rr }, 36, i => i == 2 ? Roof : Beige);
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2 / 18;
                var p = o + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (Rr + 3.56f) + Vector3.up * 4.2f;
                var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var t = Vector3.Cross(Vector3.up, n) * .7f;
                bool lit = i % 3 != 0;
                k.Quad(p - t - Vector3.up * .5f, p + t - Vector3.up * .5f, p + t + Vector3.up * .5f, p - t + Vector3.up * .5f, n, lit ? WindowCool : Glass, lit ? .8f : 0);
            }
            // Sas d'accès matériel face au joueur.
            k.Box(o + new Vector3(0, 9, -Rr - .6f), new Vector3(5.5f, 5.5f, 1.6f), 0, ConcreteDark);
            // Feux d'obstacle au sommet.
            k.Box(o + Vector3.up * (H + Rr + .3f), new Vector3(.7f, .6f, .7f), 0, RedLight, null, 3, .1f + x * .001f);        }

        static void TurbineHall(Kit k, Rng rng, float x, float z, float w, float d, float h)
        {
            k.Block(x, z, w, d, h, Cladding, CladdingRoof);
            Gable(k, x, z, w, d, G + h, 2.6f, CladdingRoof, Cladding);
            for (float px = x - w * .5f + 1.4f; px < x + w * .5f - 1; px += 2.2f)
            {
                bool lit = rng.NextDouble() < .75;
                var p = new Vector3(px, G + h - 2.4f, z - d * .5f - .06f);
                k.Quad(p + new Vector3(-.9f, -1.1f, 0), p + new Vector3(.9f, -1.1f, 0), p + new Vector3(.9f, 1.1f, 0), p + new Vector3(-.9f, 1.1f, 0),
                    Vector3.back, lit ? WindowCool : Glass, lit ? .9f : 0);
            }
            for (float px = x - w * .5f + 4; px < x + w * .5f; px += 4)
                k.Box(new Vector3(px, G + h * .5f - 1.5f, z - d * .5f - .1f), new Vector3(.18f, h - 3, .2f), 0, Cladding * .75f);
            k.Quad(new Vector3(x - 3, G, z - d * .5f - .08f), new Vector3(x + 3, G, z - d * .5f - .08f), new Vector3(x + 3, G + 7, z - d * .5f - .08f),
                new Vector3(x - 3, G + 7, z - d * .5f - .08f), Vector3.back, new Color(.2f, .23f, .26f));
            k.Box(new Vector3(x, G + 7.6f, z - d * .5f - .4f), new Vector3(.7f, .16f, .5f), 0, Sodium, null, 2.2f);
        }

        static void Transformer(Kit k, float x, float z)
        {
            k.Block(x, z, 7, 5, 4.6f, Olive, Olive * .85f);
            for (int i = 0; i < 6; i++) k.Box(new Vector3(x - 2.5f + i, G + 2.2f, z - 2.9f), new Vector3(.12f, 3.4f, .8f), 0, Olive * .8f);
            for (int i = 0; i < 3; i++)
            {
                var b = new Vector3(x - 2 + i * 2, G + 4.6f, z);
                k.Beam(b, b + new Vector3(0, 2.4f, -.4f), .3f, Insulator);
            }
            k.Block(x, z, 9, 7, .3f, ConcreteDark);
        }

        static void Stack(Kit k, float x, float z, float H, float phase)
        {
            var hs = new List<float>();
            var rs = new List<float>();
            var cs = new List<Color>();
            void Ring(float y, Color c) { hs.Add(y); rs.Add(Mathf.Lerp(2f, 1.35f, y / H)); cs.Add(c); }
            Ring(0, Concrete);
            Ring(H - 15, Concrete);
            for (int b = 0; b < 5; b++) { var c = b % 2 == 0 ? Red : White; Ring(H - 15 + b * 3, c); Ring(H - 12 + b * 3, c); }
            hs.Add(H); rs.Add(.9f); cs.Add(Interior);
            k.Lathe(new Vector3(x, G, z), hs.ToArray(), rs.ToArray(), 14, i => cs[i]);
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * Mathf.PI / 6, a1 = (i + 1) * Mathf.PI / 6;
                k.Beam(new Vector3(x + Mathf.Sin(a0) * 2.4f, G + H - 7, z + Mathf.Cos(a0) * 2.4f), new Vector3(x + Mathf.Sin(a1) * 2.4f, G + H - 7, z + Mathf.Cos(a1) * 2.4f), .12f, SteelDark);
            }
            foreach (float y in new[] { H + .2f, H * .55f })
                for (int i = 0; i < 2; i++)
                    k.Box(new Vector3(x + (i == 0 ? -1.6f : 1.6f), G + y, z - .4f), new Vector3(.45f, .45f, .45f), 0, RedLight, null, 3, phase);        }

        static Vector3 CoolingTower(Kit k, Rng rng, float x, float z, float s)
        {
            float[] f = { 0, .1f, .3f, .46f, .6f, .73f, .86f, .95f, 1 };
            float[] rr = { 14.4f, 13.6f, 11.6f, 10.4f, 9.95f, 9.6f, 10.2f, 10.8f, 11.2f };
            float H = 35.2f * s, leg = 2.8f * s;
            var hs = new float[f.Length];
            var rs = new float[f.Length];
            var cs = new Color[f.Length];
            for (int i = 0; i < f.Length; i++)
            {
                hs[i] = leg + f[i] * (H - leg);
                rs[i] = rr[i] * s;
                cs[i] = Color.Lerp(TowerC, TowerStain, Smooth(Mathf.InverseLerp(.55f, 1, f[i]))) * R(rng, .96f, 1.04f);
            }
            var o = new Vector3(x, G, z);
            // Coque éclairée par des projecteurs au pied : lumineuse en bas, plus sombre vers le sommet.
            k.Lathe(o, hs, rs, 44, i => cs[i] * 1.15f, 0, i => Mathf.Lerp(.55f, .12f, f[i]));
            k.Lathe(o, new[] { H, H + .5f, H + .5f }, new[] { rs[rs.Length - 1], rs[rs.Length - 1] + .15f, rs[rs.Length - 1] - .3f }, 44, i => ConcreteDark);            float r0 = rs[0];
            for (int j = 0; j < 40; j++)
            {
                float a = j * Mathf.PI * 2 / 40, da = Mathf.PI / 40;
                Vector3 P(float ang, float y) => o + new Vector3(Mathf.Sin(ang) * r0, y, Mathf.Cos(ang) * r0);
                k.Beam(P(a, 0), P(a + da, leg + .2f), .5f * s, ConcreteDark);
                k.Beam(P(a, 0), P(a - da, leg + .2f), .5f * s, ConcreteDark);
            }
            k.Lathe(o, new[] { 0f, leg + .3f, leg + .3f }, new[] { r0 * .9f, r0 * .9f, 0 }, 24, i => Interior);
            k.Lathe(o, new[] { 0f, .9f, .9f }, new[] { r0 + 2, r0 + 2, r0 + 1.4f }, 44, i => ConcreteDark);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f + Mathf.PI * .25f;
                k.Box(o + new Vector3(Mathf.Sin(a) * (rs[rs.Length - 1] + .3f), H + .7f, Mathf.Cos(a) * (rs[rs.Length - 1] + .3f)),
                    new Vector3(.8f, .7f, .8f), 0, RedLight, null, 3, .35f + i * .02f);
            }
            return new Vector3(x, G + H, z);
        }

        static void WaterTower(Kit k, float x, float z)
        {
            var o = new Vector3(x, G, z);
            k.Lathe(o, new[] { 0f, 22 }, new[] { 2.8f, 2.3f }, 18, i => Concrete);
            k.Lathe(o, new[] { 22f, 24.5f, 28.5f, 30.8f, 31.8f, 32.6f }, new[] { 2.3f, 6.8f, 8.8f, 8.8f, 6.2f, 0 }, 28,
                i => i == 3 ? new Color(.45f, .58f, .66f) : White * .92f);
            k.Box(o + Vector3.up * 33, new Vector3(.6f, .6f, .6f), 0, RedLight, null, 3, .7f);
            k.Lamp(o + new Vector3(0, 1, -3.2f));
        }

        static void Crane(Kit k, float x, float z, float H, float jib, float counter, float yawDeg)
        {
            const float m = .95f;
            var b = new Vector3(x, G, z);
            Vector3 C(int i, float y) => b + new Vector3((i == 0 || i == 3) ? -m : m, y, i < 2 ? -m : m);
            for (int i = 0; i < 4; i++) k.Beam(C(i, 0), C(i, H), .22f, Yellow);
            for (float y = 0; y < H - .1f; y += 3)
                for (int i = 0; i < 4; i++)
                    k.Beam(C(i, y), C((i + 1) % 4, y + 3), .1f, Yellow);
            var dir = Quaternion.Euler(0, yawDeg, 0) * Vector3.right;
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            var t = b + Vector3.up * H;
            // Flèche (treillis triangulaire) et contre-flèche.
            Vector3 L(float d) => t + dir * d + side * .8f;
            Vector3 Rt(float d) => t + dir * d - side * .8f;
            Vector3 Up(float d) => t + dir * d + Vector3.up * Mathf.Lerp(1.9f, .5f, Mathf.Clamp01(d / jib));
            k.Beam(L(-counter), L(jib), .14f, Yellow);
            k.Beam(Rt(-counter), Rt(jib), .14f, Yellow);
            k.Beam(Up(0), Up(jib), .14f, Yellow);
            for (float d = 0; d < jib; d += 3)
            {
                k.Beam(L(d), Up(d + 1.5f), .07f, Yellow);
                k.Beam(Rt(d), Up(d + 1.5f), .07f, Yellow);
                k.Beam(L(d), Rt(d + 3), .06f, Yellow);
            }
            var apex = t + Vector3.up * 8;
            for (int i = 0; i < 4; i++) k.Beam(C(i, H), apex, .14f, Yellow);
            k.Beam(apex, Up(jib * .65f), .05f, SteelDark);
            k.Beam(apex, L(-counter) - side * .8f, .05f, SteelDark);
            k.Box(t - dir * (counter - 2.2f) + Vector3.down * 1.4f, new Vector3(2.6f, 3, 2.6f), yawDeg, ConcreteDark);
            k.Box(t + dir * 1.6f + Vector3.down * 1.2f, new Vector3(2, 2.2f, 2), yawDeg, White);
            k.Quad(t + dir * 2.61f + Vector3.down * 1.6f - side * .7f, t + dir * 2.61f + Vector3.down * 1.6f + side * .7f,
                t + dir * 2.61f + Vector3.down * .5f + side * .7f, t + dir * 2.61f + Vector3.down * .5f - side * .7f, dir, Window, .8f);
            var trolley = t + dir * jib * .62f;
            k.Beam(trolley, new Vector3(trolley.x, G + 20, trolley.z), .05f, SteelDark);
            k.Box(new Vector3(trolley.x, G + 19.5f, trolley.z), new Vector3(.6f, 1, .4f), yawDeg, Yellow);
            k.Box(apex + Vector3.up * .3f, new Vector3(.6f, .6f, .6f), 0, RedLight, null, 3, .5f);
            k.Box(Up(jib) + Vector3.up * .3f, new Vector3(.5f, .5f, .5f), 0, RedLight, null, 3, .55f);        }

        static void Switchyard(Kit k, Rng rng)
        {
            float[] rows = { 68, 82, 96 };
            foreach (float z in rows)
            {
                for (float x = 78; x <= 114; x += 9) k.Beam(new Vector3(x, G, z), new Vector3(x, G + 14, z), .45f, Steel);
                k.Beam(new Vector3(77.5f, G + 14, z), new Vector3(114.5f, G + 14, z), .5f, Steel);
                k.Beam(new Vector3(77.5f, G + 11, z), new Vector3(114.5f, G + 11, z), .3f, Steel);
            }
            for (float x = 82.5f; x <= 110; x += 9)
                for (int r = 0; r < 2; r++)
                    k.Catenary(new Vector3(x, G + 11, rows[r]), new Vector3(x, G + 11, rows[r + 1]), .8f, SteelDark);
            for (float x = 80; x <= 113; x += 4)
                foreach (float z in new[] { 72f, 76, 86, 90 })
                {
                    var b = new Vector3(x, G, z);
                    k.Beam(b, b + Vector3.up * 3.6f, .32f, Insulator);
                    k.Box(b + Vector3.up * 3.8f, new Vector3(.7f, .4f, .7f), 0, Steel);
                }
            foreach (float x in new[] { 96f, 108 }) Transformer(k, x, 58);
            for (float x = 78; x <= 116; x += 19) k.Lamp(new Vector3(x, G, 65));
            k.Lamp(new Vector3(117, G, 82));
        }

        static void Pylon(Kit k, Vector3 b, Vector3 forward, out Vector3[] attach)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            float th = Mathf.Max(1, Vector3.Distance(b, Eye) / 70);
            Vector3 P(int sx, int sz, float t)
            {
                float half = Mathf.Lerp(3.4f, .9f, t);
                return b + right * (sx * half) + forward * (sz * half) + Vector3.up * (27 * t);
            }
            int[,] corners = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
            for (int i = 0; i < 4; i++) k.Beam(P(corners[i, 0], corners[i, 1], 0), P(corners[i, 0], corners[i, 1], 1), .34f * th, Steel);
            float[] bands = { 0, .26f, .5f, .74f, 1 };
            for (int f = 0; f < 4; f++)
            {
                int ax = corners[f, 0], az = corners[f, 1], bx = corners[(f + 1) % 4, 0], bz = corners[(f + 1) % 4, 1];
                for (int s = 0; s + 1 < bands.Length; s++)
                {
                    k.Beam(P(ax, az, bands[s]), P(bx, bz, bands[s + 1]), .13f * th, Steel);
                    k.Beam(P(bx, bz, bands[s]), P(ax, az, bands[s + 1]), .13f * th, Steel);
                }
            }
            var top = b + Vector3.up * 31;
            for (int i = 0; i < 4; i++) k.Beam(P(corners[i, 0], corners[i, 1], 1), top, .2f * th, Steel);
            var low = b + Vector3.up * 20.5f;
            var high = b + Vector3.up * 25.5f;
            k.Beam(low - right * 8, low + right * 8, .3f * th, Steel);
            k.Beam(high - right * 6, high + right * 6, .26f * th, Steel);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    k.Beam(low + right * (sx * 8), P(sx, sz, .62f), .12f * th, Steel);
                    k.Beam(high + right * (sx * 6), P(sx, sz, .86f), .12f * th, Steel);
                }
            attach = new Vector3[5];
            int a = 0;
            foreach (var (arm, half) in new[] { (low, 7.6f), (high, 5.6f) })
                foreach (int sx in new[] { -1, 1 })
                {
                    var end = arm + right * (sx * half);
                    k.Beam(end, end + Vector3.down * 2.3f, .2f * th, Insulator);
                    attach[a++] = end + Vector3.down * 2.3f;
                }
            attach[4] = top;
        }

        static Vector3[] PowerLine(Kit k, Vector2[] route, Vector3[] start, Vector2? before = null)
        {
            var prev = start;
            for (int i = 0; i < route.Length; i++)
            {
                var inDir = i > 0 ? route[i] - route[i - 1] : before.HasValue ? route[0] - before.Value : route[1] - route[0];
                var outDir = i + 1 < route.Length ? route[i + 1] - route[i] : inDir;
                var dir = inDir.normalized + outDir.normalized;
                var b = new Vector3(route[i].x, Height(route[i].x, route[i].y) - .2f, route[i].y);
                Pylon(k, b, new Vector3(dir.x, 0, dir.y), out var attach);
                if (prev != null)
                    for (int w = 0; w < attach.Length && w < prev.Length; w++)
                        k.Catenary(prev[w], attach[w], w == 4 ? 2.5f : 4f, SteelDark);
                prev = attach;
            }
            return prev;
        }

        static void PowerLines(Kit plant, Kit far)
        {
            var gantry = new[]
            {
                new Vector3(114.5f, G + 13.6f, 78), new Vector3(114.5f, G + 13.6f, 80), new Vector3(114.5f, G + 13.6f, 84),
                new Vector3(114.5f, G + 13.6f, 86), new Vector3(114.5f, G + 14.2f, 82),
            };
            var right = PowerLine(plant, new[] { new Vector2(132, 100), new Vector2(146, 132) }, gantry);
            PowerLine(far, new[] { new Vector2(160, 172), new Vector2(174, 212), new Vector2(186, 248) }, right, new Vector2(146, 132));
            var left = PowerLine(plant, new[] { new Vector2(-96, 40), new Vector2(-110, 82), new Vector2(-126, 128) }, null);
            PowerLine(far, new[] { new Vector2(-142, 176), new Vector2(-158, 218), new Vector2(-172, 256) }, left, new Vector2(-126, 128));
        }

        static void Warehouses(Kit k, Rng rng)
        {
            Warehouse(k, rng, -72, 70, 26, 16, 10);
            Warehouse(k, rng, -76, 92, 18, 12, 8);
            Warehouse(k, rng, 30, 92, 14, 10, 7);
            Color[] boxes = { new Color(.15f, .3f, .55f), new Color(.6f, .14f, .1f), new Color(.75f, .45f, .12f), new Color(.3f, .45f, .3f) };
            for (int i = 0; i < 8; i++) k.Block(-56, 76 + i * 2.7f, 6.06f, 2.44f, 2.6f, boxes[rng.Next(boxes.Length)], null, G + (i % 3 == 0 ? 2.6f : 0));
            for (float z = 50; z <= 98; z += 16) k.Lamp(new Vector3(-92, G, z));
            for (float x = -98; x <= 98; x += 16) k.Lamp(new Vector3(x, G, 99));
        }

    }
}
