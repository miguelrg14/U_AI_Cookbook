// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using AICookbook.Shared;

namespace AICookbook.PlanetRoutes
{
    /// <summary>
    ///     Shortest ways on a round world. The search goes from hexagon to hexagon, a string pulled tight makes arcs of great
    ///     circles of it, forty ships live on it, and somebody works out where a canal would save them the most sailing.
    /// </summary>
    public class PlanetDemo : MonoBehaviour, IAIDebugLabel
    {
        enum Tool { Route, Dig, Raise }
        static readonly string[] ToolNames = { "Route (1)", "Dig (2)", "Raise (3)" }, WhoNames = { "Ship", "On foot", "Both" }, GuessNames = { "None", "Straight line", "Ports" };
        static readonly Color Way = new Color(1f, 0.62f, 0.12f), Raw = new Color(1f, 1f, 1f, 0.75f), Lane = new Color(0.85f, 0.95f, 1f, 0.3f), Plan = new Color(1f, 0.25f, 0.45f);

        Planet planet; Router router; Trade trade; Skin skin; int seed = 2; Who who; Guess guess = Guess.Arc; Tool tool; bool lanes = true, looked = true, raw = true, spin = true; int start = -1, goal = -1, picked = -1; Route route = new Route(); readonly int[] counts = new int[3]; float reveal = 2f, clock, before; Canal canal; string dug; bool changed;
        Camera cam; Material solid, air, sky, ink; Mesh ball, lines, things, fleet; readonly Shape shape = new Shape(); readonly List<Vector3> trail = new List<Vector3>(); float left, right, yaw, pitch = 18f, near = 1f, yawTo, pitchTo = 18f, nearTo = 1f; Vector3 press; bool dragging, pressed; Vector2 scroll; Rect panelRect;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle; float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main; if (cam != null) { cam.orthographic = false; cam.fieldOfView = 32f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 40f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
            var shader = Resources.Load<Shader>("AICookbook-Planet"); Material Make(float kind, BlendMode src, BlendMode dst, CullMode side, float write, int queue) { var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = queue }; m.SetFloat("_Kind", kind); m.SetFloat("_Src", (float)src); m.SetFloat("_Dst", (float)dst); m.SetFloat("_Side", (float)side); m.SetFloat("_Write", write); return m; }
            solid = Make(0f, BlendMode.One, BlendMode.Zero, CullMode.Back, 1f, 2000); sky = Make(2f, BlendMode.One, BlendMode.Zero, CullMode.Off, 0f, 1000); air = Make(1f, BlendMode.One, BlendMode.One, CullMode.Front, 0f, 2900); ink = Make(3f, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, CullMode.Off, 0f, 3000);
            ball = Ball(); lines = New(); things = New(); fleet = New(); planet = new Planet(40); router = new Router(planet); World();
        }

        static Mesh New() { var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; m.MarkDynamic(); return m; }
        static Mesh Ball() { var p = new Planet(8); var s = new Shape(); foreach (var v in p.At) s.Point(Skin.View(v), Skin.View(v), Color.white); for (int i = 0; i < p.Count; i++) for (int k = 0; k < 6; k++) { int n = p.Near[i * 6 + 5] < 0 ? 5 : 6; if (k >= n) continue; int a = p.Near[i * 6 + k], b = p.Near[i * 6 + (k + 1) % n]; if (i < a && i < b) s.Tri(i, a, b); } var m = New(); s.To(m); return m; }
        void OnDestroy() { skin?.Dispose(); foreach (var o in new Object[] { solid, air, sky, ink, ball, lines, things, fleet }) if (o != null) Destroy(o); if (cam != null) cam.ResetProjectionMatrix(); }

        void World()
        {
            planet.Grow(seed); trade = new Trade(planet, router, seed); while (!trade.Measure(99)) { } trade.Plan(99); for (int i = 0; i < 400; i++) { trade.Step(0.1f); trade.Plan(1); } before = trade.Total(); canal = null; dug = null; picked = -1; skin?.Dispose(); skin = new Skin(planet); Houses();
            // To begin with, the two ports whose way is the least straight
            float most = 0f; for (int p = 0; p < trade.Ports.Count; p++) for (int q = 0; q < p; q++) { float d = trade.Far[p][trade.Ports[q]], a = Planet.Angle(planet.At[trade.Ports[p]], planet.At[trade.Ports[q]]); if (a < 0.5f || a > 1.6f || float.IsInfinity(d) || d / a < most) continue; most = d / a; start = trade.Ports[p]; goal = trade.Ports[q]; }
            who = Who.Ship; Search(); if (start >= 0) Face(Skin.View(route.Corners[route.Corners.Length / 2]) + Skin.View(planet.At[start]) + Skin.View(planet.At[goal])); yaw = yawTo; pitch = pitchTo;
        }

        void Face(Vector3 p) { p.Normalize(); yawTo = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg + 180f; yawTo = yaw + Mathf.DeltaAngle(yaw, yawTo); pitchTo = Mathf.Clamp(Mathf.Asin(p.y) * Mathf.Rad2Deg, -80f, 80f); }

        /// <summary> The nearest cell where this traveller can be </summary>
        int Fit(int cell) { if (cell < 0) return cell; var seen = new HashSet<int> { cell }; var q = new Queue<int>(); q.Enqueue(cell); while (q.Count > 0) { int c = q.Dequeue(); if (!float.IsInfinity(router.Price(who, c))) return c; for (int k = 0; k < 6; k++) { int n = planet.Near[c * 6 + k]; if (n >= 0 && seen.Add(n)) q.Enqueue(n); } } return cell; }

        void Search()
        {
            if (start < 0 || goal < 0) return; start = Fit(start); goal = Fit(goal); for (int g = 0; g < 3; g++) counts[g] = router.Find(who, start, goal, (Guess)g, false).Looked; route = router.Find(who, start, goal, guess); int count = route.Looked; if (!route.Found) { count = 0; foreach (int o in router.Order) if (o >= 0) count++; } skin.Looked(router.Order, count); reveal = 0f;
        }

        /// <summary> There is no way between these two for this traveller: the longest of some other ways </summary>
        void Elsewhere() { var r = new System.Random(seed); float most = 0f; int a = start, b = goal; for (int i = 0; i < 40; i++) { int p = Fit(r.Next(planet.Count)), q = Fit(r.Next(planet.Count)); if (p == q) continue; var w = router.Find(who, p, q, Guess.Arc, false); if (w.Length > most && w.Length < 1.8f) { most = w.Length; a = p; b = q; } } start = a; goal = b; Search(); if (route.Found) Face(Skin.View(route.Corners[route.Corners.Length / 2])); }

        // ---------------------------------------------------------------- hands

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 0; i < 3; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) tool = (Tool)i; if (Input.GetKeyDown(KeyCode.R)) { seed++; World(); } if (Input.GetKeyDown(KeyCode.C)) Wonder(); if (Input.GetKeyDown(KeyCode.V)) looked = !looked; if (Input.GetKeyDown(KeyCode.L)) lanes = !lanes; if (Input.GetKeyDown(KeyCode.Tab)) picked = Random.Range(0, trade.Ships.Count);
            Vector3 m = Input.mousePosition; bool over = m.x > left && m.x < right; if (over) nearTo = Mathf.Clamp(nearTo * (1f - Input.mouseScrollDelta.y * 0.08f), 0.45f, 1.25f); bool turns = Input.GetMouseButton(1) || tool == Tool.Route && Input.GetMouseButton(0);
            if (over && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) { press = m; pressed = true; dragging = false; }
            if (pressed && turns) { if ((m - press).magnitude > 6f) dragging = true; if (dragging) { spin = false; float k = 62f / Screen.height * nearTo; var d = m - last; yawTo += d.x * k; pitchTo = Mathf.Clamp(pitchTo - d.y * k, -80f, 80f); } }
            if (pressed && tool != Tool.Route && Input.GetMouseButton(0) && Pick(m, out int cell)) Edit(cell, tool == Tool.Dig);
            if (pressed && !dragging && (Input.GetMouseButtonUp(0) && tool == Tool.Route || Input.GetMouseButtonUp(1)) && Pick(m, out int at)) { spin = false; if (Input.GetMouseButtonUp(1)) start = at; else goal = at; Search(); }
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) { pressed = false; if (changed) { changed = false; Changed(); } } last = m;
#endif
        }
        Vector3 last;

        bool Pick(Vector3 mouse, out int cell) { var ray = cam.ScreenPointToRay(mouse); float b = Vector3.Dot(ray.origin, ray.direction), c = ray.origin.sqrMagnitude - 1.03f, d = b * b - c; cell = -1; if (d < 0f) return false; var p = ray.GetPoint(-b - Mathf.Sqrt(d)).normalized; cell = planet.Cell(new System.Numerics.Vector3(p.x, p.y, p.z), 0); return true; }

        void Edit(int cell, bool dig)
        {
            for (int k = -1; k < 6; k++) { int c = k < 0 ? cell : planet.Near[cell * 6 + k]; if (c < 0 || dig && k >= 0 || planet.Sea(c) == dig || trade.Ports.Contains(c)) continue; planet.Set(c, dig ? -0.05f : 0.05f); skin.Touch(c); changed = true; }
        }

        void Changed() { canal = null; trade.Changed(); Houses(); Search(); }

        void Wonder() { if (!trade.Measured) return; dug = null; canal = trade.Dig(); if (canal.Land.Length == 0) return; Face(Skin.View(planet.At[canal.Land[canal.Land.Length / 2]])); spin = false; }
        void DigIt() { if (canal == null) return; before = trade.Total(); int n = canal.Land.Length; foreach (int c in canal.Land) { planet.Set(c, -0.05f); skin.Touch(c); } Changed(); while (!trade.Measure(99)) { } dug = $"{n} cells dug: {Num((1f - trade.Total() / before) * 100f, "0.0")} % less sailing"; }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (planet == null || cam == null) return; float dt = Mathf.Min(Time.deltaTime, 0.05f); clock += dt; HandleInput(); trade.Measure(1); if (trade.Measured || trade.Waiting > 0) trade.Plan(trade.Waiting > 10 ? 2 : 1); trade.Step(dt); if (spin) yawTo += dt * 1.6f; reveal += dt * (reveal > 1f ? 9f : 0.7f); skin.Update();
        }

        void LateUpdate()
        {
            if (cam == null || planet == null) return; float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f); left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 480f * scale ? HelpSpace.Right : 0f; right = Screen.width - panel;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 9f); yaw = Mathf.Lerp(yaw, yawTo, k); pitch = Mathf.Lerp(pitch, pitchTo, k); near = Mathf.Lerp(near, nearTo, k); float wide = Mathf.Min(1f, (right - left) / Screen.height), far = 1.09f / Mathf.Sin(16f * Mathf.Deg2Rad) / Mathf.Max(0.3f, wide); far = 1f + (far - 1f) * near; var q = Quaternion.Euler(pitch, yaw, 0f); cam.transform.SetPositionAndRotation(q * Vector3.back * far, q);
            cam.ResetProjectionMatrix(); var m = cam.projectionMatrix; m.m02 = -((left + right) / Screen.width - 1f); cam.projectionMatrix = m; var sun = q * new Vector3(-0.62f, 0.55f, -0.75f).normalized; Shader.SetGlobalVector("_SunWay", sun); Shader.SetGlobalFloat("_Clock", clock % 1000f); Shader.SetGlobalFloat("_Reveal", looked && tool == Tool.Route ? reveal > 1f ? 9f : reveal : -1f);
            Lines(); Fleet(); var one = Matrix4x4.identity; void Draw(Mesh mesh, Matrix4x4 at, Material with) => Graphics.DrawMesh(mesh, at, with, 0, cam, 0, null, ShadowCastingMode.Off, false); Draw(ball, Matrix4x4.Scale(Vector3.one * 20f), sky); foreach (var p in skin.Patches) Draw(p, one, solid); Draw(things, one, solid); Draw(fleet, one, solid); Draw(ball, Matrix4x4.Scale(Vector3.one * 1.15f), air); Draw(lines, one, ink);
        }

        // ---------------------------------------------------------------- drawing

        /// <summary> The points of an arc, on the ground </summary>
        void Arc(System.Numerics.Vector3 a, System.Numerics.Vector3 b, float over, bool first) { int n = Mathf.Max(1, Mathf.CeilToInt(Planet.Angle(a, b) / 0.012f)), c = 0; if (first) c = planet.Cell(a, 0); else c = planet.Cell(a, start); for (int i = first ? 0 : 1; i <= n; i++) { var p = Planet.Between(a, b, i / (float)n); c = planet.Cell(p, c); trail.Add(Skin.View(p) * (Skin.Ground(planet.Height[c]) + over)); } }

        void Lines()
        {
            shape.Clear(); if (lanes) for (int i = 0; i < trade.Ships.Count; i++) { var s = trade.Ships[i]; if (s.Route == null || s.Route.Corners.Length < 2) continue; trail.Clear(); var at = s.At; for (int k = s.Leg + 1; k < s.Route.Corners.Length; k++) { Arc(at, s.Route.Corners[k], 0.003f, k == s.Leg + 1); at = s.Route.Corners[k]; } shape.Band(trail, i == picked ? 0.005f : 0.0022f, i == picked ? new Color(0.5f, 1f, 0.8f, 0.95f) : Lane, false); }
            if (tool == Tool.Route && route.Found)
            {
                if (raw) { trail.Clear(); for (int i = 0; i < route.Cells.Length; i++) trail.Add(Skin.View(planet.At[route.Cells[i]]) * (Skin.Ground(planet.Height[route.Cells[i]]) + 0.005f)); shape.Band(trail, 0.003f, Raw, false); }
                trail.Clear(); for (int i = 1; i < route.Corners.Length; i++) Arc(route.Corners[i - 1], route.Corners[i], 0.008f, i == 1); shape.Band(trail, 0.0085f, Way, true);
                foreach (var c in route.Corners) Spot(Skin.View(c), 0.013f, Color.white);
            }
            if (canal != null && canal.Land.Length > 0) { float glow = 0.6f + 0.4f * Mathf.Sin(clock * 6f); foreach (int c in canal.Land) Spot(Skin.View(planet.At[c]) * Skin.Ground(planet.Height[c]), 0.013f, new Color(Plan.r, Plan.g, Plan.b, glow)); } shape.To(lines);
        }

        void Spot(Vector3 p, float r, Color c) { var up = p.normalized; float h = Mathf.Max(p.magnitude, 1f) + 0.01f; var x = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var y = Vector3.Cross(up, x); shape.Uv = Vector4.zero; int m = shape.Point(up * h, up, c); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; shape.Uv = new Vector4(0f, 1f, 0f, 0f); shape.Point(up * h + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r, up, c); } for (int i = 0; i < 12; i++) shape.Tri(m, m + 1 + i, m + 1 + (i + 1) % 12); shape.Uv = new Vector4(-1f, 0f, 0f, 0f); }

        static void Basis(Vector3 up, Vector3 ahead, out Vector3 x, out Vector3 z) { z = Vector3.ProjectOnPlane(ahead, up); if (z.sqrMagnitude < 1e-8f) z = Vector3.ProjectOnPlane(Vector3.up + Vector3.right * 0.01f, up); z.Normalize(); x = Vector3.Cross(up, z); }

        /// <summary> A lighthouse and some houses in each port, on the land that is next to it </summary>
        void Houses()
        {
            shape.Clear(); foreach (int port in trade.Ports)
            {
                bool tower = false; for (int k = 0; k < 6; k++)
                {
                    int n = planet.Near[port * 6 + k]; if (n < 0 || planet.Sea(n)) continue; var up = Skin.View(planet.At[n]); float g = Skin.Ground(planet.Height[n]); Basis(up, Skin.View(planet.At[port]) - up, out var x, out var z); Color32 white = new Color32(244, 240, 230, 255), red = new Color32(214, 58, 44, 255), roof = new Color32(196, 88, 52, 255);
                    if (!tower) { tower = true; var at = up * g + z * 0.007f; for (int i = 0; i < 4; i++) shape.Box(at + up * (0.0055f + i * 0.011f), x * (0.0062f - i * 0.0009f), up * 0.0055f, z * (0.0062f - i * 0.0009f), i % 2 == 0 ? white : red, 0.88f); shape.Box(at + up * 0.0475f, x * 0.0036f, up * 0.0035f, z * 0.0036f, new Color32(255, 236, 130, 255)); shape.Box(at + up * 0.0535f, x * 0.005f, up * 0.003f, z * 0.005f, red, 0.1f); }
                    for (int i = 0; i < 3; i++) { float a = i * 2.1f + k; var at = up * g + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * 0.0085f - z * 0.003f; shape.Box(at + up * 0.0025f, x * 0.0034f, up * 0.0025f, z * 0.0028f, white); shape.Box(at + up * 0.0068f, x * 0.0041f, up * 0.0018f, z * 0.0034f, roof, 0.15f); }
                }
            }
            shape.To(things);
        }

        static readonly Color32[] Hulls = { new Color32(198, 62, 48, 255), new Color32(38, 84, 140, 255), new Color32(44, 120, 92, 255), new Color32(222, 156, 44, 255) };

        void Fleet()
        {
            shape.Clear(); for (int i = 0; i < trade.Ships.Count; i++)
            {
                var s = trade.Ships[i]; if (s.Ahead == System.Numerics.Vector3.Zero) continue; float k = i == picked ? 1.6f : 1f; var up = Skin.View(s.At); Basis(up, Skin.View(s.Ahead), out var x, out var z); var at = up * (1.001f + 0.0006f * Mathf.Sin(clock * 2f + i)); Color32 cream = new Color32(240, 232, 212, 255);
                shape.Box(at + up * (0.0022f * k), x * (0.0042f * k), up * (0.0028f * k), z * (0.0125f * k), Hulls[i % 4], 1.12f, 0.25f); shape.Box(at + up * (0.0068f * k) - z * (0.0055f * k), x * (0.0034f * k), up * (0.0024f * k), z * (0.0036f * k), cream); shape.Box(at + up * (0.011f * k) - z * (0.006f * k), x * (0.0013f * k), up * (0.0026f * k), z * (0.0015f * k), Hulls[(i + 1) % 4]);
            }
            void Pin(int cell, Color32 c) { if (cell < 0 || tool != Tool.Route) return; var up = Skin.View(planet.At[cell]); Basis(up, Vector3.up, out var x, out var z); float g = Skin.Ground(planet.Height[cell]); shape.Box(up * (g + 0.035f), x * 0.0018f, up * 0.035f, z * 0.0018f, new Color32(250, 250, 250, 255)); var f = Quaternion.AngleAxis(Mathf.Sin(clock * 3f) * 12f, up) * x; shape.Box(up * (g + 0.06f) + f * 0.0145f, f * 0.0135f, up * 0.009f, Vector3.Cross(f, up) * 0.0012f, c); }
            Pin(start, new Color32(60, 200, 110, 255)); Pin(goal, new Color32(240, 66, 60, 255)); shape.To(fleet);
        }

        public Vector3 LabelPosition => trade == null || picked < 0 || picked >= trade.Ships.Count ? Vector3.down * 1000f : Skin.View(trade.Ships[picked].At) * 1.05f;
        public string DebugLabel { get { if (trade == null || picked < 0 || picked >= trade.Ships.Count || Vector3.Dot(cam.transform.position - LabelPosition, LabelPosition) < 0f) return null; var s = trade.Ships[picked]; if (s.Route == null) return "Waiting for a way"; float go = s.Route.Cost - s.Done; for (int i = 0; i < s.Leg; i++) go -= Planet.Angle(s.Route.Corners[i], s.Route.Corners[i + 1]); return $"From port {s.From + 1} to port {s.To + 1}\n{Km(Mathf.Max(0f, go))} left, {Mathf.Max(0, s.Route.Corners.Length - s.Leg - 2)} corners\nLooked at {s.Route.Looked} cells"; } }

        static string Km(float radians) => Num(radians * Planet.Radius) + " km";
        static string Num(float n, string format = "#,0") => n.ToString(format, System.Globalization.CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            if (planet == null || cam == null) return; float scale = OverlayScale.Current; GUI.skin = CookbookSkin.Get(scale); BuildStyles(scale); float margin = 12f * scale, top = margin + 40f * scale, width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin; panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect); scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none); GUILayout.BeginVertical(panelStyle); GUILayout.Label("Round the world", titleStyle); GUILayout.Label($"{Num(planet.Count)} cells: hexagons, and the twelve pentagons a ball cannot do without.", smallStyle);
            GUILayout.Label("MOUSE", headerStyle); tool = (Tool)GUILayout.SelectionGrid((int)tool, ToolNames, 3, buttonStyle); GUILayout.Label(tool == Tool.Route ? "Click: go there. Right click: start here. Drag: turn the world." : tool == Tool.Dig ? "Drag on land to make sea of it." : "Drag on the sea to make land of it.", smallStyle);
            GUILayout.Label("WHO TRAVELS", headerStyle); int w = GUILayout.SelectionGrid((int)who, WhoNames, 3, buttonStyle); if (w != (int)who) { who = (Who)w; Search(); if (!route.Found) Elsewhere(); }
            if (!route.Found) GUILayout.Label("There is no way.", labelStyle); else { bool priced = who != Who.Ship; GUILayout.Label($"From cell to cell: {Km(route.CellCost)}{(priced ? " *" : "")}\n<color=#ffa030>With the string pulled: {Km(route.Cost)}{(priced ? " *" : "")}</color>\nIn a straight line: {Km(Planet.Angle(planet.At[start], planet.At[goal]))}", labelStyle); if (priced) GUILayout.Label(who == Who.Walker ? "* Hills and mountains count up to eight times their length." : "* Land counts double, and mountains more.", smallStyle); }
            GUILayout.Label("WHAT THE SEARCH GOES BY", headerStyle); int g = GUILayout.SelectionGrid((int)guess, GuessNames, 3, buttonStyle); if (g != (int)guess) { guess = (Guess)g; Search(); } GUILayout.Label($"Cells looked at: {Num(counts[0])} with no guess, {Num(counts[1])} with the straight line, {Num(counts[2])} with what the ports know. The way is the same.", labelStyle);
            GUILayout.BeginHorizontal(); if (GUILayout.Button(looked ? "Hide the search (V)" : "Show the search (V)", buttonStyle)) looked = !looked; if (GUILayout.Button(raw ? "Hide the cells" : "Show the cells", buttonStyle)) raw = !raw; GUILayout.EndHorizontal();
            GUILayout.Label("FORTY SHIPS, FOURTEEN PORTS", headerStyle); GUILayout.Label($"{trade.Arrived} trips done. All the ways between ports add up to {Km(trade.Measured ? trade.Total() : before)}{(trade.Waiting > 0 ? $"\n{trade.Waiting} ships looking for a new way" : "")}", labelStyle);
            GUI.enabled = trade.Measured; if (GUILayout.Button("Where would a canal help the most? (C)", buttonStyle)) Wonder(); GUI.enabled = true; if (canal != null) { if (canal.Land.Length == 0) GUILayout.Label("Nowhere.", labelStyle); else { GUILayout.Label($"Here: {canal.Land.Length} cells, and all the ways together would be {Num(canal.Saves / canal.Before * 100f, "0.0")} % shorter.", labelStyle); if (GUILayout.Button("Dig it", buttonStyle)) DigIt(); } } if (dug != null) GUILayout.Label(dug, labelStyle);
            GUILayout.BeginHorizontal(); if (GUILayout.Button(lanes ? "Hide the lanes (L)" : "Show the lanes (L)", buttonStyle)) lanes = !lanes; if (GUILayout.Button("Another world (R)", buttonStyle)) { seed++; World(); } GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return; stylesScale = scale; panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale)); titleStyle = Label(24, scale, FontStyle.Bold, Color.white); headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent); labelStyle = Label(13, scale, FontStyle.Normal, CookbookSkin.Text); labelStyle.richText = true; smallStyle = Label(12, scale, FontStyle.Normal, CookbookSkin.MutedText);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(11.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label) { fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color } };
    }
}
