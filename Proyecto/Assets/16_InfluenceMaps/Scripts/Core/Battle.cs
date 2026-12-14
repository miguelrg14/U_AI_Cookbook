// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.InfluenceMaps
{
    public enum UnitMode { Moving, Holding, Fighting, Retreating, Dead }

    public class Unit
    {
        public readonly int Id, Side;
        public Vector2 Position;
        public float Health = 1f;
        public UnitMode Mode;
        public float RespawnTimer;
        /// <summary> The control point its commander sent it to </summary>
        public int Objective = -1;
        /// <summary> Where it is going: the point, a firing position near it, or a safe place </summary>
        public Vector2 Destination;
        public readonly List<Vector2> Path = new List<Vector2>();
        public int PathIndex;
        public float RepathTimer, SpotTimer, QuietTime;
        public Unit Target;
        public Vector2 Offset;
        public float PendingDamage;
        public int KilledBy = -1;
        public bool Alive => Mode != UnitMode.Dead;
        public Unit(int id, int side)
        {
            Id = id;
            Side = side;
        }
    }

    public class ControlPoint
    {
        public readonly string Name;
        public readonly Vector2 Position;
        /// <summary> -1: nobody; otherwise the side that holds it </summary>
        public int Owner = -1;
        /// <summary> From -1 (side 1 holds it) to +1 (side 0 holds it) </summary>
        public float Progress;
        public ControlPoint(string name, Vector2 position)
        {
            Name = name;
            Position = position;
        }
    }

    /// <summary> A firing position weighed by the tactical query, with the parts of its score (for drawing) </summary>
    public struct Candidate
    {
        public Vector2 Position;
        public float Score, Cover, Safety, Distance, Crowding;
    }

    /// <summary>
    ///     A skirmish over five control points. Each side has a commander that sends its units to the points, and the
    ///     units walk, take positions, shoot, retreat and respawn. Both sides read the same influence maps, and each use
    ///     of them can be switched off:
    ///     <list type="bullet">
    ///         <item>the commander sends units back to a point the enemy closes in on, and leaves enemy strongholds alone</item>
    ///         <item>units walk on paths that avoid the enemy's ground</item>
    ///         <item>at a point they take a position chosen by a tactical query (cover, own ground, not crowding)</item>
    ///         <item>wounded units that are outnumbered fall back to the safest place nearby to recover</item>
    ///     </list>
    /// </summary>
    public class Battle
    {
        public readonly TacticalGrid Grid = new TacticalGrid();
        public readonly InfluenceMap Map;
        public readonly List<Unit> Units = new List<Unit>();
        public readonly List<ControlPoint> Points = new List<ControlPoint>();
        public readonly float[] Score = new float[2];
        public readonly int[] Kills = new int[2];
        /// <summary> What the sides use the influence maps for (each can be turned off) </summary>
        public bool CommanderReadsMaps = true, SafePaths = true, FiringPositions = true, Retreat = true;
        public static readonly Vector2[] Bases = { new Vector2(-14.5f, 0f), new Vector2(14.5f, 0f) };

        public float Speed = 2.2f;
        public float Range = 4f;
        /// <summary> Health per second taken by each shooter </summary>
        public float Damage = 0.3f;
        /// <summary> How much a path pays for walking on enemy ground </summary>
        public float RiskAversion = 3f;
        public float RespawnTime = 5f;
        /// <summary> A unit below this health falls back when the enemy's influence where it stands outweighs its side's by this factor </summary>
        public float RetreatHealth = 0.35f, Outnumbered = 1f;
        public const float UnitRadius = 0.22f, CaptureRadius = 1.6f;

        public float Time { get; private set; }
        /// <summary> Last tactical query of each unit, for drawing </summary>
        public readonly Dictionary<int, List<Candidate>> Queries = new Dictionary<int, List<Candidate>>();

        readonly Random random;
        float influenceTimer, commandTimer;
        int nextId;

        public Battle(int unitsPerSide = 10, int seed = 0)
        {
            random = new Random(seed);
            Map = new InfluenceMap(Grid);
            Points.Add(new ControlPoint("West", new Vector2(-8.5f, 0f)));
            Points.Add(new ControlPoint("North", new Vector2(0f, 6.5f)));
            Points.Add(new ControlPoint("Centre", new Vector2(0f, 0f)));
            Points.Add(new ControlPoint("South", new Vector2(0f, -6.5f)));
            Points.Add(new ControlPoint("East", new Vector2(8.5f, 0f)));
            SetUnitCount(unitsPerSide);
        }

        public int UnitsPerSide { get; private set; }

        public void SetUnitCount(int perSide)
        {
            UnitsPerSide = perSide;
            for (int side = 0; side < 2; side++)
            {
                int count = Units.FindAll(u => u.Side == side).Count;
                for (int i = count; i < perSide; i++)
                {
                    var unit = new Unit(nextId++, side) { Offset = new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 1.6f };
                    Spawn(unit);
                    Units.Add(unit);
                }
                for (int i = count; i > perSide; i--)
                    Units.RemoveAt(Units.FindLastIndex(u => u.Side == side));
            }
        }

        void Spawn(Unit unit)
        {
            unit.Position = Bases[unit.Side] + new Vector2(0f, ((float)random.NextDouble() - 0.5f) * 4f);
            unit.Health = 1f;
            unit.Mode = UnitMode.Moving;
            unit.Target = null;
            unit.Path.Clear();
            unit.RepathTimer = 0f;
            unit.Destination = unit.Objective >= 0 ? Points[unit.Objective].Position : unit.Position;
        }

        // ---------------------------------------------------------------- step

        public void Step(float dt)
        {
            Time += dt;
            influenceTimer -= dt;
            if (influenceTimer <= 0f)
            {
                influenceTimer = 0.2f;
                UpdateInfluence();
            }
            commandTimer -= dt;
            if (commandTimer <= 0f)
            {
                commandTimer = 2f;
                for (int side = 0; side < 2; side++) Command(side);
            }

            foreach (Unit unit in Units) Think(unit, dt);
            // Every shot of the step lands at once, so neither side shoots first
            foreach (Unit unit in Units) Fight(unit, dt);
            foreach (Unit unit in Units) Resolve(unit);
            foreach (Unit unit in Units) Move(unit, dt);
            Capture(dt);
        }

        public void UpdateInfluence()
        {
            var sources = new[] { new List<Source>(), new List<Source>() };
            foreach (Unit unit in Units)
                if (unit.Alive) sources[unit.Side].Add(new Source(unit.Position, 0.4f + 0.6f * unit.Health));
            foreach (ControlPoint point in Points)
                if (point.Owner >= 0) sources[point.Owner].Add(new Source(point.Position, 0.5f));
            Map.Update(sources);
        }

        // ---------------------------------------------------------------- commanders

        /// <summary> The strongest the side is anywhere within <paramref name="radius"/> m of the point </summary>
        public float StrengthAround(int side, Vector2 p, float radius)
        {
            float strongest = 0f;
            Grid.Spread(p, radius, (index, _) => strongest = Math.Max(strongest, Map.Side[side][index]));
            return strongest;
        }

        /// <summary> How far round a point the commander measures each side's strength </summary>
        public float ThreatRadius = 3f;
        /// <summary> A point where the enemy is this much stronger than us is a stronghold: better to strike elsewhere </summary>
        public float Stronghold = 1.5f;
        /// <summary> Enemy strength near one of our points that makes it worth going back to defend </summary>
        public float Threat = 1.2f;

        /// <summary> What the commander reads off the maps for a point </summary>
        public struct Assessment
        {
            public float Own, Enemy;
            public bool Threatened, IsStronghold;
        }

        public Assessment Assess(int side, ControlPoint point)
        {
            float own = StrengthAround(side, point.Position, ThreatRadius);
            float enemy = StrengthAround(1 - side, point.Position, ThreatRadius);
            return new Assessment
            {
                Own = own,
                Enemy = enemy,
                Threatened = point.Owner == side && enemy > Threat,
                IsStronghold = point.Owner != side && enemy > own + Stronghold,
            };
        }

        /// <summary> Last plan of each side: how many units it sent to each point, for drawing </summary>
        public readonly int[][] Plan = { new int[5], new int[5] };

        /// <summary>
        ///     Each unit goes to the nearest point its side doesn't hold, and keeps going until it is taken. Reading the
        ///     maps adds two things. One of our points the enemy is closing in on becomes a target too, but only for as
        ///     many units as it takes to match the enemy strength there (the rest keep attacking, or both sides would end
        ///     up defending forever). And an enemy stronghold is left alone while there is somewhere weaker to strike.
        /// </summary>
        void Command(int side)
        {
            var assessment = new Assessment[Points.Count];
            var room = new int[Points.Count];
            bool any = false;
            for (int p = 0; p < Points.Count; p++)
            {
                assessment[p] = Assess(side, Points[p]);
                bool target = CommanderReadsMaps
                    ? assessment[p].Threatened || Points[p].Owner != side && !assessment[p].IsStronghold
                    : Points[p].Owner != side;
                room[p] = !target ? 0 : assessment[p].Threatened ? (int)MathF.Ceiling(1.3f * assessment[p].Enemy) : int.MaxValue;
                any |= target;
            }
            if (!any)
                for (int p = 0; p < Points.Count; p++) room[p] = Points[p].Owner != side ? int.MaxValue : 0;

            int[] plan = Plan[side];
            Array.Clear(plan, 0, plan.Length);
            var choosing = new List<Unit>();
            foreach (Unit u in Units)
            {
                if (u.Side != side) continue;
                if (u.Objective >= 0 && room[u.Objective] > 0)
                {
                    room[u.Objective]--;
                    plan[u.Objective]++;
                }
                else choosing.Add(u);
            }
            foreach (Unit u in choosing)
            {
                Vector2 from = u.Alive ? u.Position : Bases[side];
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int p = 0; p < Points.Count; p++)
                {
                    float d = Vector2.Distance(from, Points[p].Position) + (room[p] > 0 ? 0f : 1000f);
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = p;
                }
                if (room[best] > 0) room[best]--;
                Assign(u, best);
                plan[best]++;
            }
        }

        void Assign(Unit u, int point)
        {
            if (u.Objective == point) return;
            u.Objective = point;
            u.SpotTimer = 0f;
            if (u.Alive && u.Mode != UnitMode.Retreating)
            {
                u.Destination = Points[point].Position + u.Offset;
                u.RepathTimer = 0f;
            }
        }

        // ---------------------------------------------------------------- units

        void Think(Unit u, float dt)
        {
            if (!u.Alive)
            {
                u.RespawnTimer -= dt;
                if (u.RespawnTimer <= 0f) Spawn(u);
                return;
            }
            u.Target = NearestVisibleEnemy(u);
            u.QuietTime = u.Target == null ? u.QuietTime + dt : 0f;
            if (u.QuietTime > 2f) u.Health = Math.Min(1f, u.Health + 0.1f * dt);

            float own = Map.Own(u.Side, u.Position), enemy = Map.Enemy(u.Side, u.Position);
            if (Retreat && u.Mode != UnitMode.Retreating && u.Health < RetreatHealth && enemy > own * Outnumbered + 0.2f)
            {
                u.Mode = UnitMode.Retreating;
                u.Destination = SafeSpot(u);
                u.RepathTimer = 0f;
            }
            if (u.Mode == UnitMode.Retreating)
            {
                bool safe = enemy < own * 0.9f || Vector2.Distance(u.Position, u.Destination) < 0.3f;
                if (u.Health > 0.8f && safe) u.Mode = UnitMode.Moving;
                else return;
            }

            if (u.Target != null)
            {
                u.Mode = UnitMode.Fighting;
                return;
            }
            if (u.Objective < 0) return;

            Vector2 point = Points[u.Objective].Position;
            float toPoint = Vector2.Distance(u.Position, point);
            if (FiringPositions && toPoint < 6f)
            {
                // At the point: take the best position near it, and look again now and then
                u.SpotTimer -= dt;
                if (u.SpotTimer <= 0f)
                {
                    u.SpotTimer = 2.5f;
                    Vector2 spot = FiringPosition(u, Points[u.Objective]);
                    if (Vector2.Distance(spot, u.Destination) > 0.3f)
                    {
                        u.Destination = spot;
                        u.RepathTimer = 0f;
                    }
                }
            }
            else
            {
                Vector2 wanted = point + u.Offset;
                if (!Grid.Walkable(wanted)) wanted = point;
                if (Vector2.Distance(wanted, u.Destination) > 0.3f)
                {
                    u.Destination = wanted;
                    u.RepathTimer = 0f;
                }
            }
            u.Mode = Vector2.Distance(u.Position, u.Destination) < 0.3f ? UnitMode.Holding : UnitMode.Moving;
        }

        Unit NearestVisibleEnemy(Unit u)
        {
            Unit best = null;
            float bestDistance = Range;
            foreach (Unit other in Units)
            {
                if (other.Side == u.Side || !other.Alive) continue;
                float d = Vector2.Distance(u.Position, other.Position);
                if (d > bestDistance || !Grid.LineOfSight(u.Position, other.Position)) continue;
                bestDistance = d;
                best = other;
            }
            return best;
        }

        /// <summary>
        ///     Tactical query: every open cell within 3 m of the point is scored by its cover (walls around it), how safe
        ///     it is (own influence minus the enemy's), how far it is from the point and how many allies are already
        ///     there; the best one wins
        /// </summary>
        public Vector2 FiringPosition(Unit u, ControlPoint point)
        {
            var candidates = new List<Candidate>();
            TacticalGrid.CellOf(point.Position, out int px, out int py);
            Candidate best = new Candidate { Position = point.Position, Score = float.MinValue };
            for (int y = py - 6; y <= py + 6; y++)
            {
                for (int x = px - 6; x <= px + 6; x++)
                {
                    if (!Grid.Walkable(x, y)) continue;
                    Vector2 c = TacticalGrid.CellCentre(x, y);
                    float distance = Vector2.Distance(c, point.Position);
                    if (distance > CaptureRadius - 0.25f) continue; // close enough to hold the point
                    var candidate = new Candidate
                    {
                        Position = c,
                        Cover = Math.Min(3, Grid.Cover(x, y)),
                        Safety = Math.Clamp(Map.Influence(u.Side, TacticalGrid.Index(x, y)), -2f, 2f),
                        Distance = distance,
                        Crowding = 0f,
                    };
                    foreach (Unit ally in Units)
                    {
                        if (ally == u || ally.Side != u.Side || !ally.Alive) continue;
                        float d = Vector2.Distance(ally.Destination, c);
                        if (d < 1f) candidate.Crowding += 1f - d;
                    }
                    candidate.Score = 0.6f * candidate.Cover + 0.8f * candidate.Safety - 0.3f * candidate.Distance - 2f * candidate.Crowding;
                    candidates.Add(candidate);
                    if (candidate.Score > best.Score) best = candidate;
                }
            }
            Queries[u.Id] = candidates;
            return best.Position;
        }

        /// <summary> The cell within 6 m where the side's influence most outweighs the enemy's, minus the walk </summary>
        public Vector2 SafeSpot(Unit u)
        {
            Vector2 best = Bases[u.Side];
            float bestScore = float.MinValue;
            Grid.Spread(u.Position, 6f, (index, d) =>
            {
                float score = Map.Influence(u.Side, index) - 0.15f * d;
                if (score <= bestScore) return;
                bestScore = score;
                best = TacticalGrid.CellCentre(index);
            });
            return best;
        }

        void Fight(Unit u, float dt)
        {
            if (!u.Alive || u.Mode != UnitMode.Fighting || u.Target == null || !u.Target.Alive) return;
            Unit target = u.Target;
            TacticalGrid.CellOf(target.Position, out int x, out int y);
            float cover = Grid.Cover(x, y) >= 3 ? 0.6f : 1f; // walls around the target stop some of the shots
            target.PendingDamage += Damage * cover * dt;
            target.QuietTime = 0f;
            if (target.Health - target.PendingDamage <= 0f && target.KilledBy < 0) target.KilledBy = u.Side;
        }

        void Resolve(Unit u)
        {
            if (!u.Alive) return;
            u.Health -= u.PendingDamage;
            u.PendingDamage = 0f;
            int killer = u.KilledBy;
            u.KilledBy = -1;
            if (u.Health > 0f) return;
            u.Health = 0f;
            u.Mode = UnitMode.Dead;
            u.RespawnTimer = RespawnTime;
            u.Path.Clear();
            if (killer >= 0) Kills[killer]++;
        }

        void Move(Unit u, float dt)
        {
            if (!u.Alive || u.Mode == UnitMode.Fighting) return;
            u.RepathTimer -= dt;
            if (u.RepathTimer <= 0f || u.PathIndex >= u.Path.Count && Vector2.Distance(u.Position, u.Destination) > 0.3f)
            {
                u.RepathTimer = 1.5f;
                u.Path.Clear();
                int side = u.Side;
                Func<int, float> risk = SafePaths ? i => RiskAversion * Math.Max(0f, Map.Side[1 - side][i] - Map.Side[side][i]) : null;
                u.Path.AddRange(Grid.FindPath(u.Position, u.Destination, risk));
                u.PathIndex = 0;
            }

            Vector2 velocity = Vector2.Zero;
            if (u.PathIndex < u.Path.Count)
            {
                Vector2 to = u.Path[u.PathIndex] - u.Position;
                float d = to.Length();
                if (d < 0.1f) u.PathIndex++;
                else velocity = to / d * Math.Min(Speed, d / dt);
            }
            // Keep a little apart from allies
            foreach (Unit other in Units)
            {
                if (other == u || !other.Alive || other.Side != u.Side) continue;
                Vector2 away = u.Position - other.Position;
                float d = away.Length();
                if (d > 1e-4f && d < 0.5f) velocity += away / d * (0.5f - d) * 3f;
            }
            Vector2 step = velocity * dt;
            Vector2 next = u.Position + new Vector2(step.X, 0f);
            if (Fits(next)) u.Position = next;
            next = u.Position + new Vector2(0f, step.Y);
            if (Fits(next)) u.Position = next;
        }

        bool Fits(Vector2 p)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    if (!Grid.Walkable(p + new Vector2(sx, sy) * UnitRadius * 0.95f)) return false;
            return true;
        }

        // ---------------------------------------------------------------- points

        void Capture(float dt)
        {
            foreach (ControlPoint point in Points)
            {
                int blue = 0, red = 0;
                foreach (Unit u in Units)
                {
                    if (!u.Alive || Vector2.Distance(u.Position, point.Position) > CaptureRadius) continue;
                    if (u.Side == 0) blue++;
                    else red++;
                }
                if (blue > 0 && red == 0) point.Progress = Math.Min(1f, point.Progress + 0.15f * Math.Min(blue, 3) * dt);
                else if (red > 0 && blue == 0) point.Progress = Math.Max(-1f, point.Progress - 0.15f * Math.Min(red, 3) * dt);

                if (point.Progress >= 1f) point.Owner = 0;
                else if (point.Progress <= -1f) point.Owner = 1;
                else if (point.Owner == 0 && point.Progress <= 0f || point.Owner == 1 && point.Progress >= 0f) point.Owner = -1;

                if (point.Owner >= 0) Score[point.Owner] += dt;
            }
        }
    }
}
