// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.UtilityAI
{
    /// <summary>
    ///     Visual demo of utility AI: rabbits and foxes that decide what to do by scoring every action.
    ///     Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>each animal is coloured by its current action; grass fades as it is eaten and regrows</item>
    ///         <item>the panel shows the needs of the selected animal, the score of every action and the considerations behind the winner</item>
    ///         <item>population graph and births and deaths, with sliders for metabolism, foxes, grass and speed</item>
    ///         <item>with the AI debug view (G), lines show where every animal is going</item>
    ///     </list>
    /// </summary>
    public class EcosystemDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 0;

        static readonly Rect Area = new Rect(-16f, -9f, 32f, 18f);
        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 16;

        Ecosystem world;
        Creature selected;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;

        Camera cam;
        Material lineMaterial;

        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, barLabelStyle;
        Texture2D panelBackground, pixel;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color FoxColor = new Color(0.95f, 0.5f, 0.15f);

        static Color ActionColor(CreatureAction action) => action switch
        {
            CreatureAction.Eat => new Color(0.55f, 0.9f, 0.35f),
            CreatureAction.Drink => new Color(0.35f, 0.7f, 1f),
            CreatureAction.Sleep => new Color(0.6f, 0.5f, 0.85f),
            CreatureAction.Flee => new Color(1f, 0.35f, 0.35f),
            CreatureAction.Hunt => new Color(1f, 0.3f, 0.2f),
            CreatureAction.Reproduce => new Color(1f, 0.55f, 0.8f),
            _ => new Color(0.85f, 0.85f, 0.85f),
        };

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
            var settings = world?.Settings;
            world = new Ecosystem(Area, seed++, settings);
            selected = null;
            stepBudget = 0f;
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
                    world.Step(FixedStep);
                    stepBudget -= FixedStep;
                    steps++;
                }
                if (steps == MaxStepsPerFrame) stepBudget = 0f;
            }

            if (selected != null && !selected.Alive) selected = null;
            if (selected == null) selected = world.Creatures.Find(c => c.Species == Species.Rabbit) ?? (world.Creatures.Count > 0 ? world.Creatures[0] : null);
        }

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (cam == null || !Input.GetMouseButtonDown(0)) return;
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(guiMouse)) return;

            Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);
            Creature closest = null;
            float best = 1.2f;
            foreach (var c in world.Creatures)
            {
                float d = Vector2.Distance(c.Position, point);
                if (d < best)
                {
                    best = d;
                    closest = c;
                }
            }
            if (closest != null) selected = closest;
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

            float byHeight = (Area.height + margin) * 0.5f;
            float byWidth = (Area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(Area.center.x - (areaCentre - 0.5f) * visibleWidth, Area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 420f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (world == null || Camera.current != cam || !EnsureMaterial()) return;
            bool debug = AIDebugView.Enabled;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.TRIANGLES);
            FilledRect(Area, new Color(0.1f, 0.15f, 0.12f));
            for (int i = 0; i < world.Grass.Count; i++)
            {
                float food = world.GrassFood[i];
                FilledCircle(world.Grass[i], 0.25f + 0.35f * food, Color.Lerp(new Color(0.16f, 0.2f, 0.13f), new Color(0.25f, 0.55f, 0.2f), food), 10);
            }
            foreach (var pond in world.Ponds)
                FilledCircle(pond.Center, pond.Radius, new Color(0.2f, 0.4f, 0.75f), 40);

            foreach (var c in world.Creatures)
            {
                Color color = ActionColor(c.Action);
                if (c.Species == Species.Fox)
                {
                    Triangle(c.Position, c.Heading, 0.6f, c.Action == CreatureAction.Sleep ? FoxColor * 0.6f : FoxColor);
                    FilledCircle(c.Position - c.Heading * 0.1f, 0.12f, color, 8);
                }
                else
                {
                    float size = c.Age < world.Settings.AdultAge ? 0.16f : 0.24f;
                    if (c.Action == CreatureAction.Sleep) color *= 0.7f;
                    FilledCircle(c.Position, size, color, 10);
                }
            }
            GL.End();

            GL.Begin(GL.LINES);
            Outline(Area, new Color(1f, 1f, 1f, 0.15f));
            if (debug)
            {
                foreach (var c in world.Creatures)
                {
                    Vector2? to = c.Other != null ? c.Other.Position : c.Target;
                    if (!to.HasValue) continue;
                    Color color = ActionColor(c.Action);
                    color.a = 0.5f;
                    GL.Color(color);
                    Line(c.Position, to.Value);
                }
            }
            if (selected != null)
            {
                Circle(selected.Position, 0.45f, Color.white);
                if (debug)
                {
                    float sight = selected.Species == Species.Fox ? world.Settings.FoxSight : world.Settings.RabbitSight;
                    Circle(selected.Position, sight, new Color(1f, 0.85f, 0.2f, 0.4f));
                }
            }
            GL.End();

            GL.PopMatrix();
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

        static void FilledCircle(Vector2 center, float radius, Color color, int segments)
        {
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

        public Vector3 LabelPosition => selected != null ? (Vector3)(selected.Position + Vector2.up * 0.8f) : Vector3.zero;
        public string DebugLabel => selected != null && selected.Alive ? $"{selected.Species} · {selected.Action}" : null;

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (world == null) return;
            float scale = OverlayScale.Current;
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Utility AI", titleStyle);
            GUILayout.Label("Every animal scores all its actions from its needs and what it senses, and does the best one. " +
                            "Click an animal to see why it does what it does.", smallStyle);
            GUILayout.Space(8 * scale);

            DrawSelected(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("POPULATION", headerStyle);
            GUILayout.Label($"Rabbits {world.CountAlive(Species.Rabbit)}   ·   Foxes {world.CountAlive(Species.Fox)}   ·   Births {world.Births}", labelStyle);
            GUILayout.Label($"Died of hunger {world.Deaths[CauseOfDeath.Hunger]}   ·   thirst {world.Deaths[CauseOfDeath.Thirst]}   ·   eaten {world.Deaths[CauseOfDeath.Eaten]}", labelStyle);
            DrawPopulationGraph(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("SETTINGS", headerStyle);
            var s = world.Settings;
            s.Metabolism = Slider($"Metabolism (needs grow) x{s.Metabolism:F2}", s.Metabolism, 0.25f, 2.5f);
            s.GrassRegrowth = Slider($"Grass regrowth  {s.GrassRegrowth:F3} / s", s.GrassRegrowth, 0.005f, 0.12f);
            s.Foxes = Mathf.RoundToInt(Slider($"Foxes  {s.Foxes}", s.Foxes, 0f, 5f));
            s.MaxRabbits = Mathf.RoundToInt(Slider($"Max rabbits  {s.MaxRabbits}", s.MaxRabbits, 10f, 100f));
            timeScale = Slider($"Simulation speed  x{timeScale:F2}", timeScale, 0.25f, 8f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("COLOURS", headerStyle);
            GUILayout.Label("Green eat · Blue drink · Purple sleep · Red flee / hunt · Pink reproduce · White wander. Foxes are the orange triangles.", smallStyle);
            GUILayout.Label("Left click: select an animal   ·   G: where every animal is going", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSelected(float scale)
        {
            if (selected == null) return;
            GUILayout.Label($"SELECTED: {selected.Species.ToString().ToUpperInvariant()} #{selected.Id}", headerStyle);

            Bar("Hunger", selected.Hunger, new Color(0.55f, 0.9f, 0.35f), scale);
            Bar("Thirst", selected.Thirst, new Color(0.35f, 0.7f, 1f), scale);
            Bar("Tiredness", selected.Fatigue, new Color(0.6f, 0.5f, 0.85f), scale);

            var brain = world.BrainOf(selected);
            if (selected.Scores == null) return;

            GUILayout.Space(4 * scale);
            GUILayout.Label("Action scores", smallStyle);
            int chosen = -1;
            float max = 0.0001f;
            for (int i = 0; i < brain.Actions.Count; i++)
            {
                max = Mathf.Max(max, selected.Scores[i]);
                if (brain.Kinds[i] == selected.Action) chosen = i;
            }
            for (int i = 0; i < brain.Actions.Count; i++)
            {
                Color color = ActionColor(brain.Kinds[i]);
                if (i != chosen) color *= 0.55f;
                Bar((i == chosen ? "► " : "") + brain.Actions[i].Name, selected.Scores[i] / Mathf.Max(1f, max), color, scale, selected.Scores[i].ToString("F2"));
            }

            if (chosen < 0) return;
            GUILayout.Space(4 * scale);
            GUILayout.Label($"Why {brain.Actions[chosen].Name.ToLowerInvariant()}: input → score of each consideration", smallStyle);
            foreach (var consideration in brain.Actions[chosen].Considerations)
            {
                float input = Mathf.Clamp01(consideration.Input(selected));
                GUILayout.Label($"  {consideration.Name}:  {input:F2} → {consideration.Curve.Evaluate(input):F2}", labelStyle);
            }
        }

        void Bar(string label, float value, Color color, float scale, string valueText = null)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 22f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, pixel);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y + 2f, rect.width * Mathf.Clamp01(value), rect.height - 4f), pixel);
            string text = valueText ?? value.ToString("F2");
            Vector2 size = barLabelStyle.CalcSize(new GUIContent(text));
            // dark shadow first, so the text stays readable over light bars
            for (int pass = 0; pass < 2; pass++)
            {
                float offset = pass == 0 ? Mathf.Max(1f, scale) : 0f;
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.85f) : Color.white;
                GUI.Label(new Rect(rect.x + 6f * scale + offset, rect.y + offset, rect.width, rect.height), label, barLabelStyle);
                GUI.Label(new Rect(rect.xMax - size.x - 6f * scale + offset, rect.y + offset, size.x, rect.height), text, barLabelStyle);
            }
            GUI.color = Color.white;
        }

        void DrawPopulationGraph(float scale)
        {
            GUILayout.Label("Rabbits over the last 3 minutes", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 80f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, pixel);

            var history = world.RabbitHistory;
            int max = 1;
            foreach (int n in history) max = Mathf.Max(max, n);
            float barWidth = rect.width / Ecosystem.HistoryLength;
            GUI.color = Accent;
            for (int i = 0; i < history.Count; i++)
            {
                float h = rect.height * history[i] / max;
                GUI.DrawTexture(new Rect(rect.x + i * barWidth, rect.yMax - h, Mathf.Max(1f, barWidth), h), pixel);
            }
            GUI.color = Color.white;
            Vector2 labelSize = smallStyle.CalcSize(new GUIContent($"max {max}"));
            GUI.Label(new Rect(rect.xMax - labelSize.x - 8f, rect.y + 2, labelSize.x + 4f, 20 * scale), $"max {max}", smallStyle);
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
                pixel = Texture2D.whiteTexture;
            }

            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(pad, pad, pad, pad), normal = { background = panelBackground } };
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            barLabelStyle = Label(13, scale, FontStyle.Bold, Color.white);
            barLabelStyle.wordWrap = false;
            barLabelStyle.alignment = TextAnchor.MiddleLeft;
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
