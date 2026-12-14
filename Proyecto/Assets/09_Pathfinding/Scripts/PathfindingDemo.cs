// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.Pathfinding
{
    /// <summary>
    ///     Visual demo of A*, Dijkstra and greedy best-first search on an editable grid. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>expanded cells (closed list) are coloured by their cost from the start, cells waiting in the open list are highlighted</item>
    ///         <item>the search can be animated one expansion at a time or solved instantly while the grid is edited</item>
    ///         <item>the panel compares the three algorithms on the current grid: nodes expanded and cost of the path</item>
    ///         <item>with the AI debug view (G), the cell under the mouse shows its g, h and f values</item>
    ///     </list>
    /// </summary>
    public class PathfindingDemo : MonoBehaviour, IAIDebugLabel
    {
        // Search
        PathGrid grid;
        int mapIndex;
        SearchAlgorithm algorithm = SearchAlgorithm.AStar;
        Heuristic heuristic = Heuristic.Octile;
        PathSearch search;
        List<Cell> path = new List<Cell>();
        bool animating;
        bool paused;
        float expansionsPerSecond = 60f;
        float stepBudget;
        float maxCost = 1f;
        readonly PathSearch[] comparison = new PathSearch[3];

        // Editing
        enum Drag { None, Paint, Start, Goal }
        Drag drag;
        Terrain paintTerrain;
        Cell? hovered;

        // Rendering
        Camera cam;
        Material lineMaterial;

        // UI
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, tableStyle;
        Texture2D panelBackground;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color FreeColor = new Color(0.16f, 0.18f, 0.25f);
        static readonly Color WallColor = new Color(0.06f, 0.07f, 0.1f);
        static readonly Color MudColor = new Color(0.38f, 0.28f, 0.16f);
        static readonly Color OpenColor = new Color(0.95f, 0.8f, 0.3f);
        static readonly Color PathColor = new Color(0.3f, 0.95f, 1f);
        static readonly Color StartColor = new Color(0.35f, 0.9f, 0.45f);
        static readonly Color GoalColor = new Color(1f, 0.85f, 0.25f);

        static readonly string[] AlgorithmNames = { "A*", "Dijkstra", "Greedy" };
        static readonly string[] HeuristicNames = { "Manhattan", "Octile", "Euclidean" };

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            LoadMap(0);
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        // ---------------------------------------------------------------- search

        void LoadMap(int index)
        {
            mapIndex = index;
            bool diagonals = grid?.AllowDiagonals ?? true;
            grid = PathMaps.All[index].Create();
            grid.AllowDiagonals = diagonals;
            Solve();
        }

        /// <summary> Solves instantly with the current settings (and compares the three algorithms) </summary>
        void Solve()
        {
            animating = false;
            search = new PathSearch(grid, algorithm, heuristic).Run();
            for (int i = 0; i < comparison.Length; i++)
                comparison[i] = new PathSearch(grid, (SearchAlgorithm)i, heuristic).Run();
            Refresh();
        }

        /// <summary> Starts the current algorithm again, one expansion at a time </summary>
        void Animate()
        {
            search = new PathSearch(grid, algorithm, heuristic);
            animating = true;
            paused = false;
            stepBudget = 0f;
            Refresh();
        }

        void Refresh()
        {
            path = search.Path();
            maxCost = 1f;
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                {
                    var cell = new Cell(row, column);
                    if (search.IsClosed(cell)) maxCost = Mathf.Max(maxCost, search.CostTo(cell));
                }
        }

        void Update()
        {
            HandleMouse();

            if (!animating || paused || search.Status != SearchStatus.Running) return;
            stepBudget += expansionsPerSecond * Time.deltaTime;
            int steps = Mathf.Min((int)stepBudget, 5000);
            stepBudget -= steps;
            for (int i = 0; i < steps && search.Step(); i++) { }
            if (steps > 0) Refresh();
        }

        // ---------------------------------------------------------------- editing with the mouse

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            hovered = null;
            if (cam == null) return;

            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool overPanel = panelRect.Contains(guiMouse);
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            var cell = new Cell(Mathf.RoundToInt(-world.y), Mathf.RoundToInt(world.x));
            bool inGrid = !overPanel && grid.InBounds(cell);
            if (inGrid) hovered = cell;

            if (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1)) drag = Drag.None;
            if (!inGrid) return;

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetMouseButtonDown(0))
            {
                if (cell == grid.Start) drag = Drag.Start;
                else if (cell == grid.Goal) drag = Drag.Goal;
                else
                {
                    drag = Drag.Paint;
                    Terrain brush = shift ? Terrain.Mud : Terrain.Wall;
                    paintTerrain = grid[cell] == brush ? Terrain.Free : brush;
                }
            }
            else if (Input.GetMouseButtonDown(1))
            {
                drag = Drag.Paint;
                paintTerrain = Terrain.Free;
            }

            bool changed = false;
            switch (drag)
            {
                case Drag.Paint:
                    if (cell != grid.Start && cell != grid.Goal && grid[cell] != paintTerrain)
                    {
                        grid[cell] = paintTerrain;
                        changed = true;
                    }
                    break;
                case Drag.Start:
                    if (cell != grid.Start && cell != grid.Goal && grid[cell] != Terrain.Wall) { grid.Start = cell; changed = true; }
                    break;
                case Drag.Goal:
                    if (cell != grid.Goal && cell != grid.Start && grid[cell] != Terrain.Wall) { grid.Goal = cell; changed = true; }
                    break;
            }
            if (changed) Solve();
#endif
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null || grid == null) return;

            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1.2f;

            float byHeight = (grid.Rows + margin) * 0.5f;
            float byWidth = (grid.Columns + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            float centreX = (grid.Columns - 1) * 0.5f;
            float centreY = -(grid.Rows - 1) * 0.5f;
            cam.transform.position = new Vector3(centreX - (areaCentre - 0.5f) * visibleWidth, centreY, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 400f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (grid == null || search == null || Camera.current != cam || !EnsureMaterial()) return;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                    DrawCell(new Cell(row, column));
            GL.Color(StartColor);
            Quad(Center(grid.Start), 0.38f);
            GL.Color(GoalColor);
            Quad(Center(grid.Goal), 0.38f);
            GL.End();

            GL.Begin(GL.LINES);
            DrawPath();
            if (animating && search.Current >= 0 && search.Status == SearchStatus.Running)
                Outline(grid.CellAt(search.Current), Color.white, 0.46f);
            if (hovered.HasValue && AIDebugView.Enabled)
                Outline(hovered.Value, new Color(1f, 1f, 1f, 0.6f), 0.48f);
            GL.End();

            GL.PopMatrix();
        }

        void DrawCell(Cell cell)
        {
            Terrain terrain = grid[cell];
            Color color = terrain == Terrain.Wall ? WallColor : terrain == Terrain.Mud ? MudColor : FreeColor;

            if (terrain != Terrain.Wall)
            {
                if (search.IsClosed(cell))
                {
                    // Expanded: dark blue near the start to teal at the farthest cost reached
                    float t = Mathf.Clamp01(search.CostTo(cell) / maxCost);
                    Color heat = Color.Lerp(new Color(0.15f, 0.25f, 0.55f), new Color(0.15f, 0.6f, 0.6f), t);
                    color = Color.Lerp(color, heat, terrain == Terrain.Mud ? 0.55f : 0.8f);
                }
                else if (search.IsOpen(cell))
                {
                    color = Color.Lerp(color, OpenColor, 0.45f);
                }
            }

            GL.Color(color);
            Quad(Center(cell), 0.47f);
        }

        void DrawPath()
        {
            GL.Color(PathColor);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = Center(path[i - 1]), b = Center(path[i]);
                Line(a, b);
                Line(a + new Vector3(0.03f, 0.03f), b + new Vector3(0.03f, 0.03f)); // thicker
                Line(a - new Vector3(0.03f, 0.03f), b - new Vector3(0.03f, 0.03f));
            }
        }

        void Outline(Cell cell, Color color, float half)
        {
            GL.Color(color);
            Vector3 c = Center(cell);
            Vector3 a = c + new Vector3(-half, -half), b = c + new Vector3(half, -half), d = c + new Vector3(half, half), e = c + new Vector3(-half, half);
            Line(a, b); Line(b, d); Line(d, e); Line(e, a);
        }

        static Vector3 Center(Cell cell) => new Vector3(cell.Column, -cell.Row, 0f);

        static void Quad(Vector3 c, float half)
        {
            GL.Vertex(c + new Vector3(-half, -half));
            GL.Vertex(c + new Vector3(-half, half));
            GL.Vertex(c + new Vector3(half, half));
            GL.Vertex(c + new Vector3(half, -half));
        }

        static void Line(Vector3 a, Vector3 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- AI debug label: g, h and f of the cell under the mouse

        public Vector3 LabelPosition => hovered.HasValue ? Center(hovered.Value) + new Vector3(0f, 0.6f, 0f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (!hovered.HasValue || search == null) return null;
                Cell cell = hovered.Value;
                if (grid[cell] == Terrain.Wall) return "wall";
                float g = search.CostTo(cell);
                float h = search.Estimate(cell);
                string gText = float.IsInfinity(g) ? "-" : g.ToString("F1");
                string fText = float.IsInfinity(g) ? "-" : (g + h).ToString("F1");
                return $"g {gText}  ·  h {h:F1}  ·  f {fText}";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (search == null) return;
            float scale = OverlayScale.Current;
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Pathfinding", titleStyle);
            GUILayout.Label(PathMaps.All[mapIndex].Description, smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("MAP", headerStyle);
            var mapNames = new string[PathMaps.All.Length];
            for (int i = 0; i < mapNames.Length; i++) mapNames[i] = PathMaps.All[i].Name;
            int newMap = GUILayout.SelectionGrid(mapIndex, mapNames, mapNames.Length, buttonStyle);
            if (newMap != mapIndex) LoadMap(newMap);

            GUILayout.Label("ALGORITHM", headerStyle);
            int newAlgorithm = GUILayout.Toolbar((int)algorithm, AlgorithmNames, buttonStyle);
            if (newAlgorithm != (int)algorithm)
            {
                algorithm = (SearchAlgorithm)newAlgorithm;
                if (animating) Animate(); else Solve();
            }
            GUILayout.Label(AlgorithmDescription(), smallStyle);

            GUILayout.Label("HEURISTIC", headerStyle);
            int newHeuristic = GUILayout.Toolbar((int)heuristic, HeuristicNames, buttonStyle);
            bool diagonals = GUILayout.Toggle(grid.AllowDiagonals, " Diagonal moves", labelStyle);
            if (newHeuristic != (int)heuristic || diagonals != grid.AllowDiagonals)
            {
                heuristic = (Heuristic)newHeuristic;
                grid.AllowDiagonals = diagonals;
                if (animating) Animate(); else Solve();
            }
            if (heuristic == Heuristic.Manhattan && grid.AllowDiagonals)
                GUILayout.Label("Manhattan overestimates with diagonals: A* may return a longer path.", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("ANIMATION", headerStyle);
            float logSpeed = Slider($"{expansionsPerSecond:N0} expansions / second", Mathf.Log10(expansionsPerSecond), 0f, 3.5f);
            expansionsPerSecond = Mathf.Round(Mathf.Pow(10f, logSpeed));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Animate search", buttonStyle)) Animate();
            if (animating && GUILayout.Button(paused ? "Play" : "Pause", buttonStyle)) paused = !paused;
            if (GUILayout.Button("Step", buttonStyle))
            {
                if (!animating || search.Status != SearchStatus.Running) Animate();
                paused = true;
                search.Step();
                Refresh();
            }
            if (GUILayout.Button("Solve", buttonStyle)) Solve();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULT", headerStyle);
            GUILayout.Label(StatusText(search), labelStyle);
            GUILayout.Label($"Expanded: {search.Expanded}   ·   In the open list: {search.OpenCount}", labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("COMPARISON ON THIS GRID", headerStyle);
            float column = (panelRect.width - 2f * PanelPadding(scale)) / 3f;
            GUILayout.BeginHorizontal();
            GUILayout.Label("", smallStyle, GUILayout.Width(column));
            GUILayout.Label("Expanded", smallStyle, GUILayout.Width(column));
            GUILayout.Label("Path cost", smallStyle, GUILayout.Width(column));
            GUILayout.EndHorizontal();
            for (int i = 0; i < comparison.Length; i++)
            {
                var result = comparison[i];
                if (result == null) continue;
                string cost = result.Status == SearchStatus.Found ? result.PathCost.ToString("F1") : "no path";
                GUILayout.BeginHorizontal();
                GUILayout.Label(AlgorithmNames[i], tableStyle, GUILayout.Width(column));
                GUILayout.Label(result.Expanded.ToString(), labelStyle, GUILayout.Width(column));
                GUILayout.Label(cost, labelStyle, GUILayout.Width(column));
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("EDIT THE GRID", headerStyle);
            GUILayout.Label("Left drag: walls   ·   Shift + left drag: mud   ·   Right drag: erase   ·   Drag the green and yellow cells to move start and goal", smallStyle);
            GUILayout.Label("Blue = expanded (closed list), yellow = waiting (open list), cyan = path. G: g, h and f of the cell under the mouse.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string AlgorithmDescription() => algorithm switch
        {
            SearchAlgorithm.Dijkstra => "Expands the cheapest node so far (f = g). Always finds the cheapest path, but explores in every direction.",
            SearchAlgorithm.Greedy => "Expands the node that looks closest to the goal (f = h). Explores little, but the path can be far from the best.",
            _ => "Expands the node with the lowest cost so far plus estimate (f = g + h). Cheapest path, exploring towards the goal.",
        };

        static string StatusText(PathSearch s) => s.Status switch
        {
            SearchStatus.Found => $"Path found: cost {s.PathCost:F1}, {s.Path().Count - 1} moves",
            SearchStatus.NoPath => "There is no path to the goal",
            _ => "Searching...",
        };

        /// <summary> Horizontal padding of the panel plus some room for the scrollbar </summary>
        static float PanelPadding(float scale) => 22f * scale;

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
            tableStyle = Label(15, scale, FontStyle.Bold, new Color32(215, 220, 230, 255));
            tableStyle.wordWrap = false;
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
