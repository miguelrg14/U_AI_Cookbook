// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.Director
{
    /// <summary>
    ///     Visual demo of an AI director: a survivor walks a corridor while the director decides when enemies come.
    ///     Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the corridor, what the survivor can see, the enemies rushing at it, its shots and the health kits</item>
    ///         <item>a graph of the survivor's intensity and health over the last three minutes, over the director's phases</item>
    ///         <item>the director's state and knobs, the survivor's skill, and a fixed timer to compare with</item>
    ///     </list>
    /// </summary>
    public class DirectorDemo : MonoBehaviour, IAIDebugLabel
    {
        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 8;

        static readonly Color FloorColour = new Color32(44, 48, 62, 255), SurvivorColour = new Color32(250, 250, 250, 255);
        static readonly Color EnemyColour = new Color32(240, 95, 80, 255), KitColour = new Color32(110, 220, 120, 255);
        static readonly Color SightColour = new Color32(90, 100, 128, 255), ShotColour = new Color32(255, 230, 140, 255);
        static readonly Color IntensityColour = new Color32(255, 200, 90, 255), HealthColour = new Color32(110, 220, 120, 255);
        static readonly Dictionary<string, Color> PhaseColours = new Dictionary<string, Color>
        {
            ["Build up"] = new Color32(200, 150, 60, 255),
            ["Peak"] = new Color32(220, 80, 70, 255),
            ["Fade"] = new Color32(150, 100, 190, 255),
            ["Relax"] = new Color32(70, 150, 170, 255),
            ["Timer"] = new Color32(110, 115, 130, 255),
        };
        static readonly string[] PacerNames = { "AI director", "Fixed timer" };

        Run run;
        AIDirector director = new AIDirector();
        int pacer;
        float skill = 1f;
        bool running = true;
        float timeScale = 2f;
        float stepBudget;

        Camera cam;
        Material lineMaterial;
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, worldStyle;
        float stylesScale = -1f;
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        static Vector2 V(NVector2 v) => new Vector2(v.X, v.Y);
        static readonly Rect Area = new Rect(-4f, -37f, 68f, 42f);
        static readonly Rect Graph = new Rect(0f, -35f, 60f, 6.5f);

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
            var fresh = new AIDirector
            {
                PeakIntensity = director.PeakIntensity,
                RelaxSeconds = director.RelaxSeconds,
                WaveDamageBudget = director.WaveDamageBudget,
            };
            director = fresh;
            IPacer chosen = pacer == 0 ? director : new FixedTimer();
            run = new Run(chosen, Random.Range(0, 100000)) { Skill = skill };
            stepBudget = 0f;
        }

        void Update()
        {
            if (!running) return;
            stepBudget += Time.deltaTime * timeScale;
            int steps = 0;
            while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
            {
                run.Step(FixedStep);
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
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 2f;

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
            if (run == null || Camera.current != cam || !EnsureMaterial()) return;
            Level level = run.Level;
            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            // The corridor
            for (int i = 0; i < level.Points.Count - 1; i++)
            {
                Vector2 a = V(level.Points[i]), b = V(level.Points[i + 1]);
                Vector2 min = Vector2.Min(a, b) - Vector2.one * Level.HalfWidth, max = Vector2.Max(a, b) + Vector2.one * Level.HalfWidth;
                Quad(min, max, FloorColour);
            }
            // Start and end
            Quad(V(level.Points[0]) + new Vector2(-0.4f, -Level.HalfWidth), V(level.Points[0]) + new Vector2(0.4f, Level.HalfWidth), Accent);
            Vector2 end = V(level.Points[level.Points.Count - 1]);
            Quad(end + new Vector2(-0.4f, -Level.HalfWidth), end + new Vector2(0.4f, Level.HalfWidth), Accent);

            // The graph: phases behind, then a frame
            Quad(Graph.min, Graph.max, new Color(0.08f, 0.09f, 0.13f));
            List<Sample> history = run.History;
            float now = run.Time, from = now - Run.HistorySeconds;
            // One band per stretch of the same phase
            for (int i = 0; i < history.Count;)
            {
                int j = i;
                while (j + 1 < history.Count && history[j + 1].Phase == history[i].Phase) j++;
                float t0 = Mathf.Max(from, history[i].Time - Run.SampleEvery), t1 = history[j].Time;
                if (t1 > from)
                {
                    Color colour = PhaseColours.TryGetValue(history[i].Phase, out Color c) ? c : Color.gray;
                    colour.a = 0.35f;
                    Quad(new Vector2(GraphX(t0, from), Graph.yMin), new Vector2(GraphX(t1, from), Graph.yMax), colour);
                }
                i = j + 1;
            }
            GL.End();

            GL.Begin(GL.LINES);
            // What the survivor can see
            Col(SightColour);
            float sightFrom = Mathf.Max(0f, run.S - Run.ViewRange), sightTo = Mathf.Min(level.Length, run.S + Run.ViewRange);
            for (float s = sightFrom; s < sightTo; s += 0.5f)
            {
                if (level.Direction(s) != level.Direction(Mathf.Min(s + 0.5f, sightTo))) continue; // a corner
                foreach (float side in new[] { -1f, 1f })
                    Line(V(level.Place(s, side * Level.HalfWidth * 0.95f)), V(level.Place(Mathf.Min(s + 0.5f, sightTo), side * Level.HalfWidth * 0.95f)));
            }
            Vector2 survivor = V(run.SurvivorPosition);
            if (run.Target != null)
            {
                Col(ShotColour);
                Line(survivor, V(level.Place(run.Target.S, run.Target.Lateral)));
            }
            // Graph lines: health and intensity
            Col(new Color(1f, 1f, 1f, 0.15f));
            Line(new Vector2(Graph.xMin, GraphY(0.75f)), new Vector2(Graph.xMax, GraphY(0.75f)));
            Line(new Vector2(Graph.xMin, GraphY(0.2f)), new Vector2(Graph.xMax, GraphY(0.2f)));
            for (int i = 1; i < history.Count; i++)
            {
                if (history[i - 1].Time < from) continue;
                Col(HealthColour);
                Line(new Vector2(GraphX(history[i - 1].Time, from), GraphY(history[i - 1].Health / 100f)), new Vector2(GraphX(history[i].Time, from), GraphY(history[i].Health / 100f)));
                Col(IntensityColour);
                Line(new Vector2(GraphX(history[i - 1].Time, from), GraphY(history[i - 1].Intensity)), new Vector2(GraphX(history[i].Time, from), GraphY(history[i].Intensity)));
            }
            Col(new Color(1f, 1f, 1f, 0.3f));
            Line(Graph.min, new Vector2(Graph.xMax, Graph.yMin)); Line(new Vector2(Graph.xMax, Graph.yMin), Graph.max);
            Line(Graph.max, new Vector2(Graph.xMin, Graph.yMax)); Line(new Vector2(Graph.xMin, Graph.yMax), Graph.min);
            // Health kits: a cross
            Col(KitColour);
            foreach (HealthKit kit in run.Kits)
            {
                Vector2 p = V(level.Place(kit.S, kit.Lateral));
                Line(p + new Vector2(-0.5f, 0f), p + new Vector2(0.5f, 0f));
                Line(p + new Vector2(0f, -0.5f), p + new Vector2(0f, 0.5f));
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            foreach (Enemy e in run.Enemies)
            {
                if (!e.Alive) continue;
                Color colour = run.Sees(e) ? EnemyColour : Color.Lerp(EnemyColour, FloorColour, 0.55f);
                Disc(V(level.Place(e.S, e.Lateral)), 0.42f, colour, 10);
            }
            Disc(survivor, 0.7f, SurvivorColour, 20);
            // Its health, as a ring segment under it
            Disc(survivor, 0.45f, Color.Lerp(EnemyColour, HealthColour, run.Health / 100f), 20);
            GL.End();
            GL.PopMatrix();
        }

        static float GraphX(float time, float from) => Graph.xMin + (time - from) / Run.HistorySeconds * Graph.width;
        static float GraphY(float value) => Graph.yMin + Mathf.Clamp01(value) * Graph.height;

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

        // ---------------------------------------------------------------- AI debug label: the survivor

        public Vector3 LabelPosition => run != null ? (Vector3)(V(run.SurvivorPosition) + new Vector2(0f, 1.6f)) : Vector3.zero;

        public string DebugLabel => run == null ? null : $"{run.Pacer.Phase} · intensity {run.Intensity:F2} · health {run.Health:F0}";

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            if (run == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            // Graph legend in the world
            if (cam != null)
            {
                Vector3 corner = cam.WorldToScreenPoint(new Vector2(Graph.xMin, Graph.yMax));
                GUI.Label(new Rect(corner.x, Screen.height - corner.y - 22f * scale, 700f * scale, 22f * scale),
                          "<color=#ffc85a>Intensity</color>   <color=#6edc78>Health</color>   over the last 3 minutes  ·  " +
                          "<color=#e6b45a>build up</color>  <color=#f07264>peak</color>  <color=#b48ce0>fade</color>  <color=#6ec3d7>relax</color>", worldStyle);
            }

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Survivor · AI Director", titleStyle);
            GUILayout.Label("The director watches how much the survivor is going through and paces the enemies in waves: " +
                            "build up to a peak, then let it rest, whoever is playing.", smallStyle);
            GUILayout.Space(6 * scale);

            GUILayout.Label("PACING", headerStyle);
            int chosen = GUILayout.Toolbar(pacer, PacerNames, buttonStyle);
            if (chosen != pacer)
            {
                pacer = chosen;
                Restart();
            }
            skill = Slider($"Survivor's skill: ×{skill:F1}", skill, 0.3f, 2f);
            run.Skill = skill;

            GUILayout.Space(6 * scale);
            GUILayout.Label("NOW", headerStyle);
            GUILayout.Label($"Phase: <b>{run.Pacer.Phase}</b>" + (pacer == 0 ? $"  ({director.PhaseTime:F0} s)" : ""), labelStyle);
            Bar("Intensity", run.Intensity, IntensityColour, scale);
            Bar("Health", run.Health / 100f, HealthColour, scale);
            GUILayout.Label($"{run.ActiveEnemies} enemies coming  ·  {run.Kits.Count} health kits ahead", labelStyle);
            if (pacer == 0)
                GUILayout.Label($"Next wave: {Mathf.RoundToInt(director.GroupSize)} enemies (the last one cost {director.LastWaveDamage:F0} health; " +
                                $"over {director.WaveDamageBudget:F0} shrinks the next)", smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hurt the survivor", buttonStyle)) run.Hurt(30f);
            if (GUILayout.Button("Send a mob", buttonStyle))
            {
                if (run.Spawn(8, true) == 0) run.Spawn(8, false);
            }
            GUILayout.EndHorizontal();

            if (pacer == 0)
            {
                GUILayout.Space(6 * scale);
                GUILayout.Label("THE DIRECTOR", headerStyle);
                director.PeakIntensity = Slider($"Peak at intensity {director.PeakIntensity:F2}", director.PeakIntensity, 0.4f, 1f);
                director.RelaxSeconds = Slider($"Rest for {director.RelaxSeconds:F0} s (or {director.RelaxDistance:F0} m)", director.RelaxSeconds, 5f, 60f);
                director.WaveDamageBudget = Slider($"A wave may cost {director.WaveDamageBudget:F0} health", director.WaveDamageBudget, 5f, 50f);
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("SO FAR", headerStyle);
            GUILayout.Label($"{run.Time / 60f:F1} min  ·  {run.Laps} laps  ·  {run.Kills} kills  ·  {run.Deaths} deaths  ·  {run.KitsPlaced} kits", labelStyle);
            GUILayout.Label($"Rises and falls (intensity from under 0.2 to over 0.7): {run.Swings}", labelStyle);
            GUILayout.Label($"Time intense {Percent(run.TimeHigh)}  ·  calm {Percent(run.TimeLow)}  ·  under a quarter of health {Percent(run.TimeBelowQuarterHealth)}", labelStyle);
            GUILayout.Label("Try a weak survivor and a strong one with each pacer: the timer is too much for one and too little for " +
                            "the other, the director gives both the same ups and downs.", smallStyle);

            GUILayout.Space(6 * scale);
            timeScale = Slider($"Simulation speed: ×{timeScale:F2}", timeScale, 0.25f, 6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        string Percent(float seconds) => run.Time > 0f ? $"{100f * seconds / run.Time:F0}%" : "0%";

        void Bar(string label, float value, Color colour, float scale)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, labelStyle, GUILayout.Width(80f * scale));
            Rect r = GUILayoutUtility.GetRect(10f, 14f * scale, GUILayout.ExpandWidth(true));
            r.y += 4f * scale;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0f, 0f, 0f, 0.5f), 0f, 0f);
            r.width *= Mathf.Clamp01(value);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, colour, 0f, 0f);
            GUILayout.EndHorizontal();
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
            worldStyle = Label(13, scale, FontStyle.Bold, new Color32(220, 224, 232, 255));
            worldStyle.richText = true;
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
