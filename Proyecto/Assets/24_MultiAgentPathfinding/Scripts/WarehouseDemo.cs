// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using AICookbook.Shared;

namespace AICookbook.MultiAgentPathfinding
{
    /// <summary>
    ///     A warehouse with corridors one robot wide. Finding the way is easy; the hard part is that everybody else is moving
    ///     too. Three ways to do it, from each one for itself to robots that push each other out of the way.
    /// </summary>
    public class WarehouseDemo : MonoBehaviour, IAIDebugLabel
    {
        const int Columns = 37, Rows = 24, MostRobots = 220, HistoryBeats = 40;
        static readonly string[] PlannerNames = { "Each its own", "Reservations", "Pushing" };
        static readonly string[] PlannerTexts =
        {
            "A robot takes its shortest way, waits if the next cell is taken and now and then steps aside at random.",
            "Cooperative A*: one after another, robots plan 16 beats ahead and book each cell for the beat they will be in it.",
            "PIBT: one beat at a time. Whoever has waited longest goes first, and those in its way have to move out, even if they push others.",
        };
        static readonly Color ToShelf = new Color(0.33f, 0.72f, 0.82f), ToStation = new Color(0.98f, 0.68f, 0.25f), Stuck = new Color(0.95f, 0.3f, 0.3f);

        Warehouse warehouse;
        int kind = 2, robots = 100, seed = 1, selected;
        float beatsPerSecond = 5f, clock;
        bool paused, showRoutes, showWaits = true;
        readonly List<float> history = new List<float>();
        readonly float[] lastRate = new float[3];
        readonly int[] lastRobots = new int[3];
        int deliveredBefore;
        float planTime;
        readonly List<int> route = new List<int>();

        Camera cam;
        Material lit, overlay;
        readonly Dictionary<Color, Material> tinted = new Dictionary<Color, Material>();
        Mesh robotMesh, boxMesh;
        readonly float[] headings = new float[MostRobots + 1];
        float previousShadowDistance, yaw = 0f, pitch = 62f, zoom = 1f;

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
                cam.orthographic = false; cam.fieldOfView = 30f;
                cam.nearClipPlane = 1f; cam.farClipPlane = 300f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(20, 23, 32, 255);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.55f);
            previousShadowDistance = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = 140f;
            var sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.87f); sun.intensity = 1f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.55f;

            lit = new Material(Resources.Load<Shader>("AICookbook-VertexLit")) { hideFlags = HideFlags.HideAndDontSave };
            overlay = new Material(Resources.Load<Shader>("AICookbook-GLColoredDepth")) { hideFlags = HideFlags.HideAndDontSave };
            Restart();
            BuildScenery();
            BuildRobot();
        }

        void OnDestroy()
        {
            QualitySettings.shadowDistance = previousShadowDistance;
            if (lit != null) Destroy(lit);
            if (overlay != null) Destroy(overlay);
            foreach (var m in tinted.Values) Destroy(m);
        }

        void Restart()
        {
            warehouse = new Warehouse(Columns, Rows, robots, seed) { Planner = Make(kind) };
            clock = 0f; planTime = 0f;
            ForgetHistory();
        }

        static Planner Make(int kind) => kind == 0 ? new Selfish() : kind == 1 ? (Planner)new Reservations() : new Pushing();

        void ForgetHistory() { history.Clear(); deliveredBefore = warehouse.Delivered; }

        // ---------------------------------------------------------------- simulation

        void Update()
        {
            HandleInput();
            while (warehouse.Robots.Count < robots) if (!warehouse.Add()) { robots = warehouse.Robots.Count; break; }
            while (warehouse.Robots.Count > robots) warehouse.RemoveLast();
            selected = Mathf.Min(selected, warehouse.Robots.Count - 1);
            if (paused) return;
            clock += Mathf.Min(Time.deltaTime, 0.05f) * beatsPerSecond;
            while (clock >= 1f) { clock -= 1f; Beat(); }
        }

        void Beat()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            warehouse.Step();
            planTime = Mathf.Lerp(planTime, (float)watch.Elapsed.TotalMilliseconds, planTime == 0f ? 1f : 0.05f);
            if (warehouse.Beat % HistoryBeats != 0) return;
            history.Add((warehouse.Delivered - deliveredBefore) * 100f / HistoryBeats);
            deliveredBefore = warehouse.Delivered;
            if (history.Count > 200) history.RemoveAt(0);
            // The first stretch is a warm-up: nobody has had time to arrive
            if (history.Count >= 5) { lastRate[kind] = Rate; lastRobots[kind] = robots; }
        }

        /// <summary> Boxes delivered every 100 beats, over the last stretches </summary>
        float Rate
        {
            get
            {
                float sum = 0f;
                int from = Mathf.Max(0, history.Count - 10);
                for (int i = from; i < history.Count; i++) sum += history[i];
                return history.Count == 0 ? 0f : sum / (history.Count - from);
            }
        }

        void Choose(int planner)
        {
            if (planner == kind) return;
            // Same robots in the same places, so the jam left by one planner is for the next to solve
            kind = planner;
            warehouse.Planner = Make(kind);
            planTime = 0f;
            ForgetHistory();
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1)) Choose(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Choose(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Choose(2);
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.R)) { seed++; Restart(); }
            if (Input.GetKeyDown(KeyCode.V)) showWaits = !showWaits;
            if (Input.GetKeyDown(KeyCode.L)) showRoutes = !showRoutes;
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (cam == null || panelRect.Contains(mouse) || mouse.x < HelpSpace.Right) return;
            zoom = Mathf.Clamp(zoom * (1f - Input.mouseScrollDelta.y * 0.08f), 0.35f, 1.2f);
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, 25f, 89f);
            }
            if (!Input.GetMouseButtonDown(0)) return;
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (ray.direction.y >= 0f) return;
            Vector3 hit = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
            float nearest = 1.2f;
            foreach (var r in warehouse.Robots)
            {
                float d = Vector3.Distance(Where(r), hit);
                if (d < nearest) { nearest = d; selected = r.Id; }
            }
#endif
        }

        // ---------------------------------------------------------------- looks

        static Vector3 Point(int cell) => new Vector3(cell % Columns - (Columns - 1) * 0.5f, 0f, cell / Columns - (Rows - 1) * 0.5f);

        Vector3 Where(Robot r) => Vector3.Lerp(Point(r.Before), Point(r.Cell), Mathf.SmoothStep(0f, 1f, clock) * 0.35f + clock * 0.65f);

        void BuildScenery()
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(0f, -0.5f, 0f), new Vector3(Columns + 3f, 0.48f, Rows + 3f), 0f, new Color(0.17f, 0.19f, 0.25f));
            for (int i = 0; i < warehouse.Blocked.Length; i++)
            {
                if (warehouse.Blocked[i]) continue;
                int x = i % Columns, y = i / Columns;
                b.Box(Point(i) + Vector3.down * 0.02f, new Vector3(0.96f, 0.02f, 0.96f), 0f, (x + y) % 2 == 0 ? new Color(0.36f, 0.385f, 0.45f) : new Color(0.335f, 0.36f, 0.425f));
            }
            var random = new System.Random(5);
            Color[] goods = { new Color(0.79f, 0.6f, 0.4f), new Color(0.72f, 0.52f, 0.34f), new Color(0.85f, 0.7f, 0.5f), new Color(0.45f, 0.6f, 0.68f), new Color(0.6f, 0.68f, 0.45f), new Color(0.8f, 0.47f, 0.38f) };
            for (int i = 0; i < warehouse.Blocked.Length; i++)
            {
                if (!warehouse.Blocked[i]) continue;
                Vector3 at = Point(i);
                var frame = new Color(0.24f, 0.34f, 0.52f);
                foreach (float level in new[] { 0.05f, 0.5f })
                {
                    b.Box(at + Vector3.up * level, new Vector3(1f, 0.05f, 0.92f), 0f, frame);
                    for (int k = 0; k < 4; k++)
                    {
                        if (random.NextDouble() < 0.14) continue;
                        var size = new Vector3(0.3f + (float)random.NextDouble() * 0.12f, 0.2f + (float)random.NextDouble() * 0.16f, 0.32f);
                        b.Box(at + new Vector3(k % 2 * 0.46f - 0.23f, level + 0.05f, k / 2 * 0.42f - 0.21f), size, (float)random.NextDouble() * 12f - 6f, goods[random.Next(goods.Length)]);
                    }
                }
                for (int k = 0; k < 4; k++) b.Box(at + new Vector3(k % 2 * 0.94f - 0.47f, 0f, k / 2 * 0.86f - 0.43f), new Vector3(0.05f, 0.75f, 0.05f), 0f, frame * 0.8f);
            }
            foreach (int station in warehouse.Stations)
            {
                Vector3 at = Point(station);
                float side = at.x < 0f ? -1f : 1f;
                b.Box(at, new Vector3(0.9f, 0.015f, 0.9f), 0f, new Color(0.35f, 0.75f, 0.52f));
                b.Box(at + new Vector3(side * 1.05f, 0f, 0f), new Vector3(1f, 0.4f, 0.8f), 0f, new Color(0.3f, 0.5f, 0.42f));
                b.Box(at + new Vector3(side * 1.05f, 0.4f, 0f), new Vector3(1f, 0.04f, 0.6f), 0f, new Color(0.13f, 0.14f, 0.17f));
                b.Box(at + new Vector3(side * 1.2f, 0.44f, 0f), new Vector3(0.36f, 0.28f, 0.36f), 8f, goods[station % 3]);
            }
            var go = new GameObject("Warehouse");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Warehouse");
            go.AddComponent<MeshRenderer>().sharedMaterial = lit;
        }

        void BuildRobot()
        {
            // White, so that the material gives the colour. It looks towards +z
            var b = new MeshBuilder();
            b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.68f, 0.16f, 0.74f), 0f, Color.white, 0.04f);
            b.Prism(new Vector3(0f, 0.21f, 0f), 0.24f, 0.22f, 0.05f, 12, 0f, new Color(0.75f, 0.75f, 0.75f));
            b.Box(new Vector3(0f, 0.09f, 0.34f), new Vector3(0.4f, 0.07f, 0.08f), 0f, new Color(0.18f, 0.18f, 0.2f));
            for (int s = -1; s <= 1; s += 2) b.Box(new Vector3(s * 0.33f, 0f, 0f), new Vector3(0.08f, 0.15f, 0.36f), 0f, new Color(0.15f, 0.15f, 0.17f));
            robotMesh = b.ToMesh("Robot");
            b = new MeshBuilder();
            b.Box(new Vector3(0f, 0.27f, 0f), new Vector3(0.48f, 0.34f, 0.48f), 0f, new Color(0.8f, 0.6f, 0.39f));
            b.Box(new Vector3(0f, 0.612f, 0f), new Vector3(0.09f, 0.006f, 0.485f), 0f, new Color(0.92f, 0.83f, 0.66f));
            boxMesh = b.ToMesh("Box");
        }

        Material Tint(Color color)
        {
            if (tinted.TryGetValue(color, out var m)) return m;
            m = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_Color", color);
            return tinted[color] = m;
        }

        void LateUpdate()
        {
            if (cam == null || warehouse == null || robotMesh == null) return;
            foreach (var r in warehouse.Robots)
            {
                Vector3 step = Point(r.Cell) - Point(r.Before);
                if (step.sqrMagnitude > 0.1f)
                    headings[r.Id] = Mathf.MoveTowardsAngle(headings[r.Id], Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg, Time.deltaTime * 140f * beatsPerSecond);
                Color colour = r.Still >= 6 ? Stuck : r.Loaded ? ToStation : ToShelf;
                var at = Matrix4x4.TRS(Where(r), Quaternion.Euler(0f, headings[r.Id], 0f), Vector3.one);
                Graphics.DrawMesh(robotMesh, at, Tint(colour), 0);
                // The box goes up while loading and down while leaving it
                bool arriving = r.Busy > 0;
                float full = r.Loaded ? (arriving ? Mathf.Clamp01((r.Busy - clock) * 0.5f) : 1f) : (arriving ? Mathf.Clamp01(1f - (r.Busy - clock) * 0.5f) : 0f);
                if (full > 0.02f) Graphics.DrawMesh(boxMesh, at * Matrix4x4.Scale(Vector3.one * full), lit, 0);
            }

            float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f);
            float left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 620f * scale ? HelpSpace.Right : 0f;
            float free = (Screen.width - panel - left) / Screen.height; // width over height of what is free
            float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Max((Columns + 5f) * 0.5f / (half * free), (Rows + 5f) * 0.5f / half * 0.95f) * zoom + 4f;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = zoom < 0.7f && selected >= 0 ? Vector3.Lerp(Where(warehouse.Robots[selected]), Vector3.zero, (zoom - 0.35f) / 0.35f) : Vector3.zero;
            cam.transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
            cam.ResetProjectionMatrix();
            Matrix4x4 projection = cam.projectionMatrix;
            projection.m02 = (panel - left) / Mathf.Max(1f, Screen.width);
            cam.projectionMatrix = projection;
        }

        void OnRenderObject()
        {
            if (warehouse == null || overlay == null || Camera.current != cam) return;
            overlay.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);
            if (showWaits)
                for (int i = 0; i < warehouse.Waits.Length; i++)
                {
                    float w = warehouse.Waits[i] / 20f;
                    if (w > 0.03f) Square(Point(i), 0.48f, 0.012f, Color.Lerp(new Color(0.95f, 0.75f, 0.2f, 0f), new Color(1f, 0.2f, 0.2f, 0.75f), Mathf.Sqrt(Mathf.Clamp01(w))));
                }
            foreach (var r in warehouse.Robots)
                if (showRoutes && r.Id != selected) DrawRoute(r, 0.035f, 0.35f);
            if (selected >= 0)
            {
                var r = warehouse.Robots[selected];
                DrawRoute(r, 0.09f, 0.95f);
                Ring(Where(r), 0.62f, 0.07f, Color.white);
                Ring(Point(r.Goal), 0.42f, 0.09f, r.Loaded ? ToStation : ToShelf);
            }
            if (AIDebugView.Enabled && warehouse.Planner is Pushing pushing)
                foreach (var r in warehouse.Robots)
                    if (r.Id < pushing.PushedBy.Length && pushing.PushedBy[r.Id] >= 0 && pushing.PushedBy[r.Id] < warehouse.Robots.Count)
                        Strip(Where(warehouse.Robots[pushing.PushedBy[r.Id]]), Where(r), 0.08f, 0.45f, new Color(1f, 0.4f, 0.9f, 0.9f));
            GL.End();
            GL.PopMatrix();
        }

        void DrawRoute(Robot r, float half, float alpha)
        {
            warehouse.Planner.Route(warehouse, r, route);
            Color c = r.Loaded ? ToStation : ToShelf;
            c.a = alpha;
            Vector3 from = Where(r);
            foreach (int cell in route) { Strip(from, Point(cell), half, 0.03f, c); from = Point(cell); }
        }

        static void Strip(Vector3 a, Vector3 b, float half, float height, Color c)
        {
            Vector3 along = (b - a).normalized * half, side = new Vector3(along.z, 0f, -along.x), up = Vector3.up * height;
            if (along.sqrMagnitude < 1e-6f) return;
            GL.Color(c);
            GL.Vertex(a - side - along + up); GL.Vertex(a + side - along + up); GL.Vertex(b + side + along + up); GL.Vertex(b - side + along + up);
        }

        static void Square(Vector3 at, float half, float height, Color c)
        {
            GL.Color(c);
            GL.Vertex3(at.x - half, height, at.z - half); GL.Vertex3(at.x - half, height, at.z + half);
            GL.Vertex3(at.x + half, height, at.z + half); GL.Vertex3(at.x + half, height, at.z - half);
        }

        static void Ring(Vector3 at, float radius, float width, Color c)
        {
            GL.Color(c);
            const int sides = 28;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides, y = 0.04f;
                Vector3 da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)), up = new Vector3(at.x, y, at.z);
                GL.Vertex(up + da * (radius - width)); GL.Vertex(up + da * radius); GL.Vertex(up + db * radius); GL.Vertex(up + db * (radius - width));
            }
        }

        public Vector3 LabelPosition => warehouse == null || selected < 0 ? Vector3.zero : Where(warehouse.Robots[selected]) + Vector3.up * 1.6f;

        public string DebugLabel
        {
            get
            {
                if (warehouse == null || selected < 0) return null;
                var r = warehouse.Robots[selected];
                return $"{(r.Loaded ? "Taking a box" : "Going for a box")}: {warehouse.Distances(r.Goal)[r.Cell]} cells away, {r.Since} beats so far, {r.Delivered} delivered";
            }
        }

        // ---------------------------------------------------------------- control panel

        void OnGUI()
        {
            if (warehouse == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);
            float margin = 12f * scale, top = margin + 40f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Multi-agent pathfinding", titleStyle);
            GUILayout.Label("Corridors are one robot wide. Two robots can never share a cell or swap places.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label("HOW THEY AGREE (1, 2, 3)", headerStyle);
            Choose(GUILayout.SelectionGrid(kind, PlannerNames, 3, buttonStyle));
            GUILayout.Label(PlannerTexts[kind], smallStyle);
            GUILayout.Label($"Robots  {robots}", labelStyle);
            int wanted = Mathf.RoundToInt(GUILayout.HorizontalSlider(robots, 5, MostRobots));
            if (wanted != robots) { robots = wanted; ForgetHistory(); }

            GUILayout.Space(4 * scale);
            GUILayout.Label("RESULTS", headerStyle);
            int stuck = 0;
            foreach (var r in warehouse.Robots) if (r.Still >= 6) stuck++;
            GUILayout.Label(history.Count == 0 ? "Boxes every 100 beats: measuring" : $"Boxes every 100 beats: {Rate:F0}", labelStyle);
            GUILayout.Label($"{warehouse.Delivered:N0} delivered  ·  {stuck} stuck  ·  {planTime:F2} ms per beat", smallStyle);
            DrawHistory(scale);
            for (int i = 0; i < 3; i++)
                if (lastRobots[i] > 0) GUILayout.Label($"{PlannerNames[i]}, {lastRobots[i]} robots: {lastRate[i]:F0}", smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("VIEW", headerStyle);
            showWaits = GUILayout.Toggle(showWaits, " Where they wait (V)");
            showRoutes = GUILayout.Toggle(showRoutes, " Every route (L)");
            GUILayout.Label($"Speed  {beatsPerSecond:F0} beats per second", labelStyle);
            beatsPerSecond = GUILayout.HorizontalSlider(beatsPerSecond, 1f, 60f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused;
            if (GUILayout.Button("Restart (R)", buttonStyle)) { seed++; Restart(); }
            GUILayout.EndHorizontal();
            GUILayout.Space(4 * scale);
            Key(ToShelf, "Going to a shelf", scale); Key(ToStation, "Taking a box to a station", scale); Key(Stuck, "Without moving for six beats", scale);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Key(Color color, string text, float scale)
        {
            GUILayout.BeginHorizontal();
            Rect rect = GUILayoutUtility.GetRect(14f * scale, 14f * scale, GUILayout.ExpandWidth(false));
            if (Event.current.type == EventType.Repaint) Fill(new Rect(rect.x, rect.y + 4f * scale, 12f * scale, 12f * scale), color);
            GUILayout.Label(text, smallStyle);
            GUILayout.EndHorizontal();
        }

        void DrawHistory(float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 80f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            float most = 40f;
            foreach (float h in history) most = Mathf.Max(most, h);
            int bars = Mathf.Max(60, history.Count);
            float w = rect.width / bars;
            for (int i = 0; i < history.Count; i++)
            {
                float h = rect.height * history[i] / most;
                Fill(new Rect(rect.x + i * w, rect.yMax - h, Mathf.Max(1f, w - 1f), h), CookbookSkin.Accent);
            }
            GUI.Label(new Rect(rect.x + 4 * scale, rect.y, rect.width, 22 * scale), $"{most:F0}", smallStyle);
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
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
