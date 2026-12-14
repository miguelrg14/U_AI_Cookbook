// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.NavMesh
{
    /// <summary>
    ///     Visual demo of a navigation mesh built from scratch. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the obstacles, grown by the agent's radius, and the free space split into triangles or convex polygons</item>
    ///         <item>the path: the polygons it crosses, the edges between them, the path through their middles and the
    ///         same path pulled tight by the funnel algorithm, next to the shortest path of all</item>
    ///         <item>an agent walking it; obstacles can be dragged and turned, and the mesh is rebuilt at once</item>
    ///     </list>
    /// </summary>
    public class NavMeshDemo : MonoBehaviour, IAIDebugLabel
    {
        enum View { Polygons, Triangles }

        static readonly Color FloorColour = new Color32(40, 44, 58, 255), ObstacleColour = new Color32(92, 96, 112, 255);
        static readonly Color GrownColour = new Color32(150, 110, 90, 255), MeshColour = new Color32(120, 140, 175, 255);
        static readonly Color CorridorColour = new Color32(70, 120, 150, 255), PortalColour = new Color32(120, 200, 230, 255);
        static readonly Color MidpointColour = new Color32(230, 150, 80, 255), FunnelColour = new Color32(110, 205, 165, 255);
        static readonly Color ShortestColour = new Color32(240, 220, 120, 255), AgentColour = new Color32(250, 250, 250, 255);
        static readonly string[] ViewNames = { "Convex polygons", "Triangles" };

        Layout layout;
        NavigationMesh mesh;
        MeshPath path;
        List<NVector2> shortest = new List<NVector2>();
        View view = View.Polygons;
        bool showCorridor = true, showMidpoints = true, showShortest = true;

        NVector2 agent, goal;
        int nextPoint;
        float agentSpeed = 5f;
        bool running = true;

        int dragging = -1;
        Vector2 dragOffset;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static NVector2 N(Vector2 v) => new NVector2(v.x, v.y);
        static readonly Rect Area = new Rect(Layout.MinX, Layout.MinY, Layout.MaxX - Layout.MinX, Layout.MaxY - Layout.MinY);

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
            float radius = layout?.Radius ?? 0.4f;
            layout = Layout.Default();
            layout.Radius = radius;
            agent = new NVector2(-14f, -7f);
            goal = new NVector2(14.5f, 7f);
            Rebuild();
        }

        void Rebuild()
        {
            mesh = layout.Build();
            Repath();
        }

        void Repath()
        {
            path = mesh.FindPath(agent, goal);
            shortest = path.Found ? mesh.ShortestPath(agent, goal) : new List<NVector2>();
            nextPoint = 1;
        }

        // ---------------------------------------------------------------- input and the agent

        void Update()
        {
            HandleMouse();
            if (!running || path == null || !path.Found || nextPoint >= path.Points.Count) return;
            float step = agentSpeed * Time.deltaTime;
            while (step > 0f && nextPoint < path.Points.Count)
            {
                NVector2 target = path.Points[nextPoint];
                float distance = NVector2.Distance(agent, target);
                if (distance > step)
                {
                    agent += (target - agent) / distance * step;
                    break;
                }
                agent = target;
                step -= distance;
                nextPoint++;
            }
        }

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (cam == null) return;
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool overPanel = panelRect.Contains(guiMouse);
            Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);

            if (Input.GetMouseButtonDown(0) && !overPanel)
            {
                int hit = ObstacleAt(point);
                if (hit >= 0)
                {
                    dragging = hit;
                    dragOffset = V(layout.Obstacles[hit].Centre) - point;
                }
                else if (mesh.Locate(N(point)) >= 0)
                {
                    // A new goal: the agent replans from where it is
                    goal = N(point);
                    Repath();
                }
            }
            if (Input.GetMouseButton(0) && dragging >= 0) TryMove(dragging, N(point + dragOffset), layout.Obstacles[dragging].Angle);
            if (!Input.GetMouseButton(0)) dragging = -1;

            // Right click on an obstacle: turn it
            if (Input.GetMouseButtonDown(1) && !overPanel)
            {
                int hit = ObstacleAt(point);
                if (hit >= 0) TryMove(hit, layout.Obstacles[hit].Centre, layout.Obstacles[hit].Angle + Mathf.PI / 12f);
            }
#endif
        }

        int ObstacleAt(Vector2 point)
        {
            for (int i = 0; i < layout.Obstacles.Count; i++)
                if (Geometry.InConvex(layout.Obstacles[i].World(), N(point), 0.05f)) return i;
            return -1;
        }

        /// <summary> Moves or turns an obstacle if it fits there and doesn't land on the agent or its goal </summary>
        void TryMove(int index, NVector2 centre, float angle)
        {
            Obstacle o = layout.Obstacles[index];
            if (centre == o.Centre && Mathf.Approximately(angle, o.Angle)) return;
            if (!layout.Fits(index, centre, angle, layout.Radius)) return;
            List<NVector2> grown = Geometry.Inflate(o.WorldAt(centre, angle), layout.Radius);
            if (Geometry.InConvex(grown, agent, 0.05f) || Geometry.InConvex(grown, goal, 0.05f)) return;
            o.Centre = centre;
            o.Angle = angle;
            Rebuild();
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1.5f;

            float byHeight = (Area.height + margin) * 0.5f;
            float byWidth = (Area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(Area.center.x - (areaCentre - 0.5f) * visibleWidth, Area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 430f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (mesh == null || Camera.current != cam || !EnsureMaterial()) return;
            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.TRIANGLES);
            // Floor, then the polygons the path crosses, then the obstacles
            Quad(Area.min, Area.max, Color.Lerp(Color.black, ObstacleColour, 0.55f));
            Polygon(mesh.Boundary, FloorColour);
            foreach (List<NVector2> grown in mesh.Inflated) Polygon(grown, Color.Lerp(FloorColour, GrownColour, 0.35f));
            if (showCorridor && path != null && path.Found)
                foreach (int p in path.Polygons) Polygon(mesh.PolygonPoints(p), Color.Lerp(FloorColour, CorridorColour, 0.55f));
            foreach (Obstacle o in layout.Obstacles) Polygon(o.World(), ObstacleColour);
            GL.End();

            GL.Begin(GL.LINES);
            // The mesh
            Col(new Color(MeshColour.r, MeshColour.g, MeshColour.b, 0.45f));
            if (view == View.Triangles)
                foreach (int[] t in mesh.Triangles)
                    for (int k = 0; k < 3; k++) Line(V(mesh.Vertices[t[k]]), V(mesh.Vertices[t[(k + 1) % 3]]));
            else
                for (int p = 0; p < mesh.Polygons.Count; p++) Outline(mesh.PolygonPoints(p));
            // The grown obstacles: where the agent's centre may not go
            Col(GrownColour);
            foreach (List<NVector2> grown in mesh.Inflated) Outline(grown);

            if (path != null && path.Found)
            {
                if (showCorridor)
                {
                    Col(PortalColour);
                    for (int i = 1; i + 1 < path.Portals.Count; i++) Line(V(path.Portals[i].Left), V(path.Portals[i].Right));
                }
                if (showMidpoints) Polyline(path.Midpoints, MidpointColour);
                if (showShortest) Polyline(shortest, ShortestColour, 0.06f);
                Polyline(path.Points, FunnelColour);
                Polyline(path.Points, FunnelColour, 0.04f);
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            Disc(V(goal), 0.3f, FunnelColour, 16);
            Disc(V(agent), layout.Radius, AgentColour, 24);
            if (path != null && path.Found)
                for (int i = 1; i + 1 < path.Points.Count; i++) Disc(V(path.Points[i]), 0.12f, FunnelColour, 10);
            GL.End();
            GL.PopMatrix();
        }

        static void Col(Color colour) => GL.Color(QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour);

        static void Quad(Vector2 min, Vector2 max, Color colour)
        {
            Col(colour);
            Vector2 a = min, b = new Vector2(max.x, min.y), c = max, d = new Vector2(min.x, max.y);
            GL.Vertex(a); GL.Vertex(b); GL.Vertex(c);
            GL.Vertex(a); GL.Vertex(c); GL.Vertex(d);
        }

        /// <summary> A convex polygon as a fan of triangles </summary>
        static void Polygon(List<NVector2> points, Color colour)
        {
            Col(colour);
            for (int i = 1; i + 1 < points.Count; i++)
            {
                GL.Vertex(V(points[0]));
                GL.Vertex(V(points[i]));
                GL.Vertex(V(points[i + 1]));
            }
        }

        static void Outline(List<NVector2> points)
        {
            for (int i = 0; i < points.Count; i++) Line(V(points[i]), V(points[(i + 1) % points.Count]));
        }

        static void Polyline(List<NVector2> points, Color colour, float offset = 0f)
        {
            Col(colour);
            for (int i = 1; i < points.Count; i++)
                Line(V(points[i - 1]) + Vector2.one * offset, V(points[i]) + Vector2.one * offset);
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

        // ---------------------------------------------------------------- AI debug label: the agent

        public Vector3 LabelPosition => (Vector3)(V(agent) + new Vector2(0f, layout != null ? layout.Radius + 0.6f : 1f));

        public string DebugLabel => path == null ? null : !path.Found ? "no path" :
            $"polygon {mesh.Locate(agent)} · corner {Mathf.Min(nextPoint, path.Points.Count - 1)} of {path.Points.Count - 1}";

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            if (mesh == null) return;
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

            GUILayout.Label("Agent · Navigation Mesh", titleStyle);
            GUILayout.Label("The free space as convex polygons: inside one, any two points see each other, so a path only " +
                            "has to say which polygons to cross. Then the line through them is pulled tight.", smallStyle);
            GUILayout.Space(6 * scale);

            GUILayout.Label("THE MESH", headerStyle);
            view = (View)GUILayout.Toolbar((int)view, ViewNames, buttonStyle);
            GUILayout.Label($"{mesh.Vertices.Count} corners  ·  {mesh.Triangles.Count} triangles  ·  {mesh.Polygons.Count} convex polygons  ·  " +
                            $"{mesh.Flips} edges flipped  ·  built in {mesh.BuildMilliseconds:F1} ms", labelStyle);
            bool delaunay = GUILayout.Toggle(layout.Delaunay, " Delaunay flips (no needless slivers)");
            if (delaunay != layout.Delaunay)
            {
                layout.Delaunay = delaunay;
                Rebuild();
            }
            float radius = Slider($"Agent radius: {layout.Radius:F2}  (the obstacles grow by it)", layout.Radius, 0.1f, 1f);
            if (!Mathf.Approximately(radius, layout.Radius) && layout.AllFit(radius) && FreeAt(radius))
            {
                layout.Radius = radius;
                Rebuild();
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("THE PATH", headerStyle);
            if (path == null || !path.Found) GUILayout.Label("No path to there.", labelStyle);
            else
            {
                float best = Geometry.PathLength(shortest);
                GUILayout.Label($"Crosses {path.Polygons.Count} polygons; A* looked at {path.Expanded}", labelStyle);
                GUILayout.Label($"<color=#e69650>Through the middle of each edge</color>: {path.MidpointLength:F1} m", labelStyle);
                GUILayout.Label($"<color=#6ecda5>Pulled tight (funnel)</color>: {path.Length:F1} m", labelStyle);
                GUILayout.Label($"<color=#f0dc78>Shortest of all</color>: {best:F1} m  " +
                                (path.Length <= best * 1.001f ? "(the same)" : $"(the mesh path is {100f * (path.Length / best - 1f):F1}% longer)"), labelStyle);
            }
            showCorridor = GUILayout.Toggle(showCorridor, " Polygons crossed and the edges between them");
            showMidpoints = GUILayout.Toggle(showMidpoints, " Path through the middles");
            showShortest = GUILayout.Toggle(showShortest, " Shortest path (visibility graph)");
            agentSpeed = Slider($"Agent speed: {agentSpeed:F1} m/s", agentSpeed, 1f, 12f);

            GUILayout.Space(6 * scale);
            GUILayout.Label("Left click: a new goal  ·  drag an obstacle to move it  ·  right click it to turn it. " +
                            "The mesh is rebuilt and the path found again at once.", smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary> Would the agent and its goal still be outside every obstacle with this radius? </summary>
        bool FreeAt(float radius)
        {
            foreach (Obstacle o in layout.Obstacles)
            {
                List<NVector2> grown = Geometry.Inflate(o.World(), radius);
                if (Geometry.InConvex(grown, agent, 0.05f) || Geometry.InConvex(grown, goal, 0.05f)) return false;
            }
            float r = radius + 0.05f;
            return agent.X > Layout.MinX + r && agent.X < Layout.MaxX - r && agent.Y > Layout.MinY + r && agent.Y < Layout.MaxY - r &&
                   goal.X > Layout.MinX + r && goal.X < Layout.MaxX - r && goal.Y > Layout.MinY + r && goal.Y < Layout.MaxY - r;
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
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(13, scale), fontStyle = FontStyle.Bold, wordWrap = false };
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
