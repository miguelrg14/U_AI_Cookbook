// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.DecisionTrees
{
    /// <summary>
    ///     Panel of the hunting demo: the decision tree of one hunter and one prey, with the path each one walked this
    ///     frame (every question, its answer, and the action it ended in). It also keeps several hunters and prey in
    ///     the field and brings eaten prey back after a while. Right click an agent to watch it.
    /// </summary>
    public class DecisionTreeDemo : MonoBehaviour
    {
        [SerializeField] int hunters = 2;
        [SerializeField] int prey = 6;

        static readonly Color Accent = CookbookSkin.Accent;
        static readonly Color YesColor = new Color32(110, 205, 140, 255);
        static readonly Color NoColor = new Color32(235, 100, 95, 255);
        static readonly Color IdleColor = new Color32(95, 102, 122, 255);
        static readonly Color HunterRing = new Color32(240, 80, 70, 255);
        static readonly Color PreyRing = new Color32(90, 220, 230, 255);

        /// <summary> Names of the nodes in the prefabs, as they read in the panel </summary>
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            { "HasStamina?", "Has stamina left?" },
            { "CanAttack?", "Prey within reach?" },
            { "IsNear?(LookOut)", "Hunter close?" },
            { "Search/Wander/Patrol", "Search" },
            { "Chill/Wander/Patrol", "Wander" },
            { "Stop/Watch", "Stop and watch" },
        };

        static Rect panelRect;

        AgentPopulation hunterPopulation, preyPopulation;
        DecisionTreeAgent watchedHunter, watchedPrey;
        int eaten;
        int lastPreyCount = -1;
        Camera cam;
        Vector2 panelScroll;

        GUIStyle panelStyle, titleStyle, headerStyle, labelStyle, smallStyle, nodeStyle, kindStyle, branchStyle;
        Texture2D dotFull, dotEmpty, pixel;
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

        /// <summary> Body of the first hunter or prey in the scene (the object with the rigidbody) </summary>
        static GameObject FindRoot(bool hunter)
        {
            foreach (var agent in DecisionTreeAgent.All)
                if (IsHunter(agent) == hunter) return Root(agent);
            return null;
        }

        static GameObject Root(DecisionTreeAgent agent)
        {
            var body = agent.GetComponentInParent<Rigidbody>();
            return body != null ? body.gameObject : agent.gameObject;
        }

        static bool IsHunter(DecisionTreeAgent agent) => agent.GetComponentInParent<ActionManager_Hunter>() != null;

        void Update()
        {
            hunterPopulation?.Tick(Time.deltaTime);
            if (preyPopulation != null)
            {
                // Prey are caught by the hunters' own scripts: compare with the count left last frame
                int alive = preyPopulation.Alive.Count;
                if (lastPreyCount >= 0 && alive < lastPreyCount) eaten += lastPreyCount - alive;
                preyPopulation.Tick(Time.deltaTime);
                lastPreyCount = preyPopulation.Alive.Count;
            }

            if (!Watchable(watchedHunter)) watchedHunter = Pick(true);
            if (!Watchable(watchedPrey)) watchedPrey = Pick(false);

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(1) && !IsOverPanel(Input.mousePosition) && cam != null
                && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, Mathf.Infinity))
            {
                var agent = hit.collider.GetComponentInParent<Rigidbody>()?.GetComponentInChildren<DecisionTreeAgent>();
                if (agent != null)
                {
                    if (IsHunter(agent)) watchedHunter = agent;
                    else watchedPrey = agent;
                }
            }
#endif
        }

        /// <summary> Position of the agent among the live agents of its kind, from 1 </summary>
        static int Number(DecisionTreeAgent agent)
        {
            int number = 0;
            foreach (var other in DecisionTreeAgent.All)
            {
                if (IsHunter(other) != IsHunter(agent)) continue;
                number++;
                if (other == agent) break;
            }
            return number;
        }

        static bool Watchable(DecisionTreeAgent agent) => agent != null && agent.isActiveAndEnabled;

        static DecisionTreeAgent Pick(bool hunter)
        {
            foreach (var agent in DecisionTreeAgent.All)
                if (IsHunter(agent) == hunter) return agent;
            return null;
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
            for (int ring = 0; ring < 2; ring++)
            {
                float r = radius + ring * 0.06f;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    GL.Vertex(center + new Vector3(Mathf.Cos(a0) * r, 0.05f, Mathf.Sin(a0) * r));
                    GL.Vertex(center + new Vector3(Mathf.Cos(a1) * r, 0.05f, Mathf.Sin(a1) * r));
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

            GUILayout.Label("Decision Trees", titleStyle);
            GUILayout.Label("Every frame each agent answers yes/no questions from the top of its tree down, and does the action " +
                            "the answers lead to. Highlighted: the path taken this frame.", smallStyle);
            GUILayout.Space(8 * scale);

            AgentSection("HUNTER", watchedHunter, scale);
            GUILayout.Space(6 * scale);
            AgentSection("PREY", watchedPrey, scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("FIELD", headerStyle);
            int hunterCount = hunterPopulation != null ? hunterPopulation.Alive.Count : 0;
            int preyCount = preyPopulation != null ? preyPopulation.Alive.Count : 0;
            GUILayout.Label($"Hunters {hunterCount}   ·   Prey {preyCount}   ·   Prey caught {eaten}", labelStyle);
            GUILayout.Label("Caught prey come back a few seconds later somewhere else.", smallStyle);
            GUILayout.Space(4 * scale);
            GUILayout.Label("Right click a hunter or a prey to watch its tree. The rings on the ground mark the agents shown here.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void AgentSection(string title, DecisionTreeAgent agent, float scale)
        {
            if (!Watchable(agent))
            {
                GUILayout.Label(title, headerStyle);
                GUILayout.Label("None left in the field.", labelStyle);
                return;
            }

            GUILayout.Label($"{title} #{Number(agent)}", headerStyle);
            if (agent.rootNode != null) DrawNode(agent.rootNode, agent.LastDecisionFrame, 0, null, scale);

            var stats = agent.GetComponentInParent<EntityStats>();
            if (stats != null) StaminaBar(stats, scale);
        }

        /// <summary> One line per node, indented by depth; the branch label says which answer leads to it </summary>
        void DrawNode(DecisionTreeNode node, int frame, int depth, bool? branch, float scale)
        {
            if (node == null) return;
            bool onPath = node.VisitedIn(frame);
            bool isLeaf = node is DecisionTreeAction;

            GUILayout.BeginHorizontal();
            GUILayout.Space(depth * 18f * scale);

            if (branch.HasValue)
            {
                branchStyle.normal.textColor = onPath ? (branch.Value ? YesColor : NoColor) : new Color(0.6f, 0.63f, 0.7f, 0.45f);
                GUILayout.Label(branch.Value ? "yes" : "no", branchStyle, GUILayout.Width(24f * scale));
            }

            Color dotColor = !onPath ? IdleColor : isLeaf ? Accent : ((BinaryDecisionTreeNode)node).LastResult ? YesColor : NoColor;
            Rect rect = GUILayoutUtility.GetRect(12f * scale, 22f * scale, GUILayout.Width(12f * scale));
            Dot(new Rect(rect.x, rect.center.y - 6f * scale, 12f * scale, 12f * scale), dotColor, onPath);
            GUILayout.Space(4 * scale);

            var colour = GUI.color;
            GUI.color = onPath ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            nodeStyle.fontStyle = isLeaf ? (onPath ? FontStyle.Bold : FontStyle.Normal) : FontStyle.Normal;
            GUILayout.Label(Label(node), nodeStyle);
            GUILayout.Label(isLeaf ? (onPath ? "action  ← doing" : "action") : "question", kindStyle);
            GUI.color = colour;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (node is BinaryDecisionTreeNode branchNode)
            {
                DrawNode(branchNode.trueNode, frame, depth + 1, true, scale);
                DrawNode(branchNode.falseNode, frame, depth + 1, false, scale);
            }
        }

        static string Label(DecisionTreeNode node)
        {
            string name = node.name.Replace("[T]", "").Replace("[F]", "").Trim();
            if (Labels.TryGetValue(name, out var label)) return label;
            if (name == "IsVisible?")
                return node.GetComponentInParent<ActionManager_Hunter>() != null ? "Prey in sight?" : "Hunter in sight?";
            return name;
        }

        void StaminaBar(EntityStats stats, float scale)
        {
            GUILayout.Space(4 * scale);
            Rect rect = GUILayoutUtility.GetRect(10f, 18f * scale, GUILayout.ExpandWidth(true));
            float value = stats.maxStamina > 0f ? Mathf.Clamp01(stats.GetStamina() / stats.maxStamina) : 0f;
            GUI.color = new Color(0f, 0f, 0f, 0.4f);
            GUI.DrawTexture(rect, pixel);
            GUI.color = Color.Lerp(NoColor, YesColor, value);
            GUI.DrawTexture(new Rect(rect.x, rect.y + 2f, rect.width * value, rect.height - 4f), pixel);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 6f * scale, rect.y, rect.width, rect.height), $"Stamina  {stats.GetStamina():F0} / {stats.maxStamina:F0}", kindStyle);
        }

        void Dot(Rect rect, Color color, bool full)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, full ? dotFull : dotEmpty);
            GUI.color = previous;
        }

        void BuildStyles(float scale)
        {
            if (panelStyle != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;

            pixel = Texture2D.whiteTexture;
            int dot = Mathf.Max(8, Mathf.RoundToInt(24 * scale));
            dotFull = UIShapes.Circle(dot, Color.white);
            dotEmpty = UIShapes.Circle(dot, Color.clear, Color.white, Mathf.Max(2f, 3f * scale));

            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Style(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Style(13, scale, FontStyle.Bold, Accent);
            labelStyle = Style(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Style(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            nodeStyle = Style(15, scale, FontStyle.Normal, new Color32(225, 230, 240, 255));
            nodeStyle.wordWrap = false;
            nodeStyle.alignment = TextAnchor.MiddleLeft;
            kindStyle = Style(12, scale, FontStyle.Normal, new Color32(150, 158, 176, 255));
            kindStyle.wordWrap = false;
            kindStyle.alignment = TextAnchor.MiddleLeft;
            branchStyle = new GUIStyle(kindStyle) { fontStyle = FontStyle.Bold };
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
