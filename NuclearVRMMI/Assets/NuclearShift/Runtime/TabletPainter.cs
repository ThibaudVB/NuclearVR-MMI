using System;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Petit moteur de dessin 2D (formes anti-aliasées par distance signée) pour l'écran de la tablette.
    /// Coordonnées en pixels, origine en haut à gauche, angles en degrés dans le sens horaire depuis « midi ».
    /// </summary>
    internal sealed class TabletPainter
    {
        /// <summary>Taille de l'image en pixels réels (logique × <see cref="S"/>).</summary>
        public readonly int W, H;
        /// <summary>Suréchantillonnage : on dessine en coordonnées logiques, l'image fait S fois plus de pixels.</summary>
        public readonly int S;
        public readonly Color32[] Pixels;

        public TabletPainter(int width, int height, int scale = 1)
        {
            S = Mathf.Max(1, scale);
            W = width * S;
            H = height * S;
            Pixels = new Color32[W * H];
        }

        public void Clear(Color c)
        {
            Color32 c32 = c;
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = c32;
        }

        /// <summary>Remplit le dégradé vertical de <paramref name="top"/> à <paramref name="bottom"/>.</summary>
        public void Gradient(Color top, Color bottom)
        {
            for (int y = 0; y < H; y++)
            {
                Color32 c = Color.Lerp(top, bottom, y / (float)(H - 1));
                int row = (H - 1 - y) * W;
                for (int x = 0; x < W; x++) Pixels[row + x] = c;
            }
        }

        void Shape(float x0, float y0, float x1, float y1, Func<float, float, float> distance, Color color)
        {
            // Bornes et distances en coordonnées logiques, converties en pixels réels.
            float inv = 1f / S;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 * S - 1)), iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 * S - 1));
            int ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1 * S + 1)), iy1 = Mathf.Min(H - 1, Mathf.CeilToInt(y1 * S + 1));
            for (int y = iy0; y <= iy1; y++)
            {
                int row = (H - 1 - y) * W;
                for (int x = ix0; x <= ix1; x++)
                {
                    float coverage = Mathf.Clamp01(.5f - distance((x + .5f) * inv, (y + .5f) * inv) * S) * color.a;
                    if (coverage <= 0) continue;
                    var d = Pixels[row + x];
                    Pixels[row + x] = new Color32(
                        (byte)(d.r + (color.r * 255 - d.r) * coverage),
                        (byte)(d.g + (color.g * 255 - d.g) * coverage),
                        (byte)(d.b + (color.b * 255 - d.b) * coverage), 255);
                }
            }
        }

        public void RoundRect(float x, float y, float w, float h, float radius, Color color)
        {
            float cx = x + w * .5f, cy = y + h * .5f, hw = w * .5f, hh = h * .5f;
            radius = Mathf.Min(radius, Mathf.Min(hw, hh));
            Shape(x, y, x + w, y + h, (px, py) =>
            {
                float qx = Mathf.Abs(px - cx) - (hw - radius), qy = Mathf.Abs(py - cy) - (hh - radius);
                float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
            }, color);
        }

        public void RoundRectOutline(float x, float y, float w, float h, float radius, float thickness, Color color)
        {
            float cx = x + w * .5f, cy = y + h * .5f, hw = w * .5f, hh = h * .5f;
            radius = Mathf.Min(radius, Mathf.Min(hw, hh));
            Shape(x, y, x + w, y + h, (px, py) =>
            {
                float qx = Mathf.Abs(px - cx) - (hw - radius), qy = Mathf.Abs(py - cy) - (hh - radius);
                float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                return Mathf.Abs(d + thickness * .5f) - thickness * .5f;
            }, color);
        }

        public void Circle(float cx, float cy, float r, Color color) =>
            Shape(cx - r, cy - r, cx + r, cy + r, (px, py) => new Vector2(px - cx, py - cy).magnitude - r, color);

        public void Ring(float cx, float cy, float r, float thickness, Color color)
        {
            float o = r + thickness;
            Shape(cx - o, cy - o, cx + o, cy + o, (px, py) => Mathf.Abs(new Vector2(px - cx, py - cy).magnitude - r) - thickness * .5f, color);
        }

        public void Line(float ax, float ay, float bx, float by, float thickness, Color color)
        {
            float t = thickness * .5f;
            var a = new Vector2(ax, ay);
            var ab = new Vector2(bx - ax, by - ay);
            float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            Shape(Mathf.Min(ax, bx) - t, Mathf.Min(ay, by) - t, Mathf.Max(ax, bx) + t, Mathf.Max(ay, by) + t, (px, py) =>
            {
                var p = new Vector2(px, py) - a;
                float h = Mathf.Clamp01(Vector2.Dot(p, ab) / len2);
                return (p - ab * h).magnitude - t;
            }, color);
        }

        /// <summary>Point sur un cercle : angle en degrés, sens horaire depuis midi.</summary>
        public static Vector2 Polar(float cx, float cy, float r, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(cx + Mathf.Sin(a) * r, cy - Mathf.Cos(a) * r);
        }

        /// <summary>Arc épais de <paramref name="from"/> à <paramref name="to"/> degrés (sens horaire depuis midi).</summary>
        public void Arc(float cx, float cy, float r, float thickness, float from, float to, Color color)
        {
            float o = r + thickness;
            float t = thickness * .5f;
            var p0 = Polar(cx, cy, r, from);
            var p1 = Polar(cx, cy, r, to);
            Shape(cx - o, cy - o, cx + o, cy + o, (px, py) =>
            {
                float dx = px - cx, dy = py - cy;
                float angle = Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg;
                if (angle >= from && angle <= to) return Mathf.Abs(new Vector2(dx, dy).magnitude - r) - t;
                var p = new Vector2(px, py);
                return Mathf.Min((p - p0).magnitude, (p - p1).magnitude) - t;
            }, color);
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            // Quel que soit le sens des sommets : le centre du triangle doit être « à l'intérieur ».
            float sign = Edge((a + b + c) / 3, a, b) > 0 ? -1 : 1;
            Shape(x0, y0, x1, y1, (px, py) =>
            {
                var p = new Vector2(px, py);
                return Mathf.Max(sign * Edge(p, a, b), Mathf.Max(sign * Edge(p, b, c), sign * Edge(p, c, a)));
            }, color);
        }

        // Distance signée à la droite (a, b) ; le signe dépend du sens des sommets (corrigé dans Triangle).
        static float Edge(Vector2 p, Vector2 a, Vector2 b)
        {
            var e = b - a;
            var n = new Vector2(e.y, -e.x).normalized;
            return -Vector2.Dot(p - a, n);
        }

        Color32[] paperCache;
        Color paperBase;

        /// <summary>
        /// Fond « fiche papier » : teinte chaude, grain, légères variations de ton et quadrillage millimétré.
        /// Calculé une seule fois puis recopié (pas de saccade au changement de fiche).
        /// </summary>
        public void Paper(Color paper, Color grid, float cell)
        {
            if (paperCache == null || paperBase != paper)
            {
                paperBase = paper;
                paperCache = new Color32[Pixels.Length];
                var rng = new System.Random(11);
                for (int y = 0; y < H; y++)
                {
                    float ly = (y + .5f) / S;
                    bool rowMajor = Mathf.Repeat(ly, cell * 5) < 1f, row = Mathf.Repeat(ly, cell) < .5f;
                    for (int x = 0; x < W; x++)
                    {
                        float lx = (x + .5f) / S;
                        float tone = 1 + (Mathf.PerlinNoise(lx * .012f, ly * .012f) - .5f) * .05f + ((float)rng.NextDouble() - .5f) * .025f;
                        var c = paper * tone;
                        bool colMajor = Mathf.Repeat(lx, cell * 5) < 1f, col = Mathf.Repeat(lx, cell) < .5f;
                        float g = rowMajor || colMajor ? grid.a * 1.6f : row || col ? grid.a : 0;
                        c = Color.Lerp(c, grid, g);
                        paperCache[(H - 1 - y) * W + x] = new Color(c.r, c.g, c.b, 1);
                    }
                }
            }
            Array.Copy(paperCache, Pixels, Pixels.Length);
        }

        /// <summary>Trait tracé à la main : léger tremblé, épaisseur qui varie un peu.</summary>
        public void HandLine(float ax, float ay, float bx, float by, float thickness, Color color, int seed)
        {
            const int Steps = 7;
            var a = new Vector2(ax, ay);
            var d = new Vector2(bx - ax, by - ay);
            var n = new Vector2(-d.y, d.x).normalized;
            float wobble = Mathf.Min(2.2f, d.magnitude * .025f);
            var prev = a;
            for (int i = 1; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                var p = a + d * t + n * ((Mathf.PerlinNoise(seed * 1.7f, t * 2.3f) - .5f) * 2 * wobble * Mathf.Sin(t * Mathf.PI));
                Line(prev.x, prev.y, p.x, p.y, thickness * (.85f + .3f * Mathf.PerlinNoise(t * 3, seed)), color);
                prev = p;
            }
        }

        /// <summary>Cercle au feutre : ovale un peu irrégulier, qui dépasse son point de départ.</summary>
        public void HandCircle(float cx, float cy, float rx, float ry, float thickness, Color color, int seed)
        {
            const int Steps = 44;
            float start = seed * .7f, sweep = Mathf.PI * 2.18f;
            Vector2 P(float t)
            {
                float a = start + sweep * t;
                float jitter = 1 + (Mathf.PerlinNoise(seed * 3.1f, t * 4) - .5f) * .12f + t * .05f;
                return new Vector2(cx + Mathf.Cos(a) * rx * jitter, cy + Mathf.Sin(a) * ry * jitter);
            }
            var prev = P(0);
            for (int i = 1; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                var p = P(t);
                float taper = Mathf.Lerp(.55f, 1, Mathf.Clamp01(Mathf.Min(t, 1 - t) * 8));
                Line(prev.x, prev.y, p.x, p.y, thickness * taper, color);
                prev = p;
            }
        }

        /// <summary>Hachures à 45° dans un rectangle (matière coupée sur un plan).</summary>
        public void Hatch(float x, float y, float w, float h, float spacing, float thickness, Color color)
        {
            for (float c = -h; c < w; c += spacing)
            {
                float s0 = Mathf.Max(0, -c), s1 = Mathf.Min(h, w - c);
                if (s1 <= s0) continue;
                Line(x + c + s0, y + h - s0, x + c + s1, y + h - s1, thickness, color);
            }
        }

        /// <summary>Trait de surligneur fluo : bande translucide aux extrémités irrégulières.</summary>
        public void Highlighter(float x, float y, float w, float h, Color color, int seed)
        {
            RoundRect(x, y, w, h, h * .2f, color);
            var faint = new Color(color.r, color.g, color.b, color.a * .5f);
            RoundRect(x - 4, y + h * (.15f + .1f * Mathf.PerlinNoise(seed, 0)), 6, h * .7f, 3, faint);
            RoundRect(x + w - 2, y + h * .2f, 5, h * .65f, 3, faint);
        }

        public void DashedLine(float ax, float ay, float bx, float by, float thickness, float dash, Color color)
        {
            var a = new Vector2(ax, ay);
            var d = new Vector2(bx - ax, by - ay);
            float len = d.magnitude;
            d /= Mathf.Max(1e-4f, len);
            for (float s = 0; s < len; s += dash * 2)
            {
                var p0 = a + d * s;
                var p1 = a + d * Mathf.Min(len, s + dash);
                Line(p0.x, p0.y, p1.x, p1.y, thickness, color);
            }
        }

        /// <summary>Aiguille de cadran : trait effilé + moyeu.</summary>
        public void Needle(float cx, float cy, float length, float degrees, Color color, float width = 7)
        {
            var tip = Polar(cx, cy, length, degrees);
            var tail = Polar(cx, cy, length * .18f, degrees + 180);
            Line(tail.x, tail.y, tip.x, tip.y, width, color);
            Circle(cx, cy, width * 1.6f, color);
            Circle(cx, cy, width * .7f, new Color(.04f, .07f, .1f));
        }
    }
}
