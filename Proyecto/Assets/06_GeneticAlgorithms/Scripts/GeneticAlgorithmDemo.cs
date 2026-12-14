// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary>
    ///     A genetic algorithm learns to lob a ball over a wall and under a roof into a target. Every generation the
    ///     whole population fires at once, so selection is visible: the arcs bunch up around what works.
    ///     <list type="bullet">
    ///         <item>the world view shows every shot of the generation in flight, coloured by how close it got</item>
    ///         <item>the fitness map in the panel shows the whole search space (angle × speed) with the population on it</item>
    ///         <item>the chart plots the best and mean fitness per generation</item>
    ///     </list>
    ///     Moving the target or the wall changes the problem under the population's feet.
    /// </summary>
    public class GeneticAlgorithmDemo : MonoBehaviour
    {
        static readonly string[] SelectionNames = { "Tournament", "Roulette", "Truncation" };
        static readonly string[] CrossoverNames = { "Blend", "Uniform", "None" };

        // Algorithm settings (copied into every new algorithm)
        SelectionMethod selection = SelectionMethod.Tournament;
        CrossoverMethod crossover = CrossoverMethod.Blend;
        float mutationRate = 0.15f, mutationStrength = 0.08f;
        int populationSize = 24, elites = 2;
        int seed = 1;

        GeneticAlgorithm ga;
        readonly LaunchWorld world = new LaunchWorld();
        readonly List<Shot> shots = new List<Shot>();
        int hits;

        // Playback
        bool running = true;
        float flightSpeed = 2.5f;
        float flightTime;
        float longestFlight;
        const float PauseBetweenGenerations = 0.5f;

        // Fitness map of the whole search space
        Texture2D landscape;
        const int MapWidth = 96, MapHeight = 64;
        bool landscapeDirty = true;
        float landscapeTimer;

        // Rendering
        Camera cam;
        Material lineMaterial;

        // UI
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = CookbookSkin.Accent;
        static readonly Color MeanColour = new Color32(96, 150, 230, 255);
        static readonly Color MissColour = new Color32(230, 96, 92, 255);
        static readonly Color NearColour = new Color32(240, 200, 90, 255);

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

        void OnDestroy()
        {
            if (landscape != null) Destroy(landscape);
        }

        // ---------------------------------------------------------------- evolution

        void Restart()
        {
            ga = new GeneticAlgorithm(populationSize, 2, seed);
            ApplySettings();
            EvaluateAndFire();
        }

        void ApplySettings()
        {
            ga.Selection = selection;
            ga.Crossover = crossover;
            ga.MutationRate = mutationRate;
            ga.MutationStrength = mutationStrength;
            ga.PopulationSize = populationSize;
            ga.Elites = elites;
        }

        /// <summary> Scores the population (best first) and launches its shots </summary>
        void EvaluateAndFire()
        {
            ga.Evaluate(world.Fitness);
            shots.Clear();
            hits = 0;
            longestFlight = 0f;
            foreach (var genome in ga.Population)
            {
                var shot = world.Fire(genome.Genes);
                shots.Add(shot);
                if (shot.Hit) hits++;
                longestFlight = Mathf.Max(longestFlight, shot.Duration);
            }
            flightTime = 0f;
        }

        void NextGeneration()
        {
            ApplySettings();
            ga.NextGeneration();
            EvaluateAndFire();
        }

        void FastForward(int generations)
        {
            for (int i = 0; i < generations; i++) NextGeneration();
        }

        void Update()
        {
            HandleMouse();

            if (landscapeDirty)
            {
                landscapeTimer -= Time.unscaledDeltaTime;
                if (landscapeTimer <= 0f) BuildLandscape();
            }

            if (!running || ga == null) return;
            flightTime += Time.deltaTime * flightSpeed;
            if (flightTime >= longestFlight + PauseBetweenGenerations * flightSpeed) NextGeneration();
        }

        void HandleMouse()
        {
            if (cam == null) return;
            bool left = Input.GetMouseButton(0), right = Input.GetMouseButton(1);
            if (!left && !right) return;

            Vector2 gui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (panelRect.Contains(gui)) return;
            if (Input.mousePosition.y < 60f) return; // menu buttons

            Vector3 p = cam.ScreenToWorldPoint(Input.mousePosition);
            if (left)
            {
                world.TargetX = Mathf.Clamp(p.x, world.WallX + 6f, world.Width);
                world.TargetY = Mathf.Clamp(p.y, 1f, 11f);
                world.RoofX = world.TargetX;
                world.RoofY = world.TargetY + 3f;
            }
            else
            {
                world.WallX = Mathf.Clamp(p.x, 6f, world.TargetX - 6f);
                world.WallHeight = Mathf.Clamp(p.y, 2f, 14f);
            }
            MarkWorldChanged();
        }

        void MarkWorldChanged()
        {
            landscapeDirty = true;
            landscapeTimer = 0.12f;
        }

        void BuildLandscape()
        {
            landscapeDirty = false;
            if (landscape == null)
            {
                landscape = new Texture2D(MapWidth, MapHeight, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            var pixels = new Color32[MapWidth * MapHeight];
            var genes = new float[2];
            Color low = new Color32(24, 28, 40, 255);
            for (int y = 0; y < MapHeight; y++)
            for (int x = 0; x < MapWidth; x++)
            {
                genes[0] = x / (MapWidth - 1f);
                genes[1] = y / (MapHeight - 1f);
                var shot = world.Fire(genes);
                float f = LaunchWorld.Fitness(shot);
                Color c = shot.Hit ? Color.Lerp(Accent, Color.white, Mathf.InverseLerp(0.7f, 1f, f) * 0.6f) : Color.Lerp(low, NearColour * 0.8f, f * f);
                pixels[x + y * MapWidth] = c;
            }
            landscape.SetPixels32(pixels);
            landscape.Apply();
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(400f * scale, Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;

            const float minX = -1f, minY = -1.5f, maxY = 17f;
            float maxX = world.Width + 2f;
            float byHeight = (maxY - minY) * 0.5f + 0.5f;
            float byWidth = (maxX - minX) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3((minX + maxX) * 0.5f - (areaCentre - 0.5f) * visibleWidth, (minY + maxY) * 0.5f, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (Camera.current != cam || ga == null || !EnsureMaterial()) return;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            Colour(new Color32(40, 44, 58, 255));
            Rect(-1f, -1.2f, world.Width + 2f, 0f); // ground
            Colour(new Color32(120, 126, 146, 255));
            Rect(world.WallX - world.WallWidth * 0.5f, 0f, world.WallX + world.WallWidth * 0.5f, world.WallHeight);
            Rect(world.RoofX - world.RoofWidth * 0.5f, world.RoofY, world.RoofX + world.RoofWidth * 0.5f, world.RoofY + world.RoofThickness);
            Colour(new Color32(80, 86, 104, 255));
            Rect(world.CannonX - 0.8f, 0f, world.CannonX + 0.8f, world.CannonY);
            GL.End();

            GL.Begin(GL.TRIANGLES);
            Disc(world.TargetX, world.TargetY, world.TargetRadius, new Color32(220, 80, 80, 255));
            Disc(world.TargetX, world.TargetY, world.TargetRadius * 0.66f, new Color32(240, 240, 240, 255));
            Disc(world.TargetX, world.TargetY, world.TargetRadius * 0.33f, new Color32(220, 80, 80, 255));
            GL.End();

            // Trajectories, worst first so the best are drawn on top
            GL.Begin(GL.LINES);
            int step = Mathf.FloorToInt(flightTime / LaunchWorld.TimeStep);
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                Colour(ShotColour(shot, i == 0 ? 0.95f : 0.45f));
                int last = Mathf.Min(step, shot.X.Count - 1);
                for (int k = 1; k <= last; k++)
                {
                    GL.Vertex3(shot.X[k - 1], shot.Y[k - 1], 0f);
                    GL.Vertex3(shot.X[k], shot.Y[k], 0f);
                }
            }

            // Barrel pointing like the best shot of the generation
            if (ga.Population.Count > 0)
            {
                float angle = LaunchWorld.Angle(ga.Population[0].Genes) * Mathf.Deg2Rad;
                Colour(new Color32(200, 205, 220, 255));
                GL.Vertex3(world.CannonX, world.CannonY, 0f);
                GL.Vertex3(world.CannonX + Mathf.Cos(angle) * 1.6f, world.CannonY + Mathf.Sin(angle) * 1.6f, 0f);
            }
            GL.End();

            // Balls
            GL.Begin(GL.QUADS);
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                int k = Mathf.Min(step, shot.X.Count - 1);
                Colour(ShotColour(shot, 1f));
                float half = i == 0 ? 0.22f : 0.15f;
                Rect(shot.X[k] - half, shot.Y[k] - half, shot.X[k] + half, shot.Y[k] + half);
            }
            GL.End();

            GL.PopMatrix();
        }

        static Color ShotColour(Shot shot, float alpha)
        {
            Color c = shot.Hit ? Accent : Color.Lerp(MissColour, NearColour, LaunchWorld.Fitness(shot));
            c.a = alpha;
            return c;
        }

        static void Disc(float x, float y, float radius, Color colour)
        {
            Colour(colour);
            const int segments = 28;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                GL.Vertex3(x, y, 0f);
                GL.Vertex3(x + Mathf.Cos(a0) * radius, y + Mathf.Sin(a0) * radius, 0f);
                GL.Vertex3(x + Mathf.Cos(a1) * radius, y + Mathf.Sin(a1) * radius, 0f);
            }
        }

        /// <summary> GL vertex colours skip the colour space conversion: convert by hand so they look as authored </summary>
        static void Colour(Color c) => GL.Color(QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c);

        static void Rect(float x0, float y0, float x1, float y1)
        {
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x0, y1, 0f);
            GL.Vertex3(x1, y1, 0f);
            GL.Vertex3(x1, y0, 0f);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
            if (ga == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            float top = margin + 40f * scale;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Genetic Algorithm", titleStyle);
            GUILayout.Label("Each shot is an individual with two genes: launch angle and speed. The closer it " +
                            "passes to the bullseye, the fitter it is and the likelier it is to have children.", smallStyle);
            GUILayout.Space(6 * scale);

            GUILayout.Label($"GENERATION {ga.Generation}", headerStyle);
            var best = ga.Population[0];
            GUILayout.Label($"Hits: {hits} / {shots.Count}   ·   best miss: {shots[0].Miss:F2} m", labelStyle);
            GUILayout.Label($"Best: {LaunchWorld.Angle(best.Genes):F1}°  at {LaunchWorld.Speed(best.Genes):F1} m/s   ·   diversity {ga.Diversity():F2}", labelStyle);
            DrawChart(scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("SEARCH SPACE", headerStyle);
            DrawLandscape(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("OPERATORS", headerStyle);
            GUILayout.Label("Selection", labelStyle);
            selection = (SelectionMethod)GUILayout.Toolbar((int)selection, SelectionNames, buttonStyle);
            GUILayout.Label("Crossover", labelStyle);
            crossover = (CrossoverMethod)GUILayout.Toolbar((int)crossover, CrossoverNames, buttonStyle);
            mutationRate = Slider($"Mutation rate  {mutationRate:P0} of genes", mutationRate, 0f, 0.6f);
            mutationStrength = Slider($"Mutation size  {mutationStrength:F2}", mutationStrength, 0.01f, 0.3f);
            populationSize = Mathf.RoundToInt(Slider($"Population  {populationSize}", populationSize, 6f, 80f));
            elites = Mathf.RoundToInt(Slider($"Elites kept unchanged  {elites}", elites, 0f, 5f));

            GUILayout.Space(6 * scale);
            GUILayout.Label("WORLD", headerStyle);
            float wind = Slider($"Wind  {world.Wind:+0.0;-0.0;0} m/s²", world.Wind, -3f, 3f);
            if (!Mathf.Approximately(wind, world.Wind))
            {
                world.Wind = Mathf.Round(wind * 10f) / 10f;
                MarkWorldChanged();
            }
            GUILayout.Label("Left click: move the target   ·   Right click: move and resize the wall", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("RUN", headerStyle);
            flightSpeed = Slider($"Flight speed  ×{flightSpeed:F1}", flightSpeed, 0.5f, 10f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Next generation", buttonStyle)) NextGeneration();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+20 generations", buttonStyle)) FastForward(20);
            if (GUILayout.Button("Restart", buttonStyle)) { seed++; Restart(); }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary> Best and mean fitness of the last generations </summary>
        void DrawChart(float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 80f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            var bestHistory = ga.BestHistory;
            var meanHistory = ga.MeanHistory;
            const int shown = 60;
            int count = Mathf.Min(shown, bestHistory.Count);
            int start = bestHistory.Count - count;
            float column = rect.width / shown;
            for (int i = 0; i < count; i++)
            {
                float x = rect.x + i * column;
                float mean = rect.height * meanHistory[start + i];
                float best = rect.height * bestHistory[start + i];
                GUI.color = MeanColour * new Color(1f, 1f, 1f, 0.7f);
                GUI.DrawTexture(new Rect(x, rect.yMax - mean, Mathf.Max(1f, column - 1f), mean), Texture2D.whiteTexture);
                GUI.color = Accent;
                GUI.DrawTexture(new Rect(x, rect.yMax - best - 1.5f * scale, Mathf.Max(1f, column - 1f), 3f * scale), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            var legend = new GUIStyle(smallStyle) { richText = true, fontStyle = FontStyle.Normal };
            GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(Accent)}>■</color> best fitness   " +
                            $"<color=#{ColorUtility.ToHtmlStringRGB(MeanColour)}>■</color> mean fitness   (last {shown} generations)", legend);
        }

        /// <summary> Fitness of every possible shot (x: angle, y: speed) with the population on top </summary>
        void DrawLandscape(float scale)
        {
            if (landscape == null) BuildLandscape();
            float w = panelRect.width - 34f * scale;
            Rect rect = GUILayoutUtility.GetRect(w, w * MapHeight / MapWidth, GUILayout.ExpandWidth(true));
            GUI.color = Color.white;
            // Texture row 0 (lowest speed) is drawn at the bottom, so speed grows upwards
            GUI.DrawTexture(rect, landscape);

            float dot = 5f * scale;
            for (int i = ga.Population.Count - 1; i >= 0; i--)
            {
                var genes = ga.Population[i].Genes;
                float x = rect.x + genes[0] * rect.width, y = rect.yMax - genes[1] * rect.height;
                GUI.color = i == 0 ? Color.white : new Color(1f, 1f, 1f, 0.75f);
                float size = i == 0 ? dot * 1.6f : dot;
                GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            GUILayout.Label($"Angle {LaunchWorld.MinAngle:F0}°–{LaunchWorld.MaxAngle:F0}° (right)  ·  speed {LaunchWorld.MinSpeed:F0}–{LaunchWorld.MaxSpeed:F0} m/s (up). " +
                            "Green cells hit the target; yellow ones pass close. White dots: this generation.", smallStyle);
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
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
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
