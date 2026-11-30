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
        public readonly int W, H;
        public readonly Color32[] Pixels;

        public TabletPainter(int width, int height)
        {
            W = width;
            H = height;
            Pixels = new Color32[width * height];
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
            int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 - 1)), iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 - 1));
            int ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1 + 1)), iy1 = Mathf.Min(H - 1, Mathf.CeilToInt(y1 + 1));
            for (int y = iy0; y <= iy1; y++)
            {
                int row = (H - 1 - y) * W;
                for (int x = ix0; x <= ix1; x++)
                {
                    float coverage = Mathf.Clamp01(.5f - distance(x + .5f, y + .5f)) * color.a;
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
