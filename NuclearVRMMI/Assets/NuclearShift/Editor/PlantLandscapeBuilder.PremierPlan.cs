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
    // PAYSAGE (partie 3/6) : ce qui est tout près de la salle : parking, voitures, drapeaux, lampadaires, avion.
    public static partial class PlantLandscapeBuilder
    {
        // ───────────────────────── Premier plan ─────────────────────────

        static void Foreground(Kit k, Rng rng)
        {
            // Dalle sous les réservoirs existants (ils reposaient à 0 m, le sol est à -0,5 m).
            k.Block(-3, 23, 16, 8, .5f, ConcreteDark, Concrete);

            // Clôture de la zone protégée.
            for (float x = -120; x <= 120; x += 3)
            {
                var b = new Vector3(x, G, 9.5f);
                k.Beam(b, b + Vector3.up * 2.6f, .08f, Steel);
                k.Beam(b + Vector3.up * 2.6f, b + new Vector3(0, 3f, .4f), .05f, Steel);
            }
            for (float x = -120; x < 120; x += 30)
            {
                foreach (float y in new[] { .25f, 1.3f, 2.5f }) k.Beam(new Vector3(x, G + y, 9.5f), new Vector3(x + 30, G + y, 9.5f), .045f, Steel);
                k.Beam(new Vector3(x, G + 2.8f, 9.72f), new Vector3(x + 30, G + 2.8f, 9.72f), .04f, SteelDark);
                k.Beam(new Vector3(x, G + 2.96f, 9.9f), new Vector3(x + 30, G + 2.96f, 9.9f), .04f, SteelDark);
            }

            // Bâtiment administratif (3 étages éclairés) et mâts de drapeaux.
            Office(k, rng, -46, 21, 16, 9, 11.5f, 3, Beige, .55f, Window);
            k.Block(-46, 16, 7, 2.6f, .35f, SteelDark, Steel, G + 3.2f);
            for (int i = 0; i < 2; i++)
            {
                var b = new Vector3(-33.5f + i * 1.6f, G, 15.5f);
                k.Beam(b, b + Vector3.up * 8, .07f, Steel);
                Flag(k, b + Vector3.up * 7.9f, i == 0);
            }

            // Parking : marquages, voitures, lampadaires.
            for (int i = 0; i <= 7; i++)
            {
                float x = 5.5f + i * 2.6f;
                Stripe(k, new Vector2(x, 15), new Vector2(x, 19.8f), Vector2.zero, Vector2.right, .1f);
                Stripe(k, new Vector2(x, 22.2f), new Vector2(x, 27), Vector2.zero, Vector2.right, .1f);
            }
            Color[] paints = { White, White, new Color(.7f, .72f, .74f), new Color(.08f, .09f, .1f), new Color(.14f, .22f, .42f), new Color(.6f, .1f, .08f), new Color(.4f, .42f, .44f) };
            for (int i = 0; i < 7; i++)
            {
                if (rng.NextDouble() < .8) Car(k, 6.8f + i * 2.6f, 17.4f, 0, paints[rng.Next(paints.Length)], rng.Next(3) == 0 ? 1 : 0);
                if (rng.NextDouble() < .7) Car(k, 6.8f + i * 2.6f, 24.6f, 180, i % 3 == 1 ? White : paints[rng.Next(paints.Length)], i % 3 == 1 ? 2 : rng.Next(2));
            }
            Lamp(k, 9, 21, Vector3.right);
            Lamp(k, 21, 21, Vector3.left);

            // Lampadaires de la route d'accès.
            for (float x = -98; x <= 98; x += 14) Lamp(k, x, 28.6f, Vector3.forward);

            // Conteneurs et petit atelier côté droit.
            Color[] boxes = { new Color(.15f, .3f, .55f), new Color(.6f, .14f, .1f), new Color(.75f, .45f, .12f), new Color(.4f, .42f, .4f) };
            for (int i = 0; i < 5; i++)
            {
                k.Block(31 + i * 2.7f, 20, 2.44f, 6.06f, 2.6f, boxes[i % boxes.Length]);
                if (i % 2 == 0) k.Block(31 + i * 2.7f, 20, 2.44f, 6.06f, 2.6f, boxes[(i + 1) % boxes.Length], null, G + 2.6f);
            }
            Warehouse(k, rng, 52, 21, 16, 10, 7);
        }

        static void Flag(Kit k, Vector3 top, bool french)
        {
            var right = Vector3.right * .55f;
            var down = Vector3.down * 1.1f;
            if (french)
            {
                Color[] c = { new Color(.05f, .15f, .55f), White, new Color(.85f, .1f, .12f) };
                for (int i = 0; i < 3; i++)
                {
                    var a = top + right * i;
                    k.Quad(a, a + right, a + right + down, a + down, Vector3.back, c[i]);
                    k.Quad(a, a + right, a + right + down, a + down, Vector3.forward, c[i]);
                }
            }
            else
            {
                var r3 = right * 3;
                k.Quad(top, top + r3, top + r3 + down, top + down, Vector3.back, new Color(.05f, .2f, .6f));
                k.Quad(top, top + r3, top + r3 + down, top + down, Vector3.forward, new Color(.05f, .2f, .6f));
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6;
                    k.Dot(top + r3 * .5f + down * .5f + new Vector3(Mathf.Cos(a) * .33f, Mathf.Sin(a) * .33f, -.02f), .08f, new Color(1, .85f, .1f), .2f);
                }
            }
        }

        static void Car(Kit k, float x, float z, float yaw, Color paint, int style = 0) =>
            CarModel(k, new Vector3(x, G, z), Quaternion.Euler(0, yaw, 0), paint, style, false);

        /// <summary>
        /// Voiture low poly sculptée : carrosserie extrudée d'après une silhouette de profil (capot, pare-brise,
        /// toit, coffre), habitacle rétréci vers le toit, vitres, roues à jantes, optiques. L'avant est +Z local.
        /// style 0 = berline compacte, 1 = break, 2 = utilitaire.
        /// </summary>
        static void CarModel(Kit k, Vector3 origin, Quaternion q, Color paint, int style, bool lightsOn)
        {
            var under = new Color(.05f, .05f, .055f);
            var trim = new Color(.16f, .17f, .18f);
            Vector2[] body, cabin;
            float bodyHw, roofHw, wheelR, axle;
            switch (style)
            {
                case 1:
                    body = new[] { new Vector2(-2.25f, .36f), new Vector2(2.25f, .36f), new Vector2(2.32f, .68f), new Vector2(2.12f, .9f), new Vector2(1.0f, 1.02f), new Vector2(-2.2f, 1.06f), new Vector2(-2.32f, .7f) };
                    cabin = new[] { new Vector2(1.0f, 1.02f), new Vector2(.3f, 1.55f), new Vector2(-2.0f, 1.58f), new Vector2(-2.2f, 1.06f) };
                    bodyHw = .92f; roofHw = .74f; wheelR = .34f; axle = 1.42f;
                    break;
                case 2:
                    body = new[] { new Vector2(-2.55f, .42f), new Vector2(2.5f, .42f), new Vector2(2.58f, .78f), new Vector2(2.4f, 1.08f), new Vector2(1.65f, 1.18f), new Vector2(-2.58f, 1.18f), new Vector2(-2.62f, .78f) };
                    cabin = new[] { new Vector2(1.65f, 1.18f), new Vector2(.95f, 2.08f), new Vector2(-2.5f, 2.12f), new Vector2(-2.58f, 1.18f) };
                    bodyHw = 1.0f; roofHw = .95f; wheelR = .37f; axle = 1.62f;
                    break;
                default:
                    body = new[] { new Vector2(-2.1f, .33f), new Vector2(2.1f, .33f), new Vector2(2.16f, .62f), new Vector2(2.0f, .82f), new Vector2(.92f, .95f), new Vector2(-1.62f, .99f), new Vector2(-2.06f, .9f), new Vector2(-2.16f, .62f) };
                    cabin = new[] { new Vector2(.92f, .95f), new Vector2(.12f, 1.42f), new Vector2(-1.05f, 1.44f), new Vector2(-1.62f, .99f) };
                    bodyHw = .88f; roofHw = .7f; wheelR = .32f; axle = 1.32f;
                    break;
            }
            // Carrosserie : bas de caisse sombre, pare-chocs gris, le reste en couleur.
            var bodyHws = new float[body.Length];
            for (int i = 0; i < body.Length; i++) bodyHws[i] = bodyHw;
            k.Prism(origin, q, body, bodyHws, paint, i => i == 0 ? under : i == 1 || i == body.Length - 1 ? trim : paint);
            // Habitacle : vitré sur les côtés (utilitaire : tôlé à l'arrière), pare-brise et lunette en verre.
            var cabinHws = new float[cabin.Length];
            for (int i = 0; i < cabin.Length; i++) cabinHws[i] = Mathf.Lerp(bodyHw - .05f, roofHw, Mathf.InverseLerp(cabin[0].y, cabin[1].y, cabin[i].y));
            k.Prism(origin, q, cabin, cabinHws, style == 2 ? paint : Glass, i => i == 1 ? paint : i == 3 ? paint : Glass);
            if (style == 2)
            {
                // Vitres latérales avant de l'utilitaire.
                foreach (float s in new[] { -1f, 1f })
                {
                    float wx = s * (bodyHw - .02f);
                    k.Quad(origin + q * new Vector3(wx, 1.3f, 1.55f), origin + q * new Vector3(wx, 1.3f, .55f), origin + q * new Vector3(wx, 1.95f, .55f), origin + q * new Vector3(wx, 1.95f, 1.05f),
                        q * new Vector3(s, 0, 0), Glass);
                }
            }
            else
            {
                // Montant central (pilier B) en couleur.
                float mz = Mathf.Lerp(cabin[0].x, cabin[3].x, .5f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float wx = s * (Mathf.Lerp(bodyHw, roofHw, .5f) + .01f);
                    k.Quad(origin + q * new Vector3(wx, cabin[3].y, mz - .07f), origin + q * new Vector3(wx, cabin[3].y, mz + .07f),
                        origin + q * new Vector3(wx, cabin[2].y - .02f, mz + .07f), origin + q * new Vector3(wx, cabin[2].y - .02f, mz - .07f), q * new Vector3(s, 0, 0), paint);
                }
            }
            // Roues.
            foreach (float s in new[] { -1f, 1f })
                foreach (float az in new[] { -axle, axle })
                    k.Wheel(origin + q * new Vector3(s * (bodyHw - .1f), wheelR, az), q * new Vector3(s, 0, 0), wheelR, .24f);
            // Optiques : phares à l'avant, feux rouges à l'arrière.
            float front = body[1].x + .02f, rear = body[0].x - .02f, ly = Mathf.Lerp(body[1].y, body[3].y, .55f);
            foreach (float s in new[] { -1f, 1f })
            {
                var hc = origin + q * new Vector3(s * (bodyHw - .28f), ly, front + .06f);
                var tc = origin + q * new Vector3(s * (bodyHw - .2f), ly + .05f, rear - .02f);
                k.Box(hc, new Vector3(.36f, .14f, .06f), q.eulerAngles.y, new Color(1f, .95f, .82f), null, lightsOn ? 6 : .15f);
                k.Box(tc, new Vector3(.3f, .12f, .06f), q.eulerAngles.y, new Color(.85f, .06f, .04f), null, lightsOn ? 3 : .08f);
            }
        }

        /// <summary>Avion de ligne low poly (pas de marque) : fuselage profilé, ailes en flèche, réacteurs, empennage.</summary>
        static void AirlinerModel(Kit k)
        {
            var white = new Color(.86f, .88f, .9f);
            var grey = new Color(.55f, .58f, .62f);
            var tail = new Color(.16f, .3f, .55f);
            var dark = new Color(.1f, .11f, .13f);
            // Fuselage : du cône de queue (−Z) au nez (+Z), le dessous de la queue remonte.
            float[] zs = { -19, -16, -11, -6, 9, 13.5f, 16.2f, 18 };
            float[] rs = { .3f, 1.15f, 1.85f, 1.95f, 1.95f, 1.75f, 1.1f, .25f };
            float[] ys = { 1.55f, 1.15f, .35f, 0, 0, -.05f, -.22f, -.38f };
            k.LoftZ(zs, rs, ys, 14, i => i == 0 ? grey : white);
            // Pare-brise : bandeau sombre sur le haut du nez.
            k.Quad(new Vector3(-.95f, .95f, 14.6f), new Vector3(.95f, .95f, 14.6f), new Vector3(.75f, .7f, 15.9f), new Vector3(-.75f, .7f, 15.9f), new Vector3(0, 1, .8f), dark);
            // Ailes (dièdre, flèche), stabilisateurs, dérive.
            foreach (float s in new[] { -1f, 1f })
            {
                k.Fin(new Vector3(s * 1.7f, -.75f, 4.2f), new Vector3(s * 1.7f, -.75f, -3.4f), new Vector3(s * 17.5f, .55f, -4.6f), new Vector3(s * 17.5f, .55f, -6.6f), .55f, .16f, Vector3.up, grey);
                k.Fin(new Vector3(s * .7f, 1.25f, -13.6f), new Vector3(s * .7f, 1.25f, -17.6f), new Vector3(s * 6.2f, 1.55f, -17.4f), new Vector3(s * 6.2f, 1.55f, -18.9f), .3f, .1f, Vector3.up, grey);
                // Réacteur sous l'aile, avec son mât.
                k.LoftZ(new[] { 1.2f, 2f, 5.6f, 6.6f }, new[] { .75f, 1.05f, 1.0f, .55f }, new[] { -1.75f, -1.75f, -1.75f, -1.75f }, 10, i => i == 0 ? dark : white, s * 6.2f);
                k.Fin(new Vector3(s * 6.2f, -1.0f, 5.0f), new Vector3(s * 6.2f, -1.0f, 1.6f), new Vector3(s * 6.2f, -.3f, 3.6f), new Vector3(s * 6.2f, -.3f, .4f), .25f, .2f, Vector3.right, grey);
            }
            k.Fin(new Vector3(0, 1.6f, -11.8f), new Vector3(0, 1.6f, -17.6f), new Vector3(0, 7.8f, -16.4f), new Vector3(0, 7.8f, -18.7f), .35f, .12f, Vector3.right, tail);
            // Feux : navigation rouge (gauche) / verte (droite), flashs blancs, balises rouges dessus et dessous.
            k.Box(new Vector3(-17.6f, .6f, -5.2f), Vector3.one * .45f, 0, RedLight, null, 12);
            k.Box(new Vector3(17.6f, .6f, -5.2f), Vector3.one * .45f, 0, new Color(.2f, 1f, .35f), null, 12);
            k.Box(new Vector3(-17.6f, .6f, -6.2f), Vector3.one * .4f, 0, White, null, 18, 2.42f);
            k.Box(new Vector3(17.6f, .6f, -6.2f), Vector3.one * .4f, 0, White, null, 18, 2.42f);
            k.Box(new Vector3(0, 1.7f, -19.2f), Vector3.one * .4f, 0, White, null, 18, 2.3f);
            k.Box(new Vector3(0, 2.05f, -2), Vector3.one * .4f, 0, RedLight, null, 10, .6f);
            k.Box(new Vector3(0, -2.05f, 2), Vector3.one * .4f, 0, RedLight, null, 10, .1f);
        }

        static void Lamp(Kit k, float x, float z, Vector3 arm, float h = 9)
        {
            var b = new Vector3(x, Height(x, z), z);
            var top = b + Vector3.up * h;
            var end = top + arm * 1.6f + Vector3.up * .15f;
            k.Beam(b, top, .16f, SteelDark);
            k.Beam(top, end, .09f, SteelDark);
            k.Box(end - Vector3.up * .08f, new Vector3(.45f, .14f, .45f), 0, Sodium, null, 2.4f);
            var g = new Vector3(end.x, b.y + (OnRoad(end.x, end.z, 0) ? .07f : .045f), end.z);
            k.Pool(g, 5.8f, Sodium, .2f, SurfaceColor);
        }

    }
}
