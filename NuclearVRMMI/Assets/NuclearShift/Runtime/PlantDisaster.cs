using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NuclearShift
{
    /// <summary>
    /// Fusion du cœur (800 °C) :
    ///  0 s   – noir total : toutes les lumières de la salle et du site s'éteignent, écrans compris ; grondement qui monte.
    ///  5 s   – la centrale explose : la salle de contrôle vole en éclats et le souffle éjecte le joueur dans les airs.
    ///  5–11 s – en flottant au-dessus du site, on voit les bâtiments exploser les uns après les autres, les tours s'effondrer.
    ///  11 s  – une sphère de lumière blanche jaillit de la centrale et engloutit tout : flash blanc, puis écran de fin.
    /// Le joueur est ensuite ramené dans la salle dévastée (alarme rouge) pour appuyer sur PRÊT ; PRÊT remet tout en place.
    ///
    /// Le script est coupé en 3 fichiers :
    ///  - PlantDisaster.cs        : l'histoire (ce fichier), étape par étape ;
    ///  - PlantDisaster.Effets.cs : les effets visuels (feu, fumée, débris...) ;
    ///  - PlantDisaster.Sons.cs   : les sons, fabriqués par calcul.
    /// </summary>
    public sealed partial class PlantDisaster : MonoBehaviour
    {
        public const int CurrentVersion = 1;
        public const float BlackoutDuration = 5;   // secondes de noir avant l'explosion
        public const float FlashStart = 11.6f;     // moment où la sphère blanche part de la centrale
        public const float FlashGrow = 1.5f;       // temps pour qu'elle atteigne le joueur
        public const float FlightSpeed = 3.2f;     // vitesse du vol après l'éjection (m/s)
        static readonly int BlackoutId = Shader.PropertyToID("_PlantBlackout");

        public RepairGameController game;
        public RepairMapSystems systems;
        public Camera playerCamera;
        [Tooltip("Racine du XR Origin : c'est elle qui est projetée dans les airs (la caméra suivie n'est jamais déplacée).")]
        public Transform rig;
        [Tooltip("Camera Offset du XR Origin : secoué par les explosions.")]
        public Transform cameraOffset;
        public TMP_FontAsset font;
        public Material fireMaterial, smokeMaterial, flashMaterial, debrisMaterial;
        public Vector3 ejectOffset = new Vector3(0, 30, -32);
        public Vector3 flashCenter = new Vector3(0, 12, 80);
        [HideInInspector] public int version;
        const int EndLayer = 31;

        enum Stage { Idle, Running, Aftermath }
        Stage stage;
        float t, shake, blastLevel, whiteoutAt = -1, nextPulse;
        readonly List<UnityEngine.XR.InputDevice> hapticDevices = new List<UnityEngine.XR.InputDevice>();
        bool blasted, panelShown, restored;
        Vector3 rigStart, offsetStart;
        Color savedAmbient, savedBackground;
        int savedMask;
        CameraClearFlags savedClear;

        readonly List<GameObject> spawned = new List<GameObject>(), roomSpawned = new List<GameObject>();
        readonly List<Light> lightsOff = new List<Light>();
        readonly List<Renderer> roomRenderers = new List<Renderer>();
        readonly List<Canvas> roomCanvases = new List<Canvas>(), hiddenBoards = new List<Canvas>();
        readonly List<Behaviour> locomotion = new List<Behaviour>();
        readonly List<CharacterController> controllers = new List<CharacterController>();
        readonly List<(Transform t, Vector3 p, Quaternion r)> towers = new List<(Transform, Vector3, Quaternion)>();
        readonly List<(float at, Vector3 p, float size, bool tower)> schedule = new List<(float, Vector3, float, bool)>();
        readonly List<(Transform t, float start, Vector3 p, Quaternion r)> collapsing = new List<(Transform, float, Vector3, Quaternion)>();
        readonly List<Material> fragmentMaterials = new List<Material>();
        Light blastLight, flashLight;
        Transform flashSphere;
        GameObject panel;

        // Sons synthétisés.
        AudioSource rumble;
        AudioSource[] fx;
        int fxIndex;
        AudioClip powerDown, rumbleClip, boom, bigBoom, debrisClip;

        void Awake()
        {
            Shader.SetGlobalFloat(BlackoutId, 0);
            powerDown = Synth.PowerDown();
            rumbleClip = Synth.Rumble();
            boom = Synth.Boom(3.5f, 55, 1);
            bigBoom = Synth.Boom(7, 32, 2);
            debrisClip = Synth.Debris();
            rumble = NewSource("Sfx_DisasterRumble");
            rumble.clip = rumbleClip;
            rumble.loop = true;
            fx = new AudioSource[10];
            for (int i = 0; i < fx.Length; i++) fx[i] = NewSource("Sfx_Disaster_" + i);
        }

        AudioSource NewSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0;
            a.dopplerLevel = 0;
            return a;
        }

        void Play(AudioClip clip, float volume, float pitch = 1, float delay = 0)
        {
            var a = fx[fxIndex++ % fx.Length];
            a.Stop();
            a.clip = clip;
            a.volume = Mathf.Clamp01(volume);
            a.pitch = pitch;
            if (delay > 0) a.PlayDelayed(delay); else a.Play();
        }

        void OnDisable() => Shader.SetGlobalFloat(BlackoutId, 0);

        void Update()
        {
            if (game == null) return;
            var r = game.Round;
            if (stage == Stage.Idle) UpdateWinScreen(r);
            if (stage == Stage.Idle && r.Meltdown) Begin();
            else if (stage != Stage.Idle && !r.Meltdown) { ResetAll(); return; }
            if (stage == Stage.Running) Advance(Time.deltaTime);
            else if (stage == Stage.Aftermath) Aftermath();
        }

        void LateUpdate()
        {
            if (stage != Stage.Running || rig == null) return;
            // Trajectoire d'éjection : départ brutal, puis le souffle continue de nous porter (on ne s'arrête jamais
            // dans les airs) jusqu'au flash blanc. Aucune rotation imposée, pour le confort.
            // Après le flash blanc, le joueur reste immobile (l'écran de fin ne doit pas glisser).
            if (blasted && !restored && whiteoutAt < 0)
            {
                float tau = t - BlackoutDuration;
                var dir = ejectOffset.normalized;
                float burst = ejectOffset.magnitude * (1 - Mathf.Exp(-tau / .75f));
                float carry = tau * FlightSpeed;
                var sway = new Vector3(Mathf.Sin(t * .55f) * .8f, Mathf.Sin(t * .9f) * .4f, Mathf.Cos(t * .4f) * .5f) * Mathf.Clamp01(tau / 2);
                rig.position = rigStart + dir * (burst + carry) + Vector3.up * (tau * .6f) + sway;
            }
            if (cameraOffset != null)
            {
                // Tremblement : basse fréquence (houle du souffle) + haute fréquence (vibrations, impacts).
                float a = shake * .06f;
                float tt = Time.time;
                var low = new Vector3(Mathf.PerlinNoise(tt * 6, 1) - .5f, Mathf.PerlinNoise(2, tt * 6) - .5f, Mathf.PerlinNoise(tt * 6, 3) - .5f);
                var high = new Vector3(Mathf.PerlinNoise(tt * 41, 5) - .5f, Mathf.PerlinNoise(7, tt * 41) - .5f, 0);
                cameraOffset.localPosition = offsetStart + (a > 0 ? (low * 1.4f + high * .8f) * 2 * a : Vector3.zero);
            }
        }

        // ───────────────────────── Séquence ─────────────────────────

        void Begin()
        {
            stage = Stage.Running;
            t = shake = blastLevel = nextPulse = 0;
            whiteoutAt = -1;
            blasted = panelShown = restored = false;
            if (systems != null) systems.LightingOverride = true;
            ResolvePlayer();
            if (playerCamera != null)
            {
                // On note les réglages de la caméra pour les remettre après le flash blanc.
                savedMask = playerCamera.cullingMask;
                savedClear = playerCamera.clearFlags;
                savedBackground = playerCamera.backgroundColor;
            }
            if (rig != null) rigStart = rig.position;
            if (cameraOffset != null) offsetStart = cameraOffset.localPosition;
            savedAmbient = RenderSettings.ambientLight;

            // Noir total : toutes les lampes (sauf la lune), l'éclairage du site et les écrans.
            lightsOff.Clear();
            foreach (var lamp in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!lamp.enabled || lamp.type == LightType.Directional) continue;
                lamp.enabled = false;
                lightsOff.Add(lamp); // pour les rallumer plus tard
            }
            RenderSettings.ambientLight = new Color(.02f, .022f, .03f);
            Shader.SetGlobalFloat(BlackoutId, 1);
            CollectRoom();
            foreach (var r in roomRenderers) if (IsLit(r)) r.enabled = false;
            foreach (var c in roomCanvases) c.enabled = false;
            FreezeLocomotion(true);
            CollectTowers();
            BuildSchedule();

            Play(powerDown, .9f);
            rumble.volume = 0;
            rumble.pitch = .8f;
            rumble.Play();
        }

        void Advance(float dt)
        {
            t += dt;
            if (!blasted)
            {
                float k = Mathf.Clamp01((t - 1.2f) / (BlackoutDuration - 1.2f));
                rumble.volume = k * k * .9f;
                shake = k * k * .35f;
                // Manettes : battements de plus en plus rapprochés et forts, comme la structure qui cède.
                if (t >= nextPulse && t > 1.2f)
                {
                    Haptics(.15f + .55f * k * k, .08f + .1f * k);
                    nextPulse = t + Mathf.Lerp(.9f, .14f, k);
                }
                if (t >= BlackoutDuration) Blast();
                return;
            }
            // En vol : vibration de fond continue, plus forte au départ.
            if (whiteoutAt < 0 && t >= nextPulse)
            {
                Haptics(Mathf.Lerp(.55f, .18f, Mathf.Clamp01((t - BlackoutDuration) / 4)), .12f);
                nextPulse = t + .1f;
            }

            for (int i = schedule.Count - 1; i >= 0; i--)
                if (t >= schedule[i].at)
                {
                    var e = schedule[i];
                    schedule.RemoveAt(i);
                    Explosion(e.p, e.size, e.tower);
                }
            foreach (var c in collapsing)
            {
                if (c.t == null) continue;
                float k = Mathf.Clamp01((t - c.start) / 4.5f);
                c.t.SetPositionAndRotation(c.p + Vector3.down * (k * k * 32), c.r * Quaternion.Euler(k * 16, 0, k * 7));
            }

            blastLevel *= Mathf.Exp(-dt * 2.2f);
            if (blastLight != null) blastLight.intensity = blastLevel * 45;
            shake = Mathf.MoveTowards(shake, .12f, dt * .7f);
            if (whiteoutAt < 0) rumble.volume = Mathf.MoveTowards(rumble.volume, .55f, dt * .3f);

            // La sphère blanche jaillit de la centrale et engloutit le joueur.
            if (t >= FlashStart && whiteoutAt < 0)
            {
                if (flashSphere == null) StartFlash();
                float k = Mathf.Clamp01((t - FlashStart) / FlashGrow);
                float reach = playerCamera != null ? Vector3.Distance(playerCamera.transform.position, flashCenter) : 150;
                float radius = Mathf.Lerp(2, reach + 4, Mathf.Pow(k, 2.2f));
                flashSphere.localScale = Vector3.one * radius * 2;
                if (flashLight != null) flashLight.intensity = Mathf.Lerp(20, 400, k);
                RenderSettings.ambientLight = Color.Lerp(new Color(.02f, .022f, .03f), Color.white, k * k);
                shake = Mathf.Max(shake, k * 1.1f);
                Haptics(.3f + .7f * k, .1f);
                // Dès que la sphère atteint le joueur : blanc total. (Plus loin, son autre côté dépasserait la
                // distance d'affichage de la caméra et le décor réapparaîtrait.)
                if (radius >= reach - 1 || k >= 1) Whiteout();
            }
            if (whiteoutAt >= 0 && playerCamera != null)
            {
                // Après le flash : blanc, puis orange, puis noir.
                float k = t - whiteoutAt;
                var orange = new Color(1, .5f, .15f);
                if (k < .6f) playerCamera.backgroundColor = Color.white;
                else if (k < 2f) playerCamera.backgroundColor = Color.Lerp(Color.white, orange, (k - .6f) / 1.4f);
                else playerCamera.backgroundColor = Color.Lerp(orange, Color.black, Mathf.Clamp01((k - 2) / 2));
                shake = Mathf.MoveTowards(shake, 0, dt * .5f);
                if (!panelShown && k >= 1.8f) ShowPanel();
                if (k >= 6.5f) ReturnToRoom();
            }
        }

        void Blast()
        {
            blasted = true;
            shake = 1;
            blastLevel = 1.6f;
            // La salle de contrôle vole en éclats.
            foreach (var r in roomRenderers) if (r != null) r.enabled = false;
            foreach (var c in roomCanvases) if (c != null) c.enabled = false;
            RoomFragments();
            var lightGo = Track(new GameObject("DisasterBlastLight"));
            lightGo.transform.position = new Vector3(0, 25, 40);
            blastLight = lightGo.AddComponent<Light>();
            blastLight.type = LightType.Point;
            blastLight.range = 500;
            blastLight.color = new Color(1, .7f, .38f);
            Explosion(new Vector3(rigStart.x, 1, rigStart.z + 9), 1.3f, false);
            var fire = Fire(rigStart + new Vector3(0, .2f, 1.5f), 4, roomSpawned);
            var glow = fire.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 30;
            glow.intensity = 8;
            glow.color = new Color(1, .45f, .12f);
            Play(bigBoom, 1, .85f);
            Play(debrisClip, .9f, 1, .15f);
            rumble.volume = .8f;
            Haptics(1, .7f);
            nextPulse = t + .7f;
        }

        /// <summary>Vibration des manettes (sans effet en suivi des mains ou sans casque).</summary>
        void Haptics(float amplitude, float duration)
        {
            hapticDevices.Clear();
            UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(UnityEngine.XR.InputDeviceCharacteristics.Controller, hapticDevices);
            foreach (var d in hapticDevices)
                if (d.isValid && d.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                    d.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }

        void BuildSchedule()
        {
            schedule.Clear();
            float G = -.5f;
            void At(float time, float x, float y, float z, float size, bool tower = false)
            {
                schedule.Add((BlackoutDuration + time, new Vector3(x, G + y, z), size, tower));
                // Explosions secondaires en grappe autour de chaque cible (réservoirs, transformateurs, gaines…).
                int extra = size >= 1.5f ? 3 : size >= 1 ? 2 : 1;
                for (int i = 0; i < extra; i++)
                {
                    var offset = new Vector3(Random.Range(-14f, 14f), Random.Range(-y * .6f, 6), Random.Range(-12f, 12f)) * Mathf.Max(.7f, size * .7f);
                    schedule.Add((BlackoutDuration + time + Random.Range(.12f, .9f), new Vector3(x, G + Mathf.Max(1, y), z) + offset, size * Random.Range(.35f, .6f), false));
                }
            }
            // Petites détonations en chaîne dès l'explosion : la centrale entière part en morceaux.
            for (int i = 0; i < 14; i++)
            {
                float x = Random.Range(-90f, 90f), z = Random.Range(25f, 135f);
                schedule.Add((BlackoutDuration + Random.Range(.4f, 6.2f), new Vector3(x, G + Random.Range(1, 8f), z), Random.Range(.35f, .7f), false));
            }
            At(.05f, -61, 22, 52, 2.2f);
            At(.25f, 61, 22, 52, 2.2f);
            At(.9f, -36, 10, 48, 1.4f);
            At(1.2f, 36, 10, 48, 1.4f);
            At(1.6f, 0, 4, 52, 1);
            At(1.9f, -52, 30, 70, 1);
            At(2.2f, 52, 30, 70, 1);
            At(2.5f, 96, 8, 82, 1.2f);
            At(2.9f, -24, 18, 130, 1.8f, true);
            At(3.2f, 26, 18, 128, 1.8f, true);
            At(3.6f, 62, 18, 126, 1.6f);
            At(3.9f, -60, 18, 124, 1.6f);
            At(4.2f, -42, 26, 86, .9f);
            At(4.5f, 6, 30, 117, .9f);
            At(4.9f, -46, 6, 21, .8f);
            At(5.2f, 50, 5, 21, .8f);
            At(5.5f, -72, 6, 70, .9f);
        }

        void Explosion(Vector3 p, float size, bool tower)
        {
            Fireball(p, size);
            Sparks(p, size);
            if (size >= .9f)
            {
                Smoke(p, size);
                Shockwave(new Vector3(p.x, -.4f, p.z), size);
            }
            if (size >= .6f) Fire(p + Vector3.down * Mathf.Min(p.y + .5f, 6 * size), size * 1.6f, spawned);
            Debris(p, Mathf.RoundToInt(6 * size));
            if (blastLight != null)
            {
                blastLight.transform.position = p + Vector3.up * 18;
                blastLevel = Mathf.Max(blastLevel, size);
            }
            float distance = playerCamera != null ? Vector3.Distance(playerCamera.transform.position, p) : 80;
            Play(boom, Mathf.Lerp(1, .35f, distance / 220) * Mathf.Min(1, .5f + size * .35f), Random.Range(.75f, 1.05f) / Mathf.Max(.7f, size * .6f + .4f), Mathf.Min(1.2f, distance / 343));
            float impact = Mathf.Clamp01(size * 45 / Mathf.Max(20, distance));
            shake = Mathf.Max(shake, impact);
            // L'onde de choc arrive aux manettes avec le son.
            StartCoroutine(DelayedHaptics(Mathf.Min(1.2f, distance / 343), .35f + .65f * impact, .15f + .25f * size));
            if (!tower) return;
            foreach (var tw in towers)
                if (tw.t != null && new Vector2(tw.t.position.x - p.x, tw.t.position.z - p.z).magnitude < 20)
                    collapsing.Add((tw.t, t, tw.p, tw.r));
        }

        void StartFlash()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "DisasterWhiteFlash";
            Destroy(go.GetComponent<Collider>());
            Track(go);
            flashSphere = go.transform;
            flashSphere.position = flashCenter;
            var r = go.GetComponent<Renderer>();
            if (flashMaterial != null) r.sharedMaterial = flashMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lightGo = Track(new GameObject("DisasterFlashLight"));
            lightGo.transform.position = flashCenter + Vector3.up * 10;
            flashLight = lightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.range = 800;
            flashLight.color = Color.white;
            Play(bigBoom, 1, .6f, .35f);
        }

        void Whiteout()
        {
            whiteoutAt = t;
            rumble.Stop();
            Haptics(1, .9f);
            if (flashSphere != null) flashSphere.gameObject.SetActive(false);
            if (playerCamera != null)
            {
                playerCamera.cullingMask = 1 << EndLayer;
                playerCamera.clearFlags = CameraClearFlags.SolidColor;
                playerCamera.backgroundColor = Color.white;
            }
        }

        void ReturnToRoom()
        {
            restored = true;
            stage = Stage.Aftermath;
            RestoreCamera();
            if (rig != null) rig.position = rigStart;
            if (cameraOffset != null) cameraOffset.localPosition = offsetStart;
            shake = 0;
            foreach (var g in roomSpawned) if (g != null) Destroy(g);
            roomSpawned.Clear();
            if (flashSphere != null) flashSphere.gameObject.SetActive(false);
            if (flashLight != null) flashLight.enabled = false;
            if (blastLight != null) blastLight.enabled = false;
            // Salle dévastée : alimentation de secours (écrans), éclairage coupé, alarme rouge.
            foreach (var r in roomRenderers) if (r != null) r.enabled = true;
            foreach (var c in roomCanvases) if (c != null) c.enabled = true;
            // L'écran de fin prend la place de la grande horloge (même endroit, même information).
            hiddenBoards.Clear();
            foreach (var board in FindObjectsByType<ShiftClockBoard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (board.TryGetComponent<Canvas>(out var canvas) && canvas.enabled) { canvas.enabled = false; hiddenBoards.Add(canvas); }
            FreezeLocomotion(false);
            if (!panelShown) ShowPanel();
            PlacePanel();
            if (panel != null) SetLayer(panel.transform, 0);
        }

        void Aftermath()
        {
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 3);
            if (systems != null)
                foreach (var l in systems.alarmLights) if (l != null) { l.enabled = true; l.intensity = .8f + pulse * .9f; }
            RenderSettings.ambientLight = Color.Lerp(new Color(.07f, .025f, .025f), new Color(.15f, .05f, .04f), pulse);
        }

        void ResetAll()
        {
            RestoreCamera();
            foreach (var g in spawned) if (g != null) Destroy(g);
            foreach (var g in roomSpawned) if (g != null) Destroy(g);
            spawned.Clear();
            roomSpawned.Clear();
            schedule.Clear();
            panel = null;
            flashSphere = null;
            flashLight = blastLight = null;
            foreach (var c in collapsing) if (c.t != null) c.t.SetPositionAndRotation(c.p, c.r);
            collapsing.Clear();
            foreach (var l in lightsOff) if (l != null) l.enabled = true;
            lightsOff.Clear();
            foreach (var r in roomRenderers) if (r != null) r.enabled = true;
            foreach (var c in roomCanvases) if (c != null) c.enabled = true;
            foreach (var c in hiddenBoards) if (c != null) c.enabled = true;
            hiddenBoards.Clear();
            roomRenderers.Clear();
            roomCanvases.Clear();
            if (systems != null)
            {
                foreach (var l in systems.alarmLights) if (l != null) l.enabled = false;
                systems.LightingOverride = false;
            }
            if (rig != null && stage == Stage.Running) rig.position = rigStart;
            if (cameraOffset != null) cameraOffset.localPosition = offsetStart;
            FreezeLocomotion(false);
            RenderSettings.ambientLight = savedAmbient;
            Shader.SetGlobalFloat(BlackoutId, 0);
            rumble.Stop();
            foreach (var a in fx) a.Stop();
            shake = 0;
            stage = Stage.Idle;
        }

        void RestoreCamera()
        {
            if (playerCamera == null || whiteoutAt < 0 && playerCamera.cullingMask == savedMask) return;
            playerCamera.cullingMask = savedMask;
            playerCamera.clearFlags = savedClear;
            playerCamera.backgroundColor = savedBackground;
        }

        // ───────────────────────── Salle, tours, déplacement ─────────────────────────

        /// <summary>
        /// Retrouve la caméra qui rend réellement la vue (casque ou éditeur) et la racine de son XR Origin :
        /// c'est elle qu'on projette dans les airs ; le parent direct de la caméra sert au tremblement.
        /// </summary>
        void ResolvePlayer()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled) playerCamera = main;
            else if (playerCamera == null || !playerCamera.isActiveAndEnabled)
                foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (c.isActiveAndEnabled && c.targetTexture == null) { playerCamera = c; break; }
            if (playerCamera == null) return;
            var cam = playerCamera.transform;
            Transform origin = null;
            for (var p = cam.parent; p != null; p = p.parent)
                foreach (var b in p.GetComponents<MonoBehaviour>())
                    if (b != null && b.GetType().Name == "XROrigin") origin = p;
            if (origin == null) { origin = cam; while (origin.parent != null) origin = origin.parent; }
            rig = origin != cam ? origin : null;
            cameraOffset = cam.parent != null && cam.parent != rig ? cam.parent : null;
            Debug.Log($"PlantDisaster: caméra « {playerCamera.name} », rig « {(rig != null ? rig.name : "aucun")} », offset « {(cameraOffset != null ? cameraOffset.name : "aucun")} ».");
        }

        void CollectRoom()
        {
            roomRenderers.Clear();
            roomCanvases.Clear();
            fragmentMaterials.Clear();
            var center = rig != null ? rig.position : Vector3.zero;
            bool InRoom(Vector3 p) => new Vector2(p.x - center.x, p.z - center.z).magnitude < 9 && p.y < center.y + 6;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (rig != null && r.transform.IsChildOf(rig)) continue;
                if (r.GetComponentInParent<PlantLandscape>() != null) continue;
                var b = r.bounds;
                if (b.size.magnitude > 40 || !InRoom(b.center)) continue;
                roomRenderers.Add(r);
                var m = r.sharedMaterial;
                if (m != null && !IsLit(r) && b.size.magnitude > .5f && fragmentMaterials.Count < 24 && !fragmentMaterials.Contains(m)) fragmentMaterials.Add(m);
            }
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas && c.renderMode == RenderMode.WorldSpace && InRoom(c.transform.position)) roomCanvases.Add(c);
        }

        bool IsLit(Renderer r)
        {
            if (r.GetComponent<TMP_Text>() != null) return true;
            if (systems != null && (System.Array.IndexOf(systems.screenSegments, r) >= 0 || System.Array.IndexOf(systems.pumpLamps, r) >= 0)) return true;
            foreach (var m in r.sharedMaterials)
                if (m != null && m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > .05f) return true;
            return false;
        }

        void CollectTowers()
        {
            towers.Clear();
            collapsing.Clear();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var tr = r.transform;
                if (!tr.name.StartsWith("Tour_Refroidissement")) continue;
                while (tr.parent != null && tr.parent.name.StartsWith("Tour_Refroidissement")) tr = tr.parent;
                bool known = false;
                foreach (var t0 in towers) known |= t0.t == tr;
                if (!known) towers.Add((tr, tr.position, tr.rotation));
            }
        }

        void FreezeLocomotion(bool freeze)
        {
            if (freeze)
            {
                locomotion.Clear();
                controllers.Clear();
                if (rig == null) return;
                foreach (var b in rig.GetComponentsInChildren<Behaviour>())
                {
                    string n = b.GetType().Name;
                    if (b.enabled && (n.Contains("Move") || n.Contains("Turn") || n.Contains("Teleport") || n.Contains("Locomot") || n.Contains("Climb") || n.Contains("Gravity") || n.Contains("Jump")))
                    { b.enabled = false; locomotion.Add(b); }
                }
                foreach (var c in rig.GetComponentsInChildren<CharacterController>())
                    if (c.enabled) { c.enabled = false; controllers.Add(c); }
            }
            else
            {
                foreach (var c in controllers) if (c != null) c.enabled = true;
                foreach (var b in locomotion) if (b != null) b.enabled = true;
                controllers.Clear();
                locomotion.Clear();
            }
        }

        // ───────────────────────── Écran de fin ─────────────────────────

        void ShowPanel()
        {
            panelShown = true;
            panel = Track(new GameObject("DisasterEndScreen"));
            // Écran de fin le plus simple possible : ce qui s'est passé, et quoi faire.
            EndScreenLines(panel.transform, "PERDU", new Color(1, .18f, .08f));
            SetLayer(panel.transform, EndLayer);
            PlacePanel();
        }

        // Les deux lignes communes aux écrans de fin (perdu / gagné).
        void EndScreenLines(Transform parent, string title, Color titleColor)
        {
            Line(parent, title, new Vector3(0, .12f, 0), 1.8f, titleColor, FontStyles.Bold);
            Line(parent, "Appuie sur PRÊT pour rejouer", new Vector3(0, -.12f, 0), .55f, new Color(.9f, .9f, .88f), FontStyles.Normal);
        }

        void PlacePanel() => PlaceInFront(panel);

        // Place un écran de fin à 1,70 m devant le joueur, face à lui.
        void PlaceInFront(GameObject screen)
        {
            if (screen == null || playerCamera == null) return;
            var cam = playerCamera.transform;
            var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            forward.Normalize();
            screen.transform.SetPositionAndRotation(cam.position + forward * 1.7f + Vector3.up * .05f, Quaternion.LookRotation(forward));
        }

        // ── Écran de victoire : même style que PERDU, en vert, quand les 3 rounds sont tenus. ──

        GameObject winPanel;
        readonly List<Canvas> boardsHiddenForWin = new List<Canvas>();

        void UpdateWinScreen(RepairRound round)
        {
            bool won = round.Phase == RepairPhase.Complete && round.Won;
            if (won && winPanel == null) ShowWinScreen();
            else if (!won && winPanel != null) HideWinScreen();
        }

        void ShowWinScreen()
        {
            if (playerCamera == null || !playerCamera.isActiveAndEnabled) ResolvePlayer();
            winPanel = new GameObject("WinEndScreen");
            EndScreenLines(winPanel.transform, "GAGNÉ", new Color(.35f, 1, .55f));
            PlaceInFront(winPanel);

            // Comme pour PERDU, l'écran de fin remplace la grande horloge.
            foreach (var board in FindObjectsByType<ShiftClockBoard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!board.TryGetComponent<Canvas>(out var canvas) || !canvas.enabled) continue;
                canvas.enabled = false;
                boardsHiddenForWin.Add(canvas);
            }
        }

        void HideWinScreen()
        {
            Destroy(winPanel);
            winPanel = null;
            foreach (var canvas in boardsHiddenForWin) if (canvas != null) canvas.enabled = true;
            boardsHiddenForWin.Clear();
        }

        void Line(Transform parent, string text, Vector3 local, float size, Color color, FontStyles style)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var tmp = go.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(2.4f, .3f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void SetLayer(Transform tr, int layer)
        {
            tr.gameObject.layer = layer;
            foreach (Transform c in tr) SetLayer(c, layer);
        }

    }
}
