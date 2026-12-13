// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.SteeringBehaviours
{
    /// <summary>
    ///     Visual demo of steering behaviours and flocking, seen from above. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>boids drawn as triangles pointing where they fly, coloured by their heading</item>
    ///         <item>three modes: pure flocking, a predator that hunts the flock, and the mouse as a target to arrive at or flee from</item>
    ///         <item>the panel on the right changes the weight of each rule live, to see what each one contributes</item>
    ///         <item>with the AI debug view (G), the selected boid shows its neighbours and every force acting on it</item>
    ///     </list>
    /// </summary>
    public class FlockingDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 0;
        [SerializeField] int initialBoids = 150;

        static readonly Rect Area = new Rect(-16f, -9f, 32f, 18f);
        const float FixedStep = 1f / 60f;
        const int MaxStepsPerFrame = 8;
        const float ObstacleRadius = 1.2f;
        const int MaxBoids = 400;

        // Simulation
        Flock flock;
        int boidCount;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        int selected = -1;
        readonly List<int> selectedNeighbours = new List<int>();

        // Rendering
        Camera cam;
        Material lineMaterial;

        // UI
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        Texture2D panelBackground;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color SeparationColor = new Color(1f, 0.4f, 0.35f);
        static readonly Color AlignmentColor = new Color(0.35f, 0.75f, 1f);
        static readonly Color CohesionColor = new Color(0.45f, 0.95f, 0.45f);
        static readonly Color AvoidColor = new Color(1f, 0.6f, 0.15f);
        static readonly Color GoalColor = new Color(0.95f, 0.45f, 0.95f);
        static readonly Color PredatorColor = new Color(0.95f, 0.25f, 0.25f);

        static readonly string[] ModeNames = { "Flocking", "Predator", "Mouse" };
        static readonly string[] MouseNames = { "Attract (Arrive)", "Repel (Flee)" };

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            CreateFlock();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void CreateFlock()
        {
            boidCount = initialBoids;
            var mode = flock != null ? flock.Mode : FlockMode.Flocking;
            flock = new Flock(Area, boidCount, seed) { Mode = mode };
            flock.Obstacles.Add(new Obstacle(new Vector2(-6f, 2f), 1.6f));
            flock.Obstacles.Add(new Obstacle(new Vector2(5f, -3f), 1.2f));
            flock.Obstacles.Add(new Obstacle(new Vector2(8f, 4f), 0.9f));
            selected = -1;
            stepBudget = 0f;
        }

        void Scatter()
        {
            var obstacles = new List<Obstacle>(flock.Obstacles);
            var settings = flock.Settings;
            var mode = flock.Mode;
            bool repels = flock.MouseRepels;
            flock = new Flock(Area, boidCount, ++seed, settings) { Mode = mode, MouseRepels = repels };
            flock.Obstacles.AddRange(obstacles);
            selected = -1;
        }

        // ---------------------------------------------------------------- simulation

        void Update()
        {
            HandleMouse();

            if (running)
            {
                stepBudget += Time.deltaTime * timeScale;
                int steps = 0;
                while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
                {
                    flock.Step(FixedStep);
                    stepBudget -= FixedStep;
                    steps++;
                }
                if (steps == MaxStepsPerFrame) stepBudget = 0f; // don't accumulate when the frame rate drops
            }

            if (selected >= flock.Boids.Count) selected = -1;
            if (AIDebugView.Enabled && selected < 0 && flock.Boids.Count > 0) selected = 0;
            if (selected >= 0 && AIDebugView.Enabled) flock.NeighboursOf(selected, selectedNeighbours);
            else selectedNeighbours.Clear();
        }

        // ---------------------------------------------------------------- mouse

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            flock.MouseTarget = null;
            if (cam == null) return;

            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(guiMouse)) return;

            Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);
            if (!Area.Contains(point)) return;
            flock.MouseTarget = point;

            if (Input.GetMouseButtonDown(0))
            {
                int closest = flock.ClosestBoid(point, out float distance);
                selected = closest >= 0 && distance < 1.5f ? closest : -1;
            }
            if (Input.GetMouseButtonDown(1))
                flock.ToggleObstacle(point, ObstacleRadius);
#endif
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

            // Half height that fits the area vertically and in the free width left of the panel
            float byHeight = (Area.height + margin) * 0.5f;
            float byWidth = (Area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            // Centre the area in the space left of the panel
            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width; // 0..1 of the screen
            cam.transform.position = new Vector3(Area.center.x - (areaCentre - 0.5f) * visibleWidth, Area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 400f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (flock == null || Camera.current != cam || !EnsureMaterial()) return;
            bool debug = AIDebugView.Enabled;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.TRIANGLES);
            FilledRect(Area, new Color(0.09f, 0.1f, 0.14f));
            foreach (var obstacle in flock.Obstacles)
                FilledCircle(obstacle.Center, obstacle.Radius, new Color(0.24f, 0.26f, 0.34f));

            for (int i = 0; i < flock.Boids.Count; i++)
            {
                var boid = flock.Boids[i];
                Color color = HeadingColor(boid.Heading);
                if (debug && selected >= 0 && i != selected && !selectedNeighbours.Contains(i)) color.a = 0.35f;
                Triangle(boid.Position, boid.Heading, i == selected ? 0.45f : 0.3f, i == selected ? Color.white : color);
            }

            if (flock.Mode == FlockMode.Predator)
                Triangle(flock.Predator.Position, flock.Predator.Heading, 0.7f, PredatorColor);
            GL.End();

            GL.Begin(GL.LINES);
            Outline(Area, new Color(1f, 1f, 1f, 0.15f));
            if (flock.Mode == FlockMode.Predator)
                Circle(flock.Predator.Position, flock.Settings.FleeRadius, new Color(PredatorColor.r, PredatorColor.g, PredatorColor.b, 0.25f));
            if (flock.Mode == FlockMode.Mouse && flock.MouseTarget.HasValue)
            {
                Vector2 mouse = flock.MouseTarget.Value;
                float radius = flock.MouseRepels ? flock.Settings.FleeRadius : flock.Settings.ArriveSlowingRadius;
                Circle(mouse, radius, new Color(GoalColor.r, GoalColor.g, GoalColor.b, 0.35f));
                Circle(mouse, 0.15f, GoalColor);
            }
            if (debug) DrawSelectedDebug();
            GL.End();

            GL.PopMatrix();
        }

        /// <summary> Perception and separation radii, lines to the neighbours and every force of the selected boid </summary>
        void DrawSelectedDebug()
        {
            if (selected < 0 || selected >= flock.Boids.Count) return;
            var boid = flock.Boids[selected];
            var s = flock.Settings;

            Circle(boid.Position, s.PerceptionRadius, new Color(1f, 0.85f, 0.2f, 0.45f));
            Circle(boid.Position, s.SeparationRadius, new Color(SeparationColor.r, SeparationColor.g, SeparationColor.b, 0.45f));

            GL.Color(new Color(1f, 1f, 1f, 0.25f));
            foreach (int index in selectedNeighbours)
                Line(boid.Position, flock.Boids[index].Position);

            // Feeler used to look for obstacles
            GL.Color(new Color(AvoidColor.r, AvoidColor.g, AvoidColor.b, 0.35f));
            Line(boid.Position, boid.Position + boid.Heading * s.AvoidLookAhead);

            BoidForces f = flock.ForcesOf(selected);
            const float arrowScale = 0.15f;
            Arrow(boid.Position, f.Separation * arrowScale, SeparationColor);
            Arrow(boid.Position, f.Alignment * arrowScale, AlignmentColor);
            Arrow(boid.Position, f.Cohesion * arrowScale, CohesionColor);
            Arrow(boid.Position, (f.Avoidance + f.Bounds) * arrowScale, AvoidColor);
            Arrow(boid.Position, f.Goal * arrowScale, GoalColor);
            Arrow(boid.Position, boid.Velocity * 0.3f, Color.white);
        }

        /// <summary> Hue from the direction of flight: boids flying together share a colour </summary>
        static Color HeadingColor(Vector2 heading)
        {
            float hue = (Mathf.Atan2(heading.y, heading.x) / (Mathf.PI * 2f) + 1f) % 1f;
            Color color = Color.HSVToRGB(hue, 0.45f, 1f);
            return Color.Lerp(color, Accent, 0.35f);
        }

        static void Triangle(Vector2 position, Vector2 heading, float size, Color color)
        {
            Vector2 side = new Vector2(-heading.y, heading.x);
            GL.Color(color);
            GL.Vertex(position + heading * size);
            GL.Vertex(position - heading * size * 0.6f + side * size * 0.5f);
            GL.Vertex(position - heading * size * 0.6f - side * size * 0.5f);
        }

        static void FilledRect(Rect rect, Color color)
        {
            GL.Color(color);
            Vector2 a = rect.min, b = new Vector2(rect.xMax, rect.yMin), c = rect.max, d = new Vector2(rect.xMin, rect.yMax);
            GL.Vertex(a); GL.Vertex(b); GL.Vertex(c);
            GL.Vertex(a); GL.Vertex(c); GL.Vertex(d);
        }

        static void FilledCircle(Vector2 center, float radius, Color color)
        {
            const int segments = 32;
            GL.Color(color);
            Vector2 previous = center + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                GL.Vertex(center); GL.Vertex(previous); GL.Vertex(next);
                previous = next;
            }
        }

        static void Circle(Vector2 center, float radius, Color color)
        {
            const int segments = 48;
            GL.Color(color);
            Vector2 previous = center + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Line(previous, next);
                previous = next;
            }
        }

        static void Outline(Rect rect, Color color)
        {
            GL.Color(color);
            Vector2 a = rect.min, b = new Vector2(rect.xMax, rect.yMin), c = rect.max, d = new Vector2(rect.xMin, rect.yMax);
            Line(a, b); Line(b, c); Line(c, d); Line(d, a);
        }

        static void Arrow(Vector2 from, Vector2 vector, Color color)
        {
            if (vector.sqrMagnitude < 0.0004f) return;
            Vector2 tip = from + vector;
            Vector2 dir = vector.normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float head = Mathf.Min(0.2f, vector.magnitude * 0.4f);
            GL.Color(color);
            Line(from, tip);
            Line(tip, tip - dir * head + side * head * 0.6f);
            Line(tip, tip - dir * head - side * head * 0.6f);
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

        // ---------------------------------------------------------------- AI debug label

        public Vector3 LabelPosition => selected >= 0 && selected < flock.Boids.Count
            ? (Vector3)(flock.Boids[selected].Position + Vector2.up * 0.7f)
            : Vector3.zero;

        public string DebugLabel => flock != null && selected >= 0 && selected < flock.Boids.Count
            ? $"{flock.ForcesOf(selected).Neighbours} neighbours"
            : null;

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (flock == null) return;
            float scale = OverlayScale.Current;
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);
            var s = flock.Settings;

            GUILayout.Label("Steering Behaviours", titleStyle);
            GUILayout.Label(ModeDescription(), smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("MODE", headerStyle);
            int newMode = GUILayout.Toolbar((int)flock.Mode, ModeNames, buttonStyle);
            if (newMode != (int)flock.Mode)
            {
                flock.Mode = (FlockMode)newMode;
                if (flock.Mode == FlockMode.Predator) flock.ResetPredator();
            }
            if (flock.Mode == FlockMode.Mouse)
                flock.MouseRepels = GUILayout.Toolbar(flock.MouseRepels ? 1 : 0, MouseNames, buttonStyle) == 1;

            GUILayout.Space(6 * scale);
            GUILayout.Label("FLOCKING RULES (WEIGHTS)", headerStyle);
            s.SeparationWeight = Slider($"Separation  {s.SeparationWeight:F1}", s.SeparationWeight, 0f, 5f);
            s.AlignmentWeight = Slider($"Alignment  {s.AlignmentWeight:F1}", s.AlignmentWeight, 0f, 5f);
            s.CohesionWeight = Slider($"Cohesion  {s.CohesionWeight:F1}", s.CohesionWeight, 0f, 5f);
            s.PerceptionRadius = Slider($"Perception radius  {s.PerceptionRadius:F1}", s.PerceptionRadius, 0.5f, 6f);
            s.SeparationRadius = Slider($"Separation radius  {s.SeparationRadius:F1}", s.SeparationRadius, 0.2f, 3f);

            GUILayout.Space(6 * scale);
            GUILayout.Label("MOVEMENT", headerStyle);
            s.MaxSpeed = Slider($"Max speed  {s.MaxSpeed:F1}", s.MaxSpeed, 1f, 12f);
            s.MaxForce = Slider($"Max force (turning)  {s.MaxForce:F1}", s.MaxForce, 1f, 30f);
            int newCount = Mathf.RoundToInt(Slider($"Boids  {boidCount}", boidCount, 10f, MaxBoids));
            if (newCount != boidCount)
            {
                boidCount = newCount;
                flock.SetCount(boidCount);
            }
            timeScale = Slider($"Simulation speed  x{timeScale:F2}", timeScale, 0.1f, 3f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Step", buttonStyle)) { running = false; flock.Step(FixedStep); }
            if (GUILayout.Button("Scatter", buttonStyle)) Scatter();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Clear obstacles", buttonStyle)) flock.Obstacles.Clear();
            if (GUILayout.Button("Default values", buttonStyle)) ResetSettings();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULTS", headerStyle);
            GUILayout.Label($"Average neighbours: {AverageNeighbours():F1}", labelStyle);
            if (flock.Mode == FlockMode.Predator)
                GUILayout.Label($"Boids caught: {flock.Catches}", labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("AI DEBUG (G)", headerStyle);
            GUILayout.Label("Left click: select a boid   ·   Right click: obstacle on/off", smallStyle);
            Legend("Separation", SeparationColor);
            Legend("Alignment", AlignmentColor);
            Legend("Cohesion", CohesionColor);
            Legend("Obstacles and walls", AvoidColor);
            Legend("Predator / mouse", GoalColor);
            Legend("Velocity", Color.white);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string ModeDescription() => flock.Mode switch
        {
            FlockMode.Predator => "The red predator pursues the closest boid, aiming where it will be. Boids flee when it gets close and the flock splits and joins again.",
            FlockMode.Mouse => flock.MouseRepels
                ? "The boids flee from the mouse when it is close."
                : "The boids arrive at the mouse, slowing down as they get close.",
            _ => "Each boid only sees its neighbours and follows three rules: keep its distance, fly like them and stay with them. The flock emerges from that.",
        };

        void ResetSettings()
        {
            var defaults = new FlockSettings();
            var s = flock.Settings;
            s.SeparationWeight = defaults.SeparationWeight;
            s.AlignmentWeight = defaults.AlignmentWeight;
            s.CohesionWeight = defaults.CohesionWeight;
            s.PerceptionRadius = defaults.PerceptionRadius;
            s.SeparationRadius = defaults.SeparationRadius;
            s.MaxSpeed = defaults.MaxSpeed;
            s.MaxForce = defaults.MaxForce;
            timeScale = 1f;
        }

        float AverageNeighbours()
        {
            if (flock.Boids.Count == 0) return 0f;
            int total = 0;
            for (int i = 0; i < flock.Boids.Count; i++) total += flock.ForcesOf(i).Neighbours;
            return (float)total / flock.Boids.Count;
        }

        void Legend(string text, Color color)
        {
            var previous = GUI.contentColor;
            GUI.contentColor = color;
            GUILayout.Label("■  " + text, labelStyle);
            GUI.contentColor = previous;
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

            if (panelBackground == null)
            {
                panelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                panelBackground.SetPixel(0, 0, new Color(0.07f, 0.075f, 0.105f, 0.92f));
                panelBackground.Apply();
            }

            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(pad, pad, pad, pad), normal = { background = panelBackground } };
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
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
