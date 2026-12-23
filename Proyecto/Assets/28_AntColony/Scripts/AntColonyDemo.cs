// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using AICookbook.Shared;

namespace AICookbook.AntColony
{
    /// <summary>
    ///     A colony of ants on open ground, before two bridges or in a maze. No ant knows the way: the road is in what they leave
    ///     on the floor. Draw walls across it, take the scent away and see how long they need to find another.
    /// </summary>
    public class AntColonyDemo : MonoBehaviour, IAIDebugLabel
    {
        enum Tool { Food, Wall, Dig, Wipe }

        static readonly string[] ToolNames = { "Food (1)", "Wall (2)", "Dig (3)", "Wipe (4)" }, GroundNames = { "Open ground", "Two bridges", "Maze" };
        static readonly Color HomeInk = new Color(0.25f, 0.55f, 1f), FoodInk = new Color(1f, 0.36f, 0.12f);
        const float Cell = 0.1f; const int Fine = 4, Chart_ = 120;

        Colony colony; Ground place; Tool tool; int seed = 1, speed = 2, picked = -1; bool scents = true, showScents = true, paused; string compared; float brush = 4f;
        readonly List<int> flow = new List<int>(); readonly List<Vector2> bridges = new List<Vector2>(); float next; int counted; Vector2 mouse; bool over;

        Camera cam; float unit = 60f, left, right; Rect panelRect; Vector2 scroll;
        Texture2D ground, smell, sheet; Color32[] soil, haze; SpriteRenderer floor, air; Mesh mesh; Material ink; float[] soft;
        readonly List<Vector3> points = new List<Vector3>(); readonly List<Vector2> uvs = new List<Vector2>(); readonly List<Color32> tints = new List<Color32>(); readonly List<int> tris = new List<int>();
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle; float stylesScale = -1f;

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void Start()
        {
            cam = Camera.main; if (cam != null) { cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.4f, 0.53f, 0.25f); cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity); }
            int w = Colony.Wide, h = Colony.High; ground = new Texture2D(w * Fine, h * Fine, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; smell = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; soil = new Color32[w * h * Fine * Fine]; haze = new Color32[w * h]; soft = new float[w * h];
            SpriteRenderer Layer(string name, Texture2D t, float perUnit, int order) { var r = new GameObject(name).AddComponent<SpriteRenderer>(); r.sprite = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), Vector2.one * 0.5f, perUnit, 0, SpriteMeshType.FullRect); r.sortingOrder = order; return r; }
            floor = Layer("Ground", ground, Fine / Cell, 0); air = Layer("Scents", smell, 1f / Cell, 1); sheet = Sheet(); mesh = new Mesh { indexFormat = IndexFormat.UInt32 }; mesh.MarkDynamic(); ink = new Material(floor.sharedMaterial) { mainTexture = sheet };
            var ants = new GameObject("Ants", typeof(MeshFilter), typeof(MeshRenderer)); ants.GetComponent<MeshFilter>().sharedMesh = mesh; var look = ants.GetComponent<MeshRenderer>(); look.sharedMaterial = ink; look.sortingOrder = 2; Restart();
        }

        void OnDestroy() { foreach (var o in new Object[] { ground, smell, sheet, mesh, ink }) if (o != null) Destroy(o); }

        void Restart() { colony = new Colony(seed, place) { Scents = scents }; flow.Clear(); bridges.Clear(); counted = 0; next = 5f; picked = -1; Paint(); }

        // ---------------------------------------------------------------- running

        void Update()
        {
            HandleInput(); if (paused) return;
            for (int k = Mathf.RoundToInt(speed * Mathf.Min(Time.deltaTime, 0.05f) / Colony.Dt + Random.value - 0.5f); k > 0; k--)
            {
                colony.Step(); if (colony.Time < next) continue; next += 5f; flow.Add(colony.Delivered - counted); counted = colony.Delivered; if (flow.Count > Chart_) flow.RemoveAt(0);
                if (place == Ground.TwoBridges) { var (a, b) = colony.OnBridges(); bridges.Add(new Vector2(a, b)); if (bridges.Count > Chart_) bridges.RemoveAt(0); }
            }
        }

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.R)) { seed++; Restart(); } if (Input.GetKeyDown(KeyCode.P)) paused = !paused; if (Input.GetKeyDown(KeyCode.V)) showScents = !showScents; if (Input.GetKeyDown(KeyCode.T)) { scents = !scents; colony.Scents = scents; }
            for (int i = 0; i < 4; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) tool = (Tool)i; if (Input.GetKeyDown(KeyCode.Tab)) picked = colony.Count > 0 ? Random.Range(0, colony.Count) : -1;
            Vector2 m = Input.mousePosition; over = m.x > left && m.x < right; mouse = ((Vector2)cam.ScreenToWorldPoint(m) - new Vector2(Middle, 0f)) / Cell + new Vector2(Colony.Wide, Colony.High) * 0.5f; if (!over || !Colony.Inside(mouse.x, mouse.y)) { over = false; return; }
            brush = Mathf.Clamp(brush + Input.mouseScrollDelta.y * 0.5f, 1.5f, 12f);
            if (Input.GetMouseButton(1)) { colony.Wipe(mouse.x, mouse.y, brush * 1.5f); return; } if (!Input.GetMouseButton(0)) return;
            if (tool == Tool.Food) colony.Drop(mouse.x, mouse.y, brush, 12); else if (tool == Tool.Wipe) colony.Wipe(mouse.x, mouse.y, brush * 1.5f); else { colony.Block(mouse.x, mouse.y, brush * 0.7f, tool == Tool.Wall); Paint(); }
#endif
        }

        float Middle => (left + right - Screen.width) * 0.5f / unit;
        Vector2 World(float x, float y) => new Vector2((x - Colony.Wide * 0.5f) * Cell + Middle, (y - Colony.High * 0.5f) * Cell);

        void LateUpdate()
        {
            if (cam == null || colony == null) return; float scale = OverlayScale.Current, panel = Mathf.Min(400f * scale, Screen.width * 0.5f); left = HelpSpace.Right > 0f && Screen.width - panel - HelpSpace.Right > 480f * scale ? HelpSpace.Right : 0f; right = Screen.width - panel;
            unit = Mathf.Min(Screen.height / (Colony.High * Cell + 0.3f), (right - left) / (Colony.Wide * Cell + 0.3f)); cam.orthographicSize = Screen.height * 0.5f / unit; var at = new Vector3(Middle, 0f, 0f); floor.transform.position = air.transform.position = at; Haze(); Crowd();
        }

        // ---------------------------------------------------------------- drawing

        static float Hash(float x, float y) { float v = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.547f; return v - Mathf.Floor(v); }

        /// <summary> Sand with the walls as banks of moss, their edges rounded from a softened copy of the grid </summary>
        void Paint()
        {
            int w = Colony.Wide, h = Colony.High; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = 0f; int n = 0; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int a = x + i, b = y + j; bool wall = a < 1 || b < 1 || a >= w - 1 || b >= h - 1 || colony.Wall[b * w + a]; s += wall ? 1f : 0f; n++; } soft[y * w + x] = s / n; }
            float At(float x, float y) { x = Mathf.Clamp(x, 0f, w - 1.001f); y = Mathf.Clamp(y, 0f, h - 1.001f); int i = (int)x, j = (int)y; float u = x - i, v = y - j; return Mathf.Lerp(Mathf.Lerp(soft[j * w + i], soft[j * w + i + 1], u), Mathf.Lerp(soft[j * w + w + i], soft[j * w + w + i + 1], u), v); }
            Color sand = new Color(0.83f, 0.73f, 0.55f), moss = new Color(0.4f, 0.53f, 0.25f), rim = new Color(0.62f, 0.71f, 0.38f), earth = new Color(0.4f, 0.28f, 0.17f); int W = w * Fine, H = h * Fine;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float cx = (x + 0.5f) / Fine - 0.5f, cy = (y + 0.5f) / Fine - 0.5f, s = At(cx, cy), g = Hash(x, y), low = Mathf.PerlinNoise(x * 0.012f, y * 0.012f), fine = Mathf.PerlinNoise(x * 0.09f + 40f, y * 0.09f); Color c;
                if (s > 0.5f) { c = moss * (0.82f + 0.3f * fine) * (0.94f + 0.12f * g); c = Color.Lerp(rim, c, Mathf.Clamp01((s - 0.5f) * 4f)); }
                else
                {
                    c = sand * (0.88f + 0.16f * low + 0.08f * fine) * (0.965f + 0.07f * g); float shade = At(cx - 1.1f, cy + 1.3f); c *= 1f - 0.34f * Mathf.SmoothStep(0f, 1f, (shade - 0.35f) * 4f); c = Color.Lerp(c, earth, Mathf.Clamp01((s - 0.38f) * 7f) * 0.8f);
                    float d = Mathf.Sqrt((cx + 0.5f - colony.NestX) * (cx + 0.5f - colony.NestX) + (cy + 0.5f - colony.NestY) * (cy + 0.5f - colony.NestY)); if (d < 7.5f) { float a = Mathf.Clamp01((7.5f - d) * 0.5f); Color mound = Color.Lerp(new Color(0.6f, 0.44f, 0.28f), new Color(0.72f, 0.56f, 0.38f), g) * (1f + 0.05f * (cy + 0.5f - colony.NestY) - 0.03f * (cx + 0.5f - colony.NestX)); c = Color.Lerp(c, mound, a); c = Color.Lerp(c, new Color(0.14f, 0.09f, 0.06f), Mathf.Clamp01((2.7f - d) * 2f)); }
                }
                c.a = 1f; soil[y * W + x] = c;
            }
            ground.SetPixels32(soil); ground.Apply(false);
        }

        void Haze()
        {
            air.enabled = showScents; if (!showScents || Time.frameCount % 2 == 1 && !paused) return;
            for (int i = 0; i < haze.Length; i++) { float a = Mathf.Sqrt(colony.Home[i]) * 0.62f, b = Mathf.Sqrt(colony.Food[i]) * 0.95f, sum = a + b; if (sum < 0.01f) { haze[i] = default; continue; } var c = Color.Lerp(HomeInk, FoodInk, Mathf.Clamp01(b * 1.4f / (a + b * 1.4f))); c.a = Mathf.Min(0.82f, 1f - (1f - a * 0.75f) * (1f - b)); haze[i] = c; }
            smell.SetPixels32(haze); smell.Apply(false);
        }

        /// <summary> One picture for each moment of the walk, and a round crumb </summary>
        static Texture2D Sheet()
        {
            const int n = 64; var t = new Texture2D(n * 5, n, TextureFormat.RGBA32, true); var p = new Color[n * 5 * n]; float Line(Vector2 q, Vector2 a, Vector2 b) { float k = Mathf.Clamp01(Vector2.Dot(q - a, b - a) / (b - a).sqrMagnitude); return (q - Vector2.Lerp(a, b, k)).magnitude; }
            for (int f = 0; f < 5; f++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var q = new Vector2(x + 0.5f, y + 0.5f) / n * 2f - Vector2.one; float d; float Oval(float cx, float rx, float ry) => (new Vector2((q.x - cx) / rx, q.y / ry).magnitude - 1f) * Mathf.Min(rx, ry);
                if (f == 4) d = q.magnitude - 0.85f;
                else
                {
                    d = Mathf.Min(Oval(-0.47f, 0.36f, 0.23f), Mathf.Min(Oval(0.02f, 0.22f, 0.13f), Oval(0.42f, 0.2f, 0.18f))); float wave = Mathf.Sin(f * Mathf.PI * 0.5f) * 0.17f;
                    for (int s = -1; s <= 1; s += 2) { for (int l = -1; l <= 1; l++) { float swing = (l == 0 ? -wave : wave) * s; Vector2 hip = new Vector2(0.03f + l * 0.11f, 0f), knee = new Vector2(0.03f + l * 0.24f + swing * 0.6f, s * 0.42f), foot = new Vector2(0.03f + l * 0.46f + swing, s * 0.78f); d = Mathf.Min(d, Mathf.Min(Line(q, hip, knee), Line(q, knee, foot)) - 0.032f); } d = Mathf.Min(d, Mathf.Min(Line(q, new Vector2(0.52f, s * 0.08f), new Vector2(0.72f, s * 0.3f)), Line(q, new Vector2(0.72f, s * 0.3f), new Vector2(0.95f, s * 0.24f))) - 0.022f); }
                }
                p[y * n * 5 + f * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d * n * 0.5f));
            }
            t.SetPixels(p); t.Apply(true); return t;
        }

        void Quad(Vector2 at, Vector2 ahead, int picture, Color32 c)
        {
            var side = new Vector2(-ahead.y, ahead.x); int k = points.Count; points.Add(at - ahead - side); points.Add(at - ahead + side); points.Add(at + ahead + side); points.Add(at + ahead - side); float u = picture * 0.2f; uvs.Add(new Vector2(u, 0f)); uvs.Add(new Vector2(u, 1f)); uvs.Add(new Vector2(u + 0.2f, 1f)); uvs.Add(new Vector2(u + 0.2f, 0f));
            for (int i = 0; i < 4; i++) tints.Add(c); tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
        }

        static readonly Color32 Leaf = new Color32(96, 170, 48, 255), LeafDark = new Color32(44, 92, 26, 255), Body = new Color32(48, 26, 18, 255), Loaded = new Color32(92, 34, 16, 255);

        void Crowd()
        {
            points.Clear(); uvs.Clear(); tints.Clear(); tris.Clear(); int w = Colony.Wide;
            for (int i = 0; i < colony.Pile.Length; i++) { int n = colony.Pile[i]; if (n == 0) continue; int x = i % w, y = i / w; var at = World(x + 0.5f + (Hash(x, y) - 0.5f) * 0.5f, y + 0.5f + (Hash(y, x) - 0.5f) * 0.5f); float r = Cell * (0.42f + 0.32f * Mathf.Min(1f, n / 14f)); Quad(at + new Vector2(0.02f, -0.025f), new Vector2(r, 0f), 4, LeafDark); Quad(at, new Vector2(r * 0.9f, 0f), 4, Color32.Lerp(Leaf, new Color32(170, 210, 80, 255), Hash(x + 3f, y))); }
            for (int i = 0; i < colony.Count; i++) { ref var a = ref colony.Ants[i]; var ahead = new Vector2(Mathf.Cos(a.Way), Mathf.Sin(a.Way)); var at = World(a.X, a.Y); int step = (int)(colony.Time * 14f + i * 1.7f) & 3; Quad(at, ahead * 0.145f, step, a.Carries ? Loaded : Body); if (a.Carries) Quad(at + ahead * 0.15f, ahead * 0.055f, 4, Leaf); }
            mesh.Clear(); mesh.SetVertices(points); mesh.SetUVs(0, uvs); mesh.SetColors(tints); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
        }

        void OnRenderObject()
        {
            if (colony == null || Camera.current != cam || !Pen.Begin()) return;
            if (over) Pen.Ring(World(mouse.x, mouse.y), (tool == Tool.Wipe ? brush * 1.5f : tool == Tool.Food ? brush : brush * 0.7f) * Cell, 0.03f, Color.white, 32);
            if (picked >= 0 && picked < colony.Count)
            {
                ref var a = ref colony.Ants[picked]; Vector2 at = World(a.X, a.Y); var c = a.Carries ? HomeInk : FoodInk; Pen.Ring(at, 0.3f, 0.03f, Color.white); var scent = a.Carries ? colony.Home : colony.Food;
                for (int k = -1; k <= 1; k++) { float t = a.Way + k * 0.62f; float x = a.X + Mathf.Cos(t) * 5.5f, y = a.Y + Mathf.Sin(t) * 5.5f, s = colony.Smell(scent, x, y); Vector2 p = World(x, y); Pen.Line(at, p, 0.012f, Color.white); Pen.Disc(p, 0.05f + 0.16f * Mathf.Sqrt(Mathf.Max(0f, s)), s < 0f ? Color.black : c); Pen.Ring(p, 0.17f, 0.02f, Color.white); }
            }
            Pen.End();
        }

        public Vector3 LabelPosition { get { if (colony == null || picked < 0 || picked >= colony.Count) return new Vector3(0f, -1000f, 0f); var a = colony.Ants[picked]; Vector2 p = World(a.X, a.Y); return new Vector3(p.x, p.y + 0.5f, 0f); } }
        public string DebugLabel { get { if (colony == null || picked < 0 || picked >= colony.Count) return null; var a = colony.Ants[picked]; return $"{(a.Carries ? "Carrying food" : "Looking for food")}\nWalking for {a.Age:F0} s, leaves {Mathf.Exp(-a.Age / Colony.Fades) * 100f:F0} %{(a.Lost ? "\nSmells nothing" : "")}"; } }

        // ---------------------------------------------------------------- panel

        void OnGUI()
        {
            if (colony == null || cam == null) return; float scale = OverlayScale.Current; GUI.skin = CookbookSkin.Get(scale); BuildStyles(scale); float margin = 12f * scale, top = margin + 40f * scale, width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin; panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            GUILayout.BeginArea(panelRect); scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none); GUILayout.BeginVertical(panelStyle); GUILayout.Label("Ant colony", titleStyle); GUILayout.Label("Each ant smells three spots ahead and turns to the strongest. That is all it knows.", smallStyle);
            GUILayout.Label("GROUND", headerStyle); int g = GUILayout.SelectionGrid((int)place, GroundNames, 3, buttonStyle); if (g != (int)place) { place = (Ground)g; Restart(); }
            GUILayout.Label("BRUSH", headerStyle); tool = (Tool)GUILayout.SelectionGrid((int)tool, ToolNames, 4, buttonStyle); GUILayout.Label("Wheel: size. Right drag wipes the scent with any brush.", smallStyle);
            GUILayout.Label("THE COLONY", headerStyle); int busy = 0; for (int i = 0; i < colony.Count; i++) if (colony.Ants[i].Carries) busy++; GUILayout.Label($"{colony.Count} ants, {busy} carrying food\n{colony.Delivered} pieces home, {colony.Left} left\n{(int)colony.Time / 60}:{(int)colony.Time % 60:00} since they came out", labelStyle);
            GUILayout.Label("PIECES HOME, EVERY 5 SECONDS", headerStyle); Bars(scale); if (place == Ground.TwoBridges) { GUILayout.Label("WHO TAKES THE SHORT BRIDGE", headerStyle); Share(scale); var (a, b) = colony.OnBridges(); GUILayout.Label($"Now {a} on the short one and {b} on the long one", labelStyle); }
            GUILayout.Label("SCENTS", headerStyle); GUILayout.BeginHorizontal(); if (GUILayout.Button(scents ? "They smell: yes (T)" : "They smell: no (T)", buttonStyle)) { scents = !scents; colony.Scents = scents; } if (GUILayout.Button(showScents ? "Hide them (V)" : "Show them (V)", buttonStyle)) showScents = !showScents; GUILayout.EndHorizontal();
            GUILayout.Label("<color=#6aa5ff>Blue</color>: the way home, by those who search\n<color=#ff7a45>Orange</color>: the way to food, by those who carry", labelStyle); GUILayout.Label($"Half of a scent is gone in {colony.Stays:F0} s", labelStyle); colony.Stays = Mathf.Round(GUILayout.HorizontalSlider(colony.Stays, 3f, 90f));
            if (GUILayout.Button("Compare with ants that cannot smell", buttonStyle)) Compare(); if (compared != null) GUILayout.Label(compared, labelStyle);
            GUILayout.Label($"Speed  ×{speed}", labelStyle); speed = Mathf.RoundToInt(GUILayout.HorizontalSlider(speed, 1f, 12f)); GUILayout.BeginHorizontal(); if (GUILayout.Button("Again (R)", buttonStyle)) { seed++; Restart(); } if (GUILayout.Button(paused ? "Go on (P)" : "Pause (P)", buttonStyle)) paused = !paused; if (GUILayout.Button("An ant (Tab)", buttonStyle)) picked = picked >= 0 ? -1 : Random.Range(0, colony.Count); GUILayout.EndHorizontal();
            GUILayout.EndVertical(); GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        void Compare()
        {
            int with = 0, without = 0; for (int s = 0; s < 2; s++) { var a = new Colony(50 + s, place) { Grows = false }; a.Run(90f); with += a.Delivered; var b = new Colony(50 + s, place) { Grows = false, Scents = false }; b.Run(90f); without += b.Delivered; }
            compared = $"300 ants, a minute and a half: {with / 2} pieces with scents, {without / 2} without";
        }

        void Bars(float scale) { Rect r = GUILayoutUtility.GetRect(10f, 54f * scale, GUILayout.ExpandWidth(true)); if (Event.current.type != EventType.Repaint) return; Fill(r, new Color(0f, 0f, 0f, 0.35f)); float most = 10f, w = r.width / Chart_; foreach (int f in flow) most = Mathf.Max(most, f); for (int i = 0; i < flow.Count; i++) { float h = r.height * flow[i] / most; Fill(new Rect(r.x + i * w, r.yMax - h, w + 0.4f, h), new Color(0.55f, 0.82f, 0.35f, 0.9f)); } }
        void Share(float scale) { Rect r = GUILayoutUtility.GetRect(10f, 34f * scale, GUILayout.ExpandWidth(true)); if (Event.current.type != EventType.Repaint) return; Fill(r, new Color(0f, 0f, 0f, 0.35f)); float w = r.width / Chart_; for (int i = 0; i < bridges.Count; i++) { float sum = bridges[i].x + bridges[i].y; if (sum < 1f) continue; float h = r.height * bridges[i].x / sum; Fill(new Rect(r.x + i * w, r.y, w + 0.4f, r.height - h), new Color(0.6f, 0.62f, 0.7f, 0.5f)); Fill(new Rect(r.x + i * w, r.yMax - h, w + 0.4f, h), new Color(1f, 0.6f, 0.25f, 0.9f)); } }
        static void Fill(Rect rect, Color color) { GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = Color.white; }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return; stylesScale = scale; panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale)); titleStyle = Label(24, scale, FontStyle.Bold, Color.white); headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent); labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255)); labelStyle.richText = true; smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(11.5f, scale), fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset(2, 2, 5, 5) };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label) { fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color } };
    }
}
