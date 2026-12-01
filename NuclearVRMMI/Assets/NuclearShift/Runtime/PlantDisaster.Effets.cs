using System.Collections.Generic;
using UnityEngine;

namespace NuclearShift
{
    // EFFETS VISUELS de la catastrophe : boules de feu, étincelles, onde de choc, fumée, feu, débris.
    // (Partie de PlantDisaster : la séquence elle-même est dans PlantDisaster.cs.)
    public sealed partial class PlantDisaster
    {
        GameObject Track(GameObject g) { spawned.Add(g); return g; }

        ParticleSystem Particles(string name, Vector3 position, Material material, List<GameObject> owner)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.position = position;
            owner.Add(go);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(params (Color c, float t)[] keys)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[keys.Length];
            var ak = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) { ck[i] = new GradientColorKey(keys[i].c, keys[i].t); ak[i] = new GradientAlphaKey(keys[i].c.a, keys[i].t); }
            g.SetKeys(ck, ak);
            return g;
        }

        void Fireball(Vector3 p, float size)
        {
            var ps = Particles("Fireball", p, fireMaterial, spawned);
            var m = ps.main;
            m.duration = 2;
            m.loop = false;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(6 * size, 20 * size);
            m.startSize = new ParticleSystem.MinMaxCurve(8 * size, 20 * size);
            m.gravityModifier = -.1f;
            m.maxParticles = 45;
            m.startColor = new Color(1, .85f, .55f);
            var e = ps.emission;
            e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Clamp(26 * size, 8, 30)), new ParticleSystem.Burst(.2f, (short)Mathf.Clamp(10 * size, 3, 12)) });
            var s = ps.shape;
            s.shapeType = ParticleSystemShapeType.Sphere;
            s.radius = 4 * size;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade((new Color(1, 1, .85f, 1), 0), (new Color(1, .6f, .15f, .95f), .25f), (new Color(.6f, .12f, .03f, .6f), .6f), (new Color(.1f, .05f, .04f, 0), 1));
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .5f, 1, 1.8f));
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.4f;
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        System.Collections.IEnumerator DelayedHaptics(float delay, float amplitude, float duration)
        {
            yield return new WaitForSeconds(delay);
            if (stage == Stage.Running && whiteoutAt < 0) Haptics(amplitude, duration);
        }

        /// <summary>Gerbe d'escarbilles incandescentes qui retombent.</summary>
        void Sparks(Vector3 p, float size)
        {
            var ps = Particles("Embers", p, fireMaterial, spawned);
            var m = ps.main;
            m.loop = false;
            m.duration = .4f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(12 * size, 38 * size);
            m.startSize = new ParticleSystem.MinMaxCurve(.25f, .9f);
            m.gravityModifier = 1;
            m.maxParticles = 40;
            m.startColor = new Color(1, .7f, .3f);
            var e = ps.emission;
            e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Clamp(25 * size, 8, 40)) });
            var s = ps.shape;
            s.shapeType = ParticleSystemShapeType.Hemisphere;
            s.radius = 2 * size;
            s.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade((new Color(1, .95f, .7f, 1), 0), (new Color(1, .5f, .1f, 1), .5f), (new Color(.6f, .1f, .02f, 0), 1));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .06f;
            r.lengthScale = 1;
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        /// <summary>Onde de choc : anneau de poussière lumineuse qui s'étale au sol.</summary>
        void Shockwave(Vector3 p, float size)
        {
            var ps = Particles("Shockwave", p, fireMaterial, spawned);
            var m = ps.main;
            m.loop = false;
            m.duration = .2f;
            m.startLifetime = .9f;
            m.startSpeed = 0;
            m.startSize = 1;
            m.maxParticles = 1;
            m.startColor = new Color(1, .8f, .55f, .8f);
            var e = ps.emission;
            e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, 1) });
            var s = ps.shape;
            s.enabled = false;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(90 * size, AnimationCurve.EaseInOut(0, .05f, 1, 1));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade((new Color(1, .9f, .7f, .9f), 0), (new Color(1, .55f, .2f, .5f), .35f), (new Color(.4f, .3f, .25f, 0), 1));
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ps.gameObject.SetActive(true);
            ps.Play();

            var dust = Particles("ShockDust", p, smokeMaterial, spawned);
            var dm = dust.main;
            dm.loop = false;
            dm.duration = .3f;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(3, 6);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(14 * size, 26 * size);
            dm.startSize = new ParticleSystem.MinMaxCurve(5 * size, 11 * size);
            dm.maxParticles = 24;
            dm.startColor = new Color(.32f, .28f, .24f, .6f);
            var de = dust.emission;
            de.rateOverTime = 0;
            de.SetBursts(new[] { new ParticleSystem.Burst(0, 22) });
            var ds = dust.shape;
            ds.shapeType = ParticleSystemShapeType.Circle;
            ds.radius = 4 * size;
            ds.rotation = new Vector3(-90, 0, 0);
            ds.radiusThickness = 0;
            var dd = dust.limitVelocityOverLifetime;
            dd.enabled = true;
            dd.drag = 1.2f;
            var dc = dust.colorOverLifetime;
            dc.enabled = true;
            dc.color = Fade((new Color(.4f, .3f, .22f, .7f), 0), (new Color(.2f, .19f, .18f, .4f), .5f), (new Color(.15f, .15f, .15f, 0), 1));
            var dsz = dust.sizeOverLifetime;
            dsz.enabled = true;
            dsz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.8f));
            dust.gameObject.SetActive(true);
            dust.Play();
        }

        void Smoke(Vector3 p, float size)
        {
            var ps = Particles("Smoke", p, smokeMaterial, spawned);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(10, 16);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3, 7);
            m.startSize = new ParticleSystem.MinMaxCurve(12 * size, 24 * size);
            m.maxParticles = 36;
            m.startColor = new Color(.12f, .11f, .1f, .8f);
            var e = ps.emission;
            e.rateOverTime = 2.5f;
            var s = ps.shape;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = 15;
            s.radius = 5 * size;
            s.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade((new Color(.35f, .18f, .08f, 0), 0), (new Color(.16f, .14f, .13f, .85f), .12f), (new Color(.1f, .1f, .1f, .5f), .7f), (new Color(.08f, .08f, .08f, 0), 1));
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 2.2f));
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        GameObject Fire(Vector3 p, float size, List<GameObject> owner)
        {
            var ps = Particles("Fire", p, fireMaterial, owner);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * size, 4 * size);
            m.startSize = new ParticleSystem.MinMaxCurve(2 * size, 5 * size);
            m.maxParticles = 30;
            m.startColor = new Color(1, .55f, .15f, .9f);
            var e = ps.emission;
            e.rateOverTime = 14;
            var s = ps.shape;
            s.shapeType = ParticleSystemShapeType.Circle;
            s.radius = 3 * size;
            s.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade((new Color(1, .9f, .5f, 0), 0), (new Color(1, .5f, .1f, .9f), .2f), (new Color(.5f, .08f, .02f, 0), 1));
            ps.gameObject.SetActive(true);
            ps.Play();
            return ps.gameObject;
        }

        void Debris(Vector3 p, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = (Random.onUnitSphere + Vector3.up * 1.3f).normalized;
                Chunk(p + Random.insideUnitSphere * 5, new Vector3(Random.Range(1, 4f), Random.Range(.5f, 2f), Random.Range(1, 3f)), debrisMaterial, dir * Random.Range(14, 40), spawned, 12);
            }
        }

        void RoomFragments()
        {
            // Murs, plafond, pupitre : des morceaux partent avec le joueur (souffle vers l'arrière et le haut).
            var push = ejectOffset.normalized;
            for (int i = 0; i < 56; i++)
            {
                var local = new Vector3(Random.Range(-5f, 5f), Random.Range(0, 3.6f), Random.Range(-5f, 2.6f));
                var size = i < 12 ? new Vector3(Random.Range(1.2f, 2.6f), Random.Range(.08f, .2f), Random.Range(.8f, 1.8f)) : Vector3.one * Random.Range(.15f, .9f) + Random.insideUnitSphere * .2f;
                var mat = fragmentMaterials.Count > 0 ? fragmentMaterials[Random.Range(0, fragmentMaterials.Count)] : debrisMaterial;
                var velocity = push * Random.Range(9, 17) + Random.insideUnitSphere * 7 + Vector3.up * Random.Range(0, 5f);
                Chunk(rigStart + local, Vector3.Max(size, Vector3.one * .05f), mat, velocity, roomSpawned, 11);
            }
            // Éclats de la baie vitrée.
            var glass = Particles("GlassShards", rigStart + new Vector3(0, 1.9f, 2.3f), fireMaterial, roomSpawned);
            var m = glass.main;
            m.loop = false;
            m.duration = .3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3);
            m.startSpeed = new ParticleSystem.MinMaxCurve(4, 12);
            m.startSize = new ParticleSystem.MinMaxCurve(.02f, .07f);
            m.gravityModifier = .6f;
            m.maxParticles = 140;
            m.startColor = new Color(.75f, .85f, 1, .9f);
            var e = glass.emission;
            e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(0, 130) });
            var s = glass.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(4.4f, 1.6f, .1f);
            var v = glass.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(push.x * 8);
            v.y = new ParticleSystem.MinMaxCurve(push.y * 8);
            v.z = new ParticleSystem.MinMaxCurve(push.z * 8);
            glass.gameObject.SetActive(true);
            glass.Play();
        }

        void Chunk(Vector3 position, Vector3 scale, Material material, Vector3 velocity, List<GameObject> owner, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Debris";
            Destroy(go.GetComponent<Collider>());
            owner.Add(go);
            go.transform.SetPositionAndRotation(position, Random.rotation);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var body = go.AddComponent<Rigidbody>();
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 5;
            body.useGravity = true;
            Destroy(go, life);
        }
    }
}
