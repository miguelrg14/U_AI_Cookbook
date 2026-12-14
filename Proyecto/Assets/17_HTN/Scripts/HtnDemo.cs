// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Htn
{
    /// <summary>
    ///     Visual demo of hierarchical task network planning: a cook runs a small kitchen. Everything is built and drawn
    ///     at runtime:
    ///     <list type="bullet">
    ///         <item>the kitchen, its stations and what state they are in, and the cook with what it carries</item>
    ///         <item>the current plan, step by step, and the decomposition that produced it: every task, every method
    ///         tried, which one was chosen and which failed</item>
    ///         <item>buttons that change the kitchen under the cook's feet, so it has to plan again</item>
    ///     </list>
    /// </summary>
    public class HtnDemo : MonoBehaviour, IAIDebugLabel
    {
        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 4;

        static readonly Color FloorColour = new Color32(30, 33, 44, 255), CookColour = new Color32(250, 250, 250, 255);
        static readonly Dictionary<Station, Color> StationColours = new Dictionary<Station, Color>
        {
            [Station.Pass] = new Color32(110, 205, 165, 255),
            [Station.Counter] = new Color32(150, 150, 165, 255),
            [Station.Fridge] = new Color32(120, 190, 235, 255),
            [Station.Pantry] = new Color32(190, 150, 100, 255),
            [Station.Board] = new Color32(200, 170, 120, 255),
            [Station.Grill] = new Color32(225, 120, 80, 255),
            [Station.Stove] = new Color32(235, 170, 70, 255),
            [Station.Sink] = new Color32(110, 160, 210, 255),
            [Station.Shelf] = new Color32(210, 210, 225, 255),
        };
        static readonly Dictionary<string, Color> ItemColours = new Dictionary<string, Color>
        {
            ["bun"] = new Color32(230, 180, 100, 255),
            ["patty"] = new Color32(200, 90, 90, 255),
            ["cooked patty"] = new Color32(120, 70, 50, 255),
            ["lettuce"] = new Color32(120, 210, 100, 255),
            ["chopped lettuce"] = new Color32(90, 180, 80, 255),
            ["tomato"] = new Color32(240, 80, 70, 255),
            ["chopped tomato"] = new Color32(210, 60, 60, 255),
            ["plate"] = new Color32(240, 240, 245, 255),
            ["soup pot"] = new Color32(230, 120, 60, 255),
            ["groceries"] = new Color32(190, 150, 100, 255),
            ["burger"] = new Color32(200, 140, 70, 255),
            ["salad"] = new Color32(110, 220, 120, 255),
            ["soup"] = new Color32(240, 130, 70, 255),
        };

        Kitchen kitchen;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        bool everything = true;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, treeStyle, worldStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static readonly Rect Area = new Rect(-8.5f, -4.6f, 17f, 9.2f);
        static readonly Vector2 StationSize = new Vector2(1.7f, 1.1f);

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
            bool auto = kitchen?.AutoOrders ?? true;
            kitchen = new Kitchen(Random.Range(0, 100000)) { AutoOrders = auto };
            stepBudget = 0f;
        }

        void Update()
        {
            if (!running) return;
            stepBudget += Time.deltaTime * timeScale;
            int steps = 0;
            while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
            {
                kitchen.Step(FixedStep);
                stepBudget -= FixedStep;
                steps++;
            }
            if (steps == MaxStepsPerFrame) stepBudget = 0f;
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.6f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1.2f;

            float byHeight = (Area.height + margin) * 0.5f;
            float byWidth = (Area.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(Area.center.x - (areaCentre - 0.5f) * visibleWidth, Area.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 520f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (kitchen == null || Camera.current != cam || !EnsureMaterial()) return;
            KitchenState s = kitchen.State;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            Quad(Area.min, Area.max, FloorColour);
            foreach (var pair in Kitchen.Places)
            {
                Color colour = StationColours[pair.Key];
                bool broken = pair.Key == Station.Grill && s.GrillBroken || pair.Key == Station.Stove && s.StoveBroken;
                if (broken) colour = Color.Lerp(colour, new Color(0.25f, 0.25f, 0.28f), 0.7f);
                else if (pair.Key == Station.Grill && s.GrillDirty) colour = Color.Lerp(colour, new Color(0.3f, 0.2f, 0.1f), 0.6f);
                colour.a = 0.85f;
                Vector2 c = V(pair.Value);
                Quad(c - StationSize * 0.5f, c + StationSize * 0.5f, colour);
            }
            // The step under way: a bar filling under its station
            Operator<KitchenState> step = kitchen.CurrentStep;
            if (step != null && step.Data is Step data && !data.Walk && data.Seconds > 0f)
            {
                Vector2 c = V(Kitchen.Places[data.Station]) + new Vector2(-StationSize.x * 0.5f, -StationSize.y * 0.5f + 0.1f);
                Quad(c, c + new Vector2(StationSize.x, 0.14f), new Color(0f, 0f, 0f, 0.6f));
                Quad(c, c + new Vector2(StationSize.x * Mathf.Clamp01(kitchen.StepProgress / data.Seconds), 0.14f), Accent);
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            // Plates on the shelf and in the sink, ingredients in the fridge
            for (int i = 0; i < s.CleanPlates; i++) Disc(V(Kitchen.Places[Station.Shelf]) + new Vector2(-0.55f + i * 0.28f, 0.15f), 0.12f, ItemColours["plate"], 12);
            for (int i = 0; i < s.DirtyPlates; i++) Disc(V(Kitchen.Places[Station.Sink]) + new Vector2(-0.55f + i * 0.28f, 0.15f), 0.12f, new Color(0.6f, 0.55f, 0.45f), 12);
            for (int k = 0; k < Kitchen.Ingredients.Length; k++)
            {
                string item = Kitchen.Ingredients[k];
                for (int i = 0; i < s.Stock(item); i++)
                    Disc(V(Kitchen.Places[Station.Fridge]) + new Vector2(-0.6f + i * 0.22f, 0.32f - k * 0.21f), 0.08f, ItemColours[item], 8);
            }
            // The cook, and what it carries around it
            Vector2 cook = Standing(V(kitchen.CookPosition));
            Disc(cook, 0.32f, CookColour, 20);
            for (int i = 0; i < s.Hands.Count; i++)
            {
                float angle = Mathf.PI * 0.5f + (i - (s.Hands.Count - 1) * 0.5f) * 0.55f;
                Color colour = ItemColours.TryGetValue(s.Hands[i], out Color c) ? c : Color.gray;
                Disc(cook + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.52f, 0.13f, colour, 10);
            }
            GL.End();

            GL.Begin(GL.LINES);
            // Where it is walking
            if (step != null && step.Data is Step walk && walk.Walk)
            {
                Col(new Color(1f, 1f, 1f, 0.4f));
                Line(cook, Standing(V(Kitchen.Places[walk.Station])));
            }
            foreach (var pair in Kitchen.Places)
            {
                bool broken = pair.Key == Station.Grill && s.GrillBroken || pair.Key == Station.Stove && s.StoveBroken;
                Vector2 c = V(pair.Value);
                Col(broken ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 1f, 1f, 0.25f));
                Vector2 a = c - StationSize * 0.5f, b = c + StationSize * 0.5f;
                Line(a, new Vector2(b.x, a.y)); Line(new Vector2(b.x, a.y), b); Line(b, new Vector2(a.x, b.y)); Line(new Vector2(a.x, b.y), a);
                if (broken)
                {
                    Line(a, b);
                    Line(new Vector2(a.x, b.y), new Vector2(b.x, a.y));
                }
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary> Where the cook is drawn: in front of the stations of the top and middle rows, above those of the bottom row </summary>
        static Vector2 Standing(Vector2 p) => p + new Vector2(0f, Mathf.Lerp(-0.9f, 0.9f, Mathf.Clamp01(-p.y / 1.5f)));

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

        // ---------------------------------------------------------------- AI debug label: the cook

        public Vector3 LabelPosition => kitchen != null ? (Vector3)(Standing(V(kitchen.CookPosition)) + new Vector2(0f, -0.7f)) : Vector3.zero;

        public string DebugLabel => kitchen?.CurrentStep?.Name;

        // ---------------------------------------------------------------- labels in the world and the panel (IMGUI)

        string StationNote(Station station)
        {
            KitchenState s = kitchen.State;
            return station switch
            {
                Station.Grill => s.GrillBroken ? "broken" : s.GrillDirty ? "dirty" : $"clean ({Kitchen.GrillDirtyAfter - s.GrillUses} more)",
                Station.Stove => s.StoveBroken ? "broken" : "",
                Station.Shelf => $"{s.CleanPlates} plates",
                Station.Sink => s.DirtyPlates > 0 ? $"{s.DirtyPlates} dirty" : "",
                _ => "",
            };
        }

        void OnGUI()
        {
            if (kitchen == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            // Station names in the world
            if (cam != null)
            {
                foreach (var pair in Kitchen.Places)
                {
                    Vector3 screen = cam.WorldToScreenPoint(V(pair.Value) + new Vector2(0f, (pair.Value.Y < 0f ? -1f : 1f) * (StationSize.y * 0.5f + 0.25f)));
                    string note = StationNote(pair.Key);
                    string text = Kitchen.Name(pair.Key) + (note.Length > 0 ? $"  ·  {note}" : "");
                    GUI.Label(new Rect(screen.x - 120f * scale, Screen.height - screen.y - 12f * scale, 240f * scale, 24f * scale), text, worldStyle);
                }
            }

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.6f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Cook · HTN Planning", titleStyle);
            GUILayout.Label("The cook knows how each job is done, in order of preference. The planner breaks \"run the kitchen\" down " +
                            "into smaller tasks until only actions are left, and backs up to the next method when one doesn't work out.", smallStyle);
            GUILayout.Space(6 * scale);

            KitchenState s = kitchen.State;
            GUILayout.Label("ORDERS", headerStyle);
            if (s.Orders.Count == 0) GUILayout.Label("None waiting.", labelStyle);
            foreach (Order order in s.Orders)
                GUILayout.Label($"#{order.Id} {Kitchen.ItemOf(order.Dish)}   <color=#{(order.Patience < 25f ? "ff7a6a" : "9aa3b5")}>{order.Patience:F0} s left</color>", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Burger", buttonStyle)) kitchen.AddOrder(Dish.Burger);
            if (GUILayout.Button("+ Salad", buttonStyle)) kitchen.AddOrder(Dish.Salad);
            if (GUILayout.Button("+ Soup", buttonStyle)) kitchen.AddOrder(Dish.Soup);
            GUILayout.EndHorizontal();
            kitchen.AutoOrders = GUILayout.Toggle(kitchen.AutoOrders, " Orders keep coming in");
            GUILayout.Label($"Served {kitchen.Served}   ·   lost {kitchen.Failed}", labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("CHANGE THE KITCHEN", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Empty the fridge", buttonStyle)) kitchen.EmptyFridge();
            if (GUILayout.Button("Dirty the grill", buttonStyle)) kitchen.DirtyGrill();
            if (GUILayout.Button("Smash the plates", buttonStyle)) kitchen.DropPlates();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(s.GrillBroken ? "Repair the grill" : "Break the grill", buttonStyle)) kitchen.SetGrillBroken(!s.GrillBroken);
            if (GUILayout.Button(s.StoveBroken ? "Repair the stove" : "Break the stove", buttonStyle)) kitchen.SetStoveBroken(!s.StoveBroken);
            if (GUILayout.Button("Drop everything", buttonStyle)) kitchen.DropEverything();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("PLAN", headerStyle);
            HtnPlan<KitchenState> plan = kitchen.Plan;
            if (plan != null)
            {
                var steps = new StringBuilder();
                for (int i = 0; i < plan.Steps.Count; i++)
                {
                    string name = plan.Steps[i].Name;
                    if (i < kitchen.StepIndex) steps.Append($"<color=#8d96ab>   {name}</color>\n");
                    else if (i == kitchen.StepIndex) steps.Append($"<color=#6ecda5><b>> {name}</b></color>\n");
                    else steps.Append($"   {name}\n");
                }
                GUILayout.Label(steps.ToString().TrimEnd('\n'), treeStyle);
                GUILayout.Label($"{plan.Decompositions} tasks decomposed, {plan.Backtracks} backtracks, {plan.Milliseconds:F2} ms.   " +
                                $"Plans made: {kitchen.Plans}, {kitchen.Replans} of them because the kitchen changed" +
                                (kitchen.LastReplanReason.Length > 0 ? $" (last: {kitchen.LastReplanReason})." : "."), smallStyle);
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("HOW THE PLAN WAS FOUND", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(everything, " Everything tried", GUILayout.ExpandWidth(false))) everything = true;
            GUILayout.Space(12 * scale);
            if (GUILayout.Toggle(!everything, " Only the chosen path", GUILayout.ExpandWidth(false))) everything = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("<color=#6ecda5>chosen</color>   ·   <color=#ff7a6a>tried, then given up</color>   ·   <color=#8d96ab>does not apply</color>   ·   <b>task</b>, <i>[method]</i>, action", smallStyle);
            if (plan != null)
            {
                var tree = new StringBuilder();
                int lines = 0;
                Tree(plan.Trace, 0, tree, ref lines);
                GUILayout.Label(tree.ToString().TrimEnd('\n'), treeStyle);
            }

            GUILayout.Space(6 * scale);
            timeScale = Slider($"Simulation speed: ×{timeScale:F2}", timeScale, 0.25f, 4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Tree(TraceNode node, int depth, StringBuilder text, ref int lines)
        {
            if (lines >= 140) return;
            if (!everything && node.Status != TraceStatus.Chosen) return;
            string colour = node.Status switch
            {
                TraceStatus.Chosen => "6ecda5",
                TraceStatus.Failed => "ff7a6a",
                _ => "8d96ab",
            };
            string label = node.IsMethod ? $"<i>[{node.Label}]</i>" : node.IsOperator ? node.Label : $"<b>{node.Label}</b>";
            text.Append(new string(' ', depth * 3)).Append($"<color=#{colour}>{label}</color>\n");
            lines++;
            if (lines == 140) text.Append("…\n");
            foreach (TraceNode child in node.Children) Tree(child, depth + 1, text, ref lines);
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
            smallStyle.richText = true;
            treeStyle = Label(12, scale, FontStyle.Normal, new Color32(205, 210, 222, 255));
            treeStyle.richText = true;
            treeStyle.wordWrap = false;
            worldStyle = Label(12, scale, FontStyle.Bold, new Color32(230, 233, 240, 255));
            worldStyle.alignment = TextAnchor.MiddleCenter;
            worldStyle.wordWrap = false;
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
