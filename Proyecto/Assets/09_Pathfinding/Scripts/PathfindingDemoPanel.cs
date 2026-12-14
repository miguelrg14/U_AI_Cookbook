// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.Pathfinding
{
    /// <summary> Control panel of <see cref="PathfindingDemo"/> (IMGUI) </summary>
    public partial class PathfindingDemo
    {
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, cellStyle, smallStyle, headerStyle, buttonStyle, tableStyle;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly string[] AlgorithmNames = { "A*", "Dijkstra", "Greedy" };
        static readonly string[] HeuristicNames = { "Manhattan", "Octile", "Euclidean" };
        static readonly string[] ViewNames = { "Terrain", "Cost", "Search" };

        static float PanelWidth(float scale) => 410f * scale;

        /// <summary> Horizontal padding of the panel plus some room for the scrollbar </summary>
        static float PanelPadding(float scale) => 22f * scale;

        void OnGUI()
        {
            if (grid == null || units.Count == 0) return;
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

            GUILayout.Label("Pathfinding in 3D", titleStyle);
            GUILayout.Label("Five units cross a valley to the flag. Roads are fast, grass is slower, mud and slopes are slow; water, cliffs and obstacles are blocked.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("VIEW", headerStyle);
            int newView = GUILayout.Toolbar((int)view, ViewNames, buttonStyle);
            if (newView != (int)view)
            {
                view = (View)newView;
                coloursDirty = true;
            }
            GUILayout.Label(ViewDescription(), smallStyle);

            GUILayout.Label("ALGORITHM", headerStyle);
            int newAlgorithm = GUILayout.Toolbar((int)algorithm, AlgorithmNames, buttonStyle);
            int newHeuristic = GUILayout.Toolbar((int)heuristic, HeuristicNames, buttonStyle);
            bool newDiagonals = GUILayout.Toggle(diagonals, " Diagonal moves");
            if (newAlgorithm != (int)algorithm || newHeuristic != (int)heuristic || newDiagonals != diagonals)
            {
                algorithm = (SearchAlgorithm)newAlgorithm;
                heuristic = (Heuristic)newHeuristic;
                diagonals = newDiagonals;
                RebuildGrid();
            }
            GUILayout.Label(AlgorithmDescription(), smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("GRID", headerStyle);
            float newRadius = Slider($"Unit radius: {agentRadius:F2} m", agentRadius, 0.1f, 1.2f);
            newRadius = Mathf.Round(newRadius * 20f) / 20f;
            if (!Mathf.Approximately(newRadius, agentRadius))
            {
                agentRadius = newRadius;
                gridDirty = true;
                rescanTimer = 0.1f;
            }
            int newBlur = Mathf.RoundToInt(Slider(blurRadius == 0 ? "Cost blur: off" : $"Cost blur: {2 * blurRadius + 1}×{2 * blurRadius + 1} cells", blurRadius, 0f, 4f));
            float newSlope = Mathf.Round(Slider($"Steepest walkable slope: {maxSlope:F0}°", maxSlope, 10f, 60f));
            if (newBlur != blurRadius || !Mathf.Approximately(newSlope, maxSlope))
            {
                blurRadius = newBlur;
                maxSlope = newSlope;
                RebuildGrid();
            }
            int walkable = 0;
            for (int i = 0; i < grid.CellCount; i++)
                if (grid.Walkable(grid.CellAt(i))) walkable++;
            GUILayout.Label($"{walkable} of {grid.CellCount} cells walkable  ·  scan {scanMilliseconds:F1} ms", labelStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("FOLLOWING THE PATH", headerStyle);
            float newTurn = Mathf.Round(Slider(turnDistance <= 0f ? "Turn distance: 0 (sharp corners)" : $"Turn distance: {turnDistance:F1} m", turnDistance, 0f, 4f) * 10f) / 10f;
            if (!Mathf.Approximately(newTurn, turnDistance))
            {
                turnDistance = newTurn;
                RequestAll();
            }
            unitSpeed = Mathf.Round(Slider($"Speed on roads: {unitSpeed:F0} m/s", unitSpeed, 1f, 12f));
            GUILayout.BeginHorizontal();
            showBoundaries = GUILayout.Toggle(showBoundaries, " Turn boundaries");
            showCells = GUILayout.Toggle(showCells, " Cells of the path");
            GUILayout.EndHorizontal();

            GUILayout.Space(4 * scale);
            GUILayout.Label("UNITS", headerStyle);
            UnitTable(scale);
            GUILayout.Label($"Path requests: {requests.Count} queued, up to {RequestsPerFrame} solved per frame  ·  {searchesDone} so far", smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label($"SEARCH OF UNIT {selected + 1}", headerStyle);
            PathSearch shown = ShownSearch;
            GUILayout.Label(shown == null ? "No search: the unit or the goal is walled in" : StatusText(shown), labelStyle);
            float logSpeed = Slider($"Animation: {expansionsPerSecond:N0} expansions / second", Mathf.Log10(expansionsPerSecond), 0f, 3.5f);
            expansionsPerSecond = Mathf.Round(Mathf.Pow(10f, logSpeed));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Animate", buttonStyle)) Animate();
            if (animating && GUILayout.Button(paused ? "Play" : "Pause", buttonStyle)) paused = !paused;
            if (GUILayout.Button("Step", buttonStyle))
            {
                if (!animating || animated == null || animated.Status != SearchStatus.Running) Animate();
                paused = true;
                animated?.Step();
                coloursDirty = true;
            }
            if (animating && GUILayout.Button("Done", buttonStyle))
            {
                animating = false;
                coloursDirty = true;
            }
            GUILayout.EndHorizontal();
            ComparisonTable(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("CONTROLS", headerStyle);
            GUILayout.Label("Left click: move the flag (drag it to keep moving)  ·  Left drag a rock, tree or wall: move it  ·  Click a unit: select it", smallStyle);
            GUILayout.Label("Right drag: orbit  ·  Middle drag or Shift + right drag: pan  ·  Wheel: zoom  ·  G: cost and g, h, f of the cell under the mouse", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void UnitTable(float scale)
        {
            float inner = panelRect.width - 2f * PanelPadding(scale);
            float first = inner * 0.2f, rest = (inner - first) / 3f;
            GUILayout.BeginHorizontal();
            GUILayout.Label("", smallStyle, GUILayout.Width(first));
            GUILayout.Label("State", smallStyle, GUILayout.Width(rest));
            GUILayout.Label("Path left", smallStyle, GUILayout.Width(rest));
            GUILayout.Label("Expanded", smallStyle, GUILayout.Width(rest));
            GUILayout.EndHorizontal();

            foreach (Unit unit in units)
            {
                string state = unit.Queued ? "Queued" : unit.NoPath ? "No path" : unit.Follower.Finished ? "Arrived" : "Walking";
                string left = unit.Path == null || unit.Follower.Finished ? "-" : $"{unit.Path.Remaining(Mathf.Min(unit.Follower.Target, unit.Path.Last), unit.Follower.Position):F1} m";
                string expanded = unit.Search == null ? "-" : unit.Search.Expanded.ToString();

                GUILayout.BeginHorizontal();
                Color previous = GUI.contentColor;
                GUI.contentColor = unit.Colour;
                string name = unit.Number - 1 == selected ? $"> {unit.Number}" : $"   {unit.Number}";
                if (GUILayout.Button(name, tableStyle, GUILayout.Width(first)))
                {
                    selected = unit.Number - 1;
                    animating = false;
                    comparisonDirty = true;
                    coloursDirty = true;
                }
                GUI.contentColor = previous;
                GUILayout.Label(state, cellStyle, GUILayout.Width(rest));
                GUILayout.Label(left, cellStyle, GUILayout.Width(rest));
                GUILayout.Label(expanded, cellStyle, GUILayout.Width(rest));
                GUILayout.EndHorizontal();
            }
        }

        void ComparisonTable(float scale)
        {
            if (comparison[0] == null) return;
            float inner = panelRect.width - 2f * PanelPadding(scale);
            float column = inner / 4f;
            GUILayout.Label("Same search with each algorithm:", smallStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("", smallStyle, GUILayout.Width(column));
            GUILayout.Label("Expanded", smallStyle, GUILayout.Width(column));
            GUILayout.Label("Path cost", smallStyle, GUILayout.Width(column));
            GUILayout.Label("Time", smallStyle, GUILayout.Width(column));
            GUILayout.EndHorizontal();
            for (int i = 0; i < comparison.Length; i++)
            {
                PathSearch result = comparison[i];
                if (result == null) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label(AlgorithmNames[i], tableStyle, GUILayout.Width(column));
                GUILayout.Label(result.Expanded.ToString(), cellStyle, GUILayout.Width(column));
                GUILayout.Label(result.Status == SearchStatus.Found ? result.PathCost.ToString("F1") : "no path", cellStyle, GUILayout.Width(column));
                GUILayout.Label($"{comparisonMs[i]:F2} ms", cellStyle, GUILayout.Width(column));
                GUILayout.EndHorizontal();
            }
        }

        string ViewDescription() => view switch
        {
            View.Cost => "Cost of each cell after the blur: pale is cheap, red is expensive, dark is blocked. Paths avoid the red.",
            View.Search => "Cells the selected unit's search expanded (blue to cyan by cost from the start) and left waiting (yellow). The estimate assumes road all the way, so off the roads A* explores more.",
            _ => "Roads, grass, mud, rock and water. The lines are the paths still to walk.",
        };

        string AlgorithmDescription() => algorithm switch
        {
            SearchAlgorithm.Dijkstra => "Expands the cheapest cell so far (f = g). Always the cheapest path, but explores in every direction.",
            SearchAlgorithm.Greedy => "Expands the cell that looks closest to the goal (f = h). Explores little, but walks through mud.",
            _ => "Expands the cell with the lowest cost so far plus estimate (f = g + h). Cheapest path, exploring towards the goal.",
        };

        static string StatusText(PathSearch s) => s.Status switch
        {
            SearchStatus.Found => $"Path found: cost {s.PathCost:F1} over {s.Path().Count - 1} cells, {s.Expanded} expanded",
            SearchStatus.NoPath => $"No path: {s.Expanded} cells expanded",
            _ => $"Searching... {s.Expanded} expanded, {s.OpenCount} waiting",
        };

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
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            cellStyle = new GUIStyle(labelStyle) { wordWrap = false };
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            tableStyle = Label(15, scale, FontStyle.Bold, Color.white);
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
