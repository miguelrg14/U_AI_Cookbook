// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Stealth
{
    public enum GuardState { Patrol, Suspicious, Chase, Search }

    /// <summary> A sound: footsteps, or a guard calling the others </summary>
    public class Noise
    {
        public Vector2 Position;
        public float Radius;
        public float Age;
        /// <summary> A guard telling the others where the intruder was </summary>
        public Guard From;
    }

    public class Guard
    {
        public readonly int Id;
        public Vector2 Position;
        public Vector2 Facing = new Vector2(1f, 0f);
        public GuardState State;
        /// <summary> 0: calm; 1: sure there is an intruder </summary>
        public float Awareness;
        public bool SeesPlayer;
        public readonly List<Vector2> Route = new List<Vector2>();
        public int RouteIndex;

        // Memory
        public Vector2 LastSeen, LastSeenVelocity;
        public float TimeSinceSeen = float.MaxValue;
        /// <summary> Where it is going to look: a noise, the last sighting, a likely hiding place </summary>
        public Vector2 PointOfInterest;
        public float StateTime;

        // Movement
        public readonly List<Vector2> Path = new List<Vector2>();
        public int PathIndex;
        public Vector2 PathGoal = new Vector2(float.NaN, float.NaN);
        public float RepathTimer;
        public float LookTimer;

        public Guard(int id) => Id = id;
    }

    /// <summary>
    ///     A small stealth game: the intruder picks up coins and leaves by the exit while guards patrol. Each guard sees in
    ///     a cone (walls and bushes block it, and someone inside a bush is only seen from close by), feels anyone right
    ///     next to it, and hears footsteps (running and gravel are loud, walls muffle). What it senses fills its awareness,
    ///     which drives a state machine: patrol, suspicious (go and look), chase (and call the others), and search. When
    ///     the intruder is lost, the guards share an <see cref="OccupancyMap"/> of where it could be and search it.
    /// </summary>
    public class StealthWorld
    {
        public readonly StealthMap Map = new StealthMap();
        public readonly OccupancyMap Occupancy;
        public readonly List<Guard> Guards = new List<Guard>();
        public readonly List<Noise> Noises = new List<Noise>();
        public readonly List<Vector2> CoinsLeft = new List<Vector2>();

        // The intruder
        public Vector2 PlayerPosition, PlayerVelocity;
        public bool PlayerRunning;
        public const float PlayerRadius = 0.2f, GuardRadius = 0.22f;
        public float PlayerWalk = 2f, PlayerRun = 3.8f;
        public bool Autopilot;

        // Senses
        public float SightRange = 7f;
        public float FieldOfView = 100f;
        /// <summary> Anyone this close is felt, in any direction </summary>
        public float CloseSense = 1.1f;
        /// <summary> Inside a bush, the intruder is only seen from this close </summary>
        public float BushSight = 1.6f;
        /// <summary> How fast awareness fills while the intruder is in view </summary>
        public float Alertness = 1f;
        public float GuardWalk = 1.5f, GuardRun = 3f;
        public float SearchDuration = 25f;

        /// <summary> What the autopilot fears: extra cost of each cell, high where a guard can see it or is close </summary>
        public readonly float[] Threat = new float[StealthMap.Width * StealthMap.Height];
        /// <summary> Where the autopilot is running to hide, while chased </summary>
        public Vector2? HidingSpot { get; private set; }
        /// <summary> The hiding places it weighed last, and their scores (for drawing) </summary>
        public readonly List<(Vector2 position, float score)> HidingCandidates = new List<(Vector2, float)>();

        public const float SuspiciousAt = 0.35f;

        // Statistics
        public int Collected, Escapes, Caught, TimesSpotted;
        public float SearchTime { get; private set; }

        readonly Random random;
        float stepDistance;
        float autopilotRepath;
        readonly List<Vector2> autopilotPath = new List<Vector2>();
        int autopilotIndex;

        static readonly (int x, int row)[][] Routes =
        {
            new[] { (12, 9), (30, 9), (30, 15), (12, 15) },
            new[] { (44, 2), (44, 13), (31, 13), (31, 2) },
            new[] { (3, 23), (25, 23), (45, 22), (25, 24) },
        };

        public StealthWorld(int seed = 0)
        {
            random = new Random(seed);
            Occupancy = new OccupancyMap(Map);
            for (int g = 0; g < Routes.Length; g++)
            {
                var guard = new Guard(g);
                foreach (var (x, row) in Routes[g]) guard.Route.Add(Map.CellCentre(x, StealthMap.Height - 1 - row));
                guard.Position = guard.Route[0];
                Guards.Add(guard);
            }
            ResetLevel();
        }

        /// <summary> Coins back in place, the intruder at the start, the guards back on patrol </summary>
        public void ResetLevel()
        {
            CoinsLeft.Clear();
            CoinsLeft.AddRange(Map.Coins);
            ResetPlayer();
        }

        void ResetPlayer()
        {
            PlayerPosition = Map.Start;
            PlayerVelocity = Vector2.Zero;
            autopilotPath.Clear();
            Occupancy.Stop();
            Noises.Clear();
            foreach (Guard guard in Guards)
            {
                guard.Awareness = 0f;
                guard.TimeSinceSeen = float.MaxValue;
                SetState(guard, GuardState.Patrol);
            }
        }

        // ---------------------------------------------------------------- step

        /// <summary> One step; <paramref name="move"/> is the direction the player asks for (ignored on autopilot) </summary>
        public void Step(float dt, Vector2 move, bool run)
        {
            if (Autopilot) Drive(dt, out move, out run);
            MovePlayer(dt, move, run);

            foreach (Guard guard in Guards) See(guard, dt);
            Hear();
            UpdateOccupancy(dt);
            foreach (Guard guard in Guards) Think(guard, dt);

            for (int i = Noises.Count - 1; i >= 0; i--)
            {
                Noises[i].Age += dt;
                if (Noises[i].Age > 1f) Noises.RemoveAt(i);
            }

            // Caught?
            foreach (Guard guard in Guards)
            {
                if (guard.State != GuardState.Chase || Vector2.Distance(guard.Position, PlayerPosition) > PlayerRadius + GuardRadius + 0.15f) continue;
                Caught++;
                ResetPlayer();
                return;
            }
        }

        /// <summary> A stone thrown at the point: a noise that draws the guards that hear it </summary>
        public void Throw(Vector2 p) => Noises.Add(new Noise { Position = p, Radius = 6f });

        /// <summary> How far a guard's gaze goes along the direction before a wall or a bush stops it </summary>
        public float ViewDistance(Guard guard, Vector2 direction)
        {
            for (float d = 0.1f; d < SightRange; d += 0.1f)
            {
                Tile tile = Map.At(guard.Position + direction * d);
                if (tile == Tile.Wall) return d;
                if (tile == Tile.Bush) return Math.Min(SightRange, d + 0.25f);
            }
            return SightRange;
        }

        // ---------------------------------------------------------------- the intruder

        void MovePlayer(float dt, Vector2 move, bool run)
        {
            PlayerRunning = run && move.LengthSquared() > 0.01f;
            Vector2 velocity = move.LengthSquared() > 1e-4f ? Vector2.Normalize(move) * (PlayerRunning ? PlayerRun : PlayerWalk) : Vector2.Zero;
            Vector2 before = PlayerPosition;
            PlayerPosition = MoveBody(PlayerPosition, velocity * dt, PlayerRadius);
            PlayerVelocity = (PlayerPosition - before) / dt;

            // Footsteps: running is loud, gravel is loud, walking on floor or grass makes no sound
            stepDistance += Vector2.Distance(before, PlayerPosition);
            if (stepDistance >= 0.7f)
            {
                stepDistance = 0f;
                bool gravel = Map.At(PlayerPosition) == Tile.Gravel;
                float radius = PlayerRunning ? (gravel ? 7f : 5f) : (gravel ? 3f : 0f);
                if (radius > 0f) Noises.Add(new Noise { Position = PlayerPosition, Radius = radius });
            }

            for (int i = CoinsLeft.Count - 1; i >= 0; i--)
            {
                if (Vector2.Distance(CoinsLeft[i], PlayerPosition) > 0.45f) continue;
                CoinsLeft.RemoveAt(i);
                Collected++;
            }
            if (CoinsLeft.Count == 0 && Vector2.Distance(PlayerPosition, Map.Exit) < 0.5f)
            {
                Escapes++;
                ResetLevel();
            }
        }

        /// <summary> Moves a circle, sliding along walls: one axis at a time </summary>
        public Vector2 MoveBody(Vector2 p, Vector2 delta, float radius)
        {
            Vector2 x = p + new Vector2(delta.X, 0f);
            if (Fits(x, radius)) p = x;
            Vector2 y = p + new Vector2(0f, delta.Y);
            if (Fits(y, radius)) p = y;
            return p;
        }

        bool Fits(Vector2 p, float radius)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    if (!Map.Walkable(p + new Vector2(sx, sy) * radius * 0.95f)) return false;
            return true;
        }

        /// <summary>
        ///     The autopilot, an intruder with its own tactics. Its paths go round the cells the guards can see (a threat
        ///     map adds to their cost), it waits while the only way on is in plain view, and when a guard chases it, it
        ///     runs to the best hiding place: a tactical query that scores nearby cells by how far they are from the
        ///     guards and whether they are out of their sight or inside a bush.
        /// </summary>
        void Drive(float dt, out Vector2 move, out bool run)
        {
            autopilotRepath -= dt;
            bool chased = Guards.Exists(g => g.State == GuardState.Chase && g.TimeSinceSeen < 1.5f);
            run = chased;
            if (autopilotRepath <= 0f || autopilotIndex >= autopilotPath.Count)
            {
                autopilotRepath = 0.4f;
                UpdateThreat();
                Vector2 goal;
                if (chased)
                {
                    HidingSpot = FindHidingSpot();
                    goal = HidingSpot ?? PlayerPosition;
                }
                else
                {
                    HidingSpot = null;
                    HidingCandidates.Clear();
                    goal = Map.Exit;
                    float best = float.MaxValue;
                    foreach (Vector2 coin in CoinsLeft)
                    {
                        float d = Vector2.Distance(coin, PlayerPosition);
                        if (d >= best) continue;
                        best = d;
                        goal = coin;
                    }
                }
                autopilotPath.Clear();
                autopilotPath.AddRange(Map.FindPath(PlayerPosition, goal, PlayerRadius, chased ? null : Threat));
                autopilotIndex = 0;
            }
            while (autopilotIndex < autopilotPath.Count && Vector2.Distance(autopilotPath[autopilotIndex], PlayerPosition) < 0.15f) autopilotIndex++;
            move = autopilotIndex < autopilotPath.Count ? autopilotPath[autopilotIndex] - PlayerPosition : Vector2.Zero;

            // Sneaking: don't step into a cell a guard is looking at; wait for it to look away
            if (!chased && move.LengthSquared() > 1e-4f)
            {
                Vector2 ahead = PlayerPosition + Vector2.Normalize(move) * 0.4f;
                bool watchedNow = Guards.Exists(g => CanSee(g, PlayerPosition));
                if (!watchedNow && Guards.Exists(g => CanSee(g, ahead))) move = Vector2.Zero;
            }
        }

        /// <summary> Cost the autopilot adds to each cell: 6 where a guard looks now, 3 near a guard </summary>
        void UpdateThreat()
        {
            Array.Clear(Threat, 0, Threat.Length);
            foreach (int index in SeenCells()) Threat[index] = 6f;
            foreach (Guard guard in Guards)
            {
                Map.CellOf(guard.Position, out int gx, out int gy);
                for (int y = gy - 6; y <= gy + 6; y++)
                    for (int x = gx - 6; x <= gx + 6; x++)
                        if (Map.InBounds(x, y) && Vector2.Distance(Map.CellCentre(x, y), guard.Position) < 3f)
                            Threat[Map.Index(x, y)] = Math.Max(Threat[Map.Index(x, y)], 3f);
            }
        }

        /// <summary>
        ///     Tactical query: every few cells within 9 m, out of the chasers' line of sight (or in a bush), scored by the
        ///     distance to the nearest guard, a bonus for bushes and a small cost for the distance to run
        /// </summary>
        Vector2? FindHidingSpot()
        {
            HidingCandidates.Clear();
            Map.CellOf(PlayerPosition, out int px, out int py);
            Vector2? best = null;
            float bestScore = float.MinValue;
            for (int y = py - 18; y <= py + 18; y += 2)
            {
                for (int x = px - 18; x <= px + 18; x += 2)
                {
                    if (!Map.Walkable(x, y)) continue;
                    Vector2 c = Map.CellCentre(x, y);
                    float run = Vector2.Distance(c, PlayerPosition);
                    if (run > 9f || run < 1.5f) continue;
                    bool bush = Map.At(x, y) == Tile.Bush;
                    float nearestGuard = float.MaxValue;
                    bool inSight = false;
                    foreach (Guard guard in Guards)
                    {
                        float d = Vector2.Distance(guard.Position, c);
                        nearestGuard = Math.Min(nearestGuard, d);
                        if (guard.State == GuardState.Chase && Map.LineOfSight(guard.Position, c) && !(bush && d > BushSight)) inSight = true;
                    }
                    // Running past a guard to get there is no good
                    bool towardsGuard = Guards.Exists(g => g.State == GuardState.Chase &&
                        Vector2.Dot(Vector2.Normalize(c - PlayerPosition), Vector2.Normalize(g.Position - PlayerPosition)) > 0.5f);
                    float score = nearestGuard + (bush ? 4f : 0f) - 0.4f * run - (inSight ? 8f : 0f) - (towardsGuard ? 10f : 0f);
                    HidingCandidates.Add((c, score));
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- senses

        /// <summary> Could the guard see the point right now (cone or close by, line of sight, bushes)? </summary>
        public bool CanSee(Guard guard, Vector2 p)
        {
            Vector2 to = p - guard.Position;
            float distance = to.Length();
            bool close = distance <= CloseSense;
            if (!close)
            {
                if (distance > SightRange) return false;
                float cos = Vector2.Dot(guard.Facing, to / Math.Max(distance, 1e-5f));
                if (cos < MathF.Cos(FieldOfView * 0.5f * MathF.PI / 180f)) return false;
            }
            if (Map.At(p) == Tile.Bush && distance > BushSight) return false;
            return Map.LineOfSight(guard.Position, p);
        }

        void See(Guard guard, float dt)
        {
            guard.SeesPlayer = CanSee(guard, PlayerPosition);
            guard.TimeSinceSeen += dt;
            if (!guard.SeesPlayer)
            {
                // Calms down slowly, and not while it is still hunting
                if (guard.State == GuardState.Patrol || guard.State == GuardState.Suspicious)
                    guard.Awareness = Math.Max(0f, guard.Awareness - 0.1f * dt);
                return;
            }

            float distance = Vector2.Distance(guard.Position, PlayerPosition);
            float gain = Alertness * (0.45f + 2.2f * Math.Max(0f, 1f - distance / SightRange)) * (PlayerRunning ? 1.5f : 1f);
            guard.Awareness = Math.Min(1f, guard.Awareness + gain * dt);
            guard.LastSeen = PlayerPosition;
            guard.LastSeenVelocity = PlayerVelocity;
            guard.TimeSinceSeen = 0f;

            if (guard.Awareness >= 1f && guard.State != GuardState.Chase)
            {
                TimesSpotted++;
                SetState(guard, GuardState.Chase);
                Noises.Add(new Noise { Position = guard.Position, Radius = 11f, From = guard });
            }
            else if (guard.Awareness >= SuspiciousAt && guard.State == GuardState.Patrol)
            {
                SetState(guard, GuardState.Suspicious);
                guard.PointOfInterest = PlayerPosition;
            }
            else if (guard.State == GuardState.Suspicious)
            {
                guard.PointOfInterest = PlayerPosition;
            }
        }

        /// <summary> New sounds reach the guards in range; walls halve the range </summary>
        void Hear()
        {
            foreach (Noise noise in Noises)
            {
                if (noise.Age > 0f) continue;
                foreach (Guard guard in Guards)
                {
                    if (guard == noise.From) continue;
                    float range = Map.LineOfSight(guard.Position, noise.Position) ? noise.Radius : noise.Radius * 0.5f;
                    if (Vector2.Distance(guard.Position, noise.Position) > range) continue;
                    Heard(guard, noise);
                }
            }
        }

        public void Heard(Guard guard, Noise noise)
        {
            if (noise.From != null)
            {
                // A call for help: the caller's last sighting becomes this guard's too
                if (guard.State == GuardState.Chase && guard.TimeSinceSeen < noise.From.TimeSinceSeen) return;
                guard.LastSeen = noise.From.LastSeen;
                guard.LastSeenVelocity = noise.From.LastSeenVelocity;
                guard.TimeSinceSeen = noise.From.TimeSinceSeen;
                guard.Awareness = 1f;
                if (guard.State != GuardState.Chase) SetState(guard, GuardState.Chase);
                return;
            }
            switch (guard.State)
            {
                case GuardState.Patrol:
                case GuardState.Suspicious:
                    guard.Awareness = Math.Max(guard.Awareness, 0.5f);
                    SetState(guard, GuardState.Suspicious);
                    guard.PointOfInterest = noise.Position;
                    break;
                case GuardState.Search:
                    Occupancy.Seed(noise.Position); // fresh news of where the intruder is
                    break;
            }
        }

        // ---------------------------------------------------------------- the shared search

        void UpdateOccupancy(float dt)
        {
            bool searching = Guards.Exists(g => g.State == GuardState.Search);
            if (!searching)
            {
                SearchTime = 0f;
                if (Occupancy.Active && !Guards.Exists(g => g.State == GuardState.Chase)) Occupancy.Stop();
                return;
            }
            SearchTime += dt;
            if (!Occupancy.Active || SearchTime > SearchDuration)
            {
                // Nothing found: back to the rounds
                foreach (Guard guard in Guards)
                {
                    if (guard.State != GuardState.Search) continue;
                    guard.Awareness = 0.2f;
                    SetState(guard, GuardState.Patrol);
                }
                Occupancy.Stop();
                return;
            }
            Occupancy.Spread(dt);
            Occupancy.Clear(SeenCells());
        }

        /// <summary> Every cell some guard can see right now </summary>
        public HashSet<int> SeenCells()
        {
            var seen = new HashSet<int>();
            foreach (Guard guard in Guards)
            {
                Map.CellOf(guard.Position, out int gx, out int gy);
                int reach = (int)MathF.Ceiling(SightRange / StealthMap.CellSize);
                for (int y = gy - reach; y <= gy + reach; y++)
                {
                    for (int x = gx - reach; x <= gx + reach; x++)
                    {
                        if (!Map.InBounds(x, y) || !Map.Walkable(x, y)) continue;
                        int index = Map.Index(x, y);
                        if (seen.Contains(index)) continue;
                        if (CanSee(guard, Map.CellCentre(x, y))) seen.Add(index);
                    }
                }
            }
            return seen;
        }

        // ---------------------------------------------------------------- decisions

        void SetState(Guard guard, GuardState state)
        {
            // A guard that just lost the intruder brings the freshest news: the search starts again from there
            if (state == GuardState.Search && (guard.State == GuardState.Chase || !Occupancy.Active)) Occupancy.Seed(guard.LastSeen);
            if (state == GuardState.Patrol)
            {
                // Back to the nearest point of its round
                float best = float.MaxValue;
                for (int i = 0; i < guard.Route.Count; i++)
                {
                    float d = Vector2.Distance(guard.Route[i], guard.Position);
                    if (d >= best) continue;
                    best = d;
                    guard.RouteIndex = i;
                }
            }
            guard.State = state;
            guard.StateTime = 0f;
            guard.LookTimer = 0f;
            guard.PathGoal = new Vector2(float.NaN, float.NaN);
        }

        void Think(Guard guard, float dt)
        {
            guard.StateTime += dt;
            switch (guard.State)
            {
                case GuardState.Patrol:
                {
                    Vector2 waypoint = guard.Route[guard.RouteIndex];
                    if (GoTo(guard, waypoint, GuardWalk, dt)) guard.RouteIndex = (guard.RouteIndex + 1) % guard.Route.Count;
                    break;
                }

                case GuardState.Suspicious:
                {
                    if (GoTo(guard, guard.PointOfInterest, GuardWalk, dt)) LookAround(guard, dt);
                    if (!guard.SeesPlayer && (guard.LookTimer > 4f || guard.StateTime > 12f))
                    {
                        guard.Awareness = Math.Min(guard.Awareness, 0.2f);
                        SetState(guard, GuardState.Patrol);
                    }
                    break;
                }

                case GuardState.Chase:
                {
                    if (guard.SeesPlayer)
                    {
                        GoTo(guard, PlayerPosition, GuardRun, dt);
                        break;
                    }
                    // Lost from view: run to where it was heading, then search
                    Vector2 predicted = guard.LastSeen + guard.LastSeenVelocity * 0.6f;
                    if (!Map.Walkable(predicted)) predicted = guard.LastSeen;
                    bool there = GoTo(guard, predicted, GuardRun, dt);
                    if (there || guard.TimeSinceSeen > 2.5f) SetState(guard, GuardState.Search);
                    break;
                }

                case GuardState.Search:
                {
                    guard.RepathTimer -= dt;
                    if (guard.RepathTimer <= 0f || Vector2.Distance(guard.Position, guard.PointOfInterest) < 0.3f)
                    {
                        guard.RepathTimer = 1.2f;
                        var taken = new List<Vector2>();
                        foreach (Guard other in Guards)
                            if (other != guard && other.State == GuardState.Search) taken.Add(other.PointOfInterest);
                        if (Occupancy.BestCell(guard.Position, taken, out Vector2 target)) guard.PointOfInterest = target;
                    }
                    if (GoTo(guard, guard.PointOfInterest, (GuardWalk + GuardRun) * 0.5f, dt)) LookAround(guard, dt);
                    break;
                }
            }
        }

        /// <summary> Follows a path to the point; true once there </summary>
        bool GoTo(Guard guard, Vector2 target, float speed, float dt)
        {
            if (Vector2.Distance(guard.Position, target) < 0.25f) return true;

            bool stale = float.IsNaN(guard.PathGoal.X) || Vector2.Distance(guard.PathGoal, target) > 0.6f;
            if (stale || guard.PathIndex >= guard.Path.Count)
            {
                guard.Path.Clear();
                if (Map.ClearPath(guard.Position, target, GuardRadius)) guard.Path.Add(target);
                else guard.Path.AddRange(Map.FindPath(guard.Position, target, GuardRadius));
                guard.PathIndex = 0;
                guard.PathGoal = target;
                if (guard.Path.Count == 0) return true; // can't get there: as good as there
            }

            Vector2 next = guard.Path[guard.PathIndex];
            Vector2 to = next - guard.Position;
            float distance = to.Length();
            float step = speed * dt;
            Vector2 direction = to / Math.Max(distance, 1e-5f);
            guard.Position = MoveBody(guard.Position, direction * Math.Min(step, distance), GuardRadius);
            Turn(guard, direction, dt);
            if (distance <= step + 0.05f) guard.PathIndex++;
            return guard.PathIndex >= guard.Path.Count && Vector2.Distance(guard.Position, target) < 0.4f;
        }

        void Turn(Guard guard, Vector2 towards, float dt)
        {
            float current = MathF.Atan2(guard.Facing.Y, guard.Facing.X), wanted = MathF.Atan2(towards.Y, towards.X);
            float delta = wanted - current;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            float turn = Math.Clamp(delta, -5f * dt, 5f * dt);
            guard.Facing = new Vector2(MathF.Cos(current + turn), MathF.Sin(current + turn));
        }

        /// <summary> Standing still, sweeps its gaze left and right </summary>
        void LookAround(Guard guard, float dt)
        {
            guard.LookTimer += dt;
            float angle = MathF.Atan2(guard.Facing.Y, guard.Facing.X) + MathF.Sin(guard.LookTimer * 1.6f) * 2.2f * dt;
            guard.Facing = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
    }
}
