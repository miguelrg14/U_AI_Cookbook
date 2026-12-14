// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.FlowFields
{
    /// <summary>
    ///     Visual demo of crowds: hundreds of agents steered by flow fields and kept apart by local avoidance.
    ///     Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the integration field as a heatmap and the direction of every cell as an arrow</item>
    ///         <item>walls and mud painted with the mouse; the fields are rebuilt at once and the crowd turns</item>
    ///         <item>no avoidance, separation or ORCA, with the overlaps, flow and speed they give</item>
    ///         <item>the cost of one field against one A* search per agent</item>
    ///     </list>
    /// </summary>
    public class FlowFieldDemo : MonoBehaviour, IAIDebugLabel
    {
        enum Brush { Wall, Mud, Erase }

        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 4;
        static readonly string[] AvoidanceNames = { "None", "Separation", "ORCA" };
        static readonly string[] BrushNames = { "Wall", "Mud", "Erase" };
        static readonly Color[] GroupColours = { new Color32(90, 190, 245, 255), new Color32(250, 150, 70, 255) };

        Crowd crowd;
        int map;
        int agentCount = 400;
        int shownGroup;
        bool showHeatmap = true, showArrows = true, showOverlaps = true;
        Brush brush = Brush.Wall;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        string comparison;
        int lastPainted = -1;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static NVector2 N(Vector2 v) => new NVector2(v.x, v.y);

        static Rect Area => new Rect(Crowd.MapOrigin.X, Crowd.MapOrigin.Y, Crowd.MapWidth * Crowd.CellSize, Crowd.MapHeight * Crowd.CellSize);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            Restart();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Restart()
        {
            Avoidance avoidance = crowd?.Avoidance ?? Avoidance.Orca;
            float speed = crowd?.MaxSpeed ?? 2f;
            crowd = new Crowd(map, agentCount, Random.Range(0, 100000)) { Avoidance = avoidance, MaxSpeed = speed };
            shownGroup = Mathf.Min(shownGroup, crowd.Groups.Count - 1);
            comparison = null;
            stepBudget = 0f;
        }

        // ---------------------------------------------------------------- simulation and input

        void Update()
        {
            HandleMouse();
            if (!running) return;
            stepBudget += Time.deltaTime * timeScale;
            int steps = 0;
            while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
            {
                crowd.Step(FixedStep);
                stepBudget -= FixedStep;
                steps++;
            }
            if (steps == MaxStepsPerFrame) stepBudget = 0f;
        }

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (cam == null) return;
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool overPanel = panelRect.Contains(guiMouse);
            Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);
            bool inMap = crowd.Grid.CellOf(N(point), out int x, out int y);

            // Left drag: paint with the brush
            if (Input.GetMouseButton(0) && !overPanel && inMap)
            {
                int index = crowd.Grid.Index(x, y);
                if (index != lastPainted)
                {
                    lastPainted = index;
                    byte cost = brush == Brush.Wall ? CostGrid.Wall : brush == Brush.Mud ? CostGrid.Mud : CostGrid.Open;
                    crowd.Grid.Fill(new CellRect(x, y, x + 1, y + 1), cost);
                    comparison = null;
                }
            }
            if (!Input.GetMouseButton(0)) lastPainted = -1;

            // Right click: the goal of the group shown moves there
            if (Input.GetMouseButtonDown(1) && !overPanel && inMap)
            {
                crowd.SetGoal(shownGroup, new CellRect(x - 3, y - 3, x + 3, y + 3));
                comparison = null;
            }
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
            if (crowd == null || Camera.current != cam || !EnsureMaterial()) return;
            CostGrid grid = crowd.Grid;
            FlowField field = crowd.Groups[shownGroup].Field;
            float cell = Crowd.CellSize;

            float highest = 1f;
            foreach (float value in field.Integration)
                if (!float.IsInfinity(value)) highest = Mathf.Max(highest, value);

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    int index = grid.Index(x, y);
                    byte cost = grid.Cost[index];
                    Color colour;
                    if (cost == CostGrid.Wall) colour = new Color(0.36f, 0.37f, 0.42f);
                    else
                    {
                        float value = field.Integration[index];
                        colour = float.IsInfinity(value) ? new Color(0.1f, 0.08f, 0.1f)
                               : showHeatmap ? Heat(value / highest) : new Color(0.13f, 0.15f, 0.2f);
                        if (cost > CostGrid.Open) colour = Color.Lerp(colour, new Color(0.45f, 0.3f, 0.15f), 0.65f);
                    }
                    Vector2 min = V(grid.Origin) + new Vector2(x, y) * cell;
                    Quad(min, min + new Vector2(cell, cell), colour);
                }
            }

            // Spawn areas, faint, and the agents
            for (int g = 0; g < crowd.Groups.Count; g++)
            {
                CellRect spawn = crowd.Groups[g].Spawn;
                Color colour = GroupColours[g];
                colour.a = 0.08f;
                Quad(V(grid.Origin) + new Vector2(spawn.X0, spawn.Y0) * cell, V(grid.Origin) + new Vector2(spawn.X1 + 1, spawn.Y1 + 1) * cell, colour);
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            foreach (Agent agent in crowd.Agents)
            {
                Color colour = showOverlaps && agent.Overlapping ? new Color(1f, 0.3f, 0.3f) : GroupColours[agent.Group];
                Disc(V(agent.Position), agent.Radius, colour);
            }
            GL.End();

            GL.Begin(GL.LINES);
            if (showArrows)
            {
                Color arrow = new Color(1f, 1f, 1f, 0.35f);
                Col(arrow);
                for (int y = 0; y < grid.Height; y++)
                {
                    for (int x = 0; x < grid.Width; x++)
                    {
                        Vector2 d = V(field.Direction[grid.Index(x, y)]);
                        if (d == Vector2.zero) continue;
                        Vector2 c = V(grid.CellCentre(x, y));
                        Vector2 tip = c + d * cell * 0.4f, tail = c - d * cell * 0.3f;
                        Vector2 side = new Vector2(-d.y, d.x) * cell * 0.15f;
                        Line(tail, tip);
                        Line(tip, tip - d * cell * 0.2f + side);
                        Line(tip, tip - d * cell * 0.2f - side);
                    }
                }
            }
            // Goals: an outline in the colour of their group
            for (int g = 0; g < crowd.Groups.Count; g++)
            {
                CellRect goal = crowd.Groups[g].Field.Goal;
                Vector2 a = V(grid.Origin) + new Vector2(goal.X0, goal.Y0) * cell, b = V(grid.Origin) + new Vector2(goal.X1 + 1, goal.Y1 + 1) * cell;
                Col(GroupColours[g]);
                Line(a, new Vector2(b.x, a.y)); Line(new Vector2(b.x, a.y), b); Line(b, new Vector2(a.x, b.y)); Line(new Vector2(a.x, b.y), a);
            }
            Rect area = Area;
            Col(new Color(1f, 1f, 1f, 0.15f));
            Line(area.min, new Vector2(area.xMax, area.yMin)); Line(new Vector2(area.xMax, area.yMin), area.max);
            Line(area.max, new Vector2(area.xMin, area.yMax)); Line(new Vector2(area.xMin, area.yMax), area.min);
            GL.End();

            GL.PopMatrix();
        }

        /// <summary> Near the goal dark teal, far from it warm yellow </summary>
        static Color Heat(float t)
        {
            t = Mathf.Clamp01(t);
            Color near = new Color(0.08f, 0.3f, 0.32f), middle = new Color(0.22f, 0.36f, 0.42f), far = new Color(0.5f, 0.42f, 0.25f);
            return t < 0.5f ? Color.Lerp(near, middle, t * 2f) : Color.Lerp(middle, far, (t - 0.5f) * 2f);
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

        static void Disc(Vector2 centre, float radius, Color colour)
        {
            const int segments = 10;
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

        // ---------------------------------------------------------------- AI debug label: the first agent

        public Vector3 LabelPosition => crowd != null && crowd.Agents.Count > 0 ? (Vector3)(V(crowd.Agents[0].Position) + Vector2.up * 0.6f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (crowd == null || crowd.Agents.Count == 0) return null;
                Agent a = crowd.Agents[0];
                return $"wants {a.Preferred.Length():F1} m/s, goes {a.Velocity.Length():F1} m/s";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (crowd == null) return;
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

            GUILayout.Label("Crowds · Flow Fields", titleStyle);
            GUILayout.Label("One Dijkstra search from the goal gives every cell a direction, and any number of agents read theirs from it. " +
                            "Then each agent avoids the others: not at all, by pushing them away, or with ORCA.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("MAP", headerStyle);
            int newMap = GUILayout.SelectionGrid(map, Crowd.MapNames, Crowd.MapNames.Length, buttonStyle);
            if (newMap != map)
            {
                map = newMap;
                Restart();
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("AVOIDANCE", headerStyle);
            crowd.Avoidance = (Avoidance)GUILayout.Toolbar((int)crowd.Avoidance, AvoidanceNames, buttonStyle);
            GUILayout.Label(crowd.Avoidance switch
            {
                Avoidance.None => "Every agent follows the field and walks through the others.",
                Avoidance.Separation => "Agents too close push each other away: simple, but they still bump and jostle.",
                _ => "Each neighbour rules out the velocities that would hit it in the next 3 s, sharing the effort; " +
                     "a small linear program picks the allowed velocity closest to the field's. It keeps 15% more room than the bodies need.",
            }, smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("CROWD", headerStyle);
            int newCount = Mathf.RoundToInt(Slider($"Agents: {agentCount}", agentCount, 50f, 800f) / 50f) * 50;
            if (newCount != agentCount)
            {
                agentCount = newCount;
                crowd.SetAgentCount(agentCount);
                comparison = null;
            }
            crowd.MaxSpeed = Mathf.Round(Slider($"Top speed: {crowd.MaxSpeed:F1} m/s", crowd.MaxSpeed, 0.5f, 3f) * 10f) / 10f;
            timeScale = Slider($"Simulation speed: ×{timeScale:F2}", timeScale, 0.25f, 3f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULTS", headerStyle);
            GUILayout.Label($"Arrivals: {crowd.ArrivalsPerMinute:F0} per minute   ·   average speed {crowd.AverageSpeed:F2} m/s", labelStyle);
            GUILayout.Label($"Agents sinking into each other: {crowd.OverlappingPairs} pairs", labelStyle);
            FlowField field = crowd.Groups[shownGroup].Field;
            GUILayout.Label($"Field: {field.Expanded} cells searched in {field.Milliseconds:F2} ms, rebuilt whenever the map or the goal changes", smallStyle);
            if (GUILayout.Button("Compare with one A* per agent", buttonStyle))
            {
                var (ms, cells) = crowd.AStarForEveryAgent();
                long fieldCells = 0;
                double fieldMs = 0;
                foreach (Group group in crowd.Groups)
                {
                    fieldCells += group.Field.Expanded;
                    fieldMs += group.Field.Milliseconds;
                }
                comparison = $"{crowd.Agents.Count} A* searches: {cells:N0} cells, {ms:F1} ms.   " +
                             $"{crowd.Groups.Count} flow field{(crowd.Groups.Count > 1 ? "s" : "")}: {fieldCells:N0} cells, {fieldMs:F2} ms.";
            }
            if (comparison != null) GUILayout.Label(comparison, labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("SHOW", headerStyle);
            if (crowd.Groups.Count > 1)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Field of", labelStyle, GUILayout.ExpandWidth(false));
                shownGroup = GUILayout.Toolbar(shownGroup, new[] { "Blue group", "Orange group" }, buttonStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            showHeatmap = GUILayout.Toggle(showHeatmap, " Cost to goal");
            showArrows = GUILayout.Toggle(showArrows, " Directions");
            showOverlaps = GUILayout.Toggle(showOverlaps, " Overlaps in red");
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("EDIT THE MAP", headerStyle);
            brush = (Brush)GUILayout.Toolbar((int)brush, BrushNames, buttonStyle);
            GUILayout.Label("Left drag: paint  ·  Right click: move the goal of the group shown", smallStyle);
            GUILayout.Label("Mud costs five times as much to cross: the field goes around it if the detour is shorter.", smallStyle);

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
