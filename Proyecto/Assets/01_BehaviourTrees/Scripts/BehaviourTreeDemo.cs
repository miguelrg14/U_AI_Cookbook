// Miguel Rodríguez Gallego
using UnityEngine;
using UnityEngine.SceneManagement;
using AICookbook.Shared;

namespace AICookbook.BehaviourTrees
{
    /// <summary>
    ///     Panel of the zombie infection demo: the behaviour tree of one citizen and one zombie, redrawn every frame
    ///     with the result of each node (success, failure, running, or not reached). Right click an agent to watch it;
    ///     the watched agents get a ring on the ground.
    /// </summary>
    public class BehaviourTreeDemo : MonoBehaviour
    {
        static readonly Color Accent = CookbookSkin.Accent;
        static readonly Color SuccessColor = new Color32(110, 205, 140, 255);
        static readonly Color FailureColor = new Color32(235, 100, 95, 255);
        static readonly Color RunningColor = new Color32(245, 190, 80, 255);
        static readonly Color IdleColor = new Color32(95, 102, 122, 255);
        static readonly Color CitizenRing = new Color32(90, 220, 230, 255);
        static readonly Color ZombieRing = new Color32(240, 80, 70, 255);

        static Rect panelRect;

        CitizenMovement citizen;
        ZombieMovement zombie;
        Camera cam;
        InfectCitizenLogic infect;
        Vector2 panelScroll;

        GUIStyle panelStyle, titleStyle, headerStyle, labelStyle, smallStyle, nodeStyle, kindStyle;
        Texture2D dotFull, dotEmpty, pixel;
        float stylesScale = -1f;

        /// <summary> True while the mouse is over the panel, so clicks there do not infect citizens behind it </summary>
        public static bool IsOverPanel(Vector3 mousePosition) =>
            panelRect.Contains(new Vector2(mousePosition.x, Screen.height - mousePosition.y));

        void Awake()
        {
            cam = Camera.main;
            infect = FindAnyObjectByType<InfectCitizenLogic>();
            panelRect = default;
        }

        void Update()
        {
            if (citizen == null) citizen = Pick(CitizenMovement.All);
            if (zombie == null) zombie = Pick(ZombieMovement.All);

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(1) && !IsOverPanel(Input.mousePosition) && cam != null
                && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, Mathf.Infinity))
            {
                var c = hit.collider.GetComponentInParent<CitizenMovement>();
                var z = hit.collider.GetComponentInParent<ZombieMovement>();
                if (c != null) citizen = c;
                if (z != null) zombie = z;
            }
#endif
        }

        /// <summary> The oldest agent still alive, so the watched one does not jump around </summary>
        static T Pick<T>(System.Collections.Generic.List<T> agents) where T : MonoBehaviour => agents.Count > 0 ? agents[0] : null;

        // ---------------------------------------------------------------- rings on the ground

        void OnRenderObject()
        {
            if (Camera.current != cam) return;
            var material = GLMaterial.Get();
            if (material == null) return;
            material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            if (citizen != null) Ring(citizen.transform.position, CitizenRing);
            if (zombie != null) Ring(zombie.transform.position, ZombieRing);
            if (zombie != null && zombie.Lead is Vector3 lead)
            {
                // Where the watched zombie is heading to look for the citizen it lost
                GL.Color(RunningColor);
                Vector3 a = zombie.transform.position + Vector3.up * 0.05f, b = lead + Vector3.up * 0.05f;
                GL.Vertex(a); GL.Vertex(b);
                Ring(lead, RunningColor, 0.5f);
            }
            GL.End();
            GL.PopMatrix();
        }

        static void Ring(Vector3 center, Color color, float radius = 1.3f)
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
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Behaviour Trees", titleStyle);
            GUILayout.Label("Every frame each agent walks its tree from the top. A selector tries its children in order until one " +
                            "does not fail; a sequence runs them in order until one does not succeed.", smallStyle);
            Legend(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label(citizen != null ? $"CITIZEN #{citizen.Id}" : "CITIZEN", headerStyle);
            if (citizen != null)
            {
                DrawTree(citizen.Tree, scale);
                StaminaBar(citizen, scale);
            }
            else GUILayout.Label("Every citizen has been infected.", labelStyle);

            GUILayout.Space(8 * scale);
            GUILayout.Label(zombie != null ? $"ZOMBIE #{zombie.Id}" : "ZOMBIE", headerStyle);
            if (zombie != null) DrawTree(zombie.Tree, scale);
            else GUILayout.Label("No zombies yet: left click a citizen to infect it.", labelStyle);

            GUILayout.Space(8 * scale);
            GUILayout.Label("OUTBREAK", headerStyle);
            GUILayout.Label($"Citizens {CitizenMovement.All.Count}   ·   Zombies {ZombieMovement.All.Count}", labelStyle);
            if (infect != null)
                GUILayout.Label(infect.InfectionsLeft > 0 ? $"Left click a citizen to infect it ({infect.InfectionsLeft} left)" : "Your infection is spent: watch it spread", smallStyle);
            if (GUILayout.Button("Restart")) SceneManager.LoadScene(SceneManager.GetActiveScene().name);

            GUILayout.Space(6 * scale);
            GUILayout.Label("Right click a citizen or a zombie to watch its tree. The rings on the ground mark the agents shown here.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Legend(float scale)
        {
            GUILayout.BeginHorizontal();
            LegendItem("Success", SuccessColor, true, scale);
            LegendItem("Failure", FailureColor, true, scale);
            LegendItem("Running", RunningColor, true, scale);
            LegendItem("Not reached", IdleColor, false, scale);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        void LegendItem(string text, Color color, bool full, float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f * scale, 18f * scale, GUILayout.Width(10f * scale));
            Dot(new Rect(rect.x, rect.center.y - 5f * scale, 10f * scale, 10f * scale), color, full);
            GUILayout.Label(text, kindStyle);
            GUILayout.Space(6 * scale);
        }

        /// <summary> One line per node, indented by depth, coloured by what the node returned this frame </summary>
        void DrawTree(BehaviourTree tree, float scale)
        {
            BehaviourTree.Visit(tree.Root, (node, depth) =>
            {
                bool ticked = tree.WasTicked(node);
                Color color = !ticked ? IdleColor : node.LastStatus switch
                {
                    NodeStatus.Success => SuccessColor,
                    NodeStatus.Failure => FailureColor,
                    _ => RunningColor,
                };

                GUILayout.BeginHorizontal();
                GUILayout.Space(depth * 18f * scale);
                Rect rect = GUILayoutUtility.GetRect(12f * scale, 22f * scale, GUILayout.Width(12f * scale));
                Dot(new Rect(rect.x, rect.center.y - 6f * scale, 12f * scale, 12f * scale), color, ticked);
                GUILayout.Space(4 * scale);
                var previous = GUI.color;
                GUI.color = ticked ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                nodeStyle.fontStyle = node.Children.Count > 0 ? FontStyle.Bold : FontStyle.Normal;
                GUILayout.Label(node.Name, nodeStyle);
                GUILayout.Label(Kind(node), kindStyle);
                GUI.color = previous;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            });
        }

        static string Kind(Node node) => node switch
        {
            Selector => "selector",
            Sequence => "sequence",
            Inverter => "inverter",
            Condition => "condition",
            _ => "action",
        };

        void StaminaBar(CitizenMovement agent, float scale)
        {
            GUILayout.Space(4 * scale);
            Rect rect = GUILayoutUtility.GetRect(10f, 18f * scale, GUILayout.ExpandWidth(true));
            float value = agent.maxStamina > 0f ? agent.Stamina / agent.maxStamina : 0f;
            GUI.color = new Color(0f, 0f, 0f, 0.4f);
            GUI.DrawTexture(rect, pixel);
            GUI.color = Color.Lerp(FailureColor, SuccessColor, value);
            GUI.DrawTexture(new Rect(rect.x, rect.y + 2f, rect.width * value, rect.height - 4f), pixel);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 6f * scale, rect.y, rect.width, rect.height), $"Stamina  {agent.Stamina:F1} / {agent.maxStamina:F0} s of running", kindStyle);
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
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            nodeStyle = Label(15, scale, FontStyle.Normal, new Color32(225, 230, 240, 255));
            nodeStyle.wordWrap = false;
            kindStyle = Label(12, scale, FontStyle.Normal, new Color32(150, 158, 176, 255));
            kindStyle.wordWrap = false;
            kindStyle.alignment = TextAnchor.MiddleLeft;
            nodeStyle.alignment = TextAnchor.MiddleLeft;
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
