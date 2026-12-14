// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.InfluenceMaps
{
    /// <summary>
    ///     Visual demo of influence maps and tactical queries: a skirmish over five control points. Everything is built
    ///     and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the influence, tension or vulnerability map under the battle, and the front line</item>
    ///         <item>units, their shots, the points and who holds them</item>
    ///         <item>for the selected unit: its path, its destination and the scores of its tactical query</item>
    ///         <item>switches for each use of the maps, and the knobs of the maps themselves</item>
    ///     </list>
    /// </summary>
    public class InfluenceDemo : MonoBehaviour, IAIDebugLabel
    {
        enum Layer { Influence, Tension, Vulnerability, None }

        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 4;
        static readonly string[] LayerNames = { "Influence", "Tension", "Vulnerability", "None" };
        static readonly Color[] SideColours = { new Color32(90, 165, 255, 255), new Color32(255, 100, 85, 255) };
        static readonly Color Floor = new Color32(28, 31, 42, 255), WallColour = new Color32(92, 95, 108, 255);
        static readonly string[] ModeNames = { "moving", "holding", "fighting", "falling back", "dead" };

        Battle battle;
        int unitsPerSide = 10;
        Layer layer = Layer.Influence;
        bool showFront = true, showShots = true;
        Unit selected;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        int paintValue = -1;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static NVector2 N(Vector2 v) => new NVector2(v.x, v.y);

        static Rect Area => new Rect(TacticalGrid.Origin.X, TacticalGrid.Origin.Y, TacticalGrid.Width * TacticalGrid.CellSize, TacticalGrid.Height * TacticalGrid.CellSize);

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
            Battle old = battle;
            battle = new Battle(unitsPerSide, Random.Range(0, 100000));
            if (old != null)
            {
                battle.CommanderReadsMaps = old.CommanderReadsMaps;
                battle.SafePaths = old.SafePaths;
                battle.FiringPositions = old.FiringPositions;
                battle.Retreat = old.Retreat;
                battle.RiskAversion = old.RiskAversion;
                battle.Map.Reach = old.Map.Reach;
                battle.Map.Momentum = old.Map.Momentum;
            }
            selected = battle.Units[0];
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
                battle.Step(FixedStep);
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

            // Left click: select the nearest unit
            if (Input.GetMouseButtonDown(0) && !overPanel)
            {
                float best = 1f;
                foreach (Unit u in battle.Units)
                {
                    float d = Vector2.Distance(V(u.Position), point);
                    if (!u.Alive || d >= best) continue;
                    best = d;
                    selected = u;
                }
            }

            // Right drag: build or knock down walls (not on the points or the bases)
            if (Input.GetMouseButton(1) && !overPanel && TacticalGrid.CellOf(N(point), out int x, out int y) && Editable(N(point)))
            {
                int index = TacticalGrid.Index(x, y);
                if (paintValue < 0) paintValue = battle.Grid.Blocked[index] ? 0 : 1;
                bool block = paintValue == 1;
                if (block && UnitOn(index)) return;
                battle.Grid.Blocked[index] = block;
            }
            if (!Input.GetMouseButton(1)) paintValue = -1;
#endif
        }

        bool Editable(NVector2 p)
        {
            foreach (ControlPoint point in battle.Points)
                if (NVector2.Distance(point.Position, p) < Battle.CaptureRadius + 0.3f) return false;
            foreach (NVector2 home in Battle.Bases)
                if (NVector2.Distance(home, p) < 2.5f) return false;
            return true;
        }

        bool UnitOn(int index)
        {
            NVector2 c = TacticalGrid.CellCentre(index);
            foreach (Unit u in battle.Units)
                if (u.Alive && NVector2.Distance(u.Position, c) < TacticalGrid.CellSize * 0.75f + Battle.UnitRadius) return true;
            return false;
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
            if (battle == null || Camera.current != cam || !EnsureMaterial()) return;
            TacticalGrid grid = battle.Grid;
            InfluenceMap map = battle.Map;
            float cell = TacticalGrid.CellSize;

            float highest = 0.5f;
            if (layer != Layer.None)
            {
                for (int i = 0; i < grid.Blocked.Length; i++)
                {
                    float value = layer == Layer.Influence ? Mathf.Abs(map.Influence(0, i)) : layer == Layer.Tension ? map.Tension(i) : map.Vulnerability(i);
                    highest = Mathf.Max(highest, value);
                }
            }

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            for (int y = 0; y < TacticalGrid.Height; y++)
            {
                for (int x = 0; x < TacticalGrid.Width; x++)
                {
                    int index = TacticalGrid.Index(x, y);
                    Color colour = grid.Blocked[index] ? WallColour : Floor;
                    if (!grid.Blocked[index] && layer != Layer.None) colour = LayerColour(map, index, highest);
                    Vector2 min = V(TacticalGrid.Origin) + new Vector2(x, y) * cell;
                    Quad(min, min + new Vector2(cell, cell), colour);
                }
            }
            GL.End();

            // Control points: a disc in the holder's colour, filled as far as the capture has gone
            GL.Begin(GL.TRIANGLES);
            foreach (ControlPoint point in battle.Points)
            {
                Color ring = point.Owner >= 0 ? SideColours[point.Owner] : new Color(0.8f, 0.8f, 0.8f);
                ring.a = 0.18f;
                Disc(V(point.Position), Battle.CaptureRadius, ring, 32);
                if (Mathf.Abs(point.Progress) > 0.01f)
                {
                    Color fill = SideColours[point.Progress > 0f ? 0 : 1];
                    fill.a = 0.55f;
                    Disc(V(point.Position), 0.35f * Mathf.Abs(point.Progress) + 0.05f, fill, 20);
                }
            }

            // Units
            foreach (Unit u in battle.Units)
            {
                if (!u.Alive) continue;
                Color colour = SideColours[u.Side];
                if (u.Mode == UnitMode.Retreating) colour = Color.Lerp(colour, Color.white, 0.45f);
                Disc(V(u.Position), Battle.UnitRadius, colour, 12);
                // Health: a dark wedge for what is missing
                if (u.Health < 0.99f) Disc(V(u.Position), Battle.UnitRadius * 0.55f * (1f - u.Health), new Color(0.05f, 0.05f, 0.07f), 10);
            }
            GL.End();

            GL.Begin(GL.LINES);
            if (showFront && layer != Layer.None)
            {
                Col(new Color(1f, 1f, 1f, 0.55f));
                for (int y = 0; y < TacticalGrid.Height; y++)
                {
                    for (int x = 0; x < TacticalGrid.Width; x++)
                    {
                        if (grid.Blocked[TacticalGrid.Index(x, y)] || !map.IsFront(x, y)) continue;
                        Vector2 c = V(TacticalGrid.CellCentre(x, y));
                        float here = map.Influence(0, TacticalGrid.Index(x, y));
                        // A short tick on the edge between this cell and the neighbour on the other side
                        if (x + 1 < TacticalGrid.Width && Mathf.Sign(map.Influence(0, TacticalGrid.Index(x + 1, y))) != Mathf.Sign(here) && grid.Walkable(x + 1, y))
                            Line(c + new Vector2(cell * 0.5f, -cell * 0.5f), c + new Vector2(cell * 0.5f, cell * 0.5f));
                        if (y + 1 < TacticalGrid.Height && Mathf.Sign(map.Influence(0, TacticalGrid.Index(x, y + 1))) != Mathf.Sign(here) && grid.Walkable(x, y + 1))
                            Line(c + new Vector2(-cell * 0.5f, cell * 0.5f), c + new Vector2(cell * 0.5f, cell * 0.5f));
                    }
                }
            }
            if (showShots)
            {
                foreach (Unit u in battle.Units)
                {
                    if (!u.Alive || u.Mode != UnitMode.Fighting || u.Target == null) continue;
                    Color shot = Color.Lerp(SideColours[u.Side], Color.white, 0.5f);
                    shot.a = 0.6f;
                    Col(shot);
                    Line(V(u.Position), V(u.Target.Position));
                }
            }
            // Point outlines
            foreach (ControlPoint point in battle.Points)
                Circle(V(point.Position), Battle.CaptureRadius, point.Owner >= 0 ? SideColours[point.Owner] : new Color(0.85f, 0.85f, 0.85f, 0.8f));

            // The selected unit: its path, its destination and its tactical query
            if (selected != null && selected.Alive)
            {
                Col(Color.white);
                Circle(V(selected.Position), Battle.UnitRadius + 0.1f, Color.white);
                Color path = new Color(1f, 1f, 1f, 0.6f);
                Col(path);
                Vector2 from = V(selected.Position);
                for (int i = selected.PathIndex; i < selected.Path.Count; i++)
                {
                    Line(from, V(selected.Path[i]));
                    from = V(selected.Path[i]);
                }
                Vector2 d = V(selected.Destination);
                Col(Color.white);
                Line(d + new Vector2(-0.18f, -0.18f), d + new Vector2(0.18f, 0.18f));
                Line(d + new Vector2(-0.18f, 0.18f), d + new Vector2(0.18f, -0.18f));
                if (battle.FiringPositions && battle.Queries.TryGetValue(selected.Id, out List<Candidate> candidates) && candidates.Count > 0 &&
                    selected.Objective >= 0 && NVector2.Distance(selected.Position, battle.Points[selected.Objective].Position) < 6f)
                {
                    float best = float.MinValue, worst = float.MaxValue;
                    foreach (Candidate c in candidates)
                    {
                        best = Mathf.Max(best, c.Score);
                        worst = Mathf.Min(worst, c.Score);
                    }
                    foreach (Candidate c in candidates)
                    {
                        float t = (c.Score - worst) / Mathf.Max(1e-3f, best - worst);
                        Circle(V(c.Position), 0.05f + 0.1f * t, Color.Lerp(new Color(1f, 0.35f, 0.35f, 0.5f), new Color(0.45f, 1f, 0.6f, 0.95f), t));
                    }
                }
            }

            Rect area = Area;
            Col(new Color(1f, 1f, 1f, 0.15f));
            Line(area.min, new Vector2(area.xMax, area.yMin)); Line(new Vector2(area.xMax, area.yMin), area.max);
            Line(area.max, new Vector2(area.xMin, area.yMax)); Line(new Vector2(area.xMin, area.yMax), area.min);
            GL.End();

            GL.PopMatrix();
        }

        Color LayerColour(InfluenceMap map, int index, float highest)
        {
            switch (layer)
            {
                case Layer.Influence:
                {
                    float v = map.Influence(0, index) / highest;
                    Color side = v >= 0f ? SideColours[0] : SideColours[1];
                    return Color.Lerp(Floor, side * 0.75f, Mathf.Sqrt(Mathf.Abs(v)) * 0.85f);
                }
                case Layer.Tension:
                    return Heat(map.Tension(index) / highest);
                default:
                    return Heat(map.Vulnerability(index) / highest);
            }
        }

        /// <summary> Nothing: the floor; a little: purple; a lot: warm yellow </summary>
        static Color Heat(float t)
        {
            t = Mathf.Sqrt(Mathf.Clamp01(t));
            Color middle = new Color(0.4f, 0.2f, 0.45f), hot = new Color(0.95f, 0.75f, 0.3f);
            return t < 0.5f ? Color.Lerp(Floor, middle, t * 2f) : Color.Lerp(middle, hot, (t - 0.5f) * 2f);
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
            const int segments = 28;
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

        // ---------------------------------------------------------------- AI debug label: the selected unit

        public Vector3 LabelPosition => selected != null ? (Vector3)(V(selected.Position) + Vector2.up * 0.6f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (selected == null || !selected.Alive) return null;
                string to = selected.Objective >= 0 ? " → " + battle.Points[selected.Objective].Name : "";
                return $"{ModeNames[(int)selected.Mode]}{to} · health {selected.Health:P0}";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (battle == null) return;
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

            GUILayout.Label("Influence Maps", titleStyle);
            GUILayout.Label("Every unit spreads its strength over the ground it can walk to. The two sides' maps say who controls each cell, " +
                            "where the fighting is and where the front runs, and both sides decide with them.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("MAP", headerStyle);
            layer = (Layer)GUILayout.SelectionGrid((int)layer, LayerNames, 2, buttonStyle);
            GUILayout.Label(layer switch
            {
                Layer.Influence => "Blue minus red: the colour of whoever is stronger there.",
                Layer.Tension => "Blue plus red: how much strength is around, from both sides.",
                Layer.Vulnerability => "Tension minus |influence|: high only where both sides are strong. The contested ground.",
                _ => "The bare battlefield.",
            }, smallStyle);
            GUILayout.BeginHorizontal();
            showFront = GUILayout.Toggle(showFront, " Front line");
            showShots = GUILayout.Toggle(showShots, " Shots");
            GUILayout.EndHorizontal();
            battle.Map.Reach = Mathf.Round(Slider($"Reach: {battle.Map.Reach:F1} m of walking", battle.Map.Reach, 2f, 12f) * 2f) / 2f;
            battle.Map.Momentum = Slider($"Momentum: {battle.Map.Momentum:F2}  (how slowly the map follows the units)", battle.Map.Momentum, 0f, 0.95f);

            GUILayout.Space(6 * scale);
            GUILayout.Label("WHAT THE SIDES USE IT FOR", headerStyle);
            battle.CommanderReadsMaps = GUILayout.Toggle(battle.CommanderReadsMaps, " The commander reads them");
            GUILayout.Label("It sends units back to a point the enemy closes in on, and leaves enemy strongholds alone.", smallStyle);
            battle.SafePaths = GUILayout.Toggle(battle.SafePaths, " Paths that avoid enemy ground");
            if (battle.SafePaths) battle.RiskAversion = Slider($"Risk aversion: {battle.RiskAversion:F1}", battle.RiskAversion, 0f, 10f);
            battle.FiringPositions = GUILayout.Toggle(battle.FiringPositions, " Firing positions from a tactical query");
            battle.Retreat = GUILayout.Toggle(battle.Retreat, " Wounded and outnumbered: fall back");

            GUILayout.Space(6 * scale);
            GUILayout.Label("SELECTED UNIT", headerStyle);
            if (selected != null)
            {
                string side = selected.Side == 0 ? "Blue" : "Red";
                string to = selected.Objective >= 0 ? battle.Points[selected.Objective].Name : "nowhere";
                GUILayout.Label(selected.Alive
                    ? $"{side} unit: {ModeNames[(int)selected.Mode]}, sent to {to}, health {selected.Health:P0}"
                    : $"{side} unit: dead, back in {selected.RespawnTimer:F1} s", labelStyle);
                GUILayout.Label("Its path is the white line. Near its point, the dots are the cells its tactical query weighed " +
                                "(cover, own ground, distance, allies already there): green the best, red the worst.", smallStyle);
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("BATTLE", headerStyle);
            int held0 = 0, held1 = 0;
            foreach (ControlPoint p in battle.Points)
            {
                if (p.Owner == 0) held0++;
                else if (p.Owner == 1) held1++;
            }
            GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(SideColours[0])}>Blue</color>: {battle.Score[0]:F0} points, holds {held0}, {battle.Kills[0]} kills", labelStyle);
            GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(SideColours[1])}>Red</color>: {battle.Score[1]:F0} points, holds {held1}, {battle.Kills[1]} kills", labelStyle);
            int newCount = Mathf.RoundToInt(Slider($"Units per side: {unitsPerSide}", unitsPerSide, 2f, 20f));
            if (newCount != unitsPerSide)
            {
                unitsPerSide = newCount;
                battle.SetUnitCount(unitsPerSide);
                if (!battle.Units.Contains(selected)) selected = battle.Units[0];
            }
            timeScale = Slider($"Simulation speed: ×{timeScale:F2}", timeScale, 0.25f, 3f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();
            GUILayout.Label("Left click: select a unit  ·  Right drag: build or knock down walls", smallStyle);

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
