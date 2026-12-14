// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using AICookbook.Shared;

namespace AICookbook.Pathfinding
{
    /// <summary>
    ///     Pathfinding in a 3D valley, built and drawn at runtime:
    ///     <list type="bullet">
    ///         <item>the grid is filled by scanning the scene with physics queries: ground height, bridges, and obstacles
    ///         closer to each cell than the radius of the units</item>
    ///         <item>roads, grass, mud and slopes cost differently; the costs are blurred so paths keep away from edges</item>
    ///         <item>units ask for paths through a queue, simplify them to the turns and follow them in curves, slowing down at the end</item>
    ///         <item>dragging an obstacle or the flag updates the grid and the paths</item>
    ///         <item>the search of the selected unit can be animated, and the panel compares A*, Dijkstra and greedy on it</item>
    ///     </list>
    /// </summary>
    public partial class PathfindingDemo : MonoBehaviour, IAIDebugLabel
    {
        enum View { Terrain, Cost, Search }

        // Settings
        SearchAlgorithm algorithm = SearchAlgorithm.AStar;
        Heuristic heuristic = Heuristic.Octile;
        bool diagonals = true;
        float agentRadius = 0.5f;
        int blurRadius = 1;
        float maxSlope = 30f;
        float turnDistance = 1.5f;
        float unitSpeed = 5f;
        bool showBoundaries = true;
        bool showCells;
        View view = View.Terrain;

        const float StoppingDistance = 2f;
        const int RequestsPerFrame = 2;

        // World
        PathGrid grid;
        Material litMaterial, overlayMaterial;
        Mesh terrainMesh;
        MeshCollider terrainCollider;
        Color[] cellColours;     // linear, one per cell
        Color[] vertexColours;   // linear, six per cell (two triangles)
        float[,] corners;        // ground height at each grid corner
        bool coloursDirty = true;
        float scanMilliseconds;
        Light sun;
        float previousShadowDistance;

        class Obstacle
        {
            public ObstacleSpec Spec;
            public Transform Transform;
        }

        class Bridge
        {
            public BridgeSpec Spec;
            public float HeightFrom, HeightTo;
        }

        readonly Dictionary<Collider, Obstacle> obstacles = new Dictionary<Collider, Obstacle>();
        readonly HashSet<Collider> walkways = new HashSet<Collider>();
        readonly List<Bridge> bridges = new List<Bridge>();

        // Units
        class Unit
        {
            public int Number;
            public Color Colour;
            public Transform Body;
            public Collider Collider;
            public readonly PathFollower Follower = new PathFollower();
            public PathSearch Search;
            public List<Cell> Cells = new List<Cell>();
            public List<Cell> Waypoints = new List<Cell>();
            public TurnPath Path;
            public bool Queued;
            public bool NoPath;
            public float Milliseconds;
        }

        readonly List<Unit> units = new List<Unit>();
        readonly Queue<Unit> requests = new Queue<Unit>();
        int selected;
        int searchesDone;

        static readonly Color[] UnitColours =
        {
            new Color32(235, 95, 80, 255), new Color32(80, 160, 235, 255), new Color32(245, 195, 60, 255),
            new Color32(170, 115, 225, 255), new Color32(90, 205, 150, 255),
        };

        // Goal
        Vector2 goal = PathWorld.DefaultGoal;
        Vector2 requestedGoal = PathWorld.DefaultGoal;
        Transform flag;
        Collider flagCollider;
        Vector2 goalAtLastRequest;
        float lastGoalRequest;

        // Search of the selected unit, animated or compared
        PathSearch animated;
        bool animating, paused;
        float expansionsPerSecond = 120f;
        float stepBudget;
        readonly PathSearch[] comparison = new PathSearch[3];
        readonly float[] comparisonMs = new float[3];
        bool comparisonDirty = true;

        // Camera and input
        Camera cam;
        Vector3 pivot = new Vector3(PathWorld.Columns * 0.5f, 1f, PathWorld.Rows * 0.5f - 1f);
        float yaw, pitch = 56f, distance = 84f;
        Obstacle dragged;
        Vector2 dragOffset;
        bool draggingFlag;
        float rescanTimer;
        bool gridDirty;
        Cell? hovered;
        Vector3 lastMouse;

        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[16];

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
            sunObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;

            Shader lit = Resources.Load<Shader>("AICookbook-VertexLit");
            if (lit == null) lit = Shader.Find("AICookbook/VertexLit");
            litMaterial = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
            Shader overlay = Resources.Load<Shader>("AICookbook-GLColoredDepth");
            overlayMaterial = overlay != null ? new Material(overlay) { hideFlags = HideFlags.HideAndDontSave } : GLMaterial.Get();

            grid = new PathGrid(PathWorld.Rows, PathWorld.Columns);
            BuildTerrain();
            BuildBridges();
            BuildObstacles();
            BuildFlag();
            BuildUnits();
            Scan();
            RequestAll();
        }

        void OnEnable() => AIDebugView.Register(this);
        void OnDisable() => AIDebugView.Unregister(this);

        void OnDestroy()
        {
            QualitySettings.shadowDistance = previousShadowDistance;
            if (litMaterial != null) Destroy(litMaterial);
            if (overlayMaterial != null && overlayMaterial != GLMaterial.Get()) Destroy(overlayMaterial);
        }

        // ---------------------------------------------------------------- building the world

        static Vector3 CellCentre(Cell cell) => new Vector3(cell.Column + 0.5f, 0f, cell.Row + 0.5f);

        static Cell CellAt(Vector2 point) => new Cell(
            Mathf.Clamp(Mathf.FloorToInt(point.y), 0, PathWorld.Rows - 1),
            Mathf.Clamp(Mathf.FloorToInt(point.x), 0, PathWorld.Columns - 1));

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

        void BuildTerrain()
        {
            int columns = PathWorld.Columns, rows = PathWorld.Rows;
            corners = new float[columns + 1, rows + 1];
            for (int x = 0; x <= columns; x++)
                for (int z = 0; z <= rows; z++)
                    corners[x, z] = PathWorld.Height(x, z);

            var builder = new MeshBuilder();
            cellColours = new Color[columns * rows];
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    var c00 = new Vector3(column, corners[column, row], row);
                    var c10 = new Vector3(column + 1, corners[column + 1, row], row);
                    var c01 = new Vector3(column, corners[column, row + 1], row + 1);
                    var c11 = new Vector3(column + 1, corners[column + 1, row + 1], row + 1);
                    Color colour = GroundColour(row, column);
                    builder.TriangleUp(c00, c01, c11, colour);
                    builder.TriangleUp(c00, c11, c10, colour);
                    cellColours[grid.Index(new Cell(row, column))] = colour.linear;
                }
            }
            terrainMesh = builder.ToMesh("Valley");
            terrainMesh.MarkDynamic();
            vertexColours = new Color[terrainMesh.vertexCount];

            GameObject ground = MeshObject("Valley", terrainMesh, transform);
            terrainCollider = ground.AddComponent<MeshCollider>();
            // A copy for the collider: the drawn mesh changes colour all the time, the shape never does
            terrainCollider.sharedMesh = Instantiate(terrainMesh);

            // Water: one flat sheet along the river, the ground hides it everywhere else
            var water = new MeshBuilder();
            float y = PathWorld.WaterLevel;
            water.Quad(new Vector3(29f, y, 0f), new Vector3(29f, y, rows), new Vector3(43f, y, rows), new Vector3(43f, y, 0f),
                new Vector3(36f, y - 1f, rows * 0.5f), new Color32(70, 140, 200, 255));
            GameObject waterObject = MeshObject("Water", water.ToMesh("Water"), transform);
            waterObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary> Colour of the ground of a cell: its region, rock where it is steep, and a little noise </summary>
        Color GroundColour(int row, int column)
        {
            float x = column + 0.5f, z = row + 0.5f;
            Region region = PathWorld.RegionAt(x, z);
            float noise = Mathf.PerlinNoise(x * 0.35f, z * 0.35f) * 0.12f - 0.06f;
            Color colour = region switch
            {
                Region.Road => new Color32(201, 176, 128, 255),
                Region.Mud => new Color32(112, 84, 56, 255),
                Region.Water => new Color32(84, 98, 88, 255),
                _ => Color.Lerp(new Color32(92, 150, 72, 255), new Color32(132, 170, 84, 255), Mathf.InverseLerp(0.2f, 2.2f, PathWorld.Height(x, z))),
            };
            if (region == Region.Grass || region == Region.Mud)
                colour = Color.Lerp(colour, new Color32(128, 120, 110, 255), Mathf.InverseLerp(22f, 34f, CornerSlope(row, column)));
            return new Color(colour.r + noise, colour.g + noise, colour.b + noise * 0.5f, 1f);
        }

        /// <summary> Slope of a cell from the heights of its four corners, in degrees </summary>
        float CornerSlope(int row, int column)
        {
            float h00 = corners[column, row], h10 = corners[column + 1, row];
            float h01 = corners[column, row + 1], h11 = corners[column + 1, row + 1];
            float gx = (h10 + h11 - h00 - h01) * 0.5f;
            float gz = (h01 + h11 - h00 - h10) * 0.5f;
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        void BuildBridges()
        {
            var plank = new Color32(150, 108, 66, 255);
            var rail = new Color32(110, 78, 50, 255);
            foreach (BridgeSpec spec in PathWorld.Bridges)
            {
                var bridge = new Bridge
                {
                    Spec = spec,
                    HeightFrom = PathWorld.Height(spec.From.x, spec.From.y) + 0.08f,
                    HeightTo = PathWorld.Height(spec.To.x, spec.To.y) + 0.08f,
                };
                bridges.Add(bridge);

                var from = new Vector3(spec.From.x, bridge.HeightFrom, spec.From.y);
                var to = new Vector3(spec.To.x, bridge.HeightTo, spec.To.y);
                Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized * (spec.Width * 0.5f - 0.08f);

                var builder = new MeshBuilder();
                builder.Beam(from - Vector3.up * 0.25f, to - Vector3.up * 0.25f, spec.Width, 0.25f, plank);
                for (int s = -1; s <= 1; s += 2)
                {
                    builder.Beam(from + side * s + Vector3.up * 0.55f, to + side * s + Vector3.up * 0.55f, 0.12f, 0.12f, rail);
                    for (int i = 0; i <= 4; i++)
                    {
                        Vector3 post = Vector3.Lerp(from, to, i / 4f) + side * s;
                        builder.Box(post, new Vector3(0.14f, 0.62f, 0.14f), 0f, rail);
                    }
                }
                GameObject deck = MeshObject("Bridge", builder.ToMesh("Bridge"), transform);

                // The walkable surface, for the scan: a box whose top is the deck
                var surface = new GameObject("Deck");
                surface.transform.SetParent(deck.transform, false);
                surface.transform.position = (from + to) * 0.5f - Vector3.up * 0.125f;
                surface.transform.rotation = Quaternion.LookRotation(to - from);
                var box = surface.AddComponent<BoxCollider>();
                box.size = new Vector3(spec.Width, 0.25f, Vector3.Distance(from, to));
                walkways.Add(box);
            }
        }

        void BuildObstacles()
        {
            var root = new GameObject("Obstacles").transform;
            root.SetParent(transform, false);
            int index = 0;
            foreach (ObstacleSpec spec in PathWorld.Obstacles)
            {
                var builder = new MeshBuilder();
                var go = new GameObject($"{spec.Kind} {index++}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(spec.Position.x, PathWorld.Height(spec.Position.x, spec.Position.y), spec.Position.y);
                go.transform.rotation = Quaternion.Euler(0f, spec.Angle, 0f);
                Collider collider;

                switch (spec.Kind)
                {
                    case ObstacleKind.Tree:
                    {
                        builder.Prism(Vector3.down * 0.3f, 0.22f, 0.16f, 1.6f, 6, 0f, new Color32(110, 80, 52, 255));
                        var leaves = (Color)new Color32(54, 118, 64, 255);
                        builder.Prism(Vector3.up * 1.0f, 1.25f, 0f, spec.Height * 0.55f, 7, 10f, leaves);
                        builder.Prism(Vector3.up * (1.0f + spec.Height * 0.35f), 0.95f, 0f, spec.Height * 0.5f, 7, 30f, leaves * 1.12f);
                        var capsule = go.AddComponent<CapsuleCollider>();
                        capsule.radius = 0.45f;
                        capsule.height = 2.5f;
                        capsule.center = Vector3.up * 1.2f;
                        collider = capsule;
                        break;
                    }
                    case ObstacleKind.Wall:
                    {
                        builder.Box(Vector3.down * 0.5f, new Vector3(spec.Size.x, spec.Height + 0.5f, spec.Size.y), 0f, new Color32(150, 146, 138, 255), 0.06f);
                        var box = go.AddComponent<BoxCollider>();
                        box.size = new Vector3(spec.Size.x, spec.Height, spec.Size.y);
                        box.center = Vector3.up * spec.Height * 0.5f;
                        collider = box;
                        break;
                    }
                    default:
                    {
                        builder.Box(Vector3.down * 0.4f, new Vector3(spec.Size.x, spec.Height + 0.4f, spec.Size.y), 0f, new Color32(128, 122, 116, 255), spec.Size.x * 0.25f);
                        var box = go.AddComponent<BoxCollider>();
                        box.size = new Vector3(spec.Size.x, spec.Height, spec.Size.y);
                        box.center = Vector3.up * spec.Height * 0.5f;
                        collider = box;
                        break;
                    }
                }

                go.AddComponent<MeshFilter>().sharedMesh = builder.ToMesh(go.name);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = litMaterial;
                obstacles[collider] = new Obstacle { Spec = spec, Transform = go.transform };
            }
        }

        void BuildFlag()
        {
            var builder = new MeshBuilder();
            builder.Prism(Vector3.zero, 0.55f, 0.45f, 0.12f, 10, 0f, new Color32(60, 60, 66, 255));
            builder.Prism(Vector3.zero, 0.06f, 0.05f, 2.6f, 6, 0f, new Color32(235, 235, 240, 255));
            var flagColour = (Color)new Color32(250, 205, 50, 255);
            Vector3 a = new Vector3(0.05f, 2.55f, 0f), b = new Vector3(0.05f, 1.85f, 0f), c = new Vector3(1.1f, 2.2f, 0f);
            builder.Triangle(a, b, c, new Vector3(0.4f, 2.2f, -1f), flagColour);
            builder.Triangle(a, b, c, new Vector3(0.4f, 2.2f, 1f), flagColour);
            GameObject go = MeshObject("Flag", builder.ToMesh("Flag"), transform);
            flag = go.transform;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = 0.7f;
            capsule.height = 3f;
            capsule.center = Vector3.up * 1.4f;
            capsule.isTrigger = true;
            flagCollider = capsule;
            PlaceFlag();
        }

        void BuildUnits()
        {
            for (int i = 0; i < PathWorld.Spawns.Length; i++)
            {
                Color colour = UnitColours[i % UnitColours.Length];
                var builder = new MeshBuilder();
                builder.Prism(Vector3.zero, 0.42f, 0.36f, 0.9f, 8, 22.5f, colour);
                builder.Prism(Vector3.up * 0.9f, 0.36f, 0f, 0.45f, 8, 22.5f, colour * 0.85f);
                builder.Box(new Vector3(0f, 0.55f, 0.3f), new Vector3(0.42f, 0.2f, 0.16f), 0f, new Color32(30, 34, 44, 255));
                GameObject go = MeshObject($"Unit {i + 1}", builder.ToMesh("Unit"), transform);
                var sphere = go.AddComponent<SphereCollider>();
                sphere.radius = 0.75f;
                sphere.center = Vector3.up * 0.6f;
                sphere.isTrigger = true;

                var unit = new Unit { Number = i + 1, Colour = colour, Body = go.transform, Collider = sphere };
                unit.Follower.Position = PathWorld.Spawns[i];
                unit.Follower.Forward = Vector2.right;
                units.Add(unit);
                PlaceUnit(unit);
            }
        }

        // ---------------------------------------------------------------- heights

        /// <summary> Height of whatever an agent stands on at (x, z): a bridge deck or the ground </summary>
        float SurfaceHeight(Vector2 point)
        {
            float height = GroundHeight(point);
            foreach (Bridge bridge in bridges)
            {
                Vector2 along = bridge.Spec.To - bridge.Spec.From;
                float t = Vector2.Dot(point - bridge.Spec.From, along) / along.sqrMagnitude;
                if (t < 0f || t > 1f) continue;
                Vector2 closest = bridge.Spec.From + along * t;
                if (Vector2.Distance(point, closest) > bridge.Spec.Width * 0.5f) continue;
                height = Mathf.Max(height, Mathf.Lerp(bridge.HeightFrom, bridge.HeightTo, t));
            }
            return height;
        }

        /// <summary> Height of the ground mesh at (x, z): the triangle under the point, as it is drawn </summary>
        float GroundHeight(Vector2 point)
        {
            float x = Mathf.Clamp(point.x, 0f, PathWorld.Columns - 1e-3f), z = Mathf.Clamp(point.y, 0f, PathWorld.Rows - 1e-3f);
            int column = (int)x, row = (int)z;
            float u = x - column, v = z - row;
            float h00 = corners[column, row], h10 = corners[column + 1, row];
            float h01 = corners[column, row + 1], h11 = corners[column + 1, row + 1];
            // The cell is split along its diagonal from (0, 0) to (1, 1)
            return v > u
                ? h00 + (h11 - h01) * u + (h01 - h00) * v
                : h00 + (h10 - h00) * u + (h11 - h10) * v;
        }

        void PlaceUnit(Unit unit)
        {
            Vector2 p = unit.Follower.Position;
            unit.Body.position = new Vector3(p.x, SurfaceHeight(p), p.y);
            Vector2 f = unit.Follower.Forward;
            unit.Body.rotation = Quaternion.LookRotation(new Vector3(f.x, 0f, f.y));
        }

        void PlaceFlag() => flag.position = new Vector3(goal.x, SurfaceHeight(goal), goal.y);

        // ---------------------------------------------------------------- scanning the scene into the grid

        /// <summary>
        ///     Fills the grid from the scene: a ray down from above each cell finds the ground or a bridge deck, and a capsule
        ///     as wide as the units checks whether an obstacle is in the way. Moving an obstacle only needs a new scan.
        /// </summary>
        void Scan()
        {
            var watch = Stopwatch.StartNew();
            Physics.SyncTransforms();
            float radius = Mathf.Max(0.05f, agentRadius);

            for (int row = 0; row < grid.Rows; row++)
            {
                for (int column = 0; column < grid.Columns; column++)
                {
                    var cell = new Cell(row, column);
                    Vector3 centre = CellCentre(cell);
                    var sample = new CellSample { Region = PathWorld.RegionAt(centre.x, centre.z), Slope = CornerSlope(row, column), Height = corners[column, row] };

                    int count = Physics.RaycastNonAlloc(new Ray(centre + Vector3.up * 30f, Vector3.down), hits, 60f, ~0, QueryTriggerInteraction.Ignore);
                    float best = float.NegativeInfinity;
                    for (int i = 0; i < count; i++)
                    {
                        Collider c = hits[i].collider;
                        bool deck = walkways.Contains(c);
                        if ((c != terrainCollider && !deck) || hits[i].point.y <= best) continue;
                        best = hits[i].point.y;
                        sample.Height = best;
                        if (deck)
                        {
                            sample.Region = Region.Road;
                            sample.Slope = Vector3.Angle(hits[i].normal, Vector3.up);
                        }
                        else
                        {
                            sample.Region = PathWorld.RegionAt(centre.x, centre.z);
                            sample.Slope = CornerSlope(row, column);
                        }
                    }

                    Vector3 bottom = new Vector3(centre.x, sample.Height + 0.3f + radius, centre.z);
                    Vector3 top = new Vector3(centre.x, sample.Height + 2f, centre.z);
                    int touching = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < touching && !sample.Obstacle; i++)
                        sample.Obstacle = obstacles.ContainsKey(overlaps[i]);

                    grid.Set(cell, sample);
                }
            }
            scanMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
            RebuildGrid();
        }

        /// <summary> Applies the settings that do not need a new scan (slope limit, blur, diagonals) and asks for new paths </summary>
        void RebuildGrid()
        {
            grid.MaxSlope = maxSlope;
            grid.BlurRadius = blurRadius;
            grid.AllowDiagonals = diagonals;
            grid.Rebuild();
            coloursDirty = true;
            RequestAll();
        }

        // ---------------------------------------------------------------- path requests

        void RequestAll()
        {
            foreach (Unit unit in units) Request(unit);
            goalAtLastRequest = goal;
            lastGoalRequest = Time.time;
            comparisonDirty = true;
            animating = false;
        }

        void Request(Unit unit)
        {
            if (unit.Queued) return;
            unit.Queued = true;
            requests.Enqueue(unit);
        }

        /// <summary>
        ///     Solves a few queued requests per frame, so many units asking at once spread the work over several frames
        ///     instead of stalling one
        /// </summary>
        void ProcessRequests()
        {
            for (int i = 0; i < RequestsPerFrame && requests.Count > 0; i++)
            {
                Unit unit = requests.Dequeue();
                unit.Queued = false;
                FindPath(unit);
            }
        }

        /// <summary> Where a search from <paramref name="from"/> to the goal starts and ends: the nearest walkable cells </summary>
        bool Endpoints(Vector2 from, out Cell start, out Cell end)
        {
            Cell? s = grid.NearestWalkable(CellAt(from));
            Cell? e = grid.NearestWalkable(CellAt(goal));
            start = s ?? default;
            end = e ?? default;
            return s.HasValue && e.HasValue;
        }

        void FindPath(Unit unit)
        {
            var watch = Stopwatch.StartNew();
            Vector2 position = unit.Follower.Position;
            unit.NoPath = true;
            unit.Path = null;
            unit.Cells.Clear();
            unit.Waypoints.Clear();

            if (Endpoints(position, out Cell start, out Cell end))
            {
                unit.Search = new PathSearch(grid, start, end, algorithm, heuristic).Run();
                if (unit.Search.Status == SearchStatus.Found)
                {
                    unit.NoPath = false;
                    unit.Cells = unit.Search.Path();
                    unit.Waypoints = PathSimplifier.Waypoints(unit.Cells);

                    // The agent starts where it stands and ends on the goal itself; if either is blocked, at the nearest free cell
                    var points = new List<Vector2>(unit.Waypoints.Count + 1);
                    Vector3 startCentre = CellCentre(start);
                    points.Add(start == CellAt(position) ? position : new Vector2(startCentre.x, startCentre.z));
                    if (start != CellAt(position)) points.Insert(0, position);
                    for (int i = 1; i < unit.Waypoints.Count - 1; i++)
                    {
                        Vector3 c = CellCentre(unit.Waypoints[i]);
                        points.Add(new Vector2(c.x, c.z));
                    }
                    Vector3 endCentre = CellCentre(end);
                    points.Add(end == CellAt(goal) ? goal : new Vector2(endCentre.x, endCentre.z));

                    unit.Path = new TurnPath(points, turnDistance, StoppingDistance);
                }
            }
            else
            {
                unit.Search = null;
            }

            if (unit.NoPath) unit.Follower.Stop();
            else unit.Follower.Follow(unit.Path);
            unit.Milliseconds = (float)watch.Elapsed.TotalMilliseconds;
            searchesDone++;
            if (unit.Number - 1 == selected)
            {
                comparisonDirty = true;
                coloursDirty = true;
            }
        }

        /// <summary> The three algorithms on the selected unit's search, timed </summary>
        void Compare()
        {
            comparisonDirty = false;
            Unit unit = units[selected];
            if (!Endpoints(unit.Follower.Position, out Cell start, out Cell end))
            {
                for (int i = 0; i < comparison.Length; i++) comparison[i] = null;
                return;
            }
            for (int i = 0; i < comparison.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                comparison[i] = new PathSearch(grid, start, end, (SearchAlgorithm)i, heuristic).Run();
                comparisonMs[i] = (float)watch.Elapsed.TotalMilliseconds;
            }
        }

        /// <summary> Starts the selected unit's search again, one expansion at a time </summary>
        void Animate()
        {
            Unit unit = units[selected];
            if (!Endpoints(unit.Follower.Position, out Cell start, out Cell end)) return;
            animated = new PathSearch(grid, start, end, algorithm, heuristic);
            animating = true;
            paused = false;
            stepBudget = 0f;
            view = View.Search;
            coloursDirty = true;
        }

        /// <summary> Search shown in the Search view: the animated one, or the selected unit's last one </summary>
        PathSearch ShownSearch => animating ? animated : units.Count > 0 ? units[selected].Search : null;

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (grid == null) return;
            HandleInput();

            if (gridDirty)
            {
                rescanTimer -= Time.deltaTime;
                if (rescanTimer <= 0f)
                {
                    gridDirty = false;
                    Scan();
                }
            }

            // The flag being dragged: new paths when it has moved far enough, but not more than five times a second
            if (Vector2.Distance(goal, goalAtLastRequest) > 0.5f && Time.time - lastGoalRequest > 0.2f) RequestAll();

            ProcessRequests();
            if (comparisonDirty && requests.Count == 0) Compare();

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (Unit unit in units)
            {
                unit.Follower.Speed = unitSpeed;
                Cell cell = CellAt(unit.Follower.Position);
                float ground = grid.Walkable(cell) ? grid.BaseCost(cell) : 2f;
                // Slower on bad ground: full speed on roads, about 70% on grass, 40% in mud
                unit.Follower.Step(dt, Mathf.Clamp(1f / Mathf.Sqrt(ground), 0.3f, 1f));
                PlaceUnit(unit);
            }

            if (animating && !paused && animated != null && animated.Status == SearchStatus.Running)
            {
                stepBudget += expansionsPerSecond * Time.deltaTime;
                int steps = Mathf.Min((int)stepBudget, 5000);
                stepBudget -= steps;
                for (int i = 0; i < steps && animated.Step(); i++) { }
                if (steps > 0) coloursDirty = true;
            }

            if (coloursDirty) Recolour();
        }

        // ---------------------------------------------------------------- input

        void HandleInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            hovered = null;
            if (cam == null) return;

            Vector3 mouse = Input.mousePosition;
            Vector3 delta = mouse - lastMouse;
            lastMouse = mouse;
            Vector2 guiMouse = new Vector2(mouse.x, Screen.height - mouse.y);
            bool overPanel = panelRect.Contains(guiMouse);
            Ray ray = cam.ScreenPointToRay(mouse);
            bool onGround = terrainCollider.Raycast(ray, out RaycastHit groundHit, 500f);
            Vector2 groundPoint = new Vector2(groundHit.point.x, groundHit.point.z);
            if (onGround && !overPanel) hovered = CellAt(groundPoint);

            // Camera: right drag orbits, middle drag (or shift + right drag) pans, the wheel zooms
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetMouseButton(2) || (Input.GetMouseButton(1) && shift))
            {
                float speed = distance * 0.0016f;
                Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
                pivot -= heading * new Vector3(delta.x, 0f, delta.y) * speed;
                pivot.x = Mathf.Clamp(pivot.x, 0f, PathWorld.Columns);
                pivot.z = Mathf.Clamp(pivot.z, 0f, PathWorld.Rows);
            }
            else if (Input.GetMouseButton(1))
            {
                yaw += delta.x * 0.25f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.25f, 12f, 88f);
            }
            if (!overPanel && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                distance = Mathf.Clamp(distance * (1f - Input.mouseScrollDelta.y * 0.1f), 12f, 120f);

            // Left button: drag an obstacle or the flag, select a unit, or place the goal
            if (Input.GetMouseButtonDown(0) && !overPanel)
            {
                int count = Physics.RaycastNonAlloc(ray, hits, 500f, ~0, QueryTriggerInteraction.Collide);
                RaycastHit? nearest = null;
                for (int i = 0; i < count; i++)
                    if (nearest == null || hits[i].distance < nearest.Value.distance) nearest = hits[i];

                if (nearest.HasValue && obstacles.TryGetValue(nearest.Value.collider, out Obstacle obstacle))
                {
                    dragged = obstacle;
                    Vector3 p = obstacle.Transform.position;
                    dragOffset = new Vector2(p.x, p.z) - (onGround ? groundPoint : new Vector2(p.x, p.z));
                }
                else if (nearest.HasValue && nearest.Value.collider == flagCollider)
                {
                    draggingFlag = true;
                }
                else if (nearest.HasValue && units.Exists(u => u.Collider == nearest.Value.collider))
                {
                    selected = units.FindIndex(u => u.Collider == nearest.Value.collider);
                    animating = false;
                    comparisonDirty = true;
                    coloursDirty = true;
                }
                else if (onGround)
                {
                    MoveGoal(groundPoint);
                    RequestAll();
                    draggingFlag = true;
                }
            }

            if (Input.GetMouseButton(0) && onGround)
            {
                if (dragged != null)
                {
                    Vector2 p = groundPoint + dragOffset;
                    p.x = Mathf.Clamp(p.x, 0.5f, PathWorld.Columns - 0.5f);
                    p.y = Mathf.Clamp(p.y, 0.5f, PathWorld.Rows - 0.5f);
                    dragged.Transform.position = new Vector3(p.x, GroundHeight(p), p.y);
                    if (!gridDirty)
                    {
                        gridDirty = true;
                        rescanTimer = 0.12f;
                    }
                }
                else if (draggingFlag)
                {
                    MoveGoal(groundPoint);
                }
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (dragged != null)
                {
                    dragged = null;
                    gridDirty = true;
                    rescanTimer = 0f;
                }
                if (draggingFlag && Vector2.Distance(goal, goalAtLastRequest) > 0.01f) RequestAll();
                draggingFlag = false;
            }
#endif
        }

        void MoveGoal(Vector2 point)
        {
            goal = new Vector2(Mathf.Clamp(point.x, 0.2f, PathWorld.Columns - 0.2f), Mathf.Clamp(point.y, 0.2f, PathWorld.Rows - 0.2f));
            PlaceFlag();
        }

        // ---------------------------------------------------------------- camera

        void LateUpdate()
        {
            if (cam == null) return;

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.rotation = rotation;
            cam.transform.position = pivot - rotation * Vector3.forward * distance;

            // Shift the picture left so the valley is centred in the part of the screen the panel leaves free
            float scale = OverlayScale.Current;
            float panelWidth = Mathf.Min(PanelWidth(scale), Screen.width * 0.5f);
            cam.ResetProjectionMatrix();
            Matrix4x4 projection = cam.projectionMatrix;
            projection.m02 = panelWidth / Mathf.Max(1f, Screen.width);
            cam.projectionMatrix = projection;
        }

        // ---------------------------------------------------------------- colouring the ground

        static readonly Color OpenColor = new Color(0.98f, 0.82f, 0.3f);

        /// <summary> Paints each cell of the ground for the current view </summary>
        void Recolour()
        {
            coloursDirty = false;
            PathSearch search = ShownSearch;
            float maxCost = 1f;
            if (view == View.Search && search != null)
                for (int i = 0; i < grid.CellCount; i++)
                {
                    Cell cell = grid.CellAt(i);
                    if (search.IsClosed(cell)) maxCost = Mathf.Max(maxCost, search.CostTo(cell));
                }

            for (int i = 0; i < grid.CellCount; i++)
            {
                Cell cell = grid.CellAt(i);
                Color colour = cellColours[i];
                switch (view)
                {
                    case View.Cost:
                        colour = CostColour(cell).linear;
                        break;
                    case View.Search when search != null:
                        if (search.IsClosed(cell))
                        {
                            float t = Mathf.Clamp01(search.CostTo(cell) / maxCost);
                            colour = Color.Lerp(colour, Color.Lerp(new Color(0.18f, 0.3f, 0.75f), new Color(0.2f, 0.85f, 0.85f), t).linear, 0.75f);
                        }
                        else if (search.IsOpen(cell))
                        {
                            colour = Color.Lerp(colour, OpenColor.linear, 0.65f);
                        }
                        else
                        {
                            colour *= 0.55f;
                        }
                        break;
                }
                for (int v = 0; v < 6; v++) vertexColours[i * 6 + v] = colour;
            }
            terrainMesh.colors = vertexColours;
        }

        /// <summary> Heat map of the cost: pale on roads, orange on grass, deep red in mud; dark where blocked </summary>
        Color CostColour(Cell cell)
        {
            switch (grid.BlockedBy(cell))
            {
                case Blocked.Obstacle: return new Color32(60, 24, 34, 255);
                case Blocked.Water: return new Color32(30, 52, 86, 255);
                case Blocked.Steep: return new Color32(48, 46, 54, 255);
            }
            float t = Mathf.InverseLerp(1f, 6f, grid.Cost(cell));
            return t < 0.25f
                ? Color.Lerp(new Color32(250, 244, 190, 255), new Color32(245, 170, 80, 255), t / 0.25f)
                : Color.Lerp(new Color32(245, 170, 80, 255), new Color32(170, 40, 80, 255), (t - 0.25f) / 0.75f);
        }

        // ---------------------------------------------------------------- drawing paths and marks (GL, hidden behind what is closer)

        void OnRenderObject()
        {
            if (grid == null || cam == null || Camera.current != cam || overlayMaterial == null) return;

            overlayMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);

            Unit chosen = units[selected];
            if (showCells && chosen.Cells.Count > 0)
            {
                foreach (Cell cell in chosen.Cells)
                {
                    Vector3 c = CellCentre(cell);
                    Square(new Vector2(c.x, c.z), 0.16f, new Color(1f, 1f, 1f, 0.75f));
                }
            }

            foreach (Unit unit in units)
            {
                if (unit.Path == null) continue;
                Color colour = unit.Colour;
                colour.a = unit.Number - 1 == selected ? 1f : 0.8f;
                float width = unit.Number - 1 == selected ? 0.3f : 0.2f;
                // Only what is left to walk
                Ribbon(unit.Follower.Position, unit.Path.Points[Mathf.Min(unit.Follower.Target, unit.Path.Last)], width, colour);
                for (int i = Mathf.Max(1, unit.Follower.Target); i < unit.Path.Last; i++)
                    Ribbon(unit.Path.Points[i], unit.Path.Points[i + 1], width, colour);

                if (showBoundaries && unit.Number - 1 == selected)
                {
                    for (int i = Mathf.Max(1, unit.Follower.Target); i < unit.Path.Last; i++)
                    {
                        Vector2 d = unit.Path.Directions[i];
                        Vector2 across = new Vector2(-d.y, d.x) * 0.9f;
                        Ribbon(unit.Path.BoundaryPoints[i] - across, unit.Path.BoundaryPoints[i] + across, 0.07f, new Color(1f, 1f, 1f, 0.9f));
                        Square(unit.Path.Points[i], 0.14f, colour);
                    }
                }
            }

            // Selected unit and units with no way to the goal
            foreach (Unit unit in units)
            {
                if (unit.Number - 1 == selected) Ring(unit.Follower.Position, 0.85f, 0.08f, Color.white);
                if (unit.NoPath && !unit.Queued) Ring(unit.Follower.Position, 0.7f, 0.12f, new Color(1f, 0.25f, 0.25f));
            }

            // Goal: where it was put and, if that cell is blocked, the free cell used instead
            Ring(goal, 0.9f, 0.08f, new Color(1f, 0.85f, 0.25f));
            Cell goalCell = CellAt(goal);
            if (!grid.Walkable(goalCell))
            {
                Cell? free = grid.NearestWalkable(goalCell);
                if (free.HasValue)
                {
                    Vector3 c = CellCentre(free.Value);
                    Ribbon(goal, new Vector2(c.x, c.z), 0.06f, new Color(1f, 0.85f, 0.25f, 0.8f));
                    Square(new Vector2(c.x, c.z), 0.25f, new Color(1f, 0.85f, 0.25f, 0.9f));
                }
            }

            if (hovered.HasValue)
            {
                Vector3 c = CellCentre(hovered.Value);
                Outline(new Vector2(c.x, c.z), 0.5f, new Color(1f, 1f, 1f, 0.7f));
            }

            GL.End();
            GL.PopMatrix();
        }

        const float Lift = 0.12f;

        Vector3 OnSurface(Vector2 p) => new Vector3(p.x, SurfaceHeight(p) + Lift, p.y);

        /// <summary> Flat band from a to b following the ground, split into short pieces so it bends over hills </summary>
        void Ribbon(Vector2 a, Vector2 b, float width, Color colour)
        {
            Vector2 along = b - a;
            float length = along.magnitude;
            if (length < 1e-4f) return;
            Vector2 side = new Vector2(-along.y, along.x) / length * (width * 0.5f);
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 0.5f));
            GL.Color(colour);
            for (int i = 0; i < pieces; i++)
            {
                Vector2 p0 = a + along * (i / (float)pieces), p1 = a + along * ((i + 1) / (float)pieces);
                float h0 = SurfaceHeight(p0) + Lift, h1 = SurfaceHeight(p1) + Lift;
                GL.Vertex3(p0.x - side.x, h0, p0.y - side.y);
                GL.Vertex3(p0.x + side.x, h0, p0.y + side.y);
                GL.Vertex3(p1.x + side.x, h1, p1.y + side.y);
                GL.Vertex3(p1.x - side.x, h1, p1.y - side.y);
            }
        }

        void Square(Vector2 c, float half, Color colour)
        {
            GL.Color(colour);
            float h = SurfaceHeight(c) + Lift + 0.01f;
            GL.Vertex3(c.x - half, h, c.y - half);
            GL.Vertex3(c.x - half, h, c.y + half);
            GL.Vertex3(c.x + half, h, c.y + half);
            GL.Vertex3(c.x + half, h, c.y - half);
        }

        void Outline(Vector2 c, float half, Color colour)
        {
            Vector2 a = c + new Vector2(-half, -half), b = c + new Vector2(half, -half), d = c + new Vector2(half, half), e = c + new Vector2(-half, half);
            Ribbon(a, b, 0.05f, colour);
            Ribbon(b, d, 0.05f, colour);
            Ribbon(d, e, 0.05f, colour);
            Ribbon(e, a, 0.05f, colour);
        }

        void Ring(Vector2 c, float radius, float width, Color colour)
        {
            const int sides = 24;
            GL.Color(colour);
            float h = SurfaceHeight(c) + Lift;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 i0 = c + d0 * (radius - width), o0 = c + d0 * radius, i1 = c + d1 * (radius - width), o1 = c + d1 * radius;
                GL.Vertex3(i0.x, h, i0.y);
                GL.Vertex3(o0.x, h, o0.y);
                GL.Vertex3(o1.x, h, o1.y);
                GL.Vertex3(i1.x, h, i1.y);
            }
        }

        // ---------------------------------------------------------------- AI debug label: the cell under the mouse

        public Vector3 LabelPosition => hovered.HasValue ? OnSurface(new Vector2(hovered.Value.Column + 0.5f, hovered.Value.Row + 0.5f)) + Vector3.up * 0.6f : Vector3.zero;

        public string DebugLabel
        {
            get
            {
                if (!hovered.HasValue || grid == null) return null;
                Cell cell = hovered.Value;
                CellSample sample = grid.Sample(cell);
                switch (grid.BlockedBy(cell))
                {
                    case Blocked.Obstacle: return $"Blocked: an obstacle is closer than {agentRadius:F2} m";
                    case Blocked.Water: return "Blocked: water";
                    case Blocked.Steep: return $"Blocked: slope {sample.Slope:F0}° (max {maxSlope:F0}°)";
                }

                string text = $"{sample.Region} · slope {sample.Slope:F0}° · cost {grid.BaseCost(cell):F1} → blurred {grid.Cost(cell):F1}";
                PathSearch search = ShownSearch;
                if (search != null)
                {
                    float g = search.CostTo(cell);
                    float h = search.Estimate(cell);
                    text += float.IsInfinity(g) ? $"\nnot reached · h {h:F1}" : $"\ng {g:F1} · h {h:F1} · f {g + h:F1}";
                }
                return text;
            }
        }
    }
}
