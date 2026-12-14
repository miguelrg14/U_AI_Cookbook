// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using AICookbook.Shared;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary>
    ///     Five black-box optimizers race to hit a target in a walled yard from a cannon, each with its own cannon shots
    ///     drawn in its colour: random search, a genetic algorithm, differential evolution, particle swarm and CMA-ES.
    ///     All of them get the same number of shots per round and only see the score of each shot.
    ///     <list type="bullet">
    ///         <item>each round every optimizer fires its whole population at once and the shots fly together</item>
    ///         <item>the panel charts the best score of each one against the shots spent, and counts how many it took to hit</item>
    ///         <item>the map shows the score of every turn and elevation at the best speed, with the selected population on it</item>
    ///         <item>the target and the high wall can be dragged, the wall resized and the yard's walls and roof taken away;
    ///         with the wind, every change makes the optimizers look for the target again</item>
    ///     </list>
    /// </summary>
    public partial class OptimizerRaceDemo : MonoBehaviour, IAIDebugLabel
    {
        const int Dimensions = 3;
        const float BullseyeMiss = 0.1f;

        readonly LaunchWorld3D world = new LaunchWorld3D();
        readonly Optimizer[] optimizers = new Optimizer[5];
        readonly bool[] visible = { false, true, true, true, true };
        readonly Shot3D[][] shots = new Shot3D[5][];
        readonly int[] firstHit = new int[5];
        readonly int[] firstBullseye = new int[5];
        readonly int[] evaluationsAtChange = new int[5];
        int selected = 1;
        int seed = 1;
        int populationSize = 20;

        static readonly Color[] Colours =
        {
            new Color32(170, 170, 180, 255), new Color32(245, 120, 90, 255), new Color32(90, 190, 245, 255),
            new Color32(250, 205, 70, 255), new Color32(185, 120, 245, 255),
        };

        // Run
        bool paused;
        bool animate = true;
        float flightSpeed = 1.5f;
        float roundsPerSecond = 8f;
        float roundBudget;
        float flightTime, flightDuration;
        bool roundOpen;

        // Settings of each optimizer that survive a restart
        SelectionMethod gaSelection = SelectionMethod.Tournament;
        float gaMutationRate = 0.15f, gaMutationStrength = 0.08f;
        float deF = 0.6f, deCrossover = 0.9f;
        float psoInertia = 0.72f, psoPull = 1.49f;
        float cmaSigma = 0.3f;

        // Scene
        Camera cam;
        Material litMaterial, overlayMaterial;
        Transform barrel, target;
        GameObject structures;
        float previousShadowDistance;
        Vector3 pivot = new Vector3(3f, 2f, 0f);
        float yaw = 0f, pitch = 38f, distance = 78f;
        Vector3 lastMouse;
        enum Drag { None, Target, Wall }
        Drag dragging;
        Vector3 dragOffset;

        // ---------------------------------------------------------------- lifecycle

        void Start()
        {
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = false;
                cam.fieldOfView = 38f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(24, 28, 38, 255);
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.52f);
            previousShadowDistance = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = 160f;

            var sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;

            Shader lit = Resources.Load<Shader>("AICookbook-VertexLit");
            litMaterial = new Material(lit != null ? lit : Shader.Find("AICookbook/VertexLit")) { hideFlags = HideFlags.HideAndDontSave };
            Shader overlay = Resources.Load<Shader>("AICookbook-GLColoredDepth");
            overlayMaterial = overlay != null ? new Material(overlay) { hideFlags = HideFlags.HideAndDontSave } : GLMaterial.Get();

            BuildGround();
            BuildCannon();
            BuildTarget();
            BuildStructures();
            Restart();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void OnDestroy()
        {
            QualitySettings.shadowDistance = previousShadowDistance;
            if (litMaterial != null) Destroy(litMaterial);
            if (overlayMaterial != null && overlayMaterial != GLMaterial.Get()) Destroy(overlayMaterial);
            if (landscape != null) Destroy(landscape);
        }

        // ---------------------------------------------------------------- optimizers

        /// <summary> New optimizers with fresh random starts (the settings are kept) </summary>
        void Restart()
        {
            seed++;
            optimizers[0] = new RandomSearch(Dimensions, populationSize, seed * 7 + 0);
            optimizers[1] = new GeneticOptimizer(Dimensions, populationSize, seed * 7 + 1);
            optimizers[2] = new DifferentialEvolution(Dimensions, populationSize, seed * 7 + 2);
            optimizers[3] = new ParticleSwarm(Dimensions, populationSize, seed * 7 + 3);
            optimizers[4] = new CmaEs(Dimensions, populationSize, seed * 7 + 4, cmaSigma);
            ApplySettings();
            for (int i = 0; i < optimizers.Length; i++)
            {
                firstHit[i] = firstBullseye[i] = -1;
                evaluationsAtChange[i] = 0;
                shots[i] = null;
            }
            roundOpen = false;
            landscapeDirty = true;
        }

        void ApplySettings()
        {
            if (optimizers[1] is GeneticOptimizer ga)
            {
                ga.Algorithm.Selection = gaSelection;
                ga.Algorithm.MutationRate = gaMutationRate;
                ga.Algorithm.MutationStrength = gaMutationStrength;
            }
            if (optimizers[2] is DifferentialEvolution de)
            {
                de.F = deF;
                de.CrossoverRate = deCrossover;
            }
            if (optimizers[3] is ParticleSwarm pso)
            {
                pso.Inertia = psoInertia;
                pso.Cognitive = psoPull;
                pso.Social = psoPull;
            }
        }

        /// <summary> The target moved or the wind changed: every optimizer has to look again from where it is </summary>
        void ProblemChanged()
        {
            PlaceWall(new Vector3(world.Wall.X, 0f, world.Wall.Y)); // the target may have moved next to it
            if (roundOpen) CloseRound();
            for (int i = 0; i < optimizers.Length; i++)
            {
                optimizers[i].ProblemChanged();
                evaluationsAtChange[i] = optimizers[i].Evaluations;
                firstHit[i] = firstBullseye[i] = -1;
                shots[i] = null;
            }
            target.position = ToUnity(world.Target);
            AimTarget();
            BuildStructures();
            landscapeDirty = true;
        }

        /// <summary> Every optimizer proposes its candidates and fires them </summary>
        void OpenRound()
        {
            flightDuration = 0f;
            for (int i = 0; i < optimizers.Length; i++)
            {
                IReadOnlyList<float[]> candidates = optimizers[i].Ask();
                var fired = new Shot3D[candidates.Count];
                for (int k = 0; k < candidates.Count; k++)
                {
                    fired[k] = world.Fire(candidates[k]);
                    if (visible[i]) flightDuration = Mathf.Max(flightDuration, fired[k].Duration);
                }
                shots[i] = fired;
            }
            flightTime = 0f;
            roundOpen = true;
        }

        /// <summary> Every optimizer gets the scores of its shots and learns from them </summary>
        void CloseRound()
        {
            var scores = new List<float>();
            for (int i = 0; i < optimizers.Length; i++)
            {
                scores.Clear();
                bool hit = false;
                foreach (Shot3D shot in shots[i])
                {
                    scores.Add(LaunchWorld3D.Fitness(shot));
                    hit |= shot.Hit;
                }
                optimizers[i].Tell(scores);
                int spent = optimizers[i].Evaluations - evaluationsAtChange[i];
                if (hit && firstHit[i] < 0) firstHit[i] = spent;
                if (firstBullseye[i] < 0 && MissOf(optimizers[i].BestFitness) < BullseyeMiss) firstBullseye[i] = spent;
            }
            roundOpen = false;
            landscapeDirty = true;
        }

        /// <summary> Distance by which the best shot missed the centre, from its score </summary>
        static float MissOf(float fitness) => fitness <= 0f || float.IsInfinity(fitness) ? float.PositiveInfinity : (1f / fitness - 1f) / 0.3f;

        void Update()
        {
            HandleInput();
            if (!paused)
            {
                if (animate)
                {
                    if (!roundOpen) OpenRound();
                    flightTime += Time.deltaTime * flightSpeed;
                    if (flightTime >= flightDuration + 0.4f) CloseRound();
                }
                else
                {
                    roundBudget += roundsPerSecond * Time.deltaTime;
                    int rounds = Mathf.Min((int)roundBudget, 20);
                    roundBudget -= rounds;
                    for (int r = 0; r < rounds; r++)
                    {
                        if (roundOpen) CloseRound();
                        OpenRound();
                        flightTime = float.MaxValue;
                    }
                }
            }
            AimBarrel();
            if (landscapeDirty && Time.unscaledTime >= nextLandscape) BuildLandscape();
        }

        void Step()
        {
            paused = true;
            if (roundOpen) CloseRound();
            OpenRound();
            flightTime = float.MaxValue;
        }

        // ---------------------------------------------------------------- scene

        static Vector3 ToUnity(NVector3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary> GL colours go straight to the screen: in a linear project they have to be converted first </summary>
        static Color Linear(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        GameObject MeshObject(string name, Mesh mesh, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = litMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        void BuildGround()
        {
            var builder = new MeshBuilder();
            var light = (Color)new Color32(118, 156, 92, 255);
            var dark = (Color)new Color32(106, 144, 84, 255);
            const float tile = 4f;
            for (int x = -9; x < 10; x++)
            {
                for (int z = -6; z < 6; z++)
                {
                    float x0 = x * tile, z0 = z * tile;
                    builder.Quad(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z0 + tile), new Vector3(x0 + tile, 0f, z0 + tile), new Vector3(x0 + tile, 0f, z0),
                        new Vector3(x0 + 2f, -1f, z0 + 2f), (x + z & 1) == 0 ? light : dark);
                }
            }
            MeshObject("Field", builder.ToMesh("Field"), transform).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildCannon()
        {
            var builder = new MeshBuilder();
            builder.Box(Vector3.zero, new Vector3(2.2f, 0.7f, 2.2f), 0f, new Color32(92, 80, 70, 255), 0.25f);
            builder.Prism(Vector3.up * 0.7f, 0.75f, 0.65f, 0.5f, 10, 0f, new Color32(70, 72, 80, 255));
            GameObject mount = MeshObject("Cannon", builder.ToMesh("Cannon"), transform);
            Vector3 cannon = ToUnity(world.Cannon);
            mount.transform.position = new Vector3(cannon.x, 0f, cannon.z);

            var tube = new MeshBuilder();
            // Built along +y, then turned to point where the shots go
            tube.Prism(Vector3.zero, 0.32f, 0.26f, 2.4f, 10, 0f, new Color32(48, 50, 58, 255));
            tube.Prism(Vector3.up * 2.3f, 0.32f, 0.32f, 0.2f, 10, 0f, new Color32(150, 150, 160, 255));
            GameObject go = MeshObject("Barrel", tube.ToMesh("Barrel"), transform);
            barrel = go.transform;
            barrel.position = cannon;
        }

        void BuildTarget()
        {
            var builder = new MeshBuilder();
            float radius = LaunchWorld3D.TargetRadius;
            Color red = new Color32(225, 60, 55, 255), white = new Color32(240, 240, 235, 255);
            builder.Prism(Vector3.zero, radius, radius, 0.08f, 24, 0f, red);
            builder.Prism(Vector3.up * 0.08f, radius * 0.66f, radius * 0.66f, 0.02f, 24, 0f, white);
            builder.Prism(Vector3.up * 0.1f, radius * 0.33f, radius * 0.33f, 0.02f, 24, 0f, red);
            GameObject go = MeshObject("Target", builder.ToMesh("Target"), transform);
            target = go.transform;
            target.position = ToUnity(world.Target);
            AimTarget();
        }

        /// <summary> The bullseye faces the cannon </summary>
        void AimTarget()
        {
            Vector3 toCannon = ToUnity(world.Cannon) - target.position;
            toCannon.y = 0f;
            target.rotation = Quaternion.FromToRotation(Vector3.up, toCannon.normalized);
        }

        void BuildStructures()
        {
            if (structures != null) Destroy(structures);
            var builder = new MeshBuilder();
            for (int i = 0; i < world.Blocks.Count; i++)
            {
                Block block = world.Blocks[i];
                Vector3 centre = ToUnity(block.Centre), half = ToUnity(block.Half);
                bool highWall = i == 0 && world.WallHeight > 0.01f;
                Color colour = block.Roof ? new Color32(150, 104, 64, 255) : highWall ? new Color32(150, 146, 138, 255) : new Color32(176, 168, 150, 255);
                builder.Box(centre - Vector3.up * half.y, half * 2f, 0f, colour);
            }
            structures = MeshObject("Walls", builder.ToMesh("Walls"), transform);
        }

        /// <summary> The barrel points along the selected optimizer's best shot (or the middle of the range before it has one) </summary>
        void AimBarrel()
        {
            float[] best = optimizers[selected]?.Best ?? new[] { 0.5f, 0.5f, 0.5f };
            Vector3 direction = ToUnity(LaunchWorld3D.Direction(LaunchWorld3D.Yaw(best), LaunchWorld3D.Pitch(best)));
            barrel.rotation = Quaternion.Slerp(barrel.rotation, Quaternion.FromToRotation(Vector3.up, direction), 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        // ---------------------------------------------------------------- input and camera

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (cam == null) return;
            Vector3 mouse = Input.mousePosition;
            Vector3 delta = mouse - lastMouse;
            lastMouse = mouse;
            bool overPanel = panelRect.Contains(new Vector2(mouse.x, Screen.height - mouse.y));

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetMouseButton(2) || (Input.GetMouseButton(1) && shift))
            {
                Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
                pivot -= heading * new Vector3(delta.x, 0f, delta.y) * (distance * 0.0016f);
            }
            else if (Input.GetMouseButton(1))
            {
                yaw += delta.x * 0.25f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.25f, 8f, 88f);
            }
            if (!overPanel && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                distance = Mathf.Clamp(distance * (1f - Input.mouseScrollDelta.y * 0.1f), 15f, 140f);

            // Left button: drag the high wall or the yard, or click on the far side of the field to move the target there
            Ray ray = cam.ScreenPointToRay(mouse);
            bool onGround = ray.direction.y < -1e-4f;
            Vector3 ground = onGround ? ray.origin + ray.direction * (-ray.origin.y / ray.direction.y) : Vector3.zero;
            if (Input.GetMouseButtonDown(0) && !overPanel)
            {
                if (world.Blocks.Count > 0 && world.WallHeight > 0.01f && Grab(ray, world.Blocks[0]))
                {
                    dragging = Drag.Wall;
                    dragOffset = new Vector3(world.Wall.X, 0f, world.Wall.Y) - ground;
                }
                else if (onGround && Vector2.Distance(new Vector2(ground.x, ground.z), new Vector2(world.Target.X, world.Target.Z)) < LaunchWorld3D.YardHalf + 1f)
                {
                    dragging = Drag.Target;
                    dragOffset = ToUnity(world.Target) - ground;
                    dragOffset.y = 0f;
                }
                else if (onGround && ground.x > 6f)
                {
                    PlaceTarget(ground);
                    ProblemChanged();
                }
            }
            if (dragging != Drag.None && Input.GetMouseButton(0) && onGround)
            {
                Vector3 spot = ground + dragOffset;
                if (dragging == Drag.Wall) PlaceWall(spot);
                else PlaceTarget(spot);
                // Only the scene follows while dragging; the optimizers start again when the button is released
                target.position = ToUnity(world.Target);
                AimTarget();
                BuildStructures();
            }
            if (dragging != Drag.None && !Input.GetMouseButton(0))
            {
                dragging = Drag.None;
                ProblemChanged();
            }
#endif
        }

        /// <summary> The ray from the mouse goes through the block (with a margin, so thin walls are easy to pick) </summary>
        static bool Grab(Ray ray, Block block)
        {
            var bounds = new Bounds(ToUnity(block.Centre), ToUnity(block.Half) * 2f + Vector3.one * 1.2f);
            return bounds.IntersectRay(ray);
        }

        /// <summary> The yard stays on the far side of the field, clear of the high wall </summary>
        void PlaceTarget(Vector3 spot)
        {
            float minX = Mathf.Max(8f, world.Wall.X + LaunchWorld3D.WallThickness + LaunchWorld3D.YardHalf + 1.5f);
            world.MoveTarget(new NVector2(Mathf.Clamp(spot.x, Mathf.Min(minX, 34f), 34f), Mathf.Clamp(spot.z, -18f, 18f)));
        }

        /// <summary> The high wall stays between the cannon and the yard </summary>
        void PlaceWall(Vector3 spot)
        {
            float maxX = world.Target.X - LaunchWorld3D.YardHalf - LaunchWorld3D.WallThickness - 1.5f;
            world.MoveWall(new NVector2(Mathf.Clamp(spot.x, world.Cannon.X + 4f, maxX), Mathf.Clamp(spot.z, -16f, 16f)));
        }

        void LateUpdate()
        {
            if (cam == null) return;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.rotation = rotation;
            cam.transform.position = pivot - rotation * Vector3.forward * distance;

            // Shift the picture left so the field is centred in the part of the screen the panel leaves free
            float panelWidth = Mathf.Min(PanelWidth(OverlayScale.Current), Screen.width * 0.5f);
            cam.ResetProjectionMatrix();
            Matrix4x4 projection = cam.projectionMatrix;
            projection.m02 = panelWidth / Mathf.Max(1f, Screen.width);
            cam.projectionMatrix = projection;
        }

        // ---------------------------------------------------------------- drawing the shots (GL)

        void OnRenderObject()
        {
            if (cam == null || Camera.current != cam || overlayMaterial == null) return;
            overlayMaterial.SetPass(0);
            GL.PushMatrix();

            GL.Begin(GL.LINES);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < optimizers.Length; i++)
                {
                    // The selected optimizer last, on top of the others
                    bool isSelected = i == selected;
                    if ((pass == 0) == isSelected || !visible[i] && !isSelected || shots[i] == null) continue;
                    Color colour = Colours[i];
                    colour.a = isSelected ? 0.95f : 0.45f;
                    foreach (Shot3D shot in shots[i]) Trail(shot, colour);
                }
            }
            Wind();
            GL.End();

            GL.Begin(GL.QUADS);
            for (int i = 0; i < optimizers.Length; i++)
            {
                if ((!visible[i] && i != selected) || shots[i] == null) continue;
                foreach (Shot3D shot in shots[i]) Ball(shot, Colours[i]);
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary> Index of the point the ball has reached at the current time of the flight </summary>
        int Reached(Shot3D shot) => Mathf.Min(shot.Points.Count - 1, (int)(Mathf.Min(flightTime, 1e6f) / LaunchWorld3D.TimeStep));

        void Trail(Shot3D shot, Color colour)
        {
            int last = Reached(shot);
            GL.Color(Linear(shot.Hit ? Color.Lerp(colour, Color.white, 0.6f) : colour));
            for (int k = 1; k <= last; k++)
            {
                GL.Vertex(ToUnity(shot.Points[k - 1]));
                GL.Vertex(ToUnity(shot.Points[k]));
            }
        }

        void Ball(Shot3D shot, Color colour)
        {
            int last = Reached(shot);
            if (last >= shot.Points.Count - 1 && flightTime > shot.Duration + 0.3f) return; // landed a while ago
            Vector3 p = ToUnity(shot.Points[last]);
            Vector3 right = cam.transform.right * 0.18f, up = cam.transform.up * 0.18f;
            GL.Color(Linear(colour));
            GL.Vertex(p - right - up);
            GL.Vertex(p - right + up);
            GL.Vertex(p + right + up);
            GL.Vertex(p + right - up);
        }

        /// <summary> Arrow on the ground next to the cannon, as long as the wind is strong </summary>
        void Wind()
        {
            var wind = new Vector3(world.Wind.X, 0f, world.Wind.Y);
            if (wind.sqrMagnitude < 0.01f) return;
            Vector3 start = ToUnity(world.Cannon) + new Vector3(0f, -1.1f, -4f);
            Vector3 end = start + wind * 0.8f;
            Vector3 back = -wind.normalized * 0.8f, side = Vector3.Cross(Vector3.up, wind.normalized) * 0.5f;
            GL.Color(Linear(new Color(1f, 1f, 1f, 0.9f)));
            GL.Vertex(start); GL.Vertex(end);
            GL.Vertex(end); GL.Vertex(end + back + side);
            GL.Vertex(end); GL.Vertex(end + back - side);
        }

        // ---------------------------------------------------------------- AI debug label: the selected optimizer's best shot

        public Vector3 LabelPosition => target != null ? target.position + Vector3.up * 5.4f : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                Optimizer o = optimizers[selected];
                if (o?.Best == null) return null;
                float[] b = o.Best;
                return $"{o.Name}: turn {LaunchWorld3D.Yaw(b):F1}°, elevation {LaunchWorld3D.Pitch(b):F1}°, speed {LaunchWorld3D.Speed(b):F1} m/s\nmissed by {MissOf(o.BestFitness):F2} m";
            }
        }
    }
}
