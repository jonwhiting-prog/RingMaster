using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Ringmaster
{
    /// Ringmaster: one level, three shapes, four hoops and touch steering.
    /// Ported from the Godot starter. Builds everything in code, so it runs in any scene:
    /// press Play and it appears. Gameplay uses "logical pixels" (the screen is 600 tall, y down).
    public class RingmasterGame : MonoBehaviour
    {
        [Tooltip("Lets the game fly itself, for testing.")]
        public bool autoPilot = false;
        [Tooltip("Level file in Resources/Levels, without .json")]
        public string levelName = "meadow_skies_1";

        const float PX = 220f; // player's x on screen

        class Gate { public float x; public List<HoopView> hoops = new List<HoopView>(); public bool done; public int set, k; }
        class Sparkle { public Vector2 pos; public bool got; public SpriteRenderer sr; }
        class Bit { public Vector2 p, v; public float life, size, rot, spin; public Color col; public SpriteRenderer sr; }
        class Cloud { public Transform tr; public float x, y, s; }
        enum UiState { Start, Play, Result }

        // Run this game automatically in any scene that doesn't already have one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<RingmasterGame>() == null)
                new GameObject("Ringmaster").AddComponent<RingmasterGame>();
        }

        LevelData level;
        readonly List<Gate> gates = new List<Gate>();
        readonly List<Sparkle> sparkles = new List<Sparkle>();
        readonly List<Bit> burst = new List<Bit>();
        readonly List<Cloud> clouds = new List<Cloud>();
        float finishX;
        Color themeTop = GameData.Hex("#8fd3ff"), themeBottom = GameData.Hex("#e8f7ff");

        float dist, py = 300f, vy, heat, toasty, lift, shake, bounce, bounceFrom, bounceTo, ringT, t;
        int expect, wrong, misses, got;
        bool onFire, wet, playing;
        Vector2 ringPos;
        readonly HashSet<string> seen = new HashSet<string>();

        bool touching;
        float touchY = 300f;
        string shapeKind = "circle";
        int difficulty = 1;
        string playerName = "";
        UiState ui = UiState.Start;
        string resultText = "";
        string pipText = "";
        float pipTimer;

        Camera cam;
        Transform worldRoot, levelRoot;
        PlayerView player;
        SpriteRenderer bgTop, bgBottom, impactRing, lanternPost, lanternGlow, lanternBody, lanternEdge;

        float VW => 600f * cam.aspect;
        Vector3 W(float x, float y) => new Vector3((x - VW / 2f) / 100f, (300f - y) / 100f, 0f);

        // ---------------- setup ----------------

        void Awake()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = 3f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;

            worldRoot = new GameObject("World").transform;
            bgBottom = SpriteFactory.Make(worldRoot, SpriteFactory.Pixel, themeBottom, -100, "sky-bottom");
            bgTop = SpriteFactory.Make(worldRoot, SpriteFactory.Gradient, themeTop, -99, "sky-top");

            var rng = new System.Random(5);
            for (int i = 0; i < 9; i++)
            {
                var c = new Cloud { tr = new GameObject("Cloud").transform, x = i * 260f + (float)rng.NextDouble() * 200f, y = 40f + (float)rng.NextDouble() * 480f, s = 0.6f + (float)rng.NextDouble() * 0.8f };
                c.tr.SetParent(worldRoot, false);
                AddPuff(c.tr, 0f, 0f, 26f * c.s);
                AddPuff(c.tr, 30f * c.s, -12f * c.s, 32f * c.s);
                AddPuff(c.tr, 62f * c.s, 0f, 24f * c.s);
                clouds.Add(c);
            }

            lanternPost = SpriteFactory.Make(worldRoot, SpriteFactory.Pixel, GameData.Hex("#8a6a3c"), -5, "lantern-post");
            lanternGlow = SpriteFactory.Make(worldRoot, SpriteFactory.Disc, new Color(1f, 0.9f, 0.47f, 0.35f), -4, "lantern-glow");
            lanternEdge = SpriteFactory.Make(worldRoot, SpriteFactory.Pixel, GameData.Ink, -3, "lantern-edge");
            lanternBody = SpriteFactory.Make(worldRoot, SpriteFactory.Pixel, GameData.Hex("#ffcf3f"), -2, "lantern");

            player = new PlayerView(worldRoot);
            player.SetVisible(false);
            impactRing = SpriteFactory.Make(worldRoot, SpriteFactory.RingCircle, Color.white, 30, "impact-ring");
            impactRing.enabled = false;

            if (autoPilot)
            {
                playerName = "Bot";
                StartLevel();
            }
        }

        static void AddPuff(Transform parent, float x, float y, float r)
        {
            var sr = SpriteFactory.Make(parent, SpriteFactory.Disc, new Color(1f, 1f, 1f, 0.75f), -50, "puff");
            sr.transform.localPosition = new Vector3(x / 100f, -y / 100f, 0f);
            sr.transform.localScale = Vector3.one * (r / 32f);
        }

        // ---------------- level ----------------

        void StartLevel()
        {
            if (levelRoot != null) Destroy(levelRoot.gameObject);
            levelRoot = new GameObject("Level").transform;
            levelRoot.SetParent(worldRoot, false);
            gates.Clear();
            sparkles.Clear();
            foreach (var b in burst) Destroy(b.sr.gameObject);
            burst.Clear();

            var asset = Resources.Load<TextAsset>("Levels/" + levelName);
            level = JsonUtility.FromJson<LevelData>(asset.text);
            if (level.theme != null && level.theme.Length == 2)
            {
                themeTop = GameData.Hex(level.theme[0]);
                themeBottom = GameData.Hex(level.theme[1]);
            }

            int set = 0, k = 0;
            foreach (var g in level.gates)
            {
                var gate = new Gate { x = g.x, set = set, k = k };
                foreach (var hd in g.hoops)
                {
                    var h = new HoopView(hd.type, levelRoot) { baseY = hd.y, amp = hd.amp, phase = Random.value * Mathf.PI * 2f };
                    gate.hoops.Add(h);
                }
                gates.Add(gate);
                if (++k == 4) { k = 0; set++; }
            }

            var rng = new System.Random(11);
            int perGap = Mathf.Max(1, level.sparkles_per_gap);
            for (int i = 0; i < gates.Count; i++)
            {
                float x0 = gates[i].x;
                float x1 = i + 1 < gates.Count ? gates[i + 1].x : x0 + 520f;
                float sy = 140f + (float)rng.NextDouble() * 320f;
                for (int s = 1; s <= perGap; s++)
                {
                    float y = Mathf.Clamp(sy + Mathf.Sin(s + (float)rng.NextDouble()) * 60f, 70f, 530f);
                    var sp = new Sparkle { pos = new Vector2(x0 + (x1 - x0) * s / (perGap + 1f), y) };
                    sp.sr = SpriteFactory.Make(levelRoot, SpriteFactory.Star, GameData.Hex("#ffe36b"), -10, "sparkle");
                    sparkles.Add(sp);
                }
            }
            finishX = gates[gates.Count - 1].x + level.finish_after;

            dist = 0f; py = 300f; vy = 0f; expect = 0;
            onFire = wet = false;
            heat = toasty = lift = shake = bounce = ringT = 0f;
            wrong = misses = got = 0;
            seen.Clear();
            playing = true;
            ui = UiState.Play;
            player.SetVisible(true);
            player.SetKind(shapeKind);
            Say(level.intro.Replace("{name}", Name()), 5f);
        }

        string Name() => string.IsNullOrEmpty(playerName) ? "friend" : playerName;
        ShapeStats Shape() => GameData.Shapes[shapeKind];
        float HoopY(HoopView h) => h.baseY + (h.amp > 0f ? Mathf.Sin(t * 1.6f + h.phase) * h.amp : 0f);

        // ---------------- loop ----------------

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            if (pipTimer > 0f) pipTimer -= dt;
            UpdateFx(dt);
            if (playing) Step(dt);
            Render();
        }

        void Step(float dt)
        {
            var sh = Shape();
            toasty -= dt;
            lift -= dt;
            shake -= dt;

            ReadInput();

            float spd = GameData.BaseSpeed * sh.speed * GameData.DiffSpeeds[difficulty];
            if (onFire) spd *= GameData.FireBoost;
            if (toasty > 0f) spd *= 0.5f;
            if (onFire)
            {
                heat -= dt * sh.heat;
                if (heat <= 0f) TooToasty();
            }

            float prevX = dist + PX;
            if (bounce > 0f)
            {
                // Bounce back: swoop backwards with an ease-out, then fly on.
                bounce -= dt;
                float p = 1f - Mathf.Max(bounce, 0f) / GameData.BounceSeconds;
                dist = Mathf.Lerp(bounceFrom, bounceTo, 1f - Mathf.Pow(1f - p, 3f));
                prevX = dist + PX;
            }
            else
            {
                dist += spd * dt;
            }
            float nowX = dist + PX;

            float steer = 5f * sh.steer * (wet ? sh.heavy : 1f);
            if (touching)
            {
                py += (touchY - py) * Mathf.Min(1f, steer * dt);
                vy = 0f;
            }
            else
            {
                float grav = wet ? 120f + 200f * (1f - sh.heavy) : 90f;
                vy = Mathf.Min(vy + grav * dt, wet ? 230f : 140f);
                py += vy * dt;
            }
            if (lift > 0f) py -= 200f * dt;
            py = Mathf.Clamp(py, 40f, 560f);
            if (py >= 560f) vy = 0f;

            foreach (var g in gates)
            {
                if (g.done) continue;
                if (prevX < g.x && nowX >= g.x) { HandleGate(g); break; }
            }

            foreach (var s in sparkles)
            {
                if (!s.got && Mathf.Abs(s.pos.x - nowX) < 26f && Mathf.Abs(s.pos.y - py) < 30f)
                {
                    s.got = true;
                    got++;
                }
            }

            if (nowX >= finishX) Finish();
        }

        void ReadInput()
        {
            if (autoPilot) { AutoSteer(); return; }
            bool down = false, up = false, dn = false;
            float sy = 0f;
#if ENABLE_INPUT_SYSTEM
            var pointer = Pointer.current;
            if (pointer != null)
            {
                down = pointer.press.isPressed;
                sy = pointer.position.ReadValue().y;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                up = kb.upArrowKey.isPressed || kb.wKey.isPressed;
                dn = kb.downArrowKey.isPressed || kb.sKey.isPressed;
            }
#else
            down = Input.GetMouseButton(0);
            sy = Input.mousePosition.y;
            up = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W);
            dn = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S);
#endif
            if (up || dn)
            {
                touching = true;
                touchY = py + (up ? -90f : 90f);
            }
            else
            {
                touching = down;
                if (down) touchY = (Screen.height - sy) / Screen.height * 600f;
            }
        }

        void AutoSteer()
        {
            foreach (var g in gates)
            {
                if (g.done || g.x <= dist + PX - 5f) continue;
                foreach (var h in g.hoops)
                {
                    if (h.type == GameData.Seq[expect])
                    {
                        touching = true;
                        touchY = HoopY(h);
                        return;
                    }
                }
                return;
            }
        }

        // ---------------- rules ----------------

        void HandleGate(Gate g)
        {
            string want = GameData.Seq[expect];
            HoopView hit = null;
            foreach (var h in g.hoops)
            {
                if (Mathf.Abs(py - HoopY(h)) < GameData.HoopRadius * 0.85f) { hit = h; break; }
            }
            if (hit == null)
            {
                misses++;
                BounceBack(GameData.MissLoop);
                return;
            }
            if (hit.type != want)
            {
                wrong++;
                BounceBack(GameData.WrongBounce);
                return;
            }
            g.done = true;
            foreach (var h in g.hoops) h.done = true;
            Apply(want);
            expect = (expect + 1) % 4;
        }

        void BounceBack(float back)
        {
            bounce = GameData.BounceSeconds;
            bounceFrom = dist;
            bounceTo = dist - back;
            shake = 0.35f;
            StarBurst(new Vector2(PX, py));
            Say(GameData.FailLine.Replace("{name}", Name()), 2.8f);
        }

        void StarBurst(Vector2 at)
        {
            Color[] cols = { GameData.Hex("#ffe36b"), Color.white, GameData.Hex("#ff6fa8"), GameData.Hex("#ffcf3f"), GameData.Hex("#9cc8ff") };
            for (int i = 0; i < GameData.BurstStars; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float spd = Random.Range(180f, 460f);
                var b = new Bit
                {
                    p = at,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spd,
                    life = Random.Range(0.6f, 1.1f),
                    size = Random.Range(7f, 15f),
                    col = cols[Random.Range(0, cols.Length)],
                    spin = Random.Range(-8f, 8f),
                };
                b.sr = SpriteFactory.Make(worldRoot, SpriteFactory.Star, b.col, 31, "burst");
                burst.Add(b);
            }
            ringT = 0.45f;
            ringPos = at;
        }

        void Apply(string type)
        {
            switch (type)
            {
                case "fire":
                    onFire = true;
                    heat = GameData.HeatSeconds;
                    if (!seen.Contains("fire")) Say("Fire hoop! You're speedy and warm. Find Water before your heat bar runs out.");
                    break;
                case "water":
                    onFire = false;
                    heat = 0f;
                    wet = true;
                    if (!seen.Contains("water")) Say("Splash! You're soggy and heavy now. A Wind hoop will dry you.");
                    break;
                case "wind":
                    wet = false;
                    lift = 0.45f;
                    if (!seen.Contains("wind")) Say("Whoosh! All dry. The Star hoop clears everything.");
                    break;
                default:
                    onFire = false;
                    wet = false;
                    string[] lines = { "Nice flying, {0}!", "That's a full set, {0}!", "Wow, {0}, you're a natural!" };
                    Say(string.Format(lines[Random.Range(0, lines.Length)], Name()), 2.2f);
                    break;
            }
            seen.Add(type);
        }

        void TooToasty()
        {
            onFire = false;
            heat = 0f;
            toasty = GameData.ToastySeconds;
            expect = 0;
            Gate fireGate = null;
            foreach (var g in gates) if (g.k == 0 && g.done) fireGate = g;
            if (fireGate != null)
            {
                foreach (var g in gates)
                {
                    if (g.set != fireGate.set) continue;
                    g.done = false;
                    foreach (var h in g.hoops) h.done = false;
                }
                dist = fireGate.x - PX - 260f;
            }
            Say("Too toasty! Let's swoop back to the Fire hoop and try again.", 3f);
        }

        void Finish()
        {
            playing = false;
            touching = false;
            pipTimer = 0f;
            int stars = 1;
            if (got >= sparkles.Count * 0.7f) stars++;
            if (wrong == 0) stars++;
            resultText = $"{level.title} complete!\n{stars} of 3 stars\n\n{level.outro.Replace("{name}", Name())}\n\nSparkles {got} of {sparkles.Count}   Bounces {wrong}   Loop-arounds {misses}";
            ui = UiState.Result;
            Debug.Log($"RESULT stars={stars} wrong={wrong} misses={misses} sparkles={got}/{sparkles.Count} time={t:0.0}");
        }

        // ---------------- effects and drawing ----------------

        void UpdateFx(float dt)
        {
            ringT -= dt;
            for (int i = burst.Count - 1; i >= 0; i--)
            {
                var b = burst[i];
                b.v *= 1f - 2.2f * dt;  // air drag
                b.v.y += 260f * dt;     // a little gravity
                b.p += b.v * dt;
                b.life -= dt;
                b.rot += b.spin * dt;
                if (b.life <= 0f)
                {
                    Destroy(b.sr.gameObject);
                    burst.RemoveAt(i);
                }
            }
            // Show only the gate you are flying towards; passed gates fade away.
            Gate current = null;
            foreach (var g in gates) if (!g.done) { current = g; break; }
            foreach (var g in gates)
            {
                float target = g == current ? 1f : 0f;
                foreach (var h in g.hoops) h.SetAlpha(Mathf.MoveTowards(h.alpha, target, dt * 4f));
            }
        }

        void Render()
        {
            float vw = VW;
            float camW = vw / 100f;
            cam.backgroundColor = themeBottom;
            bgBottom.color = themeBottom;
            bgBottom.transform.position = new Vector3(0, 0, 1f);
            bgBottom.transform.localScale = new Vector3((vw + 4f) / 4f, 604f / 4f, 1f); // Pixel sprite is 4 logical px
            bgTop.color = themeTop;
            bgTop.transform.position = new Vector3(0, 0, 0.9f);
            bgTop.transform.localScale = new Vector3((camW + 0.1f) * 64f, 6.04f, 1f); // Gradient sprite is 1/64 x 1 units

            float shakeX = shake > 0f ? Random.Range(-4f, 4f) : 0f;
            float span = 9f * 260f;
            foreach (var c in clouds)
            {
                float cx = Mathf.Repeat(c.x - dist * 0.3f, span) - 120f;
                c.tr.position = W(cx, c.y);
            }

            foreach (var g in gates)
                foreach (var h in g.hoops)
                    h.root.position = W(g.x - dist + shakeX, HoopY(h));

            foreach (var s in sparkles)
            {
                float x = s.pos.x - dist + shakeX;
                bool show = !s.got && x > -20f && x < vw + 20f;
                s.sr.enabled = show;
                if (show)
                {
                    s.sr.transform.position = W(x, s.pos.y);
                    s.sr.transform.localScale = Vector3.one * ((9f + Mathf.Sin(t * 6f + x) * 2f) / 10f);
                }
            }

            bool lanternOn = level != null;
            float fx = finishX - dist + shakeX;
            lanternPost.enabled = lanternGlow.enabled = lanternBody.enabled = lanternEdge.enabled = lanternOn;
            if (lanternOn)
            {
                PlaceRect(lanternPost, fx - 4f, 300f, 8f, 300f);
                lanternGlow.transform.position = W(fx, 280f);
                lanternGlow.transform.localScale = Vector3.one * (70f / 32f);
                PlaceRect(lanternEdge, fx - 25f, 247f, 50f, 62f);
                PlaceRect(lanternBody, fx - 22f, 250f, 44f, 56f);
            }

            if (level != null)
            {
                var sh = Shape();
                float y = py;
                player.root.localRotation = Quaternion.identity;
                player.root.localScale = Vector3.one;
                if (bounce > 0f)
                {
                    float bp = 1f - bounce / GameData.BounceSeconds;
                    y -= Mathf.Sin(bp * Mathf.PI) * 60f;                 // hop up and back down
                    player.root.localRotation = Quaternion.Euler(0, 0, bp * 360f); // one backflip
                    float squash = 1f + Mathf.Sin(bp * Mathf.PI * 3f) * 0.18f * (1f - bp);
                    player.root.localScale = new Vector3(squash, 2f - squash, 1f);
                }
                player.root.position = W(PX, y);
                player.SetKind(shapeKind);
                player.SetGlow(onFire);
                player.SetTint(wet ? GameData.Hex("#9cc8ff") : (toasty > 0f ? GameData.Hex("#b8b0a8") : sh.color));
                player.SetMood(bounce > 0f || toasty > 0f);
            }

            foreach (var b in burst)
            {
                b.sr.transform.position = W(b.p.x, b.p.y);
                b.sr.transform.localRotation = Quaternion.Euler(0, 0, -b.rot * Mathf.Rad2Deg);
                b.sr.transform.localScale = Vector3.one * (b.size / 10f);
                b.sr.color = new Color(b.col.r, b.col.g, b.col.b, Mathf.Clamp01(b.life * 1.6f));
            }

            impactRing.enabled = ringT > 0f;
            if (ringT > 0f)
            {
                float rp = 1f - ringT / 0.45f;
                impactRing.transform.position = W(ringPos.x, ringPos.y);
                impactRing.transform.localScale = Vector3.one * ((20f + rp * 90f) / 50f);
                impactRing.color = new Color(1f, 1f, 1f, 1f - rp);
            }
        }

        void PlaceRect(SpriteRenderer sr, float x, float y, float w, float h)
        {
            sr.transform.position = W(x + w / 2f, y + h / 2f);
            sr.transform.localScale = new Vector3(w / 4f, h / 4f, 1f);
        }

        void Say(string text, float secs = 3.2f)
        {
            pipText = "Pip: " + text;
            pipTimer = secs;
        }

        // ---------------- UI (IMGUI: simple, no extra packages) ----------------

        GUIStyle label, title, bubble, button, field, selected;
        Texture2D white;

        void MakeStyles()
        {
            if (label != null) return;
            white = Texture2D.whiteTexture;
            label = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            label.normal.textColor = GameData.Ink;
            title = new GUIStyle(label) { fontSize = 34, fontStyle = FontStyle.Bold };
            title.normal.textColor = GameData.Hex("#ff7a2f");
            bubble = new GUIStyle(label) { fontSize = 16, alignment = TextAnchor.UpperLeft, padding = new RectOffset(12, 12, 8, 8) };
            bubble.normal.background = white;
            button = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            button.normal.background = Solid(GameData.Hex("#2f8bff"));
            button.hover.background = Solid(GameData.Hex("#4a9cff"));
            button.active.background = Solid(GameData.Hex("#ffcf3f"));
            button.normal.textColor = button.hover.textColor = Color.white;
            button.active.textColor = GameData.Ink;
            selected = new GUIStyle(button);
            selected.normal.background = selected.hover.background = Solid(GameData.Hex("#ffcf3f"));
            selected.normal.textColor = selected.hover.textColor = GameData.Ink;
            field = new GUIStyle(GUI.skin.textField) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        }

        static Texture2D Solid(Color c)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void OnGUI()
        {
            MakeStyles();
            float k = Screen.height / 600f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float vw = Screen.width / k;

            if (ui == UiState.Play)
            {
                string want = GameData.Seq[expect];
                var hud = new GUIStyle(label) { fontStyle = FontStyle.Bold };
                hud.normal.textColor = want == "standard" ? GameData.Hex("#f5b400") : GameData.Hoops[want].badge;
                GUI.Label(new Rect(vw / 2f - 150f, 6f, 300f, 30f), "Next: " + GameData.Hoops[want].name, hud);
                if (onFire)
                {
                    Box(new Rect(vw / 2f - 80f, 40f, 160f, 12f), new Color(0.45f, 0.6f, 0.75f));
                    Box(new Rect(vw / 2f - 80f, 40f, 160f * Mathf.Clamp01(heat / GameData.HeatSeconds), 12f), GameData.Hex("#ff7a2f"));
                }
                var left = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft, fontSize = 18 };
                GUI.Label(new Rect(14f, 6f, 200f, 28f), "Sparkles: " + got, left);
                Box(new Rect(16f, 584f, vw - 32f, 6f), new Color(1f, 1f, 1f, 0.6f));
                Box(new Rect(16f, 584f, (vw - 32f) * Mathf.Clamp01((dist + PX) / finishX), 6f), GameData.Hex("#ffcf3f"));
                // name under the player, kept upright
                var nameStyle = new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Bold };
                float ny = py + 38f - (bounce > 0f ? Mathf.Sin((1f - bounce / GameData.BounceSeconds) * Mathf.PI) * 60f : 0f);
                GUI.Label(new Rect(PX - 60f, ny, 120f, 22f), playerName, nameStyle);
            }

            if (pipTimer > 0f && ui == UiState.Play)
            {
                float h = bubble.CalcHeight(new GUIContent(pipText), 320f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.93f);
                GUI.Box(new Rect(10f, 40f, 320f, h), pipText, bubble);
                GUI.color = old;
            }

            if (ui == UiState.Start) DrawStart(vw);
            if (ui == UiState.Result) DrawResult(vw);
        }

        void DrawStart(float vw)
        {
            var r = new Rect(vw / 2f - 230f, 60f, 460f, 470f);
            Box(r, Color.white);
            GUILayout.BeginArea(new Rect(r.x + 20f, r.y + 16f, r.width - 40f, r.height - 32f));
            GUILayout.Label("Ringmaster", title, GUILayout.Height(50f));
            GUILayout.Label("Your name", label);
            playerName = GUILayout.TextField(playerName, 12, field, GUILayout.Height(48f));
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            foreach (var kind in GameData.ShapeOrder)
            {
                if (GUILayout.Button(GameData.Shapes[kind].label, kind == shapeKind ? selected : button, GUILayout.Height(52f)))
                    shapeKind = kind;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", button, GUILayout.Width(60f), GUILayout.Height(48f))) difficulty = Mathf.Max(0, difficulty - 1);
            GUILayout.Label("Difficulty: " + GameData.DiffNames[difficulty], label, GUILayout.Height(48f));
            if (GUILayout.Button("+", button, GUILayout.Width(60f), GUILayout.Height(48f))) difficulty = Mathf.Min(GameData.DiffNames.Length - 1, difficulty + 1);
            GUILayout.EndHorizontal();
            GUILayout.Space(16f);
            if (GUILayout.Button("Let's fly!", button, GUILayout.Height(56f)))
            {
                playerName = playerName.Trim();
                StartLevel();
            }
            GUILayout.EndArea();
        }

        void DrawResult(float vw)
        {
            var r = new Rect(vw / 2f - 250f, 90f, 500f, 420f);
            Box(r, Color.white);
            GUILayout.BeginArea(new Rect(r.x + 20f, r.y + 16f, r.width - 40f, r.height - 32f));
            GUILayout.Label(resultText, label);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Fly it again", button, GUILayout.Height(52f))) StartLevel();
            GUILayout.Space(8f);
            if (GUILayout.Button("Change shape", button, GUILayout.Height(52f)))
            {
                ui = UiState.Start;
                player.SetVisible(false);
            }
            GUILayout.EndArea();
        }
    }
}
