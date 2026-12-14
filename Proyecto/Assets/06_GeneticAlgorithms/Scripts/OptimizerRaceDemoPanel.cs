// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary> Control panel of <see cref="OptimizerRaceDemo"/> (IMGUI): the race table, settings, chart and map </summary>
    public partial class OptimizerRaceDemo
    {
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, cellStyle, smallStyle, headerStyle, buttonStyle, nameStyle;
        float stylesScale = -1f;

        // Map of the search space: score of every turn (x) and elevation (y) at the selected optimizer's best speed
        const int MapSize = 56;
        Texture2D landscape;
        bool landscapeDirty = true;
        float nextLandscape;
        float landscapeSpeed = 0.5f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly string[] SelectionNames = { "Tournament", "Roulette", "Truncation" };
        static readonly string[] ShortNames = { "Random", "Genetic alg.", "Diff. evolution", "Particle swarm", "CMA-ES" };

        static float PanelWidth(float scale) => 420f * scale;
        static float PanelPadding(float scale) => 22f * scale;

        void OnGUI()
        {
            if (optimizers[0] == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Optimizers 3D", titleStyle);
            GUILayout.Label($"Five optimizers aim the same cannon at the target in the yard. Each round they all fire {populationSize} shots and only learn how close each one got.", smallStyle);
            GUILayout.Space(6 * scale);

            GUILayout.Label("THE RACE", headerStyle);
            RaceTable(scale);
            GUILayout.Label("Hit: shots until one went through the target. Bullseye: until one passed within 10 cm of its centre. Click a name to select it; the box shows or hides its shots.", smallStyle);

            GUILayout.Space(4 * scale);
            DrawChart(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label(optimizers[selected].Name.ToUpperInvariant(), headerStyle);
            GUILayout.Label(Description(selected), smallStyle);
            SelectedSettings();

            GUILayout.Space(6 * scale);
            GUILayout.Label("SEARCH SPACE", headerStyle);
            DrawLandscape(scale);

            GUILayout.Space(6 * scale);
            GUILayout.Label("PROBLEM", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Move target", buttonStyle))
            {
                int spot = (System.Array.FindIndex(LaunchWorld3D.TargetSpots, s => s.X == world.Target.X && s.Y == world.Target.Z) + 1) % LaunchWorld3D.TargetSpots.Length;
                world.MoveTarget(LaunchWorld3D.TargetSpots[spot]);
                ProblemChanged();
            }
            if (GUILayout.Button("Restart all", buttonStyle)) Restart();
            GUILayout.EndHorizontal();

            // The obstacles: change one and every optimizer has to look again
            float height = Mathf.Round(Slider(world.WallHeight > 0.01f ? $"High wall height: {world.WallHeight:F1} m" : "High wall height: no wall", world.WallHeight, 0f, 14f) * 2f) / 2f;
            float length = Mathf.Round(Slider($"High wall length: {world.WallLength:F0} m", world.WallLength, 4f, 40f));
            GUILayout.BeginHorizontal();
            bool yardWalls = GUILayout.Toggle(world.YardWalls, " Yard walls");
            bool roof = GUILayout.Toggle(world.Roof, " Roof over the yard");
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(height, world.WallHeight) || !Mathf.Approximately(length, world.WallLength) || yardWalls != world.YardWalls || roof != world.Roof)
            {
                world.WallHeight = height;
                world.WallLength = length;
                world.YardWalls = yardWalls;
                world.Roof = roof;
                world.Rebuild();
                ProblemChanged();
            }
            if (GUILayout.Button("Default obstacles", buttonStyle))
            {
                var defaults = new LaunchWorld3D();
                world.WallHeight = defaults.WallHeight;
                world.WallLength = defaults.WallLength;
                world.YardWalls = world.Roof = true;
                world.MoveWall(defaults.Wall);
                ProblemChanged();
            }

            float windX = Mathf.Round(Slider($"Wind along the field: {world.Wind.X:+0.0;-0.0;0} m/s²", world.Wind.X, -4f, 4f) * 2f) / 2f;
            float windZ = Mathf.Round(Slider($"Wind across the field: {world.Wind.Y:+0.0;-0.0;0} m/s²", world.Wind.Y, -4f, 4f) * 2f) / 2f;
            if (!Mathf.Approximately(windX, world.Wind.X) || !Mathf.Approximately(windZ, world.Wind.Y))
            {
                world.Wind = new NVector2(windX, windZ);
                ProblemChanged();
            }
            int newPopulation = Mathf.RoundToInt(Slider($"Shots per round: {populationSize} (restarts)", populationSize, 8f, 60f) / 2f) * 2;
            if (newPopulation != populationSize)
            {
                populationSize = newPopulation;
                Restart();
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("RUN", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "Play" : "Pause", buttonStyle)) paused = !paused;
            if (GUILayout.Button("Step", buttonStyle)) Step();
            GUILayout.EndHorizontal();
            animate = GUILayout.Toggle(animate, " Watch the shots fly");
            if (animate) flightSpeed = Slider($"Flight speed: ×{flightSpeed:F1}", flightSpeed, 0.5f, 4f);
            else roundsPerSecond = Mathf.Round(Slider($"{roundsPerSecond:F0} rounds per second", roundsPerSecond, 1f, 60f));

            GUILayout.Space(6 * scale);
            GUILayout.Label("CONTROLS", headerStyle);
            GUILayout.Label("Left drag: move the target's yard or the high wall  ·  Left click on the far side: put the target there  ·  Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom  ·  G: the selected optimizer's best shot", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void RaceTable(float scale)
        {
            float inner = panelRect.width - 2f * PanelPadding(scale);
            float toggle = 22f * scale, name = inner * 0.42f, rest = (inner - toggle - name) / 3f;
            GUILayout.BeginHorizontal();
            GUILayout.Label("", smallStyle, GUILayout.Width(toggle + name));
            GUILayout.Label("Best miss", smallStyle, GUILayout.Width(rest));
            GUILayout.Label("Hit", smallStyle, GUILayout.Width(rest));
            GUILayout.Label("Bullseye", smallStyle, GUILayout.Width(rest));
            GUILayout.EndHorizontal();

            for (int i = 0; i < optimizers.Length; i++)
            {
                Optimizer o = optimizers[i];
                GUILayout.BeginHorizontal();
                visible[i] = GUILayout.Toggle(visible[i], "", GUILayout.Width(toggle));
                Color previous = GUI.contentColor;
                GUI.contentColor = Colours[i];
                if (GUILayout.Button(i == selected ? $"> {ShortNames[i]}" : ShortNames[i], nameStyle, GUILayout.Width(name)))
                {
                    selected = i;
                    landscapeDirty = true;
                }
                GUI.contentColor = previous;
                float miss = MissOf(o.BestFitness);
                GUILayout.Label(float.IsInfinity(miss) ? "-" : $"{miss:F2} m", cellStyle, GUILayout.Width(rest));
                GUILayout.Label(firstHit[i] < 0 ? "-" : firstHit[i].ToString(), cellStyle, GUILayout.Width(rest));
                GUILayout.Label(firstBullseye[i] < 0 ? "-" : firstBullseye[i].ToString(), cellStyle, GUILayout.Width(rest));
                GUILayout.EndHorizontal();
            }
        }

        string Description(int index) => index switch
        {
            0 => "New shots at random every round. It learns nothing: the yardstick the others have to beat.",
            1 => "Keeps the best shots, breeds the next round from parents chosen by score (blend crossover) and mutates the children.",
            2 => "Each shot gets a challenger: another shot plus F times the difference between two more. The challenger stays only if it scores better, so steps shrink as the shots close in.",
            3 => "Each shot flies through the search space, pulled towards the best spot it has found and the best spot the swarm has found.",
            _ => "Draws shots from a cloud (an ellipse in the search space), moves it to the best ones and reshapes it along the directions that worked: it learns how the three values interact.",
        };

        void SelectedSettings()
        {
            switch (optimizers[selected])
            {
                case GeneticOptimizer _:
                {
                    int choice = GUILayout.Toolbar((int)gaSelection, SelectionNames, buttonStyle);
                    gaMutationRate = Slider($"Mutation rate: {gaMutationRate:P0}", gaMutationRate, 0f, 0.6f);
                    gaMutationStrength = Slider($"Mutation strength: {gaMutationStrength:F2}", gaMutationStrength, 0.01f, 0.3f);
                    gaSelection = (SelectionMethod)choice;
                    ApplySettings();
                    break;
                }
                case DifferentialEvolution _:
                    deF = Slider($"F (difference scale): {deF:F2}", deF, 0.1f, 1.2f);
                    deCrossover = Slider($"Crossover rate: {deCrossover:P0}", deCrossover, 0f, 1f);
                    ApplySettings();
                    break;
                case ParticleSwarm _:
                    psoInertia = Slider($"Inertia: {psoInertia:F2}", psoInertia, 0.1f, 1f);
                    psoPull = Slider($"Pull towards the bests: {psoPull:F2}", psoPull, 0.2f, 2.5f);
                    ApplySettings();
                    break;
                case CmaEs cma:
                {
                    GUILayout.Label($"Step size σ now: {cma.Sigma:F3}", labelStyle);
                    float newSigma = Mathf.Round(Slider($"Starting σ: {cmaSigma:F2} (restarts)", cmaSigma, 0.05f, 0.6f) * 20f) / 20f;
                    if (!Mathf.Approximately(newSigma, cmaSigma))
                    {
                        cmaSigma = newSigma;
                        Restart();
                    }
                    break;
                }
            }
            GUILayout.Label($"Round {optimizers[selected].Generation}  ·  {optimizers[selected].Evaluations} shots  ·  spread {optimizers[selected].Spread():F3}", labelStyle);
        }

        /// <summary> Best score of each optimizer against the shots it has spent </summary>
        void DrawChart(float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 110f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            int maxEvaluations = 200;
            foreach (Optimizer o in optimizers)
                if (o.EvaluationHistory.Count > 0) maxEvaluations = Mathf.Max(maxEvaluations, o.EvaluationHistory[o.EvaluationHistory.Count - 1]);

            float dot = 2.5f * scale;
            for (int i = 0; i < optimizers.Length; i++)
            {
                if (!visible[i] && i != selected) continue;
                List<float> best = optimizers[i].BestHistory;
                List<int> spent = optimizers[i].EvaluationHistory;
                GUI.color = Colours[i];
                for (int k = 1; k < best.Count; k++)
                {
                    float f0 = Mathf.Max(0f, best[k - 1]), f1 = Mathf.Max(0f, best[k]);
                    Vector2 a = new Vector2(rect.x + rect.width * spent[k - 1] / maxEvaluations, rect.yMax - rect.height * f0);
                    Vector2 b = new Vector2(rect.x + rect.width * spent[k] / maxEvaluations, rect.yMax - rect.height * f1);
                    int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / dot));
                    for (int p = 0; p <= pieces; p++)
                    {
                        Vector2 c = Vector2.Lerp(a, b, p / (float)pieces);
                        GUI.DrawTexture(new Rect(c.x - dot * 0.5f, c.y - dot * 0.5f, dot, dot), Texture2D.whiteTexture);
                    }
                }
            }
            GUI.color = Color.white;
            GUILayout.Label($"Best score (up to 1 on the bullseye) against shots fired, up to {maxEvaluations}", smallStyle);
        }

        /// <summary> Score of every turn and elevation at one speed, with the selected optimizer's shots on top </summary>
        void DrawLandscape(float scale)
        {
            if (landscape == null) BuildLandscape();
            float w = panelRect.width - 34f * scale;
            Rect rect = GUILayoutUtility.GetRect(w, w * 0.6f, GUILayout.ExpandWidth(true));
            GUI.color = Color.white;
            GUI.DrawTexture(rect, landscape);

            float dot = 5f * scale;
            float[][] candidates = CurrentCandidates();
            if (candidates != null)
            {
                foreach (float[] genes in candidates)
                {
                    // Dots fade with the distance between their speed and the speed of the map
                    float near = 1f - Mathf.Clamp01(Mathf.Abs(genes[2] - landscapeSpeed) * 4f);
                    GUI.color = new Color(Colours[selected].r, Colours[selected].g, Colours[selected].b, 0.35f + 0.65f * near);
                    float x = rect.x + genes[0] * rect.width, y = rect.yMax - genes[1] * rect.height;
                    GUI.DrawTexture(new Rect(x - dot * 0.5f, y - dot * 0.5f, dot, dot), Texture2D.whiteTexture);
                }
            }
            float[] best = optimizers[selected].Best;
            if (best != null)
            {
                GUI.color = Color.white;
                float x = rect.x + best[0] * rect.width, y = rect.yMax - best[1] * rect.height, size = dot * 1.8f;
                GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
            GUILayout.Label($"Turn {LaunchWorld3D.MinYaw:F0}°…{LaunchWorld3D.MaxYaw:F0}° (right) · elevation {LaunchWorld3D.MinPitch:F0}°…{LaunchWorld3D.MaxPitch:F0}° (up), " +
                            $"at {LaunchWorld3D.MinSpeed + landscapeSpeed * (LaunchWorld3D.MaxSpeed - LaunchWorld3D.MinSpeed):F1} m/s (the best shot's speed). " +
                            "Green hits; yellow passes close, blue misses by more. Dots: this round's shots, faint when their speed is far from the map's; white: the best.", smallStyle);
        }

        float[][] CurrentCandidates()
        {
            if (!roundOpen || shots[selected] == null) return null;
            var list = new List<float[]>(optimizers[selected].Ask());
            return list.ToArray();
        }

        /// <summary> Scores the map: one simulated shot per pixel (about three thousand), so at most twice a second </summary>
        void BuildLandscape()
        {
            landscapeDirty = false;
            nextLandscape = Time.unscaledTime + 0.5f;
            if (landscape == null)
            {
                landscape = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            float[] best = optimizers[selected]?.Best;
            landscapeSpeed = best != null ? best[2] : 0.5f;
            var pixels = new Color32[MapSize * MapSize];
            var genes = new float[3];
            Color low = new Color32(20, 24, 36, 255), mid = new Color32(60, 70, 130, 255), near = new Color32(235, 200, 80, 255);
            for (int y = 0; y < MapSize; y++)
            {
                for (int x = 0; x < MapSize; x++)
                {
                    genes[0] = x / (MapSize - 1f);
                    genes[1] = y / (MapSize - 1f);
                    genes[2] = landscapeSpeed;
                    Shot3D shot = world.Fire(genes);
                    float f = LaunchWorld3D.Fitness(shot);
                    // Brighter the closer the shot passed: a ramp over the first 25 m of miss, so the walls and the roof show as dark bands
                    float closeness = 1f - Mathf.Clamp01(shot.Miss / 25f);
                    pixels[x + y * MapSize] = shot.Hit
                        ? Color.Lerp(Accent, Color.white, Mathf.InverseLerp(0.7f, 1f, f) * 0.6f)
                        : closeness < 0.5f ? Color.Lerp(low, mid, closeness * 2f) : Color.Lerp(mid, near, (closeness - 0.5f) * 2f);
                }
            }
            landscape.SetPixels32(pixels);
            landscape.Apply();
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
            cellStyle = new GUIStyle(labelStyle) { wordWrap = false };
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            nameStyle = Label(15, scale, FontStyle.Bold, Color.white);
            nameStyle.wordWrap = false;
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
