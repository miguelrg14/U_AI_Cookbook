// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Goap
{
    /// <summary>
    ///     Visual demo of goal-oriented action planning: a camper that has to stay warm, fed and rested.
    ///     Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the camp, its sites and the items in them; the plan is drawn as the route the camper will walk</item>
    ///         <item>the panel shows the needs, the goal, the plan and what finding it cost, A* against uniform cost search</item>
    ///         <item>buttons change the world under the camper (take the axe, break the rod, rain on the fire) so it plans again</item>
    ///         <item>sites can be dragged: moving the forest away makes gathering branches the cheaper plan</item>
    ///     </list>
    /// </summary>
    public class GoapDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 0;

        static readonly Rect Area = new Rect(-15.5f, -10f, 31f, 20f);
        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 32;
        const float SiteRadius = 1.15f;

        Camp camp;
        bool running = true;
        float timeScale = 1.5f;
        float stepBudget;
        int dragged = -1;

        // Plans for every goal and the search compared, refreshed a few times a second
        readonly GoapPlan[] goalPlans = new GoapPlan[3];
        GoapPlan withHeuristic, withoutHeuristic;
        float refreshTimer;

        Camera cam;
        Material lineMaterial;

        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, barLabelStyle, siteStyle, stepStyle;
        Texture2D pixel;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color[] NeedColors = { new Color(0.4f, 0.75f, 1f), new Color(0.55f, 0.9f, 0.35f), new Color(0.65f, 0.55f, 0.9f) };
        static readonly string[] NeedNames = { "Cold", "Hunger", "Tiredness" };

        static readonly Color[] SiteColors =
        {
            new Color(0.55f, 0.38f, 0.25f), // camp
            new Color(0.45f, 0.42f, 0.4f),  // shed
            new Color(0.15f, 0.42f, 0.22f), // forest
            new Color(0.45f, 0.5f, 0.25f),  // grove
            new Color(0.5f, 0.52f, 0.58f),  // quarry
            new Color(0.2f, 0.45f, 0.8f),   // river
            new Color(0.6f, 0.25f, 0.45f),  // bushes
        };

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static NVector2 N(Vector2 v) => new NVector2(v.x, v.y);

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
            camp = new Camp(seed++);
            stepBudget = 0f;
            refreshTimer = 0f;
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
                    camp.Step(FixedStep);
                    stepBudget -= FixedStep;
                    steps++;
                }
                if (steps == MaxStepsPerFrame) stepBudget = 0f;
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.25f;
                RefreshComparisons();
            }
        }

        void RefreshComparisons()
        {
            for (int i = 0; i < goalPlans.Length; i++) goalPlans[i] = camp.PlanFor((Need)i);
            Need goal = camp.Goal ?? Need.Cold;
            bool previous = camp.Planner.UseHeuristic;
            camp.Planner.UseHeuristic = true;
            withHeuristic = camp.PlanFor(goal);
            camp.Planner.UseHeuristic = false;
            withoutHeuristic = camp.PlanFor(goal);
            camp.Planner.UseHeuristic = previous;
        }

        void HandleMouse()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (cam == null) return;
            Vector2 point = cam.ScreenToWorldPoint(Input.mousePosition);
            if (Input.GetMouseButtonDown(0))
            {
                Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (panelRect.Contains(guiMouse)) return;
                float best = SiteRadius * 1.3f;
                for (int i = 0; i < camp.Planner.Sites.Count; i++)
                {
                    float d = Vector2.Distance(V(camp.Planner.Sites[i]), point);
                    if (d < best)
                    {
                        best = d;
                        dragged = i;
                    }
                }
            }
            if (dragged >= 0 && Input.GetMouseButton(0))
            {
                Vector2 clamped = new Vector2(Mathf.Clamp(point.x, Area.xMin + 1.5f, Area.xMax - 1.5f), Mathf.Clamp(point.y, Area.yMin + 1.5f, Area.yMax - 1.5f));
                if (Vector2.Distance(clamped, V(camp.Planner.Sites[dragged])) > 0.01f) camp.MoveSite(dragged, N(clamped));
            }
            if (Input.GetMouseButtonUp(0)) dragged = -1;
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

        static float PanelWidth(float scale) => 440f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (camp == null || Camera.current != cam || !EnsureMaterial()) return;
            var sites = camp.Planner.Sites;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.TRIANGLES);
            FilledRect(Area, new Color(0.12f, 0.17f, 0.14f));
            for (int i = 0; i < sites.Count; i++)
            {
                Vector2 p = V(sites[i]);
                FilledCircle(p, SiteRadius + 0.12f, SiteColors[i] * 0.55f, 32);
                FilledCircle(p, SiteRadius, SiteColors[i], 32);
            }
            DrawSiteDetails();

            // The camper and what it carries
            Vector2 agent = V(camp.Position);
            FilledCircle(agent, 0.5f, new Color(0f, 0f, 0f, 0.35f), 20);
            FilledCircle(agent, 0.4f, new Color(1f, 0.85f, 0.55f), 20);
            DrawCarried(agent);
            GL.End();

            GL.Begin(GL.LINES);
            Outline(Area, new Color(1f, 1f, 1f, 0.15f));
            DrawPlanRoute(agent);
            if (dragged >= 0) Circle(V(sites[dragged]), SiteRadius + 0.35f, Color.white);
            if (camp.Phase == AgentPhase.Working) Arc(agent, 0.65f, camp.Progress, Accent);
            GL.End();

            GL.PopMatrix();
        }

        void DrawSiteDetails()
        {
            var sites = camp.Planner.Sites;

            // Fire at the camp: bigger the longer it will last
            Vector2 campPos = V(sites[Camp.CampSite]);
            if (camp.Has(Fact.FireLit))
            {
                float life = Mathf.Clamp01(camp.FireLeft / camp.FireDuration);
                float flicker = 0.9f + 0.1f * Mathf.Sin(Time.time * 13f);
                FilledCircle(campPos, (0.35f + 0.45f * life) * flicker, new Color(1f, 0.45f, 0.1f), 16);
                FilledCircle(campPos, (0.2f + 0.25f * life) * flicker, new Color(1f, 0.85f, 0.3f), 16);
            }
            else
            {
                FilledCircle(campPos, 0.35f, new Color(0.2f, 0.17f, 0.15f), 12);
            }

            // Tools in the shed
            Vector2 shed = V(sites[Camp.Shed]);
            if (camp.Has(Fact.AxeInShed)) Axe(shed + new Vector2(-0.4f, 0f), 1f);
            if (camp.Has(Fact.RodInShed)) Rod(shed + new Vector2(0.4f, 0f), 1f);

            // Trees, branches, stones, waves and berries, so the sites read at a glance
            Vector2 forest = V(sites[Camp.Forest]);
            Tree(forest + new Vector2(-0.45f, -0.2f), 0.55f);
            Tree(forest + new Vector2(0.45f, -0.3f), 0.5f);
            Tree(forest + new Vector2(0f, 0.35f), 0.6f);
            Vector2 grove = V(sites[Camp.Grove]);
            Stick(grove + new Vector2(-0.5f, 0.2f), grove + new Vector2(0.4f, 0.4f), 0.07f, new Color(0.55f, 0.4f, 0.25f));
            Stick(grove + new Vector2(-0.3f, -0.3f), grove + new Vector2(0.55f, -0.15f), 0.07f, new Color(0.55f, 0.4f, 0.25f));
            Vector2 quarry = V(sites[Camp.Quarry]);
            FilledCircle(quarry + new Vector2(-0.35f, -0.15f), 0.32f, new Color(0.72f, 0.74f, 0.78f), 6);
            FilledCircle(quarry + new Vector2(0.35f, 0.1f), 0.25f, new Color(0.3f, 0.3f, 0.35f), 6);
            Vector2 river = V(sites[Camp.River]);
            for (int i = -1; i <= 1; i++) Stick(river + new Vector2(-0.6f, i * 0.4f), river + new Vector2(0.6f, i * 0.4f + 0.1f), 0.06f, new Color(0.55f, 0.75f, 1f));
            Vector2 bushes = V(sites[Camp.Bushes]);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 1.3f;
                FilledCircle(bushes + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.45f, 0.13f, new Color(0.85f, 0.2f, 0.45f), 8);
            }
        }

        void DrawCarried(Vector2 agent)
        {
            var items = new List<int>();
            foreach (int fact in new[] { Fact.HasAxe, Fact.HasRod, Fact.HasWood, Fact.HasFlint, Fact.HasRawFish, Fact.HasMeal })
                if (camp.Has(fact)) items.Add(fact);
            for (int i = 0; i < items.Count; i++)
            {
                Vector2 p = agent + new Vector2(0.75f + 0.45f * (i % 3), 0.3f - 0.45f * (i / 3));
                switch (items[i])
                {
                    case Fact.HasAxe: Axe(p, 0.6f); break;
                    case Fact.HasRod: Rod(p, 0.6f); break;
                    case Fact.HasWood: Stick(p - new Vector2(0.2f, 0.05f), p + new Vector2(0.2f, 0.05f), 0.08f, new Color(0.55f, 0.4f, 0.25f)); break;
                    case Fact.HasFlint: FilledCircle(p, 0.14f, new Color(0.3f, 0.3f, 0.35f), 6); break;
                    case Fact.HasRawFish: FilledCircle(p, 0.15f, new Color(0.6f, 0.75f, 0.85f), 8); break;
                    case Fact.HasMeal: FilledCircle(p, 0.16f, new Color(0.95f, 0.6f, 0.3f), 8); break;
                }
            }
        }

        void DrawPlanRoute(Vector2 agent)
        {
            GoapPlan plan = camp.Plan;
            if (plan == null) return;
            Vector2 from = agent;
            for (int i = camp.StepIndex; i < plan.Steps.Count; i++)
            {
                Vector2 to = V(camp.Planner.Sites[plan.Steps[i].Site]);
                if (Vector2.Distance(from, to) > 0.05f)
                {
                    Color color = i == camp.StepIndex ? Accent : new Color(Accent.r, Accent.g, Accent.b, 0.45f);
                    DashedLine(from, to, color);
                }
                from = to;
            }
        }

        // ---------------------------------------------------------------- shapes

        static void Tree(Vector2 p, float size)
        {
            Col(new Color(0.1f, 0.3f, 0.15f));
            GL.Vertex(p + new Vector2(0f, size));
            GL.Vertex(p + new Vector2(-size * 0.6f, -size * 0.4f));
            GL.Vertex(p + new Vector2(size * 0.6f, -size * 0.4f));
        }

        static void Axe(Vector2 p, float size)
        {
            Stick(p + new Vector2(0f, -0.35f) * size, p + new Vector2(0f, 0.35f) * size, 0.06f * size, new Color(0.6f, 0.45f, 0.3f));
            FilledRect(new Rect(p.x, p.y + 0.12f * size, 0.22f * size, 0.22f * size), new Color(0.8f, 0.82f, 0.85f));
        }

        static void Rod(Vector2 p, float size)
        {
            Stick(p + new Vector2(-0.1f, -0.35f) * size, p + new Vector2(0.12f, 0.4f) * size, 0.04f * size, new Color(0.85f, 0.75f, 0.5f));
        }

        static void Stick(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 side = Vector2.Perpendicular((b - a).normalized) * width;
            Col(color);
            GL.Vertex(a - side); GL.Vertex(b - side); GL.Vertex(b + side);
            GL.Vertex(a - side); GL.Vertex(b + side); GL.Vertex(a + side);
        }

        static void FilledRect(Rect rect, Color color)
        {
            Col(color);
            Vector2 a = rect.min, b = new Vector2(rect.xMax, rect.yMin), c = rect.max, d = new Vector2(rect.xMin, rect.yMax);
            GL.Vertex(a); GL.Vertex(b); GL.Vertex(c);
            GL.Vertex(a); GL.Vertex(c); GL.Vertex(d);
        }

        static void FilledCircle(Vector2 center, float radius, Color color, int segments)
        {
            Col(color);
            Vector2 previous = center + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                GL.Vertex(center); GL.Vertex(previous); GL.Vertex(next);
                previous = next;
            }
        }

        static void Circle(Vector2 center, float radius, Color color) => Arc(center, radius, 1f, color);

        static void Arc(Vector2 center, float radius, float amount, Color color)
        {
            const int segments = 48;
            Col(color);
            int count = Mathf.CeilToInt(segments * Mathf.Clamp01(amount));
            Vector2 previous = center + new Vector2(0f, radius);
            for (int i = 1; i <= count; i++)
            {
                float angle = Mathf.PI * 0.5f - Mathf.Min(i / (float)segments, amount) * Mathf.PI * 2f;
                Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Line(previous, next);
                previous = next;
            }
        }

        static void DashedLine(Vector2 a, Vector2 b, Color color)
        {
            Col(color);
            float length = Vector2.Distance(a, b);
            Vector2 direction = (b - a) / length;
            const float dash = 0.45f, gap = 0.25f;
            for (float t = 0f; t < length; t += dash + gap) Line(a + direction * t, a + direction * Mathf.Min(length, t + dash));
        }

        static void Outline(Rect rect, Color color)
        {
            Col(color);
            Vector2 a = rect.min, b = new Vector2(rect.xMax, rect.yMin), c = rect.max, d = new Vector2(rect.xMin, rect.yMax);
            Line(a, b); Line(b, c); Line(c, d); Line(d, a);
        }

        /// <summary> Vertex colours are taken as linear: convert, so they look as picked </summary>
        static void Col(Color color) => GL.Color(QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color);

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

        public Vector3 LabelPosition => camp != null ? (Vector3)(V(camp.Position) + Vector2.up * 0.9f) : Vector3.zero;
        public string DebugLabel => camp == null ? null
            : camp.CurrentAction != null ? $"{camp.Phase} · {camp.CurrentAction.Name}" : "Idle";

        // ---------------------------------------------------------------- labels on the map (IMGUI)

        void DrawMapLabels(float scale)
        {
            if (cam == null) return;
            var sites = camp.Planner.Sites;

            // Which plan steps happen at each site
            var steps = new Dictionary<int, StringBuilder>();
            if (camp.Plan != null)
            {
                for (int i = camp.StepIndex; i < camp.Plan.Steps.Count; i++)
                {
                    int site = camp.Plan.Steps[i].Site;
                    if (!steps.TryGetValue(site, out var text)) steps[site] = text = new StringBuilder();
                    else text.Append(", ");
                    text.Append(i + 1);
                }
            }

            for (int i = 0; i < sites.Count; i++)
            {
                Vector2 screen = WorldToGui(V(sites[i]) + new Vector2(0f, -SiteRadius - 0.15f));
                ShadowLabel(new Rect(screen.x - 100f * scale, screen.y, 200f * scale, 22f * scale), Camp.SiteNames[i], siteStyle, Color.white);
                if (steps.TryGetValue(i, out var numbers))
                {
                    Vector2 top = WorldToGui(V(sites[i]) + new Vector2(0f, SiteRadius + 0.75f));
                    ShadowLabel(new Rect(top.x - 100f * scale, top.y, 200f * scale, 22f * scale), numbers.ToString(), stepStyle, Accent);
                }
            }
        }

        Vector2 WorldToGui(Vector2 world)
        {
            Vector3 screen = cam.WorldToScreenPoint(world);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        static void ShadowLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            GUI.color = color;
            GUI.Label(rect, text, style);
            GUI.color = Color.white;
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (camp == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            DrawMapLabels(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Goal-Oriented Action Planning", titleStyle);
            GUILayout.Label("The camper is only given actions with preconditions, effects and costs. For its most urgent need, " +
                            "an A* search finds the cheapest sequence of actions that reaches the goal, travel included.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("NEEDS", headerStyle);
            for (int i = 0; i < camp.Needs.Length; i++)
                Bar(NeedNames[i] + (camp.Goal == (Need)i ? "   ◄ goal" : ""), camp.Needs[i], NeedColors[i], scale);

            GUILayout.Space(6 * scale);
            DrawPlan(scale);

            GUILayout.Space(6 * scale);
            DrawSearch();

            GUILayout.Space(6 * scale);
            GUILayout.Label("CHANGE THE WORLD", headerStyle);
            GUILayout.BeginHorizontal();
            bool axeGone = !camp.Has(Fact.AxeInShed) && !camp.Has(Fact.HasAxe);
            if (GUILayout.Button(axeGone ? "Give the axe back" : "Take the axe", buttonStyle)) camp.TakeAxeAway(!axeGone);
            bool rodGone = !camp.Has(Fact.RodInShed) && !camp.Has(Fact.HasRod);
            if (GUILayout.Button(rodGone ? "New fishing rod" : "Break the rod", buttonStyle)) camp.TakeRodAway(!rodGone);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = camp.Has(Fact.FireLit);
            if (GUILayout.Button("Rain on the fire", buttonStyle)) camp.PutOutFire();
            GUI.enabled = true;
            if (GUILayout.Button("Make it hungry", buttonStyle)) camp.Needs[(int)Need.Hunger] = 1f;
            GUILayout.EndHorizontal();
            GUILayout.Label("Drag any site on the map to move it: walking is part of every plan's cost.", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("WORLD STATE", headerStyle);
            var facts = new StringBuilder();
            for (int i = 0; i < Fact.Count; i++)
            {
                if (!camp.Has(i)) continue;
                if (facts.Length > 0) facts.Append("  ·  ");
                facts.Append(Fact.Names[i]);
            }
            GUILayout.Label(facts.Length > 0 ? facts.ToString() : "nothing", labelStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("LOG", headerStyle);
            for (int i = camp.Log.Count - 1; i >= Mathf.Max(0, camp.Log.Count - 5); i--) GUILayout.Label(camp.Log[i], smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("SIMULATION", headerStyle);
            GUILayout.Label($"Simulation speed  x{timeScale:F2}", labelStyle);
            timeScale = GUILayout.HorizontalSlider(timeScale, 0.25f, 8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawPlan(float scale)
        {
            GoapPlan plan = camp.Plan;
            string goal = camp.Goal.HasValue ? Camp.GoalName(camp.Goal.Value) : "none, every need is low";
            GUILayout.Label($"PLAN  ·  goal: {goal.ToUpperInvariant()}", headerStyle);
            if (plan == null)
            {
                GUILayout.Label(camp.Goal.HasValue ? "No plan reaches the goal from here." : "Waiting by the camp.", smallStyle);
                return;
            }
            for (int i = 0; i < plan.Steps.Count; i++)
            {
                GoapAction step = plan.Steps[i];
                bool current = i == camp.StepIndex;
                string state = i < camp.StepIndex ? "✓" : current ? (camp.Phase == AgentPhase.Working ? "►" : "→") : " ";
                Color color = i < camp.StepIndex ? new Color(0.5f, 0.55f, 0.6f) : current ? Accent : new Color(0.84f, 0.86f, 0.9f);
                GUI.color = color;
                GUILayout.Label($"{state} {i + 1}. {step.Name}   ·   {Camp.SiteNames[step.Site]}   ·   cost {step.Cost:F0}", labelStyle);
                GUI.color = Color.white;
            }
            GUILayout.Label($"Total cost {plan.Cost:F1} (actions plus {camp.Planner.TravelCost:F2} per metre walked)   ·   plans made {camp.Plans}, of them after a change {camp.Replans}", smallStyle);
        }

        void DrawSearch()
        {
            GUILayout.Label("THE SEARCH", headerStyle);
            if (withHeuristic != null && withoutHeuristic != null)
            {
                string Cost(GoapPlan p) => p.Found ? $"cost {p.Cost:F1}" : "no plan";
                GUILayout.Label($"A*: {withHeuristic.Expanded} states expanded, {withHeuristic.Generated} generated, {Cost(withHeuristic)}", labelStyle);
                GUILayout.Label($"Uniform cost: {withoutHeuristic.Expanded} expanded, {withoutHeuristic.Generated} generated, {Cost(withoutHeuristic)}", labelStyle);
                GUILayout.Label("Both find the cheapest plan. The heuristic (cheapest action that sets a missing goal fact, plus the straight walk to it) never overestimates, so A* only saves work.", smallStyle);
            }
            GUILayout.Space(4);
            GUILayout.Label("Best plan for every goal right now:", smallStyle);
            for (int i = 0; i < goalPlans.Length; i++)
            {
                GoapPlan plan = goalPlans[i];
                if (plan == null) continue;
                string steps = plan.Found ? string.Join(" › ", plan.Steps.ConvertAll(s => s.Name)) + $"  ({plan.Cost:F1})" : "impossible";
                GUILayout.Label($"{Camp.GoalName((Need)i)}: {steps}", smallStyle);
            }
        }

        void Bar(string label, float value, Color color, float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 22f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, pixel);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y + 2f, rect.width * Mathf.Clamp01(value), rect.height - 4f), pixel);
            string text = value.ToString("F2");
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

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            if (pixel == null) pixel = Texture2D.whiteTexture;

            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = CookbookSkin.PanelStyle(scale, pad);
            titleStyle = Label(22, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(14, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            barLabelStyle = Label(13, scale, FontStyle.Bold, Color.white);
            barLabelStyle.wordWrap = false;
            barLabelStyle.alignment = TextAnchor.MiddleLeft;
            siteStyle = Label(14, scale, FontStyle.Bold, Color.white);
            siteStyle.wordWrap = false;
            siteStyle.alignment = TextAnchor.UpperCenter;
            stepStyle = Label(16, scale, FontStyle.Bold, Color.white);
            stepStyle.wordWrap = false;
            stepStyle.alignment = TextAnchor.UpperCenter;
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
