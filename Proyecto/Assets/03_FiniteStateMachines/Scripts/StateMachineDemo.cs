// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.FiniteStateMachines
{
    /// <summary>
    ///     Panel of the state machine demo: the state diagram of one hunter and one prey, live. The active state is
    ///     filled, the arrows leaving it are the transitions being checked this frame, and the last transition taken
    ///     glows for a moment. Under each diagram, the conditions of those transitions with their current answer.
    ///     It also keeps several hunters and prey in the field. Right click an agent to watch it.
    /// </summary>
    public class StateMachineDemo : MonoBehaviour
    {
        [SerializeField] int hunters = 2;
        [SerializeField] int prey = 7;

        static readonly Color Accent = CookbookSkin.Accent;
        static readonly Color YesColor = new Color32(110, 205, 140, 255);
        static readonly Color NoColor = new Color32(235, 100, 95, 255);
        static readonly Color IdleColor = new Color32(95, 102, 122, 255);
        static readonly Color NodeColor = new Color32(46, 52, 70, 255);
        static readonly Color HunterRing = new Color32(240, 80, 70, 255);
        static readonly Color PreyRing = new Color32(90, 220, 230, 255);
        const float GlowSeconds = 1.2f;

        static Rect panelRect;

        AgentPopulation hunterPopulation, preyPopulation;
        StatesManager watchedHunter, watchedPrey;
        int caught;
        int lastPreyCount = -1;
        Camera cam;
        Vector2 panelScroll;

        GUIStyle panelStyle, titleStyle, headerStyle, labelStyle, smallStyle, stateStyle, kindStyle;
        Texture2D disc, ring, pixel, arrowHead;
        float stylesScale = -1f;

        public static bool IsOverPanel(Vector3 mousePosition) =>
            panelRect.Contains(new Vector2(mousePosition.x, Screen.height - mousePosition.y));

        void Awake()
        {
            cam = Camera.main;
            panelRect = default;
        }

        void Start()
        {
            var area = AgentPopulation.FloorArea();
            var hunter = FindRoot(true);
            var firstPrey = FindRoot(false);
            if (hunter != null) hunterPopulation = new AgentPopulation(hunter, hunters, area);
            if (firstPrey != null) preyPopulation = new AgentPopulation(firstPrey, prey, area) { RespawnDelay = 4f };
        }

        static GameObject FindRoot(bool hunter)
        {
            foreach (var machine in StatesManager.All)
                if (IsHunter(machine) == hunter) return Root(machine);
            return null;
        }

        static GameObject Root(StatesManager machine)
        {
            var body = machine.GetComponentInParent<Rigidbody>();
            return body != null ? body.gameObject : machine.gameObject;
        }

        /// <summary> Hunters are the ones that can kill </summary>
        static bool IsHunter(StatesManager machine) => machine.GetComponentInChildren<ActionDestroyEntity>(true) != null;

        void Update()
        {
            hunterPopulation?.Tick(Time.deltaTime);
            if (preyPopulation != null)
            {
                // Prey are caught by the hunters' own scripts: compare with the count left last frame
                int alive = preyPopulation.Alive.Count;
                if (lastPreyCount >= 0 && alive < lastPreyCount) caught += lastPreyCount - alive;
                preyPopulation.Tick(Time.deltaTime);
                lastPreyCount = preyPopulation.Alive.Count;
            }

            if (!Watchable(watchedHunter)) watchedHunter = Pick(true);
            if (!Watchable(watchedPrey)) watchedPrey = Pick(false);

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(1) && !IsOverPanel(Input.mousePosition) && cam != null
                && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, Mathf.Infinity))
            {
                var body = hit.collider.GetComponentInParent<Rigidbody>();
                var machine = body != null ? body.GetComponentInChildren<StatesManager>() : null;
                if (machine != null)
                {
                    if (IsHunter(machine)) watchedHunter = machine;
                    else watchedPrey = machine;
                }
            }
#endif
        }

        static bool Watchable(StatesManager machine) => machine != null && machine.isActiveAndEnabled && machine.activeState != null;

        static StatesManager Pick(bool hunter)
        {
            foreach (var machine in StatesManager.All)
                if (IsHunter(machine) == hunter) return machine;
            return null;
        }

        static int Number(StatesManager machine)
        {
            int number = 0;
            foreach (var other in StatesManager.All)
            {
                if (IsHunter(other) != IsHunter(machine)) continue;
                number++;
                if (other == machine) break;
            }
            return number;
        }

        // ---------------------------------------------------------------- rings on the ground

        void OnRenderObject()
        {
            if (Camera.current != cam) return;
            var material = GLMaterial.Get();
            if (material == null) return;
            material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            if (Watchable(watchedHunter)) Ring(Root(watchedHunter).transform.position, HunterRing);
            if (Watchable(watchedPrey)) Ring(Root(watchedPrey).transform.position, PreyRing);
            GL.End();
            GL.PopMatrix();
        }

        static void Ring(Vector3 center, Color color, float radius = 1.4f)
        {
            GL.Color(color);
            const int segments = 40;
            for (int r = 0; r < 2; r++)
            {
                float radiusNow = radius + r * 0.06f;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    GL.Vertex(center + new Vector3(Mathf.Cos(a0) * radiusNow, 0.05f, Mathf.Sin(a0) * radiusNow));
                    GL.Vertex(center + new Vector3(Mathf.Cos(a1) * radiusNow, 0.05f, Mathf.Sin(a1) * radiusNow));
                }
            }
        }

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Finite State Machines", titleStyle);
            GUILayout.Label("Each agent is always in exactly one state. Every frame it checks only the arrows leaving that " +
                            "state; the first one whose conditions all hold moves it to the next state.", smallStyle);
            GUILayout.Space(8 * scale);

            AgentSection("HUNTER", watchedHunter, scale);
            GUILayout.Space(8 * scale);
            AgentSection("PREY", watchedPrey, scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("FIELD", headerStyle);
            int hunterCount = hunterPopulation != null ? hunterPopulation.Alive.Count : 0;
            int preyCount = preyPopulation != null ? preyPopulation.Alive.Count : 0;
            GUILayout.Label($"Hunters {hunterCount}   ·   Prey {preyCount}   ·   Prey caught {caught}", labelStyle);
            GUILayout.Label("Prey that see a neighbour fleeing panic too, so a whole group can bolt at once.", smallStyle);
            GUILayout.Space(4 * scale);
            GUILayout.Label("Right click a hunter or a prey to watch its state machine. The rings on the ground mark the agents shown here.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void AgentSection(string title, StatesManager machine, float scale)
        {
            if (!Watchable(machine))
            {
                GUILayout.Label(title, headerStyle);
                GUILayout.Label("None left in the field.", labelStyle);
                return;
            }

            GUILayout.Label($"{title} #{Number(machine)}   ·   now: {machine.activeState.name.ToUpperInvariant()}", headerStyle);
            DrawDiagram(machine, scale);
            DrawChecks(machine, scale);
        }

        /// <summary> States on a circle, transitions as arrows between them </summary>
        void DrawDiagram(StatesManager machine, float scale)
        {
            var states = machine.States;
            float width = panelRect.width - 34f * scale;
            float height = Mathf.Min(width * 0.62f, 210f * scale);
            Rect area = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.25f);
            GUI.DrawTexture(area, pixel);
            GUI.color = Color.white;

            int count = states.Count;
            if (count == 0) return;
            float nodeRadius = 17f * scale;
            var centre = area.center + new Vector2(0f, -6f * scale);
            float rx = area.width * 0.5f - nodeRadius - 34f * scale, ry = area.height * 0.5f - nodeRadius - 12f * scale;
            var positions = new Dictionary<State, Vector2>();
            for (int i = 0; i < count; i++)
            {
                // First state on top, the rest clockwise
                float angle = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / count;
                positions[states[i]] = centre + new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry);
            }

            bool glowing = Time.time - machine.LastTransitionTime < GlowSeconds;
            var drawn = new HashSet<(State, State)>();
            foreach (var state in states)
            {
                foreach (var transition in state.transitions)
                {
                    if (transition == null || transition.targetState == null || !positions.ContainsKey(transition.targetState)) continue;
                    if (!drawn.Add((state, transition.targetState))) continue;

                    bool fromActive = state == machine.activeState;
                    bool justTaken = glowing && state == machine.PreviousState && transition.targetState == machine.activeState;
                    Color colour = justTaken ? Accent : fromActive ? new Color(1f, 1f, 1f, 0.75f) : new Color(1f, 1f, 1f, 0.16f);
                    float thickness = (justTaken ? 3.5f : fromActive ? 2f : 1.5f) * scale;

                    // Two arrows between the same states are pushed apart so both show
                    bool twoWay = transition.targetState.transitions.Exists(t => t != null && t.targetState == state);
                    Arrow(positions[state], positions[transition.targetState], nodeRadius, twoWay ? 5f * scale : 0f, colour, thickness, scale);
                }
            }

            foreach (var state in states)
            {
                Vector2 p = positions[state];
                bool active = state == machine.activeState;
                bool previous = glowing && state == machine.PreviousState;
                var rect = new Rect(p.x - nodeRadius, p.y - nodeRadius, nodeRadius * 2f, nodeRadius * 2f);
                GUI.color = active ? Accent : NodeColor;
                GUI.DrawTexture(rect, disc);
                GUI.color = active ? Color.white : previous ? Accent : IdleColor;
                GUI.DrawTexture(rect, ring);
                GUI.color = Color.white;

                stateStyle.normal.textColor = active ? Color.white : new Color32(190, 196, 210, 255);
                stateStyle.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                GUI.Label(new Rect(p.x - 60f * scale, p.y + nodeRadius, 120f * scale, 18f * scale), state.name, stateStyle);
            }
        }

        /// <summary> Line from a to b that stops at the node edges, with a head at b </summary>
        void Arrow(Vector2 a, Vector2 b, float nodeRadius, float offset, Color colour, float thickness, float scale)
        {
            Vector2 direction = (b - a).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * offset;
            Vector2 start = a + direction * (nodeRadius + 2f * scale) + side;
            Vector2 end = b - direction * (nodeRadius + 4f * scale) + side;
            float length = Vector2.Distance(start, end);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            var matrix = GUI.matrix;
            GUI.color = colour;
            GUIUtility.RotateAroundPivot(angle, start);
            GUI.DrawTexture(new Rect(start.x, start.y - thickness * 0.5f, length - 6f * scale, thickness), pixel);
            GUI.matrix = matrix;

            float head = 11f * scale;
            GUIUtility.RotateAroundPivot(angle, end);
            GUI.DrawTexture(new Rect(end.x - head, end.y - head * 0.5f, head, head), arrowHead);
            GUI.matrix = matrix;
            GUI.color = Color.white;
        }

        /// <summary> Each transition out of the active state, with what its conditions answered this frame </summary>
        void DrawChecks(StatesManager machine, float scale)
        {
            GUILayout.Space(4 * scale);
            var shown = new HashSet<Transition>();
            bool hunter = IsHunter(machine);
            foreach (var transition in machine.activeState.transitions)
            {
                if (transition == null || transition.targetState == null || !shown.Add(transition)) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"→ {transition.targetState.name}", labelStyle, GUILayout.Width(92f * scale));
                var results = transition.LastResults;
                var line = new System.Text.StringBuilder();
                for (int i = 0; i < transition.conditions.Length; i++)
                {
                    // Green: holds, red: doesn't, grey: not checked this frame (an earlier arrow was taken)
                    bool known = i < results.Length && transition.LastCheckFrame >= Time.frameCount - 1;
                    string colour = !known ? "7a8196" : ColorUtility.ToHtmlStringRGB(results[i] ? YesColor : NoColor);
                    if (i > 0) line.Append("  +  ");
                    line.Append($"<color=#{colour}>{Describe(transition.conditions[i], hunter)}</color>");
                }
                GUILayout.Label(line.ToString(), kindStyle);
                GUILayout.EndHorizontal();
            }
        }

        static string Describe(ICondition condition, bool hunter)
        {
            string other = hunter ? "prey" : "hunter";
            return condition switch
            {
                ConditionHasStamina => "rested",
                ConditionNoStamina => "out of stamina",
                ConditionNotPanicking => "not panicking",
                ConditionTargetActive => $"{other} in sight",
                ConditionTargetNear => $"{other} near",
                ConditionTargetVeryClose => $"{other} very close",
                ConditionTargetOutOfSight => $"no {other} in sight",
                ConditionTargetNear_ColleagueEscaping => "a neighbour flees",
                ConditionTargetNear_ColleagueNotEscaping => "no neighbour flees",
                null => "?",
                _ => condition.GetType().Name,
            };
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;

            pixel = Texture2D.whiteTexture;
            int size = Mathf.Max(16, Mathf.RoundToInt(48 * scale));
            disc = UIShapes.Circle(size, Color.white);
            ring = UIShapes.Circle(size, Color.clear, Color.white, Mathf.Max(2f, 3f * scale));
            arrowHead = ArrowHead(Mathf.Max(8, Mathf.RoundToInt(24 * scale)));

            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Style(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Style(13, scale, FontStyle.Bold, Accent);
            labelStyle = Style(14, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            labelStyle.wordWrap = false;
            smallStyle = Style(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            stateStyle = Style(12, scale, FontStyle.Normal, Color.white);
            stateStyle.alignment = TextAnchor.UpperCenter;
            stateStyle.wordWrap = false;
            kindStyle = Style(12, scale, FontStyle.Normal, new Color32(170, 178, 195, 255));
            kindStyle.richText = true;
        }

        /// <summary> Triangle pointing right, filling the texture </summary>
        static Texture2D ArrowHead(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float halfWidth = 0.5f * (1f - u);
                float alpha = Mathf.Clamp01((halfWidth - Mathf.Abs(v - 0.5f)) * size);
                pixels[x + y * size] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        static GUIStyle Style(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale),
            fontStyle = style,
            wordWrap = true,
            normal = { textColor = color }
        };
    }
}
