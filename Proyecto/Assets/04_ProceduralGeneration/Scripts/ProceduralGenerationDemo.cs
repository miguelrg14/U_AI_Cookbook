// Miguel Rodríguez Gallego
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.ProceduralGeneration
{
    /// <summary>
    ///     Three ways to generate a map, side by side, drawn live with GL:
    ///     <list type="bullet">
    ///         <item>Noise: every cell is a function of its coordinates (fractal Perlin noise cut into biomes)</item>
    ///         <item>Caves: a cellular automaton smooths random rock into caverns, one generation at a time</item>
    ///         <item>Wave function collapse: road tiles are fixed one by one, each choice ruling out what can't fit next
    ///               to it, until the whole map is a connected road network</item>
    ///     </list>
    ///     The panel on the right switches between them, exposes their parameters and explains what is happening.
    /// </summary>
    public class ProceduralGenerationDemo : MonoBehaviour
    {
        enum Mode { Noise, Caves, Wfc }

        static readonly string[] ModeNames = { "Noise", "Caves", "WFC" };

        const int MapWidth = 64, MapHeight = 40;
        const int TileWidth = 40, TileHeight = 25;

        Mode mode = Mode.Noise;
        int seed = 1;

        // Noise
        NoiseTerrain noise;
        float[,] heights;
        Biome[,] biomes;
        float featureSize = 22f;
        int octaves = 4;
        float persistence = 0.5f;
        bool island = true;
        bool showHeight;

        // Caves
        CaveAutomaton caves;
        float caveFill = 0.46f;
        bool caveRunning = true;
        float caveTimer;
        const int CaveTargetIterations = 6;
        const float CaveStepDelay = 0.45f;

        // Wave function collapse
        WaveFunctionCollapse wfc;
        bool wfcRunning = true;
        float wfcSpeed = 120f; // observations per second
        float wfcBudget;
        float wfcFinishedTime = -1f;
        bool wfcAutoRestart = true;

        // Rendering
        Camera cam;
        Material lineMaterial;
        Vector2Int hovered = new Vector2Int(-1, -1);

        // UI
        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        float stylesScale = -1f;
        static readonly Color Accent = CookbookSkin.Accent;

        static readonly Color[] BiomeColours =
        {
            new Color32(46, 98, 168, 255),   // water
            new Color32(222, 204, 146, 255), // sand
            new Color32(112, 170, 84, 255),  // grass
            new Color32(52, 112, 66, 255),   // forest
            new Color32(132, 126, 122, 255), // mountain
        };
        static readonly Color RockColour = new Color32(54, 57, 70, 255);
        static readonly Color FloorColour = new Color32(186, 168, 132, 255);
        static readonly Color FloorEdgeColour = new Color32(150, 134, 104, 255);
        static readonly Color GroundColour = new Color32(66, 108, 72, 255);
        static readonly Color RoadColour = new Color32(214, 214, 220, 255);
        static readonly Color UndecidedColour = new Color32(30, 34, 48, 255);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            Regenerate();
        }

        // ---------------------------------------------------------------- generation

        void Regenerate()
        {
            switch (mode)
            {
                case Mode.Noise: BuildNoise(); break;
                case Mode.Caves: RestartCaves(); break;
                case Mode.Wfc: RestartWfc(); break;
            }
        }

        void BuildNoise()
        {
            noise = new NoiseTerrain(MapWidth, MapHeight, seed)
            {
                FeatureSize = featureSize,
                Octaves = octaves,
                Persistence = persistence,
                Island = island,
            };
            heights = noise.Heights(octaves);
            biomes = new Biome[MapWidth, MapHeight];
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
                biomes[x, y] = NoiseTerrain.BiomeAt(heights[x, y]);
        }

        void RestartCaves()
        {
            caves = new CaveAutomaton(MapWidth, MapHeight, seed) { Fill = caveFill };
            caves.Randomize();
            caveRunning = true;
            caveTimer = CaveStepDelay * 1.5f; // let the random start be seen first
        }

        void RestartWfc()
        {
            wfc = new WaveFunctionCollapse(TileWidth, TileHeight, seed);
            wfcBudget = 0f;
            wfcFinishedTime = -1f;
        }

        void NewSeed()
        {
            seed = Random.Range(1, 100000);
            Regenerate();
        }

        void Update()
        {
            UpdateHover();

            if (mode == Mode.Caves && caveRunning && caves != null)
            {
                caveTimer -= Time.deltaTime;
                if (caveTimer <= 0f)
                {
                    caves.Step();
                    caveTimer = CaveStepDelay;
                    if (caves.Iteration >= CaveTargetIterations) caveRunning = false;
                }
            }

            if (mode == Mode.Wfc && wfc != null)
            {
                if (wfcRunning && wfc.Status == WfcStatus.Running)
                {
                    wfcBudget += wfcSpeed * Time.deltaTime;
                    int steps = Mathf.Min((int)wfcBudget, 5000);
                    wfcBudget -= steps;
                    for (int i = 0; i < steps && wfc.Status == WfcStatus.Running; i++) wfc.Step();
                }

                if (wfc.Status != WfcStatus.Running)
                {
                    if (wfcFinishedTime < 0f) wfcFinishedTime = Time.time;
                    // A contradiction restarts at once; a finished map stays a moment so it can be seen
                    float wait = wfc.Status == WfcStatus.Contradiction ? 0.3f : 4f;
                    if (wfcRunning && wfcAutoRestart && Time.time - wfcFinishedTime > wait)
                    {
                        seed++;
                        RestartWfc();
                    }
                }
            }
        }

        void UpdateHover()
        {
            hovered = new Vector2Int(-1, -1);
            if (cam == null || panelRect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y))) return;
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            int x = Mathf.FloorToInt(world.x + 0.5f), y = Mathf.FloorToInt(-world.y + 0.5f);
            var (width, height) = GridSize();
            if (x >= 0 && y >= 0 && x < width && y < height) hovered = new Vector2Int(x, y);
        }

        (int width, int height) GridSize() => mode == Mode.Wfc ? (TileWidth, TileHeight) : (MapWidth, MapHeight);

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            var (columns, rows) = GridSize();

            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(400f * scale, Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 3f;

            // Half height that fits the grid vertically and in the free width left of the panel
            float byHeight = (rows + margin) * 0.5f;
            float byWidth = (columns + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            float centreX = (columns - 1) * 0.5f;
            float centreY = -(rows - 1) * 0.5f;
            cam.transform.position = new Vector3(centreX - (areaCentre - 0.5f) * visibleWidth, centreY, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (Camera.current != cam || !EnsureMaterial()) return;

            lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);
            switch (mode)
            {
                case Mode.Noise: DrawNoise(); break;
                case Mode.Caves: DrawCaves(); break;
                case Mode.Wfc: DrawWfc(); break;
            }
            GL.End();

            if (hovered.x >= 0)
            {
                GL.Begin(GL.LINES);
                Colour(new Color(1f, 1f, 1f, 0.9f));
                Outline(new Vector3(hovered.x, -hovered.y), 0.5f);
                GL.End();
            }
            GL.PopMatrix();
        }

        void DrawNoise()
        {
            if (heights == null) return;
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
            {
                float h = heights[x, y];
                Color colour = showHeight
                    ? new Color(h, h, h)
                    : BiomeColours[(int)biomes[x, y]] * (0.82f + 0.36f * h);
                colour.a = 1f;
                Colour(colour);
                Quad(new Vector3(x, -y), 0.5f);
            }
        }

        void DrawCaves()
        {
            if (caves == null) return;
            for (int x = 0; x < MapWidth; x++)
            for (int y = 0; y < MapHeight; y++)
            {
                Colour(caves.IsRock(x, y) ? RockColour : caves.RockNeighbours(x, y) > 0 ? FloorEdgeColour : FloorColour);
                Quad(new Vector3(x, -y), 0.5f);
            }
        }

        void DrawWfc()
        {
            if (wfc == null) return;
            for (int x = 0; x < TileWidth; x++)
            for (int y = 0; y < TileHeight; y++)
            {
                var c = new Vector3(x, -y);
                int tile = wfc.TileAt(x, y);
                if (tile < 0)
                {
                    // Undecided: the fewer options left, the brighter, so the front of the collapse glows
                    int count = wfc.OptionCount(x, y);
                    float certainty = count == 0 ? 1f : 1f - (count - 1) / (float)(WaveFunctionCollapse.TileCount - 1);
                    Colour(count == 0 ? new Color(0.8f, 0.2f, 0.25f) : Color.Lerp(UndecidedColour, new Color(0.25f, 0.42f, 0.55f), certainty * certainty));
                    Quad(c, 0.47f);
                    continue;
                }

                Colour(GroundColour);
                Quad(c, 0.5f);
                DrawRoad(c, tile);
            }

            var (lx, ly) = wfc.LastObserved;
            if (lx >= 0 && wfc.Status == WfcStatus.Running)
            {
                Colour(new Color(1f, 0.85f, 0.3f, 0.55f));
                Quad(new Vector3(lx, -ly), 0.5f);
            }
        }

        static void DrawRoad(Vector3 c, int tile)
        {
            if (tile == 0) return;
            const float half = 0.17f;
            Colour(RoadColour);
            Rect(c.x - half, c.y - half, c.x + half, c.y + half);
            if ((tile & WaveFunctionCollapse.North) != 0) Rect(c.x - half, c.y, c.x + half, c.y + 0.5f);
            if ((tile & WaveFunctionCollapse.South) != 0) Rect(c.x - half, c.y - 0.5f, c.x + half, c.y);
            if ((tile & WaveFunctionCollapse.East) != 0) Rect(c.x, c.y - half, c.x + 0.5f, c.y + half);
            if ((tile & WaveFunctionCollapse.West) != 0) Rect(c.x - 0.5f, c.y - half, c.x, c.y + half);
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

        static void Quad(Vector3 c, float half) => Rect(c.x - half, c.y - half, c.x + half, c.y + half);

        static void Outline(Vector3 c, float half)
        {
            Vector3 a = c + new Vector3(-half, -half), b = c + new Vector3(-half, half), d = c + new Vector3(half, half), e = c + new Vector3(half, -half);
            GL.Vertex(a); GL.Vertex(b);
            GL.Vertex(b); GL.Vertex(d);
            GL.Vertex(d); GL.Vertex(e);
            GL.Vertex(e); GL.Vertex(a);
        }

        bool EnsureMaterial()
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            return lineMaterial != null;
        }

        // ---------------------------------------------------------------- panel (IMGUI)

        void OnGUI()
        {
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

            GUILayout.Label("Procedural Generation", titleStyle);
            GUILayout.Label("Three ways to make a map from rules instead of drawing it. Pick one and play with its knobs.", smallStyle);
            GUILayout.Space(8 * scale);

            GUILayout.Label("GENERATOR", headerStyle);
            int newMode = GUILayout.Toolbar((int)mode, ModeNames, buttonStyle);
            if (newMode != (int)mode)
            {
                mode = (Mode)newMode;
                Regenerate();
            }
            GUILayout.Space(6 * scale);

            switch (mode)
            {
                case Mode.Noise: NoisePanel(scale); break;
                case Mode.Caves: CavesPanel(scale); break;
                case Mode.Wfc: WfcPanel(scale); break;
            }

            GUILayout.Space(6 * scale);
            GUILayout.Label("UNDER THE CURSOR", headerStyle);
            GUILayout.Label(HoverText(), labelStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void NoisePanel(float scale)
        {
            GUILayout.Label("Every cell asks the noise function for a height at its coordinates and gets a biome from it. " +
                            "No cell looks at any other: the smooth shapes come from the noise itself.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label("PARAMETERS", headerStyle);
            bool changed = false;
            float newSize = Slider($"Feature size  {featureSize:F0} cells", featureSize, 6f, 48f);
            int newOctaves = Mathf.RoundToInt(Slider($"Octaves  {octaves}", octaves, 1f, 7f));
            float newPersistence = Slider($"Persistence  {persistence:F2}", persistence, 0.2f, 0.8f);
            bool newIsland = GUILayout.Toggle(island, " Island: lower the edges");
            showHeight = GUILayout.Toggle(showHeight, " Show the raw height instead of biomes");
            if (!Mathf.Approximately(newSize, featureSize) || newOctaves != octaves || !Mathf.Approximately(newPersistence, persistence) || newIsland != island)
            {
                featureSize = Mathf.Round(newSize);
                octaves = newOctaves;
                persistence = newPersistence;
                island = newIsland;
                changed = true;
            }
            if (GUILayout.Button("New seed", buttonStyle)) { NewSeed(); changed = false; }
            if (changed) BuildNoise();

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULT", headerStyle);
            DrawComposition(scale);
            GUILayout.Label("Octave 1 gives the continents; each extra octave adds detail twice as small and " +
                            "'persistence' times as strong. Try 1 octave, then 7.", smallStyle);
        }

        void CavesPanel(float scale)
        {
            GUILayout.Label("Start from random rock. Each generation, a cell becomes rock if more than 4 of its 8 " +
                            "neighbours are rock and floor if fewer than 4. Noise melts into caverns in a few steps.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label("PARAMETERS", headerStyle);
            float newFill = Slider($"Initial rock  {caveFill:P0}", caveFill, 0.3f, 0.6f);
            if (!Mathf.Approximately(newFill, caveFill))
            {
                caveFill = newFill;
                RestartCaves();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(caveRunning ? "Pause" : "Play", buttonStyle))
            {
                caveRunning = !caveRunning;
                if (caveRunning && caves.Iteration >= CaveTargetIterations) RestartCaves();
            }
            if (GUILayout.Button("Step", buttonStyle)) { caveRunning = false; caves.Step(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Random start", buttonStyle)) { caveRunning = false; caves.Fill = caveFill; caves.Randomize(); }
            if (GUILayout.Button("New seed", buttonStyle)) NewSeed();
            GUILayout.EndHorizontal();

            GUILayout.Space(6 * scale);
            GUILayout.Label("RESULT", headerStyle);
            GUILayout.Label($"Generation {caves.Iteration}   ·   rock {caves.RockShare():P0}", labelStyle);
            GUILayout.Label("Below ~40% rock the caves open into one big space; above ~52% they close into " +
                            "separate pockets. The darker floor marks cells that touch a wall.", smallStyle);
        }

        void WfcPanel(float scale)
        {
            GUILayout.Label("Each cell can be any of 16 road tiles. A road on a side must meet a road on the " +
                            "neighbour's side. Each step fixes the most certain cell and removes what no longer fits around it.", smallStyle);
            GUILayout.Space(4 * scale);

            GUILayout.Label("SPEED", headerStyle);
            float logSpeed = Slider($"{wfcSpeed:N0} cells / second", Mathf.Log10(wfcSpeed), 0f, 3.5f);
            wfcSpeed = Mathf.Round(Mathf.Pow(10f, logSpeed));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(wfcRunning ? "Pause" : "Play", buttonStyle)) wfcRunning = !wfcRunning;
            if (GUILayout.Button("Step", buttonStyle)) { wfcRunning = false; wfc.Step(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart", buttonStyle)) RestartWfc();
            if (GUILayout.Button("New seed", buttonStyle)) NewSeed();
            GUILayout.EndHorizontal();
            wfcAutoRestart = GUILayout.Toggle(wfcAutoRestart, " Start a new map when one is finished");

            GUILayout.Space(6 * scale);
            GUILayout.Label("PROGRESS", headerStyle);
            int total = TileWidth * TileHeight;
            Rect bar = GUILayoutUtility.GetRect(10f, 10f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = Accent;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * wfc.Decided / total, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string status = wfc.Status switch
            {
                WfcStatus.Done => "Done: every road is connected",
                WfcStatus.Contradiction => "Contradiction: a cell ran out of tiles, starting over",
                _ => $"{wfc.Decided} / {total} cells decided",
            };
            GUILayout.Label(status, labelStyle);
            GUILayout.Label($"Tile options ruled out: {wfc.Eliminations:N0}", labelStyle);
            GUILayout.Label("Brighter blue = fewer tiles left (lower entropy), so the next choice is always on the edge of what is " +
                            "already built. The yellow cell is the last one chosen.", smallStyle);
        }

        /// <summary> Share of each biome as a stacked bar with a legend </summary>
        void DrawComposition(float scale)
        {
            var shares = Biomes.Composition(biomes);
            Rect bar = GUILayoutUtility.GetRect(10f, 14f * scale, GUILayout.ExpandWidth(true));
            float x = bar.x;
            for (int i = 0; i < Biomes.Count; i++)
            {
                float w = bar.width * shares[i];
                GUI.color = BiomeColours[i];
                GUI.DrawTexture(new Rect(x, bar.y, w, bar.height), Texture2D.whiteTexture);
                x += w;
            }
            GUI.color = Color.white;

            var line = new System.Text.StringBuilder();
            for (int i = 0; i < Biomes.Count; i++)
            {
                if (i > 0) line.Append("   ");
                line.Append($"<color=#{ColorUtility.ToHtmlStringRGB(BiomeColours[i])}>■</color> {Biomes.Names[i]} {shares[i]:P0}");
            }
            var rich = new GUIStyle(smallStyle) { richText = true, fontStyle = FontStyle.Normal };
            GUILayout.Label(line.ToString(), rich);
        }

        string HoverText()
        {
            if (hovered.x < 0) return "Point at a cell.";
            int x = hovered.x, y = hovered.y;
            switch (mode)
            {
                case Mode.Noise:
                    return $"({x}, {y})   height {heights[x, y]:F2}   ·   {Biomes.Names[(int)biomes[x, y]]}";
                case Mode.Caves:
                    return $"({x}, {y})   {(caves.IsRock(x, y) ? "rock" : "floor")}   ·   {caves.RockNeighbours(x, y)} rock neighbours";
                default:
                    int count = wfc.OptionCount(x, y);
                    return count == 1
                        ? $"({x}, {y})   decided: {TileName(wfc.TileAt(x, y))}"
                        : $"({x}, {y})   {count} tiles still possible   ·   entropy {wfc.Entropy(x, y):F2}";
            }
        }

        static string TileName(int tile) => WaveFunctionCollapse.BitCount(tile) switch
        {
            0 => "open ground",
            1 => "dead end",
            2 => tile == (WaveFunctionCollapse.North | WaveFunctionCollapse.South) || tile == (WaveFunctionCollapse.East | WaveFunctionCollapse.West) ? "straight road" : "corner",
            3 => "T junction",
            _ => "crossroads",
        };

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
