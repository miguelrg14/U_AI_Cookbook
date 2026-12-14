// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.Neuroevolution
{
    /// <summary>
    ///     Visual demo of neuroevolution: cars driven by small neural networks learn to drive around a circuit,
    ///     generation after generation, with no training data. Everything is built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the leading car shows its five distance sensors; crashed cars fade out</item>
    ///         <item>the panel draws the network of the leader live (blue positive, red negative weights) and the fitness of every generation</item>
    ///         <item>mutation, population and speed can be changed while it evolves, and the track can be swapped to test what was learnt</item>
    ///         <item>with the AI debug view (G), every car shows its sensors</item>
    ///     </list>
    /// </summary>
    public class NeuroevolutionDemo : MonoBehaviour, IAIDebugLabel
    {
        [SerializeField] int seed = 1;

        const float FixedStep = 1f / 30f;
        const int MaxStepsPerFrame = 30;

        Race race;
        int trackSeed;
        bool running = true;
        float timeScale = 1f;
        float stepBudget;
        int leader = -1;

        Camera cam;
        Material lineMaterial;
        readonly List<Vector2> leftEdge = new List<Vector2>(), rightEdge = new List<Vector2>();
        Rect trackBounds;

        Rect panelRect;
        Vector2 panelScroll;
        GUIStyle panelStyle, titleStyle, labelStyle, smallStyle, headerStyle, buttonStyle;
        Texture2D panelBackground, pixel;
        float stylesScale = -1f;

        static readonly Color Accent = new Color32(110, 205, 165, 255);
        static readonly Color SensorColor = new Color(1f, 0.85f, 0.25f);
        static readonly Color PositiveColor = new Color(0.35f, 0.65f, 1f);
        static readonly Color NegativeColor = new Color(1f, 0.4f, 0.35f);

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(17, 19, 27, 255);
            }
            trackSeed = seed;
            race = new Race(seed, new Track(trackSeed));
            OnTrackChanged();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void OnTrackChanged()
        {
            race.Track.Edges(leftEdge, rightEdge);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var p in leftEdge) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            foreach (var p in rightEdge) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            trackBounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // ---------------------------------------------------------------- simulation

        void Update()
        {
            if (running)
            {
                stepBudget += Time.deltaTime * timeScale;
                int steps = 0;
                while (stepBudget >= FixedStep && steps < MaxStepsPerFrame)
                {
                    race.Step(FixedStep);
                    stepBudget -= FixedStep;
                    steps++;
                }
                if (steps == MaxStepsPerFrame) stepBudget = 0f;
            }
            leader = race.Leader();
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            float available = Mathf.Max(1f, Screen.width - panelWidth);
            float aspect = (float)Screen.width / Screen.height;
            const float margin = 1.5f;

            float byHeight = (trackBounds.height + margin) * 0.5f;
            float byWidth = (trackBounds.width + margin) * 0.5f / (aspect * available / Screen.width);
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);

            float visibleWidth = cam.orthographicSize * 2f * aspect;
            float areaCentre = available * 0.5f / Screen.width;
            cam.transform.position = new Vector3(trackBounds.center.x - (areaCentre - 0.5f) * visibleWidth, trackBounds.center.y, -10f);
            cam.transform.rotation = Quaternion.identity;
        }

        static float PanelWidth(float scale) => 420f * scale;

        // ---------------------------------------------------------------- drawing (GL)

        void OnRenderObject()
        {
            if (race == null || Camera.current != cam || !EnsureMaterial()) return;
            leader = race.Leader(); // the buttons can change the cars between Update and drawing
            bool debug = AIDebugView.Enabled;
            Track track = race.Track;

            lineMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.QUADS);
            GL.Color(new Color(0.07f, 0.075f, 0.1f)); // asphalt (the project is in linear space: this shows as a dark grey)
            for (int i = 0; i < track.Count; i++)
            {
                int j = (i + 1) % track.Count;
                GL.Vertex(leftEdge[i]); GL.Vertex(leftEdge[j]); GL.Vertex(rightEdge[j]); GL.Vertex(rightEdge[i]);
            }
            GL.End();

            GL.Begin(GL.LINES);
            GL.Color(new Color(1f, 1f, 1f, 0.55f));
            for (int i = 0; i < track.Count; i++)
            {
                int j = (i + 1) % track.Count;
                Line(leftEdge[i], leftEdge[j]);
                Line(rightEdge[i], rightEdge[j]);
            }
            GL.Color(new Color(1f, 1f, 1f, 0.12f));
            for (int i = 0; i < track.Count; i += 4) Line(track.Point(i), track.Point(i + 2)); // dashed centre line
            GL.Color(Color.white);
            Line(leftEdge[0], rightEdge[0]); // start / finish

            for (int i = 0; i < race.Cars.Count; i++)
            {
                var car = race.Cars[i];
                if (car.Alive && (i == leader || debug)) DrawSensors(car, i == leader ? 1f : 0.25f);
            }
            GL.End();

            GL.Begin(GL.TRIANGLES);
            for (int i = 0; i < race.Cars.Count; i++)
            {
                if (i == leader) continue;
                var car = race.Cars[i];
                Color color = car.Alive ? Accent : new Color(0.9f, 0.35f, 0.3f, 0.35f);
                Triangle(car.Position, car.Forward, 0.4f, color);
            }
            if (leader >= 0) Triangle(race.Cars[leader].Position, race.Cars[leader].Forward, 0.55f, Color.white);
            GL.End();

            GL.PopMatrix();
        }

        void DrawSensors(Car car, float alpha)
        {
            for (int s = 0; s < Car.SensorCount; s++)
            {
                float angle = car.Angle + Car.SensorAngles[s] * Mathf.Deg2Rad;
                Vector2 hit = car.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * car.Sensors[s];
                GL.Color(new Color(SensorColor.r, SensorColor.g, SensorColor.b, alpha * 0.8f));
                Line(car.Position, hit);
            }
        }

        static void Triangle(Vector2 position, Vector2 heading, float size, Color color)
        {
            Vector2 side = new Vector2(-heading.y, heading.x);
            GL.Color(color);
            GL.Vertex(position + heading * size);
            GL.Vertex(position - heading * size * 0.6f + side * size * 0.45f);
            GL.Vertex(position - heading * size * 0.6f - side * size * 0.45f);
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

        // ---------------------------------------------------------------- AI debug label

        public Vector3 LabelPosition => leader >= 0 && leader < race.Cars.Count ? (Vector3)(race.Cars[leader].Position + Vector2.up * 0.9f) : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (race == null || leader < 0 || leader >= race.Cars.Count) return null;
                var car = race.Cars[leader];
                return $"steer {car.Steering:+0.00;-0.00}  ·  throttle {car.Throttle:+0.00;-0.00}";
            }
        }

        // ---------------------------------------------------------------- control panel (IMGUI)

        void OnGUI()
        {
            if (race == null) return;
            leader = race.Leader();
            float scale = OverlayScale.Current;
            BuildStyles(scale);

            float margin = 12f * scale;
            float top = margin + 40f * scale; // below the "AI debug" status label
            float width = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f) - margin;
            panelRect = new Rect(Screen.width - width - margin, top, width, Screen.height - top - margin);

            GUILayout.BeginArea(panelRect);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            GUILayout.BeginVertical(panelStyle);

            GUILayout.Label("Neuroevolution", titleStyle);
            GUILayout.Label("Each car is driven by a small neural network that sees the track through five sensors. Nobody teaches them: " +
                            "the networks of the cars that get furthest are crossed and mutated to make the next generation.", smallStyle);
            GUILayout.Space(8 * scale);

            float length = race.Track.Length;
            GUILayout.Label($"GENERATION {race.Generation}", headerStyle);
            GUILayout.Label($"Driving: {race.AliveCount} / {race.Cars.Count}   ·   {race.Time:F1} s of {race.Settings.MaxGenerationTime:F0} s", labelStyle);
            if (leader >= 0)
                GUILayout.Label($"Leader: {race.Cars[leader].BestProgress / length:P0} of a lap", labelStyle);
            GUILayout.Label($"Best ever: {race.AllTimeBest / length:F2} laps  (a car stops after {race.Settings.Laps})", labelStyle);
            DrawHistory(scale, length);

            GUILayout.Space(6 * scale);
            GUILayout.Label("NETWORK OF THE LEADER", headerStyle);
            if (leader >= 0) DrawNetwork(race.Cars[leader].Brain, scale);
            GUILayout.Label("Inputs: 5 sensors and speed  ·  Outputs: steering and throttle. Blue positive, red negative.", smallStyle);

            GUILayout.Space(6 * scale);
            GUILayout.Label("EVOLUTION", headerStyle);
            var genetics = race.Genetics;
            genetics.MutationRate = Slider($"Mutation rate  {genetics.MutationRate:P0} of the weights", genetics.MutationRate, 0f, 0.5f);
            genetics.MutationStrength = Slider($"Mutation strength  {genetics.MutationStrength:F2}", genetics.MutationStrength, 0.05f, 1.5f);
            race.Settings.Population = Mathf.RoundToInt(Slider($"Population  {race.Settings.Population} (next generation)", race.Settings.Population, 10f, 100f));
            timeScale = Slider($"Simulation speed  x{timeScale:F1}", timeScale, 0.5f, 20f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Play", buttonStyle)) running = !running;
            if (GUILayout.Button("Next generation", buttonStyle)) race.EndGeneration();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New track", buttonStyle))
            {
                race.ChangeTrack(new Track(++trackSeed));
                OnTrackChanged();
            }
            if (GUILayout.Button("Restart evolution", buttonStyle)) race.NewPopulation();
            GUILayout.EndHorizontal();
            GUILayout.Label("'New track' keeps the population: a well trained one drives a track it has never seen.", smallStyle);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary> Best (bars) and average (dots) laps of every generation </summary>
        void DrawHistory(float scale, float length)
        {
            GUILayout.Label("Laps per generation: best (bars) and average (dots)", smallStyle);
            Rect rect = GUILayoutUtility.GetRect(10f, 80f * scale, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(rect, pixel);

            var best = race.BestHistory;
            int count = Mathf.Min(60, best.Count);
            if (count > 0)
            {
                int start = best.Count - count;
                float max = race.Settings.Laps * length;
                float barWidth = rect.width / 60f;
                for (int i = 0; i < count; i++)
                {
                    float h = rect.height * Mathf.Clamp01(best[start + i] / max);
                    GUI.color = Accent;
                    GUI.DrawTexture(new Rect(rect.x + i * barWidth, rect.yMax - h, Mathf.Max(1f, barWidth - 1f), h), pixel);
                    float a = rect.height * Mathf.Clamp01(race.AverageHistory[start + i] / max);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(rect.x + i * barWidth, rect.yMax - a - 1.5f * scale, Mathf.Max(2f, barWidth - 1f), 3f * scale), pixel);
                }
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 4, rect.y + 2, rect.width, 20 * scale), $"{race.Settings.Laps} laps", smallStyle);
        }

        /// <summary> Neurons as squares coloured by their activation, weights as lines coloured by sign </summary>
        void DrawNetwork(NeuralNetwork network, float scale)
        {
            Rect rect = GUILayoutUtility.GetRect(10f, 150f * scale, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;

            int layers = network.Layers.Length;
            Vector2 Node(int layer, int neuron)
            {
                float x = Mathf.Lerp(rect.x + 20f * scale, rect.xMax - 20f * scale, layer / (float)(layers - 1));
                int count = network.Layers[layer];
                float y = rect.center.y + (neuron - (count - 1) * 0.5f) * Mathf.Min(24f * scale, rect.height / count);
                return new Vector2(x, y);
            }

            for (int layer = 1; layer < layers; layer++)
                for (int to = 0; to < network.Layers[layer]; to++)
                    for (int from = 0; from < network.Layers[layer - 1]; from++)
                    {
                        float w = network.Genome[network.WeightIndex(layer, to, from)];
                        Color color = w >= 0f ? PositiveColor : NegativeColor;
                        color.a = Mathf.Clamp01(Mathf.Abs(w) * 0.6f);
                        DrawGuiLine(Node(layer - 1, from), Node(layer, to), color, Mathf.Clamp(Mathf.Abs(w) * 2f, 1f, 3f) * scale);
                    }

            float size = 12f * scale;
            for (int layer = 0; layer < layers; layer++)
                for (int neuron = 0; neuron < network.Layers[layer]; neuron++)
                {
                    float a = network.Activation(layer, neuron);
                    Vector2 c = Node(layer, neuron);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(c.x - size * 0.5f - 1f, c.y - size * 0.5f - 1f, size + 2f, size + 2f), pixel);
                    GUI.color = a >= 0f ? Color.Lerp(Color.black, PositiveColor, a) : Color.Lerp(Color.black, NegativeColor, -a);
                    GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), pixel);
                }
            GUI.color = Color.white;
        }

        void DrawGuiLine(Vector2 a, Vector2 b, Color color, float thickness)
        {
            Matrix4x4 matrix = GUI.matrix;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.color = color;
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, Vector2.Distance(a, b), thickness), pixel);
            GUI.matrix = matrix;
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

            if (panelBackground == null)
            {
                panelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                panelBackground.SetPixel(0, 0, new Color(0.07f, 0.075f, 0.105f, 0.92f));
                panelBackground.Apply();
                pixel = Texture2D.whiteTexture;
            }

            int pad = Mathf.RoundToInt(16 * scale);
            panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(pad, pad, pad, pad), normal = { background = panelBackground } };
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
