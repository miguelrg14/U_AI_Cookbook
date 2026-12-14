// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Stealth
{
    /// <summary>
    ///     Visual demo of perception and stealth. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the guards' vision cones, cut by walls and bushes, and the sounds they hear</item>
    ///         <item>each guard's awareness and state: patrol, suspicious, chase, search</item>
    ///         <item>the shared occupancy map of where the intruder could be, while they search</item>
    ///         <item>an intruder to play (WASD, Shift to run) or an autopilot that sneaks and hides</item>
    ///     </list>
    /// </summary>
    public class StealthDemo : MonoBehaviour, IAIDebugLabel
    {
        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 4;

        static readonly Color Floor = new Color32(30, 33, 44, 255), Wall = new Color32(92, 95, 108, 255);
        static readonly Color Bush = new Color32(46, 104, 62, 255), Gravel = new Color32(78, 68, 56, 255);
        static readonly Color Player = new Color32(120, 220, 255, 255), Coin = new Color32(255, 205, 70, 255);
        static readonly Color[] StateColours =
        {
            new Color32(150, 200, 150, 255), // patrol
            new Color32(255, 200, 70, 255),  // suspicious
            new Color32(255, 80, 70, 255),   // chase
            new Color32(200, 130, 255, 255), // search
        };
        static readonly string[] StateNames = { "patrolling", "suspicious", "chasing", "searching" };

        StealthWorld world;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        bool showCones = true, showOccupancy = true, showNoises = true, showPaths = true, showTactics = true;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static NVector2 N(Vector2 v) => new NVector2(v.x, v.y);

        static Rect Area => new Rect(StealthMap.Origin.X, StealthMap.Origin.Y, StealthMap.Width * StealthMap.CellSize, StealthMap.Height * StealthMap.CellSize);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            world = new StealthWorld(Random.Range(0, 100000)) { Autopilot = true };
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Restart()
        {
            StealthWorld old = world;
            world = new StealthWorld(Random.Range(0, 100000))
            {
                Autopilot = old.Autopilot,
                SightRange = old.SightRange,
                FieldOfView = old.FieldOfView,
                Alertness = old.Alertness,
                GuardWalk = old.GuardWalk,
                GuardRun = old.GuardRun,
                SearchDuration = old.SearchDuration,
            };
            stepBudget = 0f;
        }

        // ---------------------------------------------------------------- simulation and input

        void Update()
        {
            Vector2 move = Vector2.zero;
            bool run = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // Taking the keys back from the autopilot
            if (move != Vector2.zero) world.Autopilot = false;

            if (cam != null && Input.GetMouseButtonDown(0))
            {
                Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);
                if (!panelRect.Contains(guiMouse) && world.Map.Walkable(N(point))) world.Throw(N(point));
            }
#endif
            if (!running) return;
            stepBudget += Time.deltaTime * timeScale;
            int steps = 0;
            while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
            {
                world.Step(FixedStep, N(move), run);
                stepBudget -= FixedStep;
                steps++;
            }
            if (steps == MaxStepsPerFrame) stepBudget = 0f;
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1f;
            Rect area = Area;

            float byHeight = (area.height + margin) * 0.5f;
            float byWidth = (area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(area.center.x - (areaCentre - 0.5f) * visibleWidth, area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 430f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (world == null || Camera.current != cam || !EnsureMaterial()) return;
            StealthMap map = world.Map;
            float cell = StealthMap.CellSize;

            float highest = 1e-6f;
            if (showOccupancy && world.Occupancy.Active)
                foreach (float p in world.Occupancy.Probability) highest = Mathf.Max(highest, p);

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            for (int y = 0; y < StealthMap.Height; y++)
            {
                for (int x = 0; x < StealthMap.Width; x++)
                {
                    Tile tile = map.At(x, y);
                    Color colour = tile switch { Tile.Wall => Wall, Tile.Bush => Bush, Tile.Gravel => Gravel, _ => Floor };
                    if (showOccupancy && world.Occupancy.Active && tile != Tile.Wall)
                    {
                        float p = world.Occupancy.Probability[map.Index(x, y)] / highest;
                        if (p > 0.002f) colour = Color.Lerp(colour, new Color(0.75f, 0.35f, 1f), 0.15f + 0.7f * Mathf.Sqrt(p));
                    }
                    Vector2 min = V(StealthMap.Origin) + new Vector2(x, y) * cell;
                    Quad(min, min + new Vector2(cell, cell), colour);
                }
            }
            // The exit, open once every coin is taken
            Vector2 exit = V(map.Exit);
            Color exitColour = world.CoinsLeft.Count == 0 ? new Color(0.4f, 1f, 0.6f, 0.8f) : new Color(0.4f, 1f, 0.6f, 0.25f);
            Quad(exit - Vector2.one * cell * 0.45f, exit + Vector2.one * cell * 0.45f, exitColour);
            GL.End();

            // Vision cones
            GL.Begin(GL.TRIANGLES);
            if (showCones)
            {
                foreach (Guard guard in world.Guards)
                {
                    Color colour = StateColours[(int)guard.State];
                    colour.a = guard.SeesPlayer ? 0.32f : 0.16f;
                    Cone(guard, colour);
                    Color close = colour;
                    close.a *= 0.5f;
                    Disc(V(guard.Position), world.CloseSense, close, 20);
                }
            }

            foreach (NVector2 coin in world.CoinsLeft) Disc(V(coin), 0.13f, Coin, 8);

            // The intruder: faint while hidden in a bush
            Color player = Player;
            if (map.At(world.PlayerPosition) == Tile.Bush) player.a = 0.45f;
            Disc(V(world.PlayerPosition), StealthWorld.PlayerRadius, player, 14);

            foreach (Guard guard in world.Guards)
            {
                Vector2 p = V(guard.Position);
                Disc(p, StealthWorld.GuardRadius, StateColours[(int)guard.State], 14);
                Vector2 f = V(guard.Facing);
                Vector2 side = new Vector2(-f.y, f.x);
                Col(new Color(0.08f, 0.08f, 0.1f));
                GL.Vertex(p + f * StealthWorld.GuardRadius * 0.9f);
                GL.Vertex(p + side * 0.09f);
                GL.Vertex(p - side * 0.09f);
            }
            GL.End();

            // Awareness bars over the guards
            GL.Begin(GL.QUADS);
            foreach (Guard guard in world.Guards)
            {
                Vector2 a = V(guard.Position) + new Vector2(-0.35f, 0.38f);
                Quad(a, a + new Vector2(0.7f, 0.09f), new Color(0f, 0f, 0f, 0.6f));
                Color fill = guard.Awareness >= 1f ? StateColours[2] : guard.Awareness >= StealthWorld.SuspiciousAt ? StateColours[1] : StateColours[0];
                Quad(a, a + new Vector2(0.7f * guard.Awareness, 0.09f), fill);
            }
            GL.End();

            GL.Begin(GL.LINES);
            // Sounds: rings that grow to the distance they carry
            if (showNoises)
            {
                foreach (Noise noise in world.Noises)
                {
                    float t = Mathf.Clamp01(noise.Age / 0.6f);
                    Color colour = noise.From != null ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 1f, 1f);
                    colour.a = 0.6f * (1f - t);
                    Circle(V(noise.Position), noise.Radius * Mathf.Lerp(0.15f, 1f, t), colour);
                }
            }
            // Where each guard is heading, and what it is looking for
            if (showPaths)
            {
                foreach (Guard guard in world.Guards)
                {
                    Color colour = StateColours[(int)guard.State];
                    colour.a = 0.45f;
                    Col(colour);
                    Vector2 from = V(guard.Position);
                    for (int i = guard.PathIndex; i < guard.Path.Count; i++)
                    {
                        Line(from, V(guard.Path[i]));
                        from = V(guard.Path[i]);
                    }
                    if (guard.State != GuardState.Patrol)
                    {
                        Vector2 poi = V(guard.PointOfInterest);
                        Line(poi + new Vector2(-0.15f, -0.15f), poi + new Vector2(0.15f, 0.15f));
                        Line(poi + new Vector2(-0.15f, 0.15f), poi + new Vector2(0.15f, -0.15f));
                    }
                    if (guard.TimeSinceSeen < 30f)
                    {
                        // Memory: the last place it saw the intruder
                        Color memory = StateColours[2];
                        memory.a = 0.5f;
                        Circle(V(guard.LastSeen), 0.2f, memory);
                    }
                }
            }
            // The autopilot's tactics while chased: the best hiding places it weighed, and the one it chose
            if (showTactics && world.Autopilot && world.HidingSpot.HasValue && world.Guards.Exists(g => g.State == GuardState.Chase))
            {
                var ranked = new System.Collections.Generic.List<(NVector2 position, float score)>(world.HidingCandidates);
                ranked.Sort((a, b) => b.score.CompareTo(a.score));
                int shown = Mathf.Min(10, ranked.Count);
                for (int i = 0; i < shown; i++)
                {
                    float t = 1f - (float)i / shown;
                    Circle(V(ranked[i].position), 0.06f + 0.08f * t, new Color(0.4f, 1f, 1f, 0.25f + 0.45f * t));
                }
                Circle(V(world.HidingSpot.Value), 0.3f, Player);
            }
            Rect area = Area;
            Col(new Color(1f, 1f, 1f, 0.15f));
            Line(area.min, new Vector2(area.xMax, area.yMin)); Line(new Vector2(area.xMax, area.yMin), area.max);
            Line(area.max, new Vector2(area.xMin, area.yMax)); Line(new Vector2(area.xMin, area.yMax), area.min);
            GL.End();

            GL.PopMatrix();
        }

        /// <summary> The cone as a fan of rays, each cut where a wall or bush stops the view </summary>
        void Cone(Guard guard, Color colour)
        {
            const int rays = 40;
            float half = world.FieldOfView * 0.5f * Mathf.Deg2Rad;
            float facing = Mathf.Atan2(guard.Facing.Y, guard.Facing.X);
            Vector2 centre = V(guard.Position);
            Vector2 previous = Vector2.zero;
            Col(colour);
            for (int i = 0; i <= rays; i++)
            {
                float angle = facing - half + 2f * half * i / rays;
                var direction = new NVector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = centre + V(direction) * world.ViewDistance(guard, direction);
                if (i > 0)
                {
                    GL.Vertex(centre);
                    GL.Vertex(previous);
                    GL.Vertex(point);
                }
                previous = point;
            }
        }

        /// <summary> Vertex colours are taken as linear: convert, so they look as picked </summary>
        static void Col(Color colour) => GL.Color(QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour);

        static void Quad(Vector2 min, Vector2 max, Color colour)
        {
            Col(colour);
            GL.Vertex(min);
            GL.Vertex(new Vector2(min.x, max.y));
            GL.Vertex(max);
            GL.Vertex(new Vector2(max.x, min.y));
        }

        static void Disc(Vector2 centre, float radius, Color colour, int segments)
        {
            Col(colour);
            Vector2 previous = centre + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                GL.Vertex(centre); GL.Vertex(previous); GL.Vertex(next);
                previous = next;
            }
        }

        static void Circle(Vector2 centre, float radius, Color colour)
        {
            const int segments = 32;
            Col(colour);
            Vector2 previous = centre + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Line(previous, next);
                previous = next;
            }
        }

        static void Line(Vector2 a, Vector2 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- AI debug label: the first guard

        public Vector3 LabelPosition => world != null ? (Vector3)(V(world.Guards[0].Position) + Vector2.up * 0.8f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (world == null) return null;
                Guard g = world.Guards[0];
                return $"{StateNames[(int)g.State]} · awareness {g.Awareness:P0}";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (world == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Perception & Stealth", titleStyle);
            GUILayout.Label("Guards see in a cone and hear footsteps. What they sense fills their awareness, which drives what they do; " +
                            "when they lose the intruder, they share a map of where it could be and search it.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("THE INTRUDER", headerStyle);
            world.Autopilot = GUILayout.Toggle(world.Autopilot, " Autopilot");
            GUILayout.Label(world.Autopilot
                ? "Its paths avoid what the guards can see, it waits for them to look away, and when chased it runs to the best hiding place nearby."
                : "WASD or arrows to move, Shift to run. Running and gravel are loud; inside a bush you are only seen from close by.", smallStyle);
            GUILayout.Label("Left click: throw a stone. The guards that hear it go to look.", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("GUARDS", headerStyle);
            foreach (Guard guard in world.Guards)
            {
                string sees = guard.SeesPlayer ? " · sees you" : "";
                GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(StateColours[(int)guard.State])}>■</color> Guard {guard.Id + 1}: {StateNames[(int)guard.State]}, awareness {guard.Awareness:P0}{sees}", labelStyle);
            }
            if (world.Occupancy.Active)
                GUILayout.Label($"Searching for {world.SearchTime:F0} of {world.SearchDuration:F0} s. Purple: where the intruder could be; it spreads every moment and is wiped where a guard looks.", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("SENSES", headerStyle);
            world.SightRange = Mathf.Round(Slider($"Sight range: {world.SightRange:F1} m", world.SightRange, 3f, 12f) * 2f) / 2f;
            world.FieldOfView = Mathf.Round(Slider($"Field of view: {world.FieldOfView:F0}°", world.FieldOfView, 40f, 180f) / 5f) * 5f;
            world.Alertness = Slider($"Alertness: ×{world.Alertness:F2}  (how fast seeing you fills awareness)", world.Alertness, 0.25f, 3f);
            world.GuardRun = Mathf.Round(Slider($"Chase speed: {world.GuardRun:F1} m/s  (yours: {world.PlayerRun:F1})", world.GuardRun, 2f, 4.5f) * 10f) / 10f;
            world.SearchDuration = Mathf.Round(Slider($"Search for: {world.SearchDuration:F0} s", world.SearchDuration, 5f, 60f));

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULTS", headerStyle);
            GUILayout.Label($"Coins {world.Collected}  ·  escapes {world.Escapes}  ·  spotted {world.TimesSpotted}  ·  caught {world.Caught}", labelStyle);
            timeScale = Slider($"Simulation speed: ×{timeScale:F2}", timeScale, 0.25f, 3f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("SHOW", headerStyle);
            GUILayout.BeginHorizontal();
            showCones = GUILayout.Toggle(showCones, " Vision");
            showNoises = GUILayout.Toggle(showNoises, " Sounds");
            showOccupancy = GUILayout.Toggle(showOccupancy, " Search map");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            showPaths = GUILayout.Toggle(showPaths, " Paths and memory");
            showTactics = GUILayout.Toggle(showTactics, " Hiding places");
            GUILayout.EndHorizontal();
            GUILayout.Label("Green: patrol  ·  yellow: suspicious  ·  red: chase  ·  purple: search. " +
                            "The bar over a guard is its awareness; the ring is where it last saw you.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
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
            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = CookbookSkin.PanelStyle(scale, pad);
            titleStyle = Label(22, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(14, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            labelStyle.richText = true;
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(14, scale), fontStyle = FontStyle.Bold, wordWrap = false };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale),
            fontStyle = style,
            wordWrap = true,
            normal = { textColor = color }
        };
    }
}
