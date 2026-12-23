// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.BellWarden
{
    /// <summary>
    ///     A duel against the Bell Warden, a boss whose behaviour tree is drawn beside the arena while it thinks: what it
    ///     is doing, what it refused and why, what it remembers about you, and the last twenty seconds to go back over.
    ///     The fight and the tree live in the Core folder, without scene objects; this shows them.
    /// </summary>
    public class WardenDemo : MonoBehaviour, IAIDebugLabel
    {
        internal enum Who { You, Novice, Regular, Expert }
        const float Tick = 1f / 60f;

        internal Fight fight;
        internal Who who = Who.Regular;
        internal bool paused, showTree = true;
        /// <summary> Frame of the time strip being looked at, or -1 to follow the fight </summary>
        internal int scrub = -1;
        internal Lab lab;
        internal bool showLab;
        internal readonly Director director = new Director();
        internal int wins, losses;
        internal struct Note { public int Tick; public Happening Kind; }
        internal readonly List<Note> notes = new List<Note>(256);

        Bot bot;
        BossRig boss;
        HeroRig hero;
        Court court;
        Fx fx;
        TreeView view;
        Camera cam;
        Light moon;
        Material stone, bossSkin, heroSkin, night, flat, glow;
        readonly Transform[] bells = new Transform[8];
        readonly Vector4[] fireAt = new Vector4[6], fireColour = new Vector4[6];

        float high, accumulator, stop, shake, over, bossFlash, heroFlash, banner, oldShadows, message;
        string bannerText, messageText;
        Color messageInk;
        V heroWas, bossWas;
        Vector3 away = new Vector3(0f, 0f, -1f), focus;
        int seed = 1, read, shownTick;
        Orders held;
        GUIStyle titleStyle, smallStyle, bigStyle, midStyle;
        float stylesScale = -1f;
        internal Rect arena;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.orthographic = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.025f, 0.06f);
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 200f;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) moon = l;
            if (moon == null) moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.66f, 0.74f, 1f);
            moon.intensity = 1.05f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.85f;
            moon.shadowBias = 0.03f;
            moon.transform.rotation = Quaternion.Euler(46f, 142f, 0f);
            oldShadows = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = 45f;

            Shader lit = Resources.Load<Shader>("AICookbook-Warden"), thin = Resources.Load<Shader>("AICookbook-WardenFx");
            stone = new Material(lit); bossSkin = new Material(lit); heroSkin = new Material(lit); night = new Material(lit);
            flat = new Material(thin); glow = new Material(thin);
            glow.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.One);
            glow.renderQueue = 3100;

            court = new Court(transform, stone, night);
            boss = new BossRig(transform, bossSkin);
            hero = new HeroRig(transform, heroSkin);
            fx = new Fx(transform, flat, glow);
            var shapes = new Shapes();
            for (int i = 0; i < bells.Length; i++)
            {
                shapes.Turn(new Paint(0xa47c40, 0.9f), Shapes.Profile(1.15f, 0f, 1.1f, 0.12f, 0.85f, 0.35f, 0.72f, 1.05f, 0.45f, 1.45f, 0f, 1.55f), 20);
                shapes.Turn(new Paint(0xd2ac5e, 1f), Shapes.Profile(1.17f, 0f, 1.2f, 0.09f, 1.1f, 0.14f), 20);
                shapes.Turn(new Paint(0xffab38, 0f, 0.8f), Shapes.Profile(0.9f, 0.02f, 0f, 0.3f), 20);
                shapes.Tube(new Paint(0x6a5030, 0.8f), new Vector3(0f, 1.5f, 0f), new Vector3(0f, 1.8f, 0f), 0.14f, 0.14f);
                bells[i] = shapes.Part("FallingBell" + i, transform, bossSkin);
                bells[i].gameObject.SetActive(false);
            }
            fight = new Fight(seed);
            bot = new Bot(Player.Regular, seed);
            view = new TreeView(this);
            Restart(false);
        }

        void OnDestroy()
        {
            if (cam != null) cam.ResetProjectionMatrix();
            if (oldShadows > 0f) QualitySettings.shadowDistance = oldShadows;
            fx?.Drop();
            foreach (var f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) Destroy(f.sharedMesh);
            foreach (var m in new[] { stone, bossSkin, heroSkin, night, flat, glow }) if (m != null) Destroy(m);

        }

        /// <summary> A new fight. What the boss has learned stays unless told to forget </summary>
        internal void Restart(bool keepHabits = true)
        {
            if (who != Who.You) bot.Player = Player.Levels[(int)who - 1];
            if (!keepHabits) { director.Reset(); wins = losses = 0; }
            fight.Tempo = fight.On.Director ? director.Tempo : 0.5f;
            fight.Reset(++seed, keepHabits);
            bot.Reset(seed);
            read = 0; over = 0f; accumulator = 0f; scrub = -1; stop = 0f; message = 0f;
            held = default;
            notes.Clear();
            heroWas = fight.Hero.Pos; bossWas = fight.Boss.Pos;
            away = new Vector3(0f, 0f, -1f); focus = new Vector3(0f, 1.4f, -1f);
            boss.Snap(At(bossWas), Dir(fight.Boss.Face));
            Banner("THE BELL WARDEN", 2.2f);
        }

        internal void Choose(Who w) { who = w; Restart(); }

        void Banner(string text, float seconds) { bannerText = text; banner = seconds; }
        void Say(string text, Color ink) { messageText = text; messageInk = ink; message = 1.1f; }

        static Vector3 At(V v) => new Vector3(v.X, 0f, v.Y);
        static Vector3 Dir(V v) => new Vector3(v.X, 0f, v.Y);

        // ---------------------------------------------------------------- running

        void Update()
        {
            if (fight == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            ReadKeys();
            if (showLab)
            {
                if (lab != null && !lab.Finished)
                {
                    var sw = Stopwatch.StartNew();
                    while (!lab.Finished && sw.ElapsedMilliseconds < 25) lab.Step();
                }
                return;
            }
            stop -= dt;
            if (!paused && stop <= 0f)
            {
                accumulator += dt;
                for (int guard = 0; accumulator >= Tick && guard < 8 && stop <= 0f; guard++) { accumulator -= Tick; Step(); }
            }
            if (fight.Winner != 0 && !paused)
            {
                over += dt;
                if (over > (who == Who.You ? 12f : 4.5f)) Restart();
            }
            banner -= dt; message -= dt;
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.8f * Mathf.Max(0.25f, shake * 3f));
            bossFlash = Mathf.MoveTowards(bossFlash, 0f, dt * 5f);
            heroFlash = Mathf.MoveTowards(heroFlash, 0f, dt * 4f);
        }

        /// <summary> One tick of the fight, and whatever it throws up </summary>
        internal void Step()
        {
            if (fight.Winner != 0) return;
            heroWas = fight.Hero.Pos; bossWas = fight.Boss.Pos;
            Orders o;
            if (who == Who.You) { o = held; held.Roll = held.Light = held.Heavy = held.Heal = false; }
            else o = bot.Act(fight);
            fight.Step(o);
            while (read < fight.Happened) Show(fight.Events[read++ % fight.Events.Length]);
        }

        void Show(Occurrence e)
        {
            var at = At(e.At);
            switch (e.Kind)
            {
                case Happening.Hit:
                    stop = 0.09f; shake = Mathf.Max(shake, e.Amount > 30f ? 0.45f : 0.28f); heroFlash = 1f;
                    fx.Sparks(at + Vector3.up * 1.1f, 18, 1f, 0.35f, 0.2f, 6f); fx.Flash(at + Vector3.up * 1.1f, 0.6f, 1f, 0.3f, 0.2f);
                    Say($"-{e.Amount.ToString("F0", CultureInfo.InvariantCulture)}  {MoveDef.Of(e.Move).Name}", new Color(1f, 0.45f, 0.35f));
                    break;
                case Happening.Parry:
                    stop = 0.14f; shake = Mathf.Max(shake, 0.2f);
                    var mid = at + Dir((fight.Boss.Pos - e.At).Unit) * 0.6f + Vector3.up * 1.25f;
                    fx.Sparks(mid, 34, 1f, 0.9f, 0.55f, 8f); fx.Flash(mid, 0.9f, 1f, 0.95f, 0.7f);
                    Say("Parry", new Color(1f, 0.93f, 0.65f));
                    break;
                case Happening.Block:
                    stop = 0.05f; shake = Mathf.Max(shake, 0.18f);
                    fx.Sparks(at + Vector3.up * 1.2f, 12, 0.8f, 0.85f, 1f, 5f); fx.Dust(at, 6, 2f, 0.3f);
                    Say($"Blocked  -{e.Amount.ToString("F0", CultureInfo.InvariantCulture)}", new Color(0.75f, 0.82f, 1f));
                    break;
                case Happening.Dodged: Say("Slipped through", new Color(0.65f, 0.95f, 0.85f)); break;
                case Happening.Struck:
                    stop = e.Amount > 15f ? 0.09f : 0.045f; bossFlash = 1f; shake = Mathf.Max(shake, e.Amount > 15f ? 0.16f : 0.06f);
                    var hit = at + Vector3.up * 1.7f;
                    fx.Sparks(hit, e.Amount > 15f ? 22 : 10, 1f, 0.75f, 0.35f, 6f); fx.Flash(hit, e.Amount > 15f ? 0.55f : 0.3f, 1f, 0.8f, 0.45f);
                    break;
                case Happening.Slam:
                    shake = Mathf.Max(shake, e.Move == Move.Leap ? 0.6f : 0.48f);
                    fx.Dust(at, 40, 7f, 0.55f); fx.Sparks(at + Vector3.up * 0.1f, 16, 1f, 0.7f, 0.3f, 5f);
                    break;
                case Happening.Land:
                    shake = Mathf.Max(shake, 0.3f); fx.Dust(at, 24, 5f, 0.5f); fx.Sparks(at + Vector3.up * 0.2f, 20, 1f, 0.75f, 0.3f, 6f);
                    break;
                case Happening.Stagger: shake = Mathf.Max(shake, 0.25f); Say("Staggered", new Color(1f, 0.85f, 0.4f)); break;
                case Happening.Phase:
                    shake = 0.5f; fx.Dust(at, 30, 9f, 0.6f);
                    Banner(e.Amount >= 3f ? "THE BELL CRACKS" : "THE BELL TOLLS", 2.2f);
                    break;
                case Happening.Over:
                    bool won = e.Amount > 0f;
                    if (won) wins++; else losses++;
                    if (fight.On.Director) director.After(won);
                    Banner(won ? "THE BELL IS SILENT" : "THE WANDERER FALLS", 20f);
                    break;
            }
            if (e.Kind != Happening.Struck && e.Kind != Happening.Slam && notes.Count < 2000) notes.Add(new Note { Tick = e.Tick, Kind = e.Kind });
        }

        internal void SetSwitches(Switches s)
        {
            bool random = s.Random != fight.On.Random;
            if (s.Director && !fight.On.Director) director.Reset();
            fight.On = s;
            if (random) { fight.Brain.Rethink(); scrub = -1; }
            fight.Tempo = s.Director ? director.Tempo : 0.5f;
        }

        internal void OpenLab()
        {
            showLab = true;
            if (lab == null) lab = new Lab(60);
        }

        void ReadKeys()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.B)) { if (showLab) showLab = false; else OpenLab(); }
            if (showLab) return;
            if (Input.GetKeyDown(KeyCode.P)) { paused = !paused; if (!paused) scrub = -1; }
            if (Input.GetKeyDown(KeyCode.T)) showTree = !showTree;
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.Tab)) Choose((Who)(((int)who + 1) % 4));
            if (Input.GetKeyDown(KeyCode.Period)) StepOne();
            if (Input.GetKeyDown(KeyCode.Comma)) StepBack();
            if (who != Who.You) return;

            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            Vector3 ahead = -away, side = Vector3.Cross(Vector3.up, ahead), move = ahead * z + side * x;
            held.Move = move.sqrMagnitude > 0.01f ? new V(move.x, move.z).Unit : default;
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool inArena = arena.Contains(mouse) && mouse.y < arena.yMax - 60f;
            held.Roll |= Input.GetKeyDown(KeyCode.Space);
            held.Light |= Input.GetKeyDown(KeyCode.J) || inArena && Input.GetMouseButtonDown(0);
            held.Heavy |= Input.GetKeyDown(KeyCode.K) || inArena && Input.GetMouseButtonDown(1);
            held.Block = Input.GetKey(KeyCode.L) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            held.Heal |= Input.GetKeyDown(KeyCode.E);
#endif
        }

        /// <summary> Paused: one tick on, or one frame forward along the strip </summary>
        internal void StepOne()
        {
            paused = true;
            if (scrub >= 0 && scrub < fight.Brain.Trace.Count - 1) scrub++;
            else { scrub = -1; stop = 0f; Step(); }
        }

        internal void StepBack()
        {
            paused = true;
            var trace = fight.Brain.Trace;
            scrub = Mathf.Max(trace.First, (scrub < 0 ? trace.Count - 1 : scrub) - 1);
        }

        // ---------------------------------------------------------------- showing

        void LateUpdate()
        {
            if (fight == null) return;
            Layout();
            if (showLab) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f), time = Time.time;
            bool still = paused || stop > 0f;
            // Stepped by hand, the bodies move by as much as the ticks that went by
            float alpha = still ? 1f : Mathf.Clamp01(accumulator / Tick), moving = !still ? dt : paused ? Mathf.Clamp(fight.Tick - shownTick, 0, 30) * Tick : 0f;
            shownTick = fight.Tick;
            Vector3 heroAt = At(V.Lerp(heroWas, fight.Hero.Pos, alpha)), bossAt = At(V.Lerp(bossWas, fight.Boss.Pos, alpha));
            float into = still ? 0f : alpha, heroT = fight.Hero.T + into, bossT = fight.Boss.T + into, tick = fight.Tick + into - 1f;
            // The animation keeps going a little after the fight ends
            if (fight.Winner != 0) { if (fight.Hero.State == HeroState.Dead) heroT = over * 60f; moving = dt; }

            boss.Animate(fight, bossAt, Dir(fight.Boss.Face), bossT, moving, time);
            hero.Animate(fight, heroAt, Dir(fight.Hero.Face), heroT, moving, time);
            if (boss.Stepped && fight.Boss.Move != Move.Leap) { fx.Dust(boss.Root.position, 3, 1.6f, 0.35f); shake = Mathf.Max(shake, 0.05f); }

            var move = fight.Boss.Move;
            var def = MoveDef.Of(move);
            if (move != Move.None && move != Move.Bells && move != Move.Chain && moving > 0f && fight.Boss.Reel == 0 && bossT > fight.Boss.Wind - 9 && bossT < fight.Boss.Wind + def.Active + 5)
                fx.Trail(0, boss.TipNear, boss.TipFar);
            if (moving > 0f && fight.Hero.Attacking)
            {
                float from = fight.Hero.State == HeroState.Light ? Hero.LightHit - 4 : Hero.HeavyHit - 5;
                if (heroT > from && heroT < from + 11) fx.Trail(1, hero.TipNear, hero.TipFar);
            }
            if (moving > 0f && fight.Hero.State == HeroState.Roll && Time.frameCount % 3 == 0) fx.Dust(heroAt, 1, 0.8f, 0.25f);
            if (moving > 0f && fight.Hero.State == HeroState.Heal && Time.frameCount % 4 == 0) fx.Rise(heroAt + Vector3.up, 1f, 0.6f, 0.2f);
            if (moving > 0f && move != Move.None && bossT < fight.Boss.Wind && fight.Boss.Reel == 0 && def.Heavy) fx.Rise(boss.TipFar, 1f, 0.4f, 0.15f);
            if (moving > 0f && fight.Boss.Phase >= 3 && fight.Boss.Hp > 0f && Time.frameCount % 2 == 0) fx.Rise(boss.HeadAt, 1f, 0.45f, 0.1f);
            if (move == Move.Chain) Chain(boss.LeftHand, boss.ChainBell.position);

            int bell = 0;
            foreach (var z in fight.Hazards)
            {
                if (!z.Live) continue;
                if (fight.On.Telegraphs) fx.Threat(z, tick);
                if (z.Move == Move.Bells && z.At - tick < 34f && bell < bells.Length)
                {
                    float q = Mathf.Clamp01((tick - z.At + 34f) / 34f);
                    bells[bell].gameObject.SetActive(true);
                    bells[bell].SetPositionAndRotation(At(z.From) + Vector3.up * (13f * (1f - q * q)), Quaternion.Euler(0f, z.Id * 40f, Mathf.Sin(tick * 0.3f) * 4f * (1f - q)));
                    bell++;
                }
            }
            for (; bell < bells.Length; bell++) bells[bell].gameObject.SetActive(false);

            if (AIDebugView.Enabled) DrawMind();
            MoveCamera(heroAt, bossAt, dt);
            fx.Draw(cam, moving, time, court.Fires);
            fx.Flat.Show(); fx.Light.Show();

            bossSkin.SetColor("_Flash", new Color(1f, 0.75f, 0.5f, bossFlash * 0.35f));
            heroSkin.SetColor("_Flash", new Color(1f, 0.25f, 0.2f, heroFlash * 0.6f));
            bossSkin.SetFloat("_Glow", fight.Boss.Hp <= 0f ? Mathf.Max(0f, 1f - over * 0.5f) : 1f + (move != Move.None && bossT < fight.Boss.Wind ? 0.5f * bossT / fight.Boss.Wind : 0f) + (fight.Boss.Phase - 1) * 0.12f);
            Lights(time);
        }

        void Lights(float time)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 f = court.Fires[i];
                float flick = 1f + 0.09f * Mathf.Sin(time * 11f + i * 2f) + 0.06f * Mathf.Sin(time * 23f + i);
                fireAt[i] = new Vector4(f.x * 0.92f, f.y + 0.4f, f.z * 0.92f, 13f);
                fireColour[i] = new Vector4(2.1f, 0.85f, 0.26f, 0f) * flick;
            }
            Shader.SetGlobalVectorArray("_FireAt", fireAt);
            Shader.SetGlobalVectorArray("_FireColour", fireColour);
            float rage = fight.Boss.Phase >= 3 ? 1f : 0f;
            Shader.SetGlobalVector("_SkyLight", Vector4.Lerp(new Vector4(0.16f, 0.2f, 0.34f, 0f), new Vector4(0.24f, 0.14f, 0.24f, 0f), rage));
            Shader.SetGlobalVector("_FloorLight", new Vector4(0.09f, 0.07f, 0.075f, 0f));
            Shader.SetGlobalVector("_Mist", new Vector4(0.0075f, 0.0085f, 0.02f, 0f));
        }

        void Chain(Vector3 from, Vector3 to)
        {
            Vector3 right = cam.transform.right, up = cam.transform.up;
            var ink = new Color(0.25f, 0.17f, 0.06f, 1f);
            for (int i = 1; i < 22; i++)
            {
                float q = i / 22f;
                Vector3 p = Vector3.Lerp(from, to, q) - Vector3.up * (Mathf.Sin(q * Mathf.PI) * 0.25f);
                fx.Flat.Spot(p, right * (i % 2 == 0 ? 0.13f : 0.07f), up * (i % 2 == 0 ? 0.07f : 0.13f), ink);
            }
        }

        /// <summary> G: what the boss knows: the old picture of the hero it works from and its reach </summary>
        void DrawMind()
        {
            var seen = fight.Perceived;
            Color ghost = new Color(0.2f, 1f, 0.8f, 0.8f);
            fx.Sector(seen.Pos, seen.Face, 0.42f, 0.52f, Mathf.PI, ghost, ghost, 0.08f, fx.Light);
            Color ring = new Color(0.1f, 0.3f, 1f, 0.45f);
            fx.Sector(fight.Boss.Pos, fight.Boss.Face, Warden.Near - 0.05f, Warden.Near + 0.05f, Mathf.PI, ring, ring, 0.07f, fx.Light);
            fx.Sector(fight.Boss.Pos, fight.Boss.Face, 0.9f, 2.2f, 0.06f, ring, ring, 0.07f, fx.Light);
        }

        void Layout()
        {
            float scale = OverlayScale.Current, W = Screen.width, H = Screen.height;
            float panel = showTree && !showLab ? Mathf.Round(Mathf.Clamp(W * 0.44f, 520f, H * 0.82f)) : 0f;
            float left = HelpSpace.Right > 0f && W - panel - HelpSpace.Right > 320f * scale ? HelpSpace.Right : 0f;
            arena = new Rect(left, 0f, W - panel - left, H);
        }

        void MoveCamera(Vector3 heroAt, Vector3 bossAt, float dt)
        {
            Vector3 d = heroAt - bossAt;
            float apart = d.magnitude;
            if (apart > 1.6f) away = Vector3.Slerp(away, d / apart, 1f - Mathf.Exp(-dt * Mathf.Clamp01((apart - 1.6f) / 2f) * 2.2f)).normalized;
            Vector3 aim = Vector3.Lerp(heroAt, bossAt, 0.48f) + Vector3.up * 1.5f;
            focus = Vector3.Lerp(focus, aim, 1f - Mathf.Exp(-dt * 7f));
            // A leap goes high: step back and look up with it
            float leap = fight.Boss.Move == Move.Leap && fight.Boss.T > 14 && fight.Boss.T < fight.Boss.Wind ? Mathf.Sin((fight.Boss.T - 14f) / (fight.Boss.Wind - 14f) * Mathf.PI) : 0f;
            high = Mathf.Lerp(high, leap, 1f - Mathf.Exp(-Mathf.Max(dt, 0.016f) * 8f));
            float far = 8.2f + apart * 0.62f + high * 5.5f;
            Vector3 eye = focus + away * far + Vector3.up * (4.1f + apart * 0.36f);
            if (shake > 0.001f) eye += new Vector3(Mathf.PerlinNoise(Time.time * 31f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 37f) - 0.5f, Mathf.PerlinNoise(Time.time * 29f, 3f) - 0.5f) * shake;
            cam.transform.position = eye;
            cam.transform.LookAt(focus + Vector3.up * (high * 2.6f));
            // The middle of the view goes to the middle of the free part of the screen, and it widens if that part is narrow
            float aspect = (float)Screen.width / Screen.height, free = arena.width / Screen.height;
            float fov = 42f;
            if (free < 1.15f) fov = 2f * Mathf.Atan(Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f) * 1.15f / Mathf.Max(0.55f, free)) * Mathf.Rad2Deg;
            var p = Matrix4x4.Perspective(fov, aspect, cam.nearClipPlane, cam.farClipPlane);
            p.m02 = -(arena.center.x / Screen.width * 2f - 1f);
            cam.projectionMatrix = p;
            court.Clear(eye, focus);
        }

        public Vector3 LabelPosition => boss == null ? Vector3.zero : boss.Root.position + Vector3.up * 5.4f;
        public string DebugLabel
        {
            get
            {
                if (fight == null || showLab) return null;
                var b = fight.Boss;
                string what = b.Reel > 0 ? "reeling" : b.Move != Move.None ? MoveDef.Of(b.Move).Name.ToLowerInvariant() : "stalking";
                return fight.Brain.Trick == null || b.Move == Move.None ? what : what + ": " + fight.Brain.Trick;
            }
        }

        // ---------------------------------------------------------------- text over the arena

        void OnGUI()
        {
            if (fight == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            if (showLab) { view.DrawLab(); return; }
            DrawHud(scale);
            if (showTree) view.Draw(new Rect(arena.xMax, 0f, Screen.width - arena.xMax, Screen.height));
        }

        internal static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color ink)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.75f * ink.a);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            GUI.color = ink;
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }

        void Bar(Rect r, float value, Color ink)
        {
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(0f, 0f, 0f, 0.65f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), ink);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height * 0.3f), new Color(1f, 1f, 1f, 0.18f));
        }

        void DrawHud(float s)
        {
            float cx = arena.center.x, width = Mathf.Min(arena.width - 40f * s, 640f * s), top = 46f * s;
            var b = fight.Boss;
            var h = fight.Hero;
            Shadowed(new Rect(cx - width / 2f, top, width, 26f * s), "The Bell Warden  ·  phase " + b.Phase, titleStyle, new Color(0.96f, 0.86f, 0.62f));
            var bar = new Rect(cx - width / 2f, top + 30f * s, width, 12f * s);
            Bar(bar, b.Hp / Boss.MaxHp, new Color(0.72f, 0.16f, 0.12f));
            for (int i = 1; i < 3; i++) Fill(new Rect(bar.x + bar.width * i / 3f - 1f, bar.y, 2f, bar.height), new Color(0.96f, 0.86f, 0.62f, 0.7f));
            Bar(new Rect(cx - width * 0.3f, bar.yMax + 6f * s, width * 0.6f, 4f * s), b.Reel > 0 ? b.Reel / 150f : b.Posture / 100f, b.Reel > 0 ? new Color(1f, 0.9f, 0.5f) : new Color(0.86f, 0.62f, 0.22f));

            float w = Mathf.Min(arena.width - 40f * s, 380f * s), y = Screen.height - 128f * s;
            var life = new Rect(cx - w / 2f, y, w, 13f * s);
            Bar(life, h.Hp / Hero.MaxHp, new Color(0.3f, 0.68f, 0.38f));
            Bar(new Rect(life.x, life.yMax + 6f * s, w * 0.75f, 7f * s), h.Stamina / 100f, new Color(0.85f, 0.75f, 0.3f));
            for (int i = 0; i < 2; i++) Fill(new Rect(life.xMax - 13f * s - i * 18f * s, life.yMax + 5f * s, 11f * s, 10f * s), i < h.Flasks ? new Color(1f, 0.55f, 0.18f) : new Color(0.2f, 0.2f, 0.24f, 0.9f));
            string name = who == Who.You ? "You" : who + " bot";
            Shadowed(new Rect(life.x, life.y - 22f * s, w, 20f * s), $"{name}   {wins} won, {losses} lost" + (paused ? "   PAUSED" : ""), smallStyle, new Color(0.9f, 0.92f, 1f));
            // Above the menu and help buttons of the bottom left corner
            var hint = new Rect(arena.x, Screen.height - 82f * s, arena.width, 20f * s);
            if (who == Who.You) Shadowed(hint, "WASD  Space roll  J light  K heavy  L block  E drink", midStyle, new Color(0.8f, 0.84f, 0.95f, 0.85f));
            else Shadowed(hint, "Tab: play the hero yourself", midStyle, new Color(0.8f, 0.84f, 0.95f, 0.7f));
            if (banner > 0f)
            {
                var ink = new Color(0.98f, 0.9f, 0.68f, Mathf.Clamp01(banner));
                bool small = arena.width < 620f * s;
                Shadowed(new Rect(arena.x, Screen.height * 0.2f, arena.width, 60f * s), bannerText, small ? titleStyle : bigStyle, ink);
                if (fight.Winner != 0) Shadowed(new Rect(arena.x, Screen.height * 0.2f + 68f * s, arena.width, 26f * s), "R: again. It remembers how you fought.", midStyle, ink);
            }
            if (message > 0f) Shadowed(new Rect(arena.x, Screen.height - 188f * s, arena.width, 28f * s), messageText, titleStyle, new Color(messageInk.r, messageInk.g, messageInk.b, Mathf.Clamp01(message * 2f)));
        }

        void BuildStyles(float s)
        {
            if (titleStyle != null && Mathf.Approximately(s, stylesScale)) return;
            stylesScale = s;
            GUIStyle Label(float size, FontStyle style) => new GUIStyle(GUI.skin.label)
            {
                fontSize = OverlayScale.Font(size, s), fontStyle = style, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0), normal = { textColor = Color.white }
            };
            titleStyle = Label(21, FontStyle.Bold);
            smallStyle = Label(15, FontStyle.Bold); smallStyle.alignment = TextAnchor.MiddleLeft;
            midStyle = Label(15, FontStyle.Normal);
            bigStyle = Label(44, FontStyle.Bold);
        }
    }
}
