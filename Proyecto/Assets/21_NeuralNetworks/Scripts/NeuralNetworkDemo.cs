// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.NeuralNetworks
{
    /// <summary>
    ///     A network learns by backpropagation in front of you. In "Digits" it learns to read numbers and then reads the ones
    ///     you draw; in "Points" it splits a square into two colours, and every neuron shows the part of the job it does.
    /// </summary>
    public class NeuralNetworkDemo : MonoBehaviour
    {
        enum Mode { Digits, Points }

        const int FieldSide = 40;
        const float BudgetMs = 11f;
        static readonly Color Blue = new Color(0.36f, 0.66f, 1f), Orange = new Color(1f, 0.6f, 0.28f), Dark = new Color(0.09f, 0.1f, 0.14f);
        static readonly Color Good = new Color(0.43f, 0.8f, 0.65f), Bad = new Color(0.95f, 0.4f, 0.36f);
        static readonly int[][] DigitSizes = { new[] { 16 }, new[] { 40, 24 }, new[] { 60, 32, 16 } };
        static readonly string[] DigitSizeNames = { "16", "40 · 24", "60 · 32 · 16" };
        static readonly int[][] PointSizes = { new[] { 3 }, new[] { 8 }, new[] { 8, 8 }, new[] { 8, 8, 6 } };
        static readonly string[] PointSizeNames = { "3", "8", "8 · 8", "8 · 8 · 6" };

        Mode mode = Mode.Digits;
        Pattern pattern = Pattern.Spirals;
        Activation activation = Activation.Tanh;
        Method method = Method.Adam;
        int size = 1, seed = 1;
        float rate = 0.002f, batches = 1f, wildness = 1f;
        bool running = true;

        Network network;
        Trainer trainer;
        PointExamples points;
        DigitExamples digits;
        float batchDebt;
        readonly List<float> history = new List<float>();
        float nextHistory;

        // The canvas: what the player has drawn, or a digit of its own when nobody draws
        readonly List<Vector2[]> strokes = new List<Vector2[]>();
        readonly List<Vector2> stroke = new List<Vector2>();
        readonly float[] seen = new float[Digits.Pixels];
        readonly System.Random showcase = new System.Random(5);
        bool drawn, drawing;
        float nextShow;
        float[] evidence;
        readonly float[] answer = new float[10];

        struct Card { public Texture2D Picture; public int Label, Answer; }
        readonly Card[] cards = new Card[14];
        int nextCard;
        float cardTimer;

        Texture2D seenTexture, evidenceTexture, weights, field;
        Color32[] weightPixels, fieldPixels;
        float nextRefresh;
        Rect[][] nodes;
        readonly float[] probe = new float[2];

        Rect panelRect;
        Vector2 scroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle, centred, big;
        float stylesScale = -1f;
        Material lineMaterial;

        void Start()
        {
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color32(17, 19, 27, 255);
            }
            seenTexture = Picture(Digits.Side, FilterMode.Point);
            evidenceTexture = Picture(Digits.Side, FilterMode.Bilinear);
            for (int i = 0; i < cards.Length; i++) cards[i] = new Card { Picture = Picture(Digits.Side, FilterMode.Bilinear), Label = -1 };
            Restart();
        }

        static Texture2D Picture(int side, FilterMode filter) => Picture(side, side, filter);
        static Texture2D Picture(int width, int height, FilterMode filter) =>
            new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };

        void OnDestroy()
        {
            foreach (var c in cards) Destroy(c.Picture);
            Destroy(seenTexture); Destroy(evidenceTexture); Destroy(weights); Destroy(field);
        }

        // ---------------------------------------------------------------- training

        void SwitchTo(Mode next)
        {
            mode = next;
            size = next == Mode.Digits ? 1 : 2;
            rate = next == Mode.Digits ? 0.002f : 0.01f;
            batches = next == Mode.Digits ? 1f : 4f;
            method = Method.Adam;
            points = null;
            Restart();
        }

        void Restart()
        {
            int[] hidden = mode == Mode.Digits ? DigitSizes[size] : PointSizes[size];
            var sizes = new int[hidden.Length + 2];
            sizes[0] = mode == Mode.Digits ? Digits.Pixels : 2;
            for (int i = 0; i < hidden.Length; i++) sizes[i + 1] = hidden[i];
            sizes[sizes.Length - 1] = mode == Mode.Digits ? 10 : 2;
            network = new Network(seed, activation, sizes);

            IExamples examples;
            if (mode == Mode.Digits) examples = digits = new DigitExamples { Wildness = wildness };
            else examples = points = points ?? new PointExamples(pattern, 260, 3);
            trainer = new Trainer(network, examples, method, rate, seed) { Batch = mode == Mode.Digits ? 32 : 16 };
            // Small weights: the same right answers, and the pictures of the first layer can be understood
            trainer.Optimizer.Decay = mode == Mode.Digits ? 1f : 0f;

            history.Clear();
            history.Add(trainer.Right);
            nextHistory = 0f; batchDebt = 0f; nextRefresh = 0f;
            for (int i = 0; i < cards.Length; i++) cards[i].Label = -1;

            int tiles = 0;
            for (int l = 1; l < network.Layers; l++) tiles = Mathf.Max(tiles, network.Sizes[l]);
            int side = mode == Mode.Digits ? Digits.Side : FieldSide;
            int rows = mode == Mode.Digits ? 1 : network.Layers - 1;
            Destroy(weights);
            weights = Picture(tiles * side, rows * side, FilterMode.Bilinear);
            weightPixels = new Color32[tiles * side * rows * side];
            if (field == null) { field = Picture(FieldSide, FilterMode.Bilinear); fieldPixels = new Color32[FieldSide * FieldSide]; }
        }

        void Update()
        {
            if (running)
            {
                batchDebt = Mathf.Min(batchDebt + batches * Time.deltaTime * 60f, batches * 3f + 1f);
                var watch = Stopwatch.StartNew();
                while (batchDebt >= 1f && watch.Elapsed.TotalMilliseconds < BudgetMs)
                {
                    trainer.TrainBatch();
                    batchDebt -= 1f;
                    if (mode == Mode.Digits && Time.time > cardTimer) KeepCard();
                }
                if (Time.time > nextHistory) { nextHistory = Time.time + 0.25f; history.Add(trainer.Right); }
            }

            if (mode == Mode.Digits)
            {
                if (!drawn && !drawing && Time.time > nextShow)
                {
                    nextShow = Time.time + 1.6f;
                    Digits.Make(showcase, showcase.Next(10), seen, wildness);
                }
                Read();
            }
            if (Time.time > nextRefresh)
            {
                nextRefresh = Time.time + 0.1f;
                if (mode == Mode.Digits) PaintWeights(); else PaintField();
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.C)) Clear();
            if (Input.GetKeyDown(KeyCode.P)) running = !running;
            if (Input.GetKeyDown(KeyCode.R)) Restart();
#endif
        }

        void KeepCard()
        {
            cardTimer = Time.time + 0.28f;
            ref Card card = ref cards[nextCard];
            nextCard = (nextCard + 1) % cards.Length;
            card.Label = trainer.LastLabel; card.Answer = trainer.LastAnswer;
            Paint(card.Picture, trainer.Input, Color.white);
        }

        static void Paint(Texture2D texture, float[] pixels, Color ink)
        {
            var colors = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) colors[i] = Color.Lerp(Dark, ink, pixels[i]);
            texture.SetPixels32(colors);
            texture.Apply(false);
        }

        // ---------------------------------------------------------------- reading what is on the canvas

        void Read()
        {
            int best = trainer.Ask(seen);
            trainer.Probabilities.CopyTo(answer, 0);
            evidence = trainer.Evidence(seen, best); // it leaves the outputs of this digit in the network, for the diagram
            float max = 1e-6f;
            for (int i = 0; i < evidence.Length; i++) max = Mathf.Max(max, Mathf.Abs(evidence[i]));

            Paint(seenTexture, seen, Color.white);
            var colors = new Color32[Digits.Pixels];
            for (int i = 0; i < colors.Length; i++)
            {
                float e = evidence[i] / max;
                colors[i] = Color.Lerp(Color.Lerp(Dark, new Color(0.35f, 0.37f, 0.44f), seen[i]), e > 0f ? Blue : Orange, Mathf.Abs(e) * 0.9f);
            }
            evidenceTexture.SetPixels32(colors);
            evidenceTexture.Apply(false);
        }

        void Clear()
        {
            strokes.Clear(); stroke.Clear();
            drawn = drawing = false;
            nextShow = 0f;
        }

        void Redraw()
        {
            var all = new List<Vector2[]>(strokes);
            if (stroke.Count > 0) all.Add(stroke.ToArray());
            Digits.Draw(all, seen, 1.05f);
        }

        void HandleCanvas(Rect rect)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
            {
                if (e.button == 1) { Clear(); e.Use(); return; }
                if (!drawn) { strokes.Clear(); drawn = true; }
                drawing = true;
                stroke.Clear();
                AddPoint(rect, e.mousePosition);
                e.Use();
            }
            else if (drawing && e.type == EventType.MouseDrag) { AddPoint(rect, e.mousePosition); e.Use(); }
            else if (drawing && e.rawType == EventType.MouseUp)
            {
                drawing = false;
                strokes.Add(stroke.ToArray());
                stroke.Clear();
                Redraw();
            }
        }

        void AddPoint(Rect rect, Vector2 mouse)
        {
            var p = new Vector2(Mathf.Clamp01((mouse.x - rect.x) / rect.width), 1f - Mathf.Clamp01((mouse.y - rect.y) / rect.height));
            if (stroke.Count > 0 && (stroke[stroke.Count - 1] - p).sqrMagnitude < 0.0001f) return;
            stroke.Add(p);
            Redraw();
        }

        // ---------------------------------------------------------------- textures of the diagram

        static Color Sign(float value) => value >= 0f ? Color.Lerp(Dark, Blue, value) : Color.Lerp(Dark, Orange, -value);

        /// <summary> What each neuron of the first layer looks for: its weights, laid out like the picture they multiply </summary>
        void PaintWeights()
        {
            int count = network.Sizes[1], side = Digits.Side, width = weights.width;
            float[] w = network.Weights[0];
            for (int n = 0; n < count; n++)
            {
                float max = 1e-6f;
                for (int i = 0; i < Digits.Pixels; i++) max = Mathf.Max(max, Mathf.Abs(w[n * Digits.Pixels + i]));
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                        weightPixels[y * width + n * side + x] = Sign(w[n * Digits.Pixels + y * side + x] / max);
            }
            weights.SetPixels32(weightPixels);
            weights.Apply(false);
        }

        /// <summary> Asks the network about every point of the square, and keeps what each neuron answered </summary>
        void PaintField()
        {
            int width = weights.width;
            for (int y = 0; y < FieldSide; y++)
                for (int x = 0; x < FieldSide; x++)
                {
                    probe[0] = (x + 0.5f) / FieldSide * 2f - 1f; probe[1] = (y + 0.5f) / FieldSide * 2f - 1f;
                    trainer.Ask(probe);
                    float sure = trainer.Probabilities[1] * 2f - 1f;
                    fieldPixels[y * FieldSide + x] = Color.Lerp(Dark, sure > 0f ? Blue : Orange, 0.15f + 0.6f * Mathf.Abs(sure));
                    for (int l = 1; l < network.Layers; l++)
                        for (int n = 0; n < network.Sizes[l]; n++)
                        {
                            float v = network.Outputs[l][n];
                            if (l == network.Layers - 1) v = trainer.Probabilities[n] * 2f - 1f;
                            else if (activation == Activation.Sigmoid) v = v * 2f - 1f;
                            weightPixels[((l - 1) * FieldSide + y) * width + n * FieldSide + x] = Sign(Mathf.Clamp(v, -1f, 1f));
                        }
                }
            field.SetPixels32(fieldPixels); field.Apply(false);
            weights.SetPixels32(weightPixels); weights.Apply(false);
        }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (trainer == null) return;
            float scale = OverlayScale.Current;
            GUI.skin = CookbookSkin.Get(scale);
            BuildStyles(scale);

            float margin = 12f * scale, top = margin + 40f * scale;
            float width = Mathf.Min(400f * scale, Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);
            // Next to the help panel while it is open, unless the window is too narrow for both
            float left = HelpSpace.Right > 0f && panelRect.x - HelpSpace.Right > 620f * scale ? HelpSpace.Right : 0f;
            var area = new Rect(left + margin * 2f, margin * 2f, panelRect.x - left - margin * 4f, Screen.height - margin * 4f - 44f * scale);

            if (mode == Mode.Digits) DrawDigits(area, scale); else DrawPoints(area, scale);
            DrawPanel(scale);
        }

        void DrawDigits(Rect area, float scale)
        {
            float strip = area.height * 0.13f, gap = 14f * scale;
            float canvas = Mathf.Min(area.width * 0.29f, (area.height - strip) * 0.5f);
            float y = area.y;
            GUI.Label(new Rect(area.x, y, canvas, 24 * scale), drawn ? "YOUR DIGIT" : "DRAW A DIGIT HERE", headerStyle);
            y += 26 * scale;
            var rect = new Rect(area.x, y, canvas, canvas);
            HandleCanvas(rect);
            Fill(rect, Dark);
            Frame(rect, drawn ? Good : new Color(1f, 1f, 1f, 0.3f), 2f * scale);
            if (drawn || drawing) DrawStrokes(rect, scale);
            else { GUI.color = new Color(1f, 1f, 1f, 0.45f); GUI.DrawTexture(Shrink(rect, 3f * scale), seenTexture); GUI.color = Color.white; }

            y = rect.yMax + gap;
            float half = (canvas - gap) * 0.5f;
            GUI.Label(new Rect(area.x, y, half, 40 * scale), "What it sees", smallStyle);
            GUI.Label(new Rect(area.x + half + gap, y, half, 40 * scale), "What convinces it", smallStyle);
            y += 24 * scale;
            GUI.DrawTexture(new Rect(area.x, y, half, half), seenTexture);
            GUI.DrawTexture(new Rect(area.x + half + gap, y, half, half), evidenceTexture);
            y += half + 4 * scale;
            GUI.Label(new Rect(area.x, y, canvas, 60 * scale), "Blue: more ink there would make it surer. Orange: less sure.", smallStyle);

            var diagram = new Rect(rect.xMax + gap * 2.5f, area.y, area.xMax - rect.xMax - gap * 2.5f, area.height - strip - gap * 2f);
            LayDigits(diagram, scale);
            if (Event.current.type == EventType.Repaint) { DrawLinks(scale, 260); DrawDigitNodes(diagram, scale); }

            // The last examples it trained on
            float cell = Mathf.Min(strip - 24 * scale, area.width / cards.Length - 6 * scale), cy = area.yMax - cell;
            GUI.Label(new Rect(area.x, cy - 24 * scale, area.width, 24 * scale), "IT TRAINS WITH THESE (and its answer to each, before learning from it)", headerStyle);
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[(nextCard + i) % cards.Length];
                if (card.Label < 0) continue;
                var r = new Rect(area.x + i * (cell + 6 * scale), cy, cell, cell);
                GUI.DrawTexture(r, card.Picture);
                bool right = card.Label == card.Answer;
                Frame(r, right ? Good : Bad, 2f * scale);
                GUI.color = right ? Good : Bad;
                GUI.Label(new Rect(r.x + 4 * scale, r.y, cell, 24 * scale), card.Answer.ToString(), labelStyle);
                GUI.color = Color.white;
            }
        }

        void LayDigits(Rect area, float scale)
        {
            // First layer in a block of small pictures, the others in columns, and the answers with their bars
            nodes = new Rect[network.Layers][];
            int first = network.Sizes[1], columns = first <= 16 ? 2 : first <= 40 ? 4 : 5, rows = Mathf.CeilToInt(first / (float)columns);
            float top = area.y + 26 * scale, height = area.height - 26 * scale;
            float cell = Mathf.Min(height / rows, area.width * 0.42f / columns);
            nodes[1] = new Rect[first];
            for (int n = 0; n < first; n++)
                nodes[1][n] = new Rect(area.x + n % columns * cell, top + (height - cell * rows) * 0.5f + n / columns * cell, cell - 5 * scale, cell - 5 * scale);
            float x0 = area.x + columns * cell, x1 = area.xMax - 170 * scale;
            for (int l = 2; l < network.Layers; l++)
            {
                int count = network.Sizes[l];
                float x = Mathf.Lerp(x0, x1, (l - 1f) / (network.Layers - 2f)), step = height / count, d = Mathf.Min(step * 0.72f, 26 * scale);
                if (l == network.Layers - 1) d = Mathf.Min(step * 0.6f, 34 * scale);
                nodes[l] = new Rect[count];
                for (int n = 0; n < count; n++) nodes[l][n] = new Rect(x - d * 0.5f, top + (n + 0.5f) * step - d * 0.5f, d, d);
            }
        }

        void DrawDigitNodes(Rect area, float scale)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 24 * scale), "WHAT EACH NEURON OF THE FIRST LAYER LOOKS FOR", headerStyle);
            int first = network.Sizes[1];
            for (int n = 0; n < first; n++)
            {
                GUI.DrawTextureWithTexCoords(nodes[1][n], weights, new Rect((float)n * Digits.Side / weights.width, 0f, (float)Digits.Side / weights.width, 1f));
                float a = Strength(1, n);
                Color c = a >= 0f ? Blue : Orange;
                c.a = Mathf.Abs(a);
                Frame(nodes[1][n], c, 2.5f * scale);
            }
            int last = network.Layers - 1;
            for (int l = 2; l < last; l++)
                for (int n = 0; n < network.Sizes[l]; n++) { Fill(Shrink(nodes[l][n], -1.5f * scale), new Color(1f, 1f, 1f, 0.35f)); Fill(nodes[l][n], Sign(Strength(l, n))); }

            int best = Network.Largest(answer);
            for (int n = 0; n < 10; n++)
            {
                Rect r = nodes[last][n];
                bool top = n == best;
                GUI.color = top ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(new Rect(r.x - 10 * scale, r.y - 10 * scale, r.width + 20 * scale, r.height + 20 * scale), n.ToString(), big);
                GUI.color = Color.white;
                var bar = new Rect(r.xMax + 12 * scale, r.y + r.height * 0.2f, 90 * scale, r.height * 0.6f);
                Fill(bar, new Color(1f, 1f, 1f, 0.07f));
                Fill(new Rect(bar.x, bar.y, bar.width * answer[n], bar.height), top ? Good : new Color(0.5f, 0.55f, 0.65f));
                if (answer[n] > 0.005f) GUI.Label(new Rect(bar.xMax + 6 * scale, r.y - 4 * scale, 60 * scale, r.height + 8 * scale), $"{answer[n]:P0}", smallStyle);
            }
        }

        float Strength(int layer, int neuron)
        {
            float v = network.Outputs[layer][neuron];
            if (activation == Activation.Sigmoid) v = v * 2f - 1f;
            return Mathf.Clamp(v, -1f, 1f);
        }

        void DrawPoints(Rect area, float scale)
        {
            float side = Mathf.Min(area.width * 0.42f, area.height - 60 * scale);
            var rect = new Rect(area.x, area.y + 26 * scale + (area.height - 26 * scale - side) * 0.3f, side, side);
            GUI.Label(new Rect(area.x, rect.y - 26 * scale, side, 24 * scale), "WHAT THE NETWORK ANSWERS AT EACH POINT", headerStyle);
            Event e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && rect.Contains(e.mousePosition))
            {
                var p = new Vector2((e.mousePosition.x - rect.x) / side * 2f - 1f, 1f - (e.mousePosition.y - rect.y) / side * 2f);
                points.Points.Add(new Vector3(p.x, p.y, e.button == 1 ? 1 : 0));
                e.Use();
            }
            var diagram = new Rect(rect.xMax + 40 * scale, rect.y, area.xMax - rect.xMax - 40 * scale, side);
            LayPoints(diagram, scale);
            GUI.Label(new Rect(rect.x, rect.yMax + 6 * scale, side, 50 * scale), "Click or drag: add orange points. Right button: blue ones.", smallStyle);
            GUI.Label(new Rect(diagram.x, rect.yMax + 6 * scale, diagram.width, 60 * scale),
                "Each square is what one neuron answers over the whole picture. The first layer can only draw straight borders; the next ones combine them.", smallStyle);
            if (e.type != EventType.Repaint) return;

            GUI.DrawTexture(rect, field);
            float dot = 9f * scale;
            foreach (Vector3 p in points.Points)
            {
                float x = rect.x + (p.x * 0.5f + 0.5f) * side, y = rect.y + (0.5f - p.y * 0.5f) * side;
                if (!rect.Contains(new Vector2(x, y))) continue;
                Fill(new Rect(x - dot * 0.5f - 1f, y - dot * 0.5f - 1f, dot + 2f, dot + 2f), new Color(0.05f, 0.05f, 0.08f));
                Fill(new Rect(x - dot * 0.5f, y - dot * 0.5f, dot, dot), p.z > 0.5f ? Blue : Orange);
            }
            Frame(rect, new Color(1f, 1f, 1f, 0.3f), 2f * scale);

            DrawLinks(scale, 400);
            string[] inputs = { "x", "y" };
            for (int n = 0; n < 2; n++) { Fill(nodes[0][n], new Color(0.2f, 0.22f, 0.3f)); GUI.Label(nodes[0][n], inputs[n], centred); }
            for (int l = 1; l < network.Layers; l++)
                for (int n = 0; n < network.Sizes[l]; n++)
                {
                    GUI.DrawTextureWithTexCoords(nodes[l][n], weights, new Rect((float)n * FieldSide / weights.width, (l - 1f) * FieldSide / weights.height,
                        (float)FieldSide / weights.width, (float)FieldSide / weights.height));
                    Frame(nodes[l][n], new Color(1f, 1f, 1f, 0.35f), 1.5f * scale);
                }
        }

        void LayPoints(Rect area, float scale)
        {
            nodes = new Rect[network.Layers][];
            for (int l = 0; l < network.Layers; l++)
            {
                int count = network.Sizes[l];
                float step = area.height / count, d = l == 0 ? 34 * scale : Mathf.Min(step * 0.82f, 96 * scale);
                float x = Mathf.Lerp(area.x + 20 * scale, area.xMax - 50 * scale, l / (network.Layers - 1f));
                nodes[l] = new Rect[count];
                float spread = Mathf.Min(step, 150 * scale);
                for (int n = 0; n < count; n++) nodes[l][n] = new Rect(x - d * 0.5f, area.center.y + (n - (count - 1) * 0.5f) * spread - d * 0.5f, d, d);
            }
        }

        /// <summary> The strongest weights between the layers on screen, blue for positive and orange for negative </summary>
        void DrawLinks(float scale, int most)
        {
            if (lineMaterial == null) lineMaterial = GLMaterial.Get();
            if (lineMaterial == null) return;
            lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.QUADS);
            int start = nodes[0] == null ? 1 : 0;
            for (int l = start; l < network.Layers - 1; l++)
            {
                float[] w = network.Weights[l];
                int from = network.Sizes[l], to = network.Sizes[l + 1];
                float max = 1e-6f;
                foreach (float v in w) max = Mathf.Max(max, Mathf.Abs(v));
                float limit = w.Length > most ? 0.3f : 0.02f;
                for (int j = 0; j < to; j++)
                    for (int i = 0; i < from; i++)
                    {
                        float v = w[j * from + i] / max, strong = Mathf.Abs(v);
                        if (strong < limit) continue;
                        if (mode == Mode.Digits) strong *= 0.25f + 0.75f * Mathf.Abs(Strength(l, i)); // what is flowing now
                        Color c = v > 0f ? Blue : Orange;
                        c.a = strong * 0.6f;
                        GL.Color(c);
                        Rect ra = nodes[l][i], rb = nodes[l + 1][j];
                        Vector2 a = new Vector2(ra.xMax, ra.center.y), b = new Vector2(rb.x, rb.center.y);
                        if (l == 1 && mode == Mode.Digits) a = ra.center;
                        Vector2 side = new Vector2(a.y - b.y, b.x - a.x).normalized * (0.5f + strong * 1.4f) * scale;
                        GL.Vertex(a - side); GL.Vertex(a + side); GL.Vertex(b + side); GL.Vertex(b - side);
                    }
            }
            GL.End();
            GL.PopMatrix();
        }

        void DrawStrokes(Rect rect, float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            float half = rect.width * 0.035f;
            void Line(IReadOnlyList<Vector2> line)
            {
                for (int i = 0; i < line.Count; i++)
                {
                    Vector2 b = Put(line[i]), a = i > 0 ? Put(line[i - 1]) : b;
                    int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / (half * 0.35f)));
                    for (int k = 1; k <= steps; k++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, k / (float)steps);
                        GUI.DrawTexture(new Rect(p.x - half, p.y - half, half * 2f, half * 2f), Brush());
                    }
                }
            }
            Vector2 Put(Vector2 p) => new Vector2(rect.x + p.x * rect.width, rect.y + (1f - p.y) * rect.height);
            foreach (var s in strokes) Line(s);
            Line(stroke);
        }

        Texture2D brush;
        Texture2D Brush() => brush != null ? brush : brush = UIShapes.Circle(32, Color.white);

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Frame(Rect r, Color color, float thick)
        {
            Fill(new Rect(r.x, r.y, r.width, thick), color); Fill(new Rect(r.x, r.yMax - thick, r.width, thick), color);
            Fill(new Rect(r.x, r.y + thick, thick, r.height - thick * 2f), color); Fill(new Rect(r.xMax - thick, r.y + thick, thick, r.height - thick * 2f), color);
        }

        static Rect Shrink(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - by * 2f, r.height - by * 2f);

        // ---------------------------------------------------------------- control panel

        void DrawPanel(float scale)
        {
            GUILayout.BeginArea(panelRect);
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Backpropagation", titleStyle);
            int picked = GUILayout.SelectionGrid((int)mode, new[] { "Digits", "Points" }, 2, buttonStyle);
            if (picked != (int)mode) SwitchTo((Mode)picked);
            GUILayout.Label(mode == Mode.Digits
                ? "It starts knowing nothing. For each digit it answers, its error goes back through the network and says how to correct every weight. Then draw one yourself."
                : "Two inputs, x and y, and one question: orange or blue? Watch the border bend as it learns.", smallStyle);

            GUILayout.Space(4 * scale);
            GUILayout.Label("RESULTS", headerStyle);
            GUILayout.Label($"Right answers: {trainer.Right:P1}   ·   error {trainer.Loss:F3}", labelStyle);
            GUILayout.Label($"{trainer.Seen:N0} examples   ·   {network.ParameterCount:N0} weights", smallStyle);
            DrawHistory(scale);
            if (mode == Mode.Digits) DrawConfusion(scale);

            GUILayout.Space(4 * scale);
            GUILayout.Label("NETWORK (starts again)", headerStyle);
            var names = mode == Mode.Digits ? DigitSizeNames : PointSizeNames;
            int newSize = GUILayout.SelectionGrid(size, names, names.Length, buttonStyle);
            int newActivation = GUILayout.SelectionGrid((int)activation, new[] { "Tanh", "ReLU", "Sigmoid" }, 3, buttonStyle);
            int newPattern = (int)pattern;
            if (mode == Mode.Points) newPattern = GUILayout.SelectionGrid((int)pattern, new[] { "Rings", "Spirals", "Corners", "Moons" }, 4, buttonStyle);
            if (newSize != size || newActivation != (int)activation || newPattern != (int)pattern)
            {
                if (newPattern != (int)pattern) points = null;
                size = newSize; activation = (Activation)newActivation; pattern = (Pattern)newPattern;
                Restart();
            }

            GUILayout.Space(4 * scale);
            GUILayout.Label("LEARNING", headerStyle);
            method = (Method)GUILayout.SelectionGrid((int)method, new[] { "SGD", "Momentum", "Adam" }, 3, buttonStyle);
            rate = Mathf.Pow(10f, Slider($"Learning rate  {rate:0.0000}", Mathf.Log10(rate), -4f, 0f));
            trainer.Optimizer.Method = method; trainer.Optimizer.Rate = rate;
            batches = Mathf.Pow(10f, Slider($"Speed  {batches * trainer.Batch * 60f:N0} examples / s at most", Mathf.Log10(batches), -1.5f, 2f));
            if (mode == Mode.Digits) digits.Wildness = wildness = Slider($"Bad handwriting  {wildness:F1}", wildness, 0f, 1.6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause (P)" : "Play (P)", buttonStyle)) running = !running;
            if (GUILayout.Button("Restart (R)", buttonStyle)) { seed++; Restart(); }
            if (mode == Mode.Digits && GUILayout.Button("Clear (C)", buttonStyle)) Clear();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawHistory(float scale)
        {
            GUILayout.Label("Right answers since the start (full height: 100%)", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 74f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            const int bars = 120;
            float w = rect.width / bars;
            for (int i = 0; i < Mathf.Min(bars, history.Count); i++)
            {
                // The whole history squeezed into the width
                int k = history.Count <= bars ? i : Mathf.RoundToInt(i * (history.Count - 1f) / (bars - 1f));
                float h = rect.height * history[k];
                Fill(new Rect(rect.x + i * w, rect.yMax - h, Mathf.Max(1f, w - 0.5f), h), CookbookSkin.Accent);
            }
        }

        /// <summary> Rows: the digit it was. Columns: what it answered. Mistakes in red </summary>
        void DrawConfusion(float scale)
        {
            GUILayout.Label("Mistakes: digit it was (rows), answer (columns)", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 170f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            float cell = rect.height / 11f, x0 = rect.x + (rect.width - cell * 1.6f * 11f) * 0.5f, wide = cell * 1.6f;
            for (int i = 0; i < 10; i++)
            {
                GUI.Label(new Rect(x0 + (i + 1) * wide, rect.y, wide, cell), i.ToString(), centred);
                GUI.Label(new Rect(x0, rect.y + (i + 1) * cell, wide, cell), i.ToString(), centred);
                int total = 1;
                for (int j = 0; j < 10; j++) total += trainer.Answers[i, j];
                for (int j = 0; j < 10; j++)
                {
                    float share = trainer.Answers[i, j] / (float)total;
                    Color c = i == j ? Color.Lerp(Dark, Good, share * 0.85f) : Color.Lerp(Dark, Bad, Mathf.Clamp01(share * 6f));
                    Fill(new Rect(x0 + (j + 1) * wide + 1f, rect.y + (i + 1) * cell + 1f, wide - 2f, cell - 2f), c);
                }
            }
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
            panelStyle = CookbookSkin.PanelStyle(scale, Mathf.RoundToInt(16 * scale));
            titleStyle = Label(24, scale, FontStyle.Bold, Color.white);
            headerStyle = Label(13, scale, FontStyle.Bold, CookbookSkin.Accent);
            labelStyle = Label(15, scale, FontStyle.Normal, new Color32(215, 220, 230, 255));
            smallStyle = Label(13, scale, FontStyle.Italic, new Color32(170, 178, 195, 255));
            centred = Label(12, scale, FontStyle.Normal, new Color32(190, 197, 212, 255));
            centred.alignment = TextAnchor.MiddleCenter; centred.wordWrap = false; centred.padding = new RectOffset();
            big = Label(26, scale, FontStyle.Bold, Color.white);
            big.alignment = TextAnchor.MiddleCenter; big.wordWrap = false; big.padding = new RectOffset();
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = OverlayScale.Font(14, scale), fontStyle = FontStyle.Bold, wordWrap = false };
        }

        static GUIStyle Label(float size, float scale, FontStyle style, Color color) => new GUIStyle(GUI.skin.label)
        {
            fontSize = OverlayScale.Font(size, scale), fontStyle = style, wordWrap = true, normal = { textColor = color }
        };
    }
}
