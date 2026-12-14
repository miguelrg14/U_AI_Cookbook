// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.FlowFields
{
    public enum Avoidance { None, Separation, Orca }

    public class Agent
    {
        public Vector2 Position, Velocity;
        /// <summary> Velocity the flow field asks for, before avoiding the others </summary>
        public Vector2 Preferred;
        public float Radius;
        public int Group;
        /// <summary> Touching another agent in the last step </summary>
        public bool Overlapping;
    }

    /// <summary> Agents that start in one area and head for one goal, all sharing one flow field </summary>
    public class Group
    {
        public FlowField Field;
        public CellRect Spawn;
        public int Arrived;
    }

    /// <summary>
    ///     Hundreds of agents crossing a map. Each one reads where to go from its group's flow field and then avoids the
    ///     others: not at all, by pushing away from the ones too close (separation), or with ORCA, which picks a velocity
    ///     that won't collide with any neighbour in the next seconds. Agents that reach the goal start again from their
    ///     group's spawn area, so the crowd keeps flowing.
    /// </summary>
    public class Crowd
    {
        public const int MapWidth = 80, MapHeight = 45;
        public const float CellSize = 0.4f;
        public static readonly Vector2 MapOrigin = new Vector2(-16f, -9f);
        public static readonly string[] MapNames = { "Crossing", "Bottleneck", "Pillars" };

        public readonly CostGrid Grid = new CostGrid(MapWidth, MapHeight, CellSize, MapOrigin);
        public readonly List<Group> Groups = new List<Group>();
        public readonly List<Agent> Agents = new List<Agent>();

        public Avoidance Avoidance = Avoidance.Orca;
        public float MaxSpeed = 2f;
        public float Radius = 0.16f;
        public float TimeHorizon = 3f;
        public float NeighbourDistance = 1.5f;
        public int MaxNeighbours = 16;
        /// <summary> ORCA keeps this much more room around each agent than its body, so that pressure doesn't push bodies together </summary>
        public float Margin = 1.15f;

        // Statistics
        public float Time { get; private set; }
        public int OverlappingPairs { get; private set; }
        public float AverageSpeed { get; private set; }
        readonly Queue<float> arrivals = new Queue<float>();
        public float ArrivalsPerMinute => arrivals.Count * 60f / 30f;

        readonly Random random;
        readonly Dictionary<long, List<int>> buckets = new Dictionary<long, List<int>>();
        readonly List<OrcaLine> lines = new List<OrcaLine>();
        readonly List<(float distance, int index)> neighbours = new List<(float, int)>();

        public Crowd(int map, int agents, int seed = 0)
        {
            random = new Random(seed);
            LoadMap(map);
            SetAgentCount(agents);
        }

        // ---------------------------------------------------------------- maps

        public void LoadMap(int map)
        {
            Grid.Clear();
            Groups.Clear();
            Agents.Clear();
            var left = new CellRect(0, 0, 7, MapHeight - 1);
            var right = new CellRect(MapWidth - 8, 0, MapWidth - 1, MapHeight - 1);

            switch (map)
            {
                case 0: // Two groups swap sides through a row of blocks
                    for (int i = 0; i < 3; i++)
                    {
                        int y = 5 + i * 14;
                        Grid.Fill(new CellRect(37, y, 42, y + 6), CostGrid.Wall);
                    }
                    Grid.Fill(new CellRect(24, 18, 30, 26), CostGrid.Mud);
                    Grid.Fill(new CellRect(49, 18, 55, 26), CostGrid.Mud);
                    AddGroup(left, right);
                    AddGroup(right, left);
                    break;
                case 1: // Everyone through one door
                    Grid.Fill(new CellRect(40, 0, 41, MapHeight - 1), CostGrid.Wall);
                    Grid.Fill(new CellRect(40, 20, 41, 24), CostGrid.Open);
                    AddGroup(new CellRect(0, 0, 13, MapHeight - 1), right);
                    break;
                default: // A forest of pillars, with mud
                    var pillars = new Random(7);
                    for (int i = 0; i < 70; i++)
                    {
                        int x = pillars.Next(12, MapWidth - 14), y = pillars.Next(1, MapHeight - 3);
                        Grid.Fill(new CellRect(x, y, x + pillars.Next(1, 3), y + pillars.Next(1, 3)), CostGrid.Wall);
                    }
                    Grid.Fill(new CellRect(30, 8, 44, 16), CostGrid.Mud);
                    AddGroup(left, right);
                    break;
            }
            RebuildFields();
        }

        void AddGroup(CellRect spawn, CellRect goal) => Groups.Add(new Group { Spawn = spawn, Field = new FlowField(Grid, goal) });

        /// <summary> Rebuilds the fields whose map changed since they were built </summary>
        public void RebuildFields()
        {
            foreach (Group group in Groups)
                if (group.Field.Dirty) group.Field.Build();
        }

        public void SetGoal(int group, CellRect goal)
        {
            Groups[group].Field.SetGoal(goal);
            RebuildFields();
        }

        // ---------------------------------------------------------------- agents

        public void SetAgentCount(int count)
        {
            while (Agents.Count > count) Agents.RemoveAt(Agents.Count - 1);
            while (Agents.Count < count)
            {
                var agent = new Agent { Group = Agents.Count % Groups.Count, Radius = Radius };
                Agents.Add(agent);
                Respawn(agent);
            }
        }

        /// <summary> Somewhere free in its group's spawn area </summary>
        void Respawn(Agent agent)
        {
            CellRect spawn = Groups[agent.Group].Spawn;
            Vector2 best = Vector2.Zero;
            float bestClearance = -1f;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int x = random.Next(spawn.X0, spawn.X1 + 1), y = random.Next(spawn.Y0, spawn.Y1 + 1);
                if (!Grid.Walkable(x, y)) continue;
                Vector2 p = Grid.CellCentre(x, y) + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * CellSize * 0.6f;
                float clearance = float.MaxValue;
                foreach (Agent other in Agents)
                    if (other != agent) clearance = Math.Min(clearance, Vector2.Distance(other.Position, p));
                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    best = p;
                }
                if (clearance > 3f * agent.Radius) break;
            }
            agent.Position = best;
            agent.Velocity = Vector2.Zero;
        }

        // ---------------------------------------------------------------- simulation

        public void Step(float dt)
        {
            Time += dt;
            RebuildFields();
            BuildBuckets();

            // What each agent wants: follow its field at full speed
            foreach (Agent agent in Agents)
            {
                Group group = Groups[agent.Group];
                agent.Preferred = group.Field.Sample(agent.Position) * MaxSpeed;
            }

            // How it avoids the others; every agent decides from the same snapshot of the crowd
            var velocities = new Vector2[Agents.Count];
            for (int i = 0; i < Agents.Count; i++) velocities[i] = NewVelocity(i, dt);

            float speedSum = 0f;
            for (int i = 0; i < Agents.Count; i++)
            {
                Agent agent = Agents[i];
                agent.Velocity = velocities[i];
                agent.Position += agent.Velocity * dt;
                KeepOutOfWalls(agent);
                speedSum += agent.Velocity.Length();

                Group group = Groups[agent.Group];
                if (Grid.CellOf(agent.Position, out int x, out int y) && group.Field.Goal.Contains(x, y))
                {
                    group.Arrived++;
                    arrivals.Enqueue(Time);
                    Respawn(agent);
                }
            }
            while (arrivals.Count > 0 && arrivals.Peek() < Time - 30f) arrivals.Dequeue();
            AverageSpeed = Agents.Count > 0 ? speedSum / Agents.Count : 0f;
            CountOverlaps();
        }

        Vector2 NewVelocity(int i, float dt)
        {
            Agent agent = Agents[i];
            switch (Avoidance)
            {
                case Avoidance.None:
                    return agent.Preferred;

                case Avoidance.Separation:
                {
                    Vector2 push = Vector2.Zero;
                    FindNeighbours(i, (agent.Radius * 2f) * 1.6f);
                    foreach (var (distance, j) in neighbours)
                    {
                        Agent other = Agents[j];
                        float reach = (agent.Radius + other.Radius) * 1.6f;
                        Vector2 away = distance > 1e-4f ? (agent.Position - other.Position) / distance : new Vector2(1f, 0f);
                        push += away * (reach - distance) / reach;
                    }
                    Vector2 v = agent.Preferred + push * MaxSpeed * 2f;
                    float length = v.Length();
                    return length > MaxSpeed ? v / length * MaxSpeed : v;
                }

                default:
                {
                    lines.Clear();
                    FindNeighbours(i, NeighbourDistance);
                    foreach (var (_, j) in neighbours)
                    {
                        Agent other = Agents[j];
                        lines.Add(Orca.Line(agent.Position, agent.Velocity, agent.Radius * Margin, other.Position, other.Velocity, other.Radius * Margin, TimeHorizon, dt));
                    }
                    return Orca.Solve(lines, MaxSpeed, agent.Preferred);
                }
            }
        }

        /// <summary> Up to <see cref="MaxNeighbours"/> nearest agents within <paramref name="range"/>, from the spatial buckets </summary>
        void FindNeighbours(int i, float range)
        {
            neighbours.Clear();
            Agent agent = Agents[i];
            int cx = Bucket(agent.Position.X), cy = Bucket(agent.Position.Y);
            int reach = (int)Math.Ceiling(range / BucketSize);
            float rangeSquared = range * range;
            for (int by = cy - reach; by <= cy + reach; by++)
            {
                for (int bx = cx - reach; bx <= cx + reach; bx++)
                {
                    if (!buckets.TryGetValue(Key(bx, by), out var list)) continue;
                    foreach (int j in list)
                    {
                        if (j == i) continue;
                        float d = Vector2.DistanceSquared(agent.Position, Agents[j].Position);
                        if (d < rangeSquared) neighbours.Add((MathF.Sqrt(d), j));
                    }
                }
            }
            if (neighbours.Count > MaxNeighbours)
            {
                neighbours.Sort((a, b) => a.distance.CompareTo(b.distance));
                neighbours.RemoveRange(MaxNeighbours, neighbours.Count - MaxNeighbours);
            }
        }

        const float BucketSize = 1f;
        static int Bucket(float v) => (int)Math.Floor(v / BucketSize);
        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        void BuildBuckets()
        {
            foreach (var list in buckets.Values) list.Clear();
            for (int i = 0; i < Agents.Count; i++)
            {
                long key = Key(Bucket(Agents[i].Position.X), Bucket(Agents[i].Position.Y));
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                list.Add(i);
            }
        }

        /// <summary> Pushes the agent out of any wall cell it overlaps, and back inside the map </summary>
        void KeepOutOfWalls(Agent agent)
        {
            if (Grid.CellOf(agent.Position, out int cx, out int cy) && !Grid.Walkable(cx, cy))
            {
                // A wall was drawn on it: to the centre of the nearest open cell
                for (int r = 1; r < 6; r++)
                {
                    bool done = false;
                    for (int y = cy - r; y <= cy + r && !done; y++)
                        for (int x = cx - r; x <= cx + r && !done; x++)
                            if (Grid.Walkable(x, y))
                            {
                                agent.Position = Grid.CellCentre(x, y);
                                done = true;
                            }
                    if (done) break;
                }
            }

            Grid.CellOf(agent.Position, out cx, out cy);
            for (int y = cy - 1; y <= cy + 1; y++)
            {
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    if (Grid.Walkable(x, y) || (x == cx && y == cy)) continue;
                    Vector2 min = Grid.Origin + new Vector2(x, y) * CellSize, max = min + new Vector2(CellSize, CellSize);
                    Vector2 closest = Vector2.Clamp(agent.Position, min, max);
                    Vector2 offset = agent.Position - closest;
                    float distance = offset.Length();
                    if (distance >= agent.Radius || distance < 1e-6f) continue;
                    agent.Position = closest + offset / distance * agent.Radius;
                }
            }

            Vector2 low = Grid.Origin + new Vector2(agent.Radius, agent.Radius);
            Vector2 high = Grid.Origin + new Vector2(Grid.Width, Grid.Height) * CellSize - new Vector2(agent.Radius, agent.Radius);
            agent.Position = Vector2.Clamp(agent.Position, low, high);
        }

        void CountOverlaps()
        {
            BuildBuckets();
            int pairs = 0;
            foreach (Agent agent in Agents) agent.Overlapping = false;
            for (int i = 0; i < Agents.Count; i++)
            {
                Agent agent = Agents[i];
                FindNeighbours(i, agent.Radius * 2f);
                foreach (var (distance, j) in neighbours)
                {
                    // A little slack: touching is fine, sinking into each other is not
                    if (distance >= (agent.Radius + Agents[j].Radius) * 0.85f) continue;
                    agent.Overlapping = Agents[j].Overlapping = true;
                    if (j > i) pairs++;
                }
            }
            OverlappingPairs = pairs;
        }

        // ---------------------------------------------------------------- comparison with A*

        /// <summary>
        ///     What the same agents would cost with one A* search each: total time and cells expanded, against the
        ///     single search that builds every group's flow field
        /// </summary>
        public (double milliseconds, long expanded) AStarForEveryAgent()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            long expanded = 0;
            foreach (Agent agent in Agents)
            {
                if (!Grid.CellOf(agent.Position, out int x, out int y)) continue;
                Groups[agent.Group].Field.AStar(x, y, out int cells);
                expanded += cells;
            }
            return (timer.Elapsed.TotalMilliseconds, expanded);
        }
    }
}
