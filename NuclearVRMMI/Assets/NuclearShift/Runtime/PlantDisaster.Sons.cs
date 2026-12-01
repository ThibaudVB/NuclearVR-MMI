using System.Collections.Generic;
using UnityEngine;

namespace NuclearShift
{
    // SONS de la catastrophe, fabriqués par calcul au lancement (pas de fichier audio) :
    // coupure de courant, grondement, explosions, gravats.
    public sealed partial class PlantDisaster
    {
        // ───────────────────────── Synthèse audio ─────────────────────────

        static class Synth
        {
            const int Rate = 44100;

            static AudioClip Make(string name, float[] data)
            {
                float max = 1e-5f;
                foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
                for (int i = 0; i < data.Length; i++) data[i] *= .92f / max;
                var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            /// <summary>Disjoncteurs qui claquent puis ronflement électrique qui s'effondre.</summary>
            public static AudioClip PowerDown()
            {
                var rng = new System.Random(3);
                int n = (int)(Rate * 2.6f);
                var d = new float[n];
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = Mathf.Lerp(100, 18, Mathf.Clamp01(t / 2.2f));
                    phase += 2 * Mathf.PI * f / Rate;
                    float env = Mathf.Clamp01(1 - t / 2.5f);
                    float hum = (Mathf.Sin((float)phase) + .5f * Mathf.Sin((float)phase * 3) + .25f * Mathf.Sin((float)phase * 5)) * env * env;
                    float clack = 0;
                    foreach (float at in new[] { 0f, .09f, .21f })
                        if (t >= at && t < at + .05f) clack += (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-(t - at) * 90) * 1.6f;
                    d[i] = hum * .6f + clack;
                }
                return Make("PowerDown", d);
            }

            /// <summary>Grondement grave en boucle (bruit brun filtré).</summary>
            public static AudioClip Rumble()
            {
                var rng = new System.Random(5);
                int n = Rate * 4;
                var d = new float[n];
                float brown = 0, low = 0;
                for (int i = 0; i < n; i++)
                {
                    brown = brown * .995f + (float)(rng.NextDouble() * 2 - 1) * .05f;
                    low += (brown - low) * .03f;
                    float t = i / (float)Rate;
                    d[i] = low + .25f * Mathf.Sin(2 * Mathf.PI * 31 * t) * (.6f + .4f * Mathf.Sin(2 * Mathf.PI * .5f * t));
                }
                // Fondu aux extrémités pour une boucle sans clic.
                int fade = Rate / 10;
                for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] *= k; d[n - 1 - i] *= k; }
                return Make("Rumble", d);
            }

            /// <summary>Explosion : craquement initial, souffle grave qui décroît.</summary>
            public static AudioClip Boom(float seconds, float thump, int seed)
            {
                var rng = new System.Random(seed);
                int n = (int)(Rate * seconds);
                var d = new float[n];
                float low = 0, mid = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float noise = (float)(rng.NextDouble() * 2 - 1);
                    low += (noise - low) * .02f;
                    mid += (noise - mid) * .25f;
                    float attack = Mathf.Clamp01(t / .008f);
                    float body = Mathf.Exp(-t * 3.2f / seconds * 2.5f);
                    float crack = Mathf.Exp(-t * 18);
                    float sub = Mathf.Sin(2 * Mathf.PI * thump * t * (1 - t * .1f)) * Mathf.Exp(-t * 2.2f);
                    d[i] = attack * (low * 6 * body + mid * crack * 1.2f + sub * .9f);
                }
                return Make("Boom", d);
            }

            /// <summary>Gravats et tôles qui retombent.</summary>
            public static AudioClip Debris()
            {
                var rng = new System.Random(9);
                int n = Rate * 3;
                var d = new float[n];
                for (int k = 0; k < 70; k++)
                {
                    int start = (int)(Mathf.Pow((float)rng.NextDouble(), 1.6f) * (n - Rate / 4));
                    float decay = 30 + (float)rng.NextDouble() * 90, amp = (float)rng.NextDouble() * .8f + .2f;
                    for (int i = 0; i < Rate / 4 && start + i < n; i++)
                        d[start + i] += (float)(rng.NextDouble() * 2 - 1) * amp * Mathf.Exp(-i / (float)Rate * decay) * (1 - start / (float)n);
                }
                return Make("Debris", d);
            }
        }
    }
}
