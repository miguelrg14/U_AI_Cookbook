// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.DeepReinforcementLearning
{
    /// <summary>
    ///     Rockets learn to land. A fleet nobody sees trains as fast as the computer allows, while a few rockets fly at normal
    ///     speed with what has been learned so far. The colour of the sky is what the critic expects from each place.
    /// </summary>
    public class RocketLandingDemo : MonoBehaviour, IAIDebugLabel
    {
        class Flyer
        {
            public readonly Rocket Rocket = new Rocket();
            public Vector2 From;
            public float FromAngle, Rest, Gust;
            public bool Mine;
            public readonly List<Vector2> Trail = new List<Vector2>();
        }

        struct Spark { public Vector2 Position, Velocity; public float Life, Size; public Color Color; }

        const int Shown = 9, MapColumns = 60, MapRows = 26;
        static readonly Color Good = new Color(0.43f, 0.85f, 0.66f), Bad = new Color(0.97f, 0.42f, 0.34f), Gold = new Color(1f, 0.82f, 0.35f);
        static readonly string[] AlgorithmNames = { "REINFORCE", "Actor-critic", "PPO" };
        static readonly string[] AlgorithmTexts =
        {
            "No critic: each action is judged by everything that happened after it. Very noisy, so it goes up and down.",
            "A critic says what to expect, and each action is judged by the surprise. The actor learns once from each flight.",
            "Actor-critic that learns five times from each flight, with a brake: an action that has changed enough is left alone.",
        };
        static readonly string[] ActionNames = { "Coast", "Engine", "Turn left", "Turn right" };

        PolicyLearner learner;
        Algorithm algorithm = Algorithm.Ppo;
        int seed = 1;
        bool running = true, showMap = true, padMoves = true, windVaries;
        float budget = 10f, wind, padAt, padGoal, nextPad = 14f;

        readonly List<Flyer> flyers = new List<Flyer>();
        readonly List<Spark> sparks = new List<Spark>();
        readonly System.Random random = new System.Random(3);
        readonly Queue<bool> shownResults = new Queue<bool>();
        readonly float[] map = new float[(MapColumns + 1) * (MapRows + 1)];
        readonly float[] chances = new float[Rocket.Actions];
        float mapMin, mapMax = 1f, nextMap, clock, nextStart, learnedPerSecond;
        int lastSteps;
        Flyer mine;

        Camera cam;
        Material material;
        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(11, 13, 24, 255);
            }
            Restart();
        }

        void Restart()
        {
            learner = new PolicyLearner(algorithm, 48, seed);
            lastSteps = 0; learnedPerSecond = 0f;
            shownResults.Clear();
            flyers.Clear(); sparks.Clear();
            nextStart = 0f; nextMap = 0f;
            mine = null;
        }

        // ---------------------------------------------------------------- simulation

        void Update()
        {
            learner.Wind = wind; learner.WindVaries = windVaries;
            if (running)
            {
                var watch = Stopwatch.StartNew();
                while (watch.Elapsed.TotalMilliseconds < budget) learner.Work();
            }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            learnedPerSecond = Mathf.Lerp(learnedPerSecond, (learner.Steps - lastSteps) / Mathf.Max(1e-4f, Time.deltaTime), 0.05f);
            lastSteps = learner.Steps;

            HandleInput();
            if (padMoves && Time.timeSinceLevelLoad > nextPad)
            {
                nextPad = Time.timeSinceLevelLoad + 12f;
                padGoal = (float)random.NextDouble() * 14f - 7f;
            }
            padAt = Mathf.MoveTowards(padAt, padGoal, dt * 3f);

            nextStart -= dt;
            int others = flyers.Count - (mine != null ? 1 : 0);
            if (others < Shown && nextStart <= 0f)
            {
                nextStart = 0.45f;
                Launch(false);
            }

            clock += dt;
            while (clock >= Rocket.Step) { clock -= Rocket.Step; Decide(); }
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                f.Rocket.Pad = padAt;
                if (f.Rocket.Ending == Ending.Flying) { Flames(f, dt); continue; }
                f.Rest -= dt;
                if (f.Rest > 0f) continue;
                flyers.RemoveAt(i);
                if (f == mine) mine = null;
            }
            MoveSparks(dt);

            if (showMap && learner.Algorithm != Algorithm.Reinforce && Time.unscaledTime > nextMap) { nextMap = Time.unscaledTime + 0.2f; ReadMap(); }
        }

        void Launch(bool byPlayer)
        {
            var f = new Flyer { Mine = byPlayer, Gust = (float)random.NextDouble() * 2f - 1f };
            f.Rocket.Reset(random);
            f.Rocket.Pad = padAt;
            f.From = f.Rocket.Position; f.FromAngle = f.Rocket.Angle;
            flyers.Add(f);
            if (byPlayer) mine = f;
        }

        void Decide()
        {
            foreach (var f in flyers)
            {
                var r = f.Rocket;
                f.From = r.Position; f.FromAngle = r.Angle;
                if (r.Ending != Ending.Flying) continue;
                r.Wind = windVaries ? wind * f.Gust : wind;
                int action = f.Mine ? Keys() : learner.Try(r, random);
                if (f == Watched()) learner.Chances.CopyTo(chances, 0);
                r.Advance(action);
                f.Trail.Add(r.Position);
                if (f.Trail.Count > 60) f.Trail.RemoveAt(0);
                if (r.Ending != Ending.Flying) Finish(f);
            }
        }

        void Finish(Flyer f)
        {
            var r = f.Rocket;
            bool landed = r.Ending == Ending.Landed;
            f.Rest = landed ? 1.6f : 0.5f;
            if (!f.Mine)
            {
                shownResults.Enqueue(landed);
                if (shownResults.Count > 20) shownResults.Dequeue();
            }
            if (r.Ending == Ending.Crashed)
                for (int i = 0; i < 34; i++)
                {
                    float a = Random.value * Mathf.PI, v = Random.Range(1f, 6f);
                    sparks.Add(new Spark { Position = r.Position, Velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v, Life = Random.Range(0.4f, 1.1f), Size = Random.Range(0.06f, 0.2f), Color = Color.Lerp(Bad, Gold, Random.value) });
                }
            else if (landed)
                for (int i = 0; i < 16; i++)
                    sparks.Add(new Spark { Position = r.Position, Velocity = new Vector2(Random.Range(-3f, 3f), Random.Range(0f, 0.7f)), Life = Random.Range(0.3f, 0.8f), Size = Random.Range(0.05f, 0.14f), Color = new Color(0.8f, 0.85f, 0.9f, 0.6f) });
        }

        Flyer Watched()
        {
            foreach (var f in flyers) if (!f.Mine && f.Rocket.Ending == Ending.Flying) return f;
            return null;
        }

        static int Keys()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) return Rocket.TurnLeft;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) return Rocket.TurnRight;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) return Rocket.Main;
#endif
            return Rocket.Nothing;
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F) && mine == null) Launch(true);
            if (Input.GetKeyDown(KeyCode.P)) running = !running;
            if (Input.GetKeyDown(KeyCode.R)) { seed++; Restart(); }
            if (Input.GetKeyDown(KeyCode.V)) showMap = !showMap;
            if (cam == null || !Input.GetMouseButton(0)) return;
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(mouse) || mouse.y > Screen.height - 60f * OverlayScale.Current) return;
            padGoal = Mathf.Clamp(cam.ScreenToWorldPoint(Input.mousePosition).x, -9f, 9f);
            nextPad = Time.timeSinceLevelLoad + 20f;
#endif
        }

        void Flames(Flyer f, float dt)
        {
            var r = f.Rocket;
            if (r.Action == Rocket.Nothing || Random.value > dt * 60f) return;
            Vector2 at = Place(f), up = Direction(Turned(f));
            if (r.Action == Rocket.Main)
                sparks.Add(new Spark { Position = at - up * 0.1f, Velocity = r.Velocity - up * Random.Range(3f, 5f) + Random.insideUnitCircle * 0.5f, Life = Random.Range(0.15f, 0.4f), Size = Random.Range(0.07f, 0.15f), Color = Color.Lerp(Bad, Gold, Random.value) });
            else
            {
                float s = r.Action == Rocket.TurnLeft ? -1f : 1f;
                Vector2 right = new Vector2(up.y, -up.x);
                sparks.Add(new Spark { Position = at + up * 0.95f - right * s * 0.2f, Velocity = r.Velocity - right * s * 2.5f, Life = 0.2f, Size = 0.06f, Color = new Color(0.8f, 0.9f, 1f, 0.8f) });
            }
        }

        void MoveSparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Life -= dt;
                if (s.Life <= 0f) { sparks[i] = sparks[sparks.Count - 1]; sparks.RemoveAt(sparks.Count - 1); continue; }
                s.Velocity.y -= dt * 1.5f;
                s.Position += s.Velocity * dt;
                if (s.Position.y < 0f) { s.Position.y = 0f; s.Velocity.y *= -0.3f; }
                sparks[i] = s;
            }
        }

        /// <summary> Asks the critic about the whole sky, for a rocket upright and going down slowly </summary>
        void ReadMap()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int y = 0; y <= MapRows; y++)
                for (int x = 0; x <= MapColumns; x++)
                {
                    float v = learner.Value(MapX(x) - padAt, MapY(y), new Vector2(0f, -1f));
                    map[y * (MapColumns + 1) + x] = v;
                    min = Mathf.Min(min, v); max = Mathf.Max(max, v);
                }
            mapMin = min; mapMax = Mathf.Max(max, min + 0.01f);
        }

        const float Wide = 24f, High = 17.5f;
        static float MapX(int x) => Mathf.Lerp(-Wide, Wide, x / (float)MapColumns);
        static float MapY(int y) => Mathf.Lerp(0f, High, y / (float)MapRows);

        // ---------------------------------------------------------------- drawing

        Vector2 Place(Flyer f) => f.Rocket.Ending == Ending.Flying ? Vector2.Lerp(f.From, f.Rocket.Position, clock / Rocket.Step) : f.Rocket.Position;
        float Turned(Flyer f) => f.Rocket.Ending == Ending.Flying ? Mathf.Lerp(f.FromAngle, f.Rocket.Angle, clock / Rocket.Step) : f.Rocket.Angle;
        static Vector2 Direction(float angle) => new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle));

        void LateUpdate()
        {
            if (cam == null) return;
            float panel = Mathf.Min(400f * OverlayScale.Current, Screen.width * 0.5f);
            float aspect = (float)Screen.width / Screen.height, free = Mathf.Max(1f, Screen.width - panel);
            // The whole sky fits to the left of the panel
            float half = Mathf.Max((High + 2f) * 0.5f, (Rocket.HalfWidth + 0.5f) / (aspect * free / Screen.width));
            cam.orthographicSize = half;
            float centre = free * 0.5f / Screen.width;
            cam.transform.SetPositionAndRotation(new Vector3((0.5f - centre) * half * 2f * aspect, half - 2f, -10f), Quaternion.identity);
        }

        void OnRenderObject()
        {
            if (learner == null || Camera.current != cam) return;
            if (material == null) material = GLMaterial.Get();
            if (material == null) return;
            material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);
            DrawSky();
            DrawGround();
            foreach (var f in flyers) DrawTrail(f);
            foreach (var s in sparks)
            {
                Color c = s.Color; c.a *= Mathf.Clamp01(s.Life * 3f) * 0.6f;
                Box(s.Position, Vector2.up, s.Size, s.Size * 0.45f, c);
                Box(s.Position, Vector2.up, s.Size * 0.45f, s.Size, c);
                Box(s.Position, Vector2.up, s.Size * 0.75f, s.Size * 0.75f, c);
            }
            foreach (var f in flyers) DrawRocket(f);
            GL.End();
            GL.PopMatrix();
        }

        void DrawSky()
        {
            bool critic = showMap && learner.Algorithm != Algorithm.Reinforce && learner.Updates > 0;
            Color low = new Color(0.12f, 0.13f, 0.24f), high = new Color(0.035f, 0.04f, 0.09f);
            Color Sky(int x, int y)
            {
                Color night = Color.Lerp(low, high, y / (float)MapRows);
                if (!critic) return night;
                float t = Mathf.InverseLerp(mapMin, mapMax, map[y * (MapColumns + 1) + x]);
                Color c = t < 0.5f ? Color.Lerp(new Color(0.2f, 0.06f, 0.2f), new Color(0.07f, 0.2f, 0.36f), t * 2f)
                                   : Color.Lerp(new Color(0.07f, 0.2f, 0.36f), new Color(0.16f, 0.62f, 0.52f), t * 2f - 1f);
                return Color.Lerp(night, c * 0.55f, 0.8f);
            }
            for (int y = 0; y < MapRows; y++)
                for (int x = 0; x < MapColumns; x++)
                {
                    GL.Color(Sky(x, y)); GL.Vertex3(MapX(x), MapY(y), 0f);
                    GL.Color(Sky(x, y + 1)); GL.Vertex3(MapX(x), MapY(y + 1), 0f);
                    GL.Color(Sky(x + 1, y + 1)); GL.Vertex3(MapX(x + 1), MapY(y + 1), 0f);
                    GL.Color(Sky(x + 1, y)); GL.Vertex3(MapX(x + 1), MapY(y), 0f);
                }
            for (int i = 0; i < 130; i++)
            {
                float x = Mathf.Repeat(i * 7.713f, Wide * 2f) - Wide, y = 3f + Mathf.Repeat(i * 5.391f, High - 3f);
                float shine = 0.25f + 0.25f * Mathf.Sin(i * 3.1f + Time.time * (0.5f + i % 5 * 0.3f));
                Box(new Vector2(x, y), Vector2.up, 0.018f + i % 3 * 0.008f, 0.018f + i % 3 * 0.008f, new Color(1f, 1f, 1f, shine));
            }
        }

        static float Hill(float x, float phase) => Mathf.Sin(x * 0.42f + phase) * 0.5f + Mathf.Sin(x * 0.97f + phase * 2f) * 0.25f;

        void DrawGround()
        {
            for (int layer = 0; layer < 2; layer++)
            {
                Color c = layer == 0 ? new Color(0.07f, 0.06f, 0.12f) : new Color(0.045f, 0.04f, 0.08f);
                float lift = layer == 0 ? 1.3f : 0.6f;
                for (int i = 0; i < 90; i++)
                {
                    float a = Mathf.Lerp(-Wide, Wide, i / 90f), b = Mathf.Lerp(-Wide, Wide, (i + 1) / 90f);
                    Four(new Vector2(a, 0f), new Vector2(a, lift + Hill(a, layer * 2f + 1f)), new Vector2(b, lift + Hill(b, layer * 2f + 1f)), new Vector2(b, 0f), c);
                }
            }
            Four(new Vector2(-Wide, -6f), new Vector2(-Wide, 0f), new Vector2(Wide, 0f), new Vector2(Wide, -6f), new Color(0.03f, 0.026f, 0.05f));
            Four(new Vector2(-Wide, -0.08f), new Vector2(-Wide, 0f), new Vector2(Wide, 0f), new Vector2(Wide, -0.08f), new Color(0.2f, 0.17f, 0.25f));

            float w = Rocket.PadHalfWidth, blink = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            Four(new Vector2(padAt - w - 0.25f, -0.5f), new Vector2(padAt - w, 0.02f), new Vector2(padAt + w, 0.02f), new Vector2(padAt + w + 0.25f, -0.5f), new Color(0.5f, 0.54f, 0.62f));
            Four(new Vector2(padAt - w, -0.1f), new Vector2(padAt - w, 0.04f), new Vector2(padAt + w, 0.04f), new Vector2(padAt + w, -0.1f), Good);
            for (int s = -1; s <= 1; s += 2) Box(new Vector2(padAt + s * w, 0.14f), Vector2.up, 0.07f, 0.1f, Color.Lerp(Gold, Color.white, blink));

            // Wind: streaks across the sky
            if (Mathf.Abs(wind) < 0.02f) return;
            for (int i = 0; i < 26; i++)
            {
                float x = Mathf.Repeat(i * 5.17f + Time.time * wind * 9f * (0.7f + i % 4 * 0.2f), Wide * 2f) - Wide, y = 1.5f + Mathf.Repeat(i * 3.7f, High - 3f);
                Four(new Vector2(x, y), new Vector2(x, y + 0.03f), new Vector2(x + 1.3f, y + 0.03f), new Vector2(x + 1.3f, y), new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Abs(wind)) * (windVaries ? 0.18f : 0.35f)));
            }
        }

        void DrawTrail(Flyer f)
        {
            Color c = f.Mine ? Gold : Color.white;
            for (int i = 1; i < f.Trail.Count; i++)
            {
                Vector2 a = f.Trail[i - 1], b = f.Trail[i], side = new Vector2(a.y - b.y, b.x - a.x).normalized * 0.025f;
                c.a = 0.4f * i / f.Trail.Count * (f.Rocket.Ending == Ending.Flying ? 1f : Mathf.Clamp01(f.Rest * 2f));
                Four(a - side, a + side, b + side, b - side, c);
            }
        }

        void DrawRocket(Flyer f)
        {
            var r = f.Rocket;
            if (r.Ending == Ending.Crashed || r.Ending == Ending.Lost) return;
            Vector2 at = Place(f), up = Direction(Turned(f)), right = new Vector2(up.y, -up.x);
            float fade = r.Ending == Ending.Flying ? 1f : Mathf.Clamp01(f.Rest * 2f);
            Color body = f.Mine ? Gold : r.Ending == Ending.Landed ? Good : r.Ending != Ending.Flying ? Bad : new Color(0.9f, 0.92f, 0.97f), dark = Color.Lerp(body, Color.black, 0.35f), red = new Color(0.86f, 0.3f, 0.27f);
            body.a = dark.a = red.a = fade;
            Vector2 P(float x, float y) => at + right * x + up * y;

            if (r.Action == Rocket.Main && r.Ending == Ending.Flying)
            {
                float flame = 0.55f + 0.25f * Mathf.Sin(Time.time * 60f + at.x);
                Four(P(-0.13f, 0.12f), P(0f, -flame), P(0f, -flame), P(0.13f, 0.12f), new Color(1f, 0.6f, 0.2f, 0.9f));
                Four(P(-0.07f, 0.12f), P(0f, -flame * 0.55f), P(0f, -flame * 0.55f), P(0.07f, 0.12f), new Color(1f, 0.95f, 0.7f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Four(P(s * 0.12f, 0.4f), P(s * 0.17f, 0.42f), P(s * 0.4f, 0f), P(s * 0.33f, 0f), dark); // legs
                Four(P(s * 0.16f, 0.95f), P(s * 0.16f, 0.72f), P(s * 0.3f, 0.66f), P(s * 0.3f, 0.74f), red); // fins
            }
            Four(P(-0.17f, 0.14f), P(-0.17f, 1f), P(0f, 1f), P(0f, 0.14f), body);
            Four(P(0f, 0.14f), P(0f, 1f), P(0.17f, 1f), P(0.17f, 0.14f), dark);
            Four(P(-0.17f, 1f), P(0f, 1.36f), P(0f, 1.36f), P(0.17f, 1f), red);
            Box(P(0f, 0.8f), up, 0.07f, 0.07f, new Color(0.3f, 0.65f, 0.9f, fade));

            if (!AIDebugView.Enabled || r.Ending != Ending.Flying) return;
            Vector2 v = r.Velocity * 0.6f, vs = new Vector2(-v.y, v.x).normalized * 0.03f, c0 = P(0f, 0.6f);
            Four(c0 - vs, c0 + vs, c0 + v + vs, c0 + v - vs, new Color(1f, 0.9f, 0.3f, 0.8f));
        }

        static void Four(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            GL.Color(color);
            GL.Vertex(a); GL.Vertex(b); GL.Vertex(c); GL.Vertex(d);
        }

        static void Box(Vector2 centre, Vector2 up, float halfWidth, float halfHeight, Color color)
        {
            Vector2 x = new Vector2(up.y, -up.x) * halfWidth, y = up * halfHeight;
            Four(centre - x - y, centre - x + y, centre + x + y, centre + x - y, color);
        }

        public Vector3 LabelPosition { get { var f = Watched(); return f == null ? Vector3.zero : (Vector3)(Place(f) + Vector2.up * 1.9f); } }

        public string DebugLabel
        {
            get
            {
                var f = Watched();
                return f == null ? null : $"{ActionNames[f.Rocket.Action]} {chances[f.Rocket.Action]:P0}";
            }
        }

        // ---------------------------------------------------------------- control panel

        void OnGUI()
        {
            if (learner == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            float margin = 12f * scale, top = margin + 40f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Deep reinforcement learning", titleStyle);
            GUILayout.Label("Nobody tells them how to fly: only how well each try went. 48 rockets train out of sight, as fast as they can; the ones you see fly with what has been learned so far.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label("RESULTS", headerStyle);
            int good = 0;
            foreach (bool b in shownResults) if (b) good++;
            GUILayout.Label($"Landings on screen: {(shownResults.Count == 0 ? "-" : $"{good} of the last {shownResults.Count}")}", labelStyle);
            GUILayout.Label($"In training, still trying things: {learner.LandedShare:P0}", labelStyle);
            GUILayout.Label($"{learner.Flights:N0} flights  ·  {learner.Steps:N0} decisions  ·  {learnedPerSecond:N0} / s", smallStyle);
            DrawHistory(scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("ALGORITHM (starts again)", headerStyle);
            int picked = GUILayout.SelectionGrid((int)algorithm, AlgorithmNames, 3, buttonStyle);
            if (picked != (int)algorithm) { algorithm = (Algorithm)picked; Restart(); }
            GUILayout.Label(AlgorithmTexts[(int)algorithm], smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("WHAT ONE OF THEM IS THINKING", headerStyle);
            for (int a = 0; a < Rocket.Actions; a++) DrawChance(a, scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("THE WORLD", headerStyle);
            wind = Slider($"Wind  {wind:+0.0;-0.0;0.0}   (they don't know about it)", wind, -0.8f, 0.8f);
            if (Mathf.Abs(wind) < 0.04f) wind = 0f;
            windVaries = GUILayout.Toggle(windVaries, " A different wind in each flight");
            padMoves = GUILayout.Toggle(padMoves, " The pad moves by itself");
            showMap = GUILayout.Toggle(showMap, " Sky: what the critic expects (V)");
            budget = Slider($"Training time  {budget:F0} ms per frame", budget, 1f, 14f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Stop training (P)" : "Train (P)", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart (R)", buttonStyle)) { seed++; Restart(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(mine == null ? "Fly one yourself (F)" : "Arrows: engine and turn", buttonStyle) && mine == null) Launch(true);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawChance(int action, float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 20f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            GUI.Label(new Rect(rect.x, rect.y - 2 * scale, 90 * scale, rect.height + 4 * scale), ActionNames[action], smallStyle);
            var bar = new Rect(rect.x + 90 * scale, rect.y + 5 * scale, rect.width - 90 * scale, rect.height - 9 * scale);
            Fill(bar, new Color(0f, 0f, 0f, 0.35f));
            Fill(new Rect(bar.x, bar.y, bar.width * chances[action], bar.height), CookbookSkin.Accent);
        }

        void DrawHistory(float scale)
        {
            GUILayout.Label("Landings in training since the start (full height: 100%)", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 84f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            var history = learner.History;
            const int bars = 120;
            float w = rect.width / bars;
            for (int i = 0; i < Mathf.Min(bars, history.Count); i++)
            {
                int k = history.Count <= bars ? i : Mathf.RoundToInt(i * (history.Count - 1f) / (bars - 1f));
                float h = rect.height * history[k];
                Fill(new Rect(rect.x + i * w, rect.yMax - h, Mathf.Max(1f, w - 0.5f), h), CookbookSkin.Accent);
            }
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        float Slider(string label, float value, float min, float max)
        {
            GUILayout.Label(label, labelStyle);
            return GUILayout.HorizontalSlider(value, min, max);
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(14, scale), fontStyle = FontStyle.Bold, wordWrap = false };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color }
        };
    }
}
