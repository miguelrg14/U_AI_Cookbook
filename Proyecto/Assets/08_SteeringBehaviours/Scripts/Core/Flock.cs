// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.SteeringBehaviours
{
    /// <summary> What the flock reacts to besides itself </summary>
    public enum FlockMode
    {
        /// <summary> Only the three boid rules (plus obstacles and walls) </summary>
        Flocking,
        /// <summary> A predator pursues the closest boid and the boids flee from it </summary>
        Predator,
        /// <summary> The boids are attracted to (Arrive) or repelled by (Flee) the mouse </summary>
        Mouse,
    }

    /// <summary> Tunable values of the simulation (the demo panel edits them live) </summary>
    public class FlockSettings
    {
        public float MaxSpeed = 5f;
        public float MaxForce = 10f;

        public float PerceptionRadius = 2.5f;
        public float SeparationRadius = 1f;

        public float SeparationWeight = 1.5f;
        public float AlignmentWeight = 1f;
        public float CohesionWeight = 1f;
        public float WanderWeight = 0.3f;
        public float AvoidanceWeight = 3f;
        public float BoundsWeight = 3f;

        /// <summary> Weight of fleeing the predator or the mouse, and of arriving at the mouse </summary>
        public float GoalWeight = 3f;
        public float FleeRadius = 4f;
        public float ArriveSlowingRadius = 3f;

        public float PredatorSpeed = 5.6f;
        public float PredatorForce = 6f;
        public float CatchRadius = 0.35f;

        public float AvoidLookAhead = 2.5f;
        public float BoidRadius = 0.25f;
        public float WallMargin = 1.5f;
    }

    /// <summary> Every force applied to a boid in the last step, already weighted (for the debug view) </summary>
    public struct BoidForces
    {
        public Vector2 Separation, Alignment, Cohesion, Wander, Avoidance, Bounds, Goal;
        public int Neighbours;
    }

    /// <summary>
    ///     A flock of boids on a rectangle with circular obstacles. Each step every boid adds up
    ///     its weighted steering forces using the state of the previous step (so the order of the boids
    ///     doesn't matter) and then all of them move.
    /// </summary>
    public class Flock
    {
        public readonly List<SteeringAgent> Boids = new List<SteeringAgent>();
        public readonly List<Obstacle> Obstacles = new List<Obstacle>();
        public readonly FlockSettings Settings;
        public readonly Rect Bounds;

        public FlockMode Mode = FlockMode.Flocking;
        public SteeringAgent Predator { get; private set; }
        public int Catches { get; private set; }

        /// <summary> Mouse position on the plane, or null when it is outside the area </summary>
        public Vector2? MouseTarget;
        /// <summary> In <see cref="FlockMode.Mouse"/>: flee from the mouse instead of arriving at it </summary>
        public bool MouseRepels;

        BoidForces[] forces = new BoidForces[0];
        readonly SpatialGrid grid;
        readonly System.Random random;
        readonly List<Vector2> positions = new List<Vector2>();
        readonly List<int> found = new List<int>();
        readonly List<SteeringAgent> neighbours = new List<SteeringAgent>();

        public Flock(Rect bounds, int count, int seed = 0, FlockSettings settings = null)
        {
            Bounds = bounds;
            Settings = settings ?? new FlockSettings();
            random = new System.Random(seed);
            grid = new SpatialGrid(Settings.PerceptionRadius);
            SetCount(count);
            Predator = new SteeringAgent(bounds.center, Vector2.right * Settings.PredatorSpeed, Settings.PredatorSpeed, Settings.PredatorForce);
        }

        /// <summary> Forces of boid <paramref name="index"/> in the last step </summary>
        public BoidForces ForcesOf(int index) => index >= 0 && index < forces.Length ? forces[index] : default;

        /// <summary> Adds or removes boids until there are <paramref name="count"/> </summary>
        public void SetCount(int count)
        {
            count = Mathf.Max(0, count);
            while (Boids.Count > count) Boids.RemoveAt(Boids.Count - 1);
            while (Boids.Count < count) Boids.Add(Spawn());
        }

        SteeringAgent Spawn()
        {
            Vector2 position = RandomPointInside(Settings.WallMargin);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Settings.MaxSpeed * 0.5f;
            return new SteeringAgent(position, velocity, Settings.MaxSpeed, Settings.MaxForce)
            {
                WanderAngle = (float)random.NextDouble() * Mathf.PI * 2f
            };
        }

        /// <summary> A random point inside the area and clear of every obstacle (as far as a few tries go) </summary>
        Vector2 RandomPointInside(float margin)
        {
            Vector2 point = Vector2.zero;
            for (int tries = 0; tries < 20; tries++)
            {
                point = new Vector2(
                    Mathf.Lerp(Bounds.xMin + margin, Bounds.xMax - margin, (float)random.NextDouble()),
                    Mathf.Lerp(Bounds.yMin + margin, Bounds.yMax - margin, (float)random.NextDouble()));
                if (Clear(point)) break;
            }
            return point;
        }

        bool Clear(Vector2 point)
        {
            foreach (var obstacle in Obstacles)
            {
                float touching = obstacle.Radius + Settings.BoidRadius;
                if ((point - obstacle.Center).sqrMagnitude < touching * touching) return false;
            }
            return true;
        }

        /// <summary> Indices of the boids that boid <paramref name="index"/> perceives </summary>
        public void NeighboursOf(int index, List<int> results)
        {
            grid.Rebuild(CollectPositions());
            grid.Query(Boids[index].Position, Settings.PerceptionRadius, results, index);
        }

        List<Vector2> CollectPositions()
        {
            positions.Clear();
            foreach (var boid in Boids) positions.Add(boid.Position);
            return positions;
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            var s = Settings;
            if (forces.Length != Boids.Count) forces = new BoidForces[Boids.Count];

            grid.Rebuild(CollectPositions());
            bool predatorActive = Mode == FlockMode.Predator;

            // 1. Every boid decides with the state of this step
            for (int i = 0; i < Boids.Count; i++)
            {
                var boid = Boids[i];
                boid.MaxSpeed = s.MaxSpeed;
                boid.MaxForce = s.MaxForce;

                grid.Query(boid.Position, s.PerceptionRadius, found, i);
                neighbours.Clear();
                foreach (int index in found) neighbours.Add(Boids[index]);

                var f = new BoidForces
                {
                    Neighbours = neighbours.Count,
                    Separation = Steering.Separation(boid, neighbours, s.SeparationRadius) * s.SeparationWeight,
                    Alignment = Steering.Alignment(boid, neighbours) * s.AlignmentWeight,
                    Cohesion = Steering.Cohesion(boid, neighbours) * s.CohesionWeight,
                    Wander = Steering.Wander(boid, random, 2f, 1f, 0.3f) * s.WanderWeight,
                    Avoidance = Steering.AvoidObstacles(boid, Obstacles, s.AvoidLookAhead, s.BoidRadius) * s.AvoidanceWeight,
                    Bounds = Steering.StayWithin(boid, Bounds, s.WallMargin) * s.BoundsWeight,
                };

                if (predatorActive)
                    f.Goal = Steering.Flee(boid, Predator.Position, s.FleeRadius) * s.GoalWeight;
                else if (Mode == FlockMode.Mouse && MouseTarget.HasValue)
                    f.Goal = (MouseRepels
                        ? Steering.Flee(boid, MouseTarget.Value, s.FleeRadius)
                        : Steering.Arrive(boid, MouseTarget.Value, s.ArriveSlowingRadius)) * s.GoalWeight;

                forces[i] = f;
            }

            // 2. Then all of them move: the forces are added in order of priority until the boid's force runs out,
            // and none may end up inside an obstacle
            for (int i = 0; i < Boids.Count; i++)
            {
                var f = forces[i];
                Vector2 total = Vector2.zero;
                float budget = s.MaxForce;
                Steering.Accumulate(ref total, ref budget, f.Avoidance);
                Steering.Accumulate(ref total, ref budget, f.Bounds);
                Steering.Accumulate(ref total, ref budget, f.Goal);
                Steering.Accumulate(ref total, ref budget, f.Separation);
                Steering.Accumulate(ref total, ref budget, f.Alignment);
                Steering.Accumulate(ref total, ref budget, f.Cohesion);
                Steering.Accumulate(ref total, ref budget, f.Wander);
                Boids[i].Integrate(total, dt);
                Steering.KeepOutOfObstacles(Boids[i], Obstacles, s.BoidRadius);
            }

            if (predatorActive) StepPredator(dt);
        }

        /// <summary> Pursues the closest boid; a boid it touches is caught and reappears somewhere else </summary>
        void StepPredator(float dt)
        {
            var s = Settings;
            Predator.MaxSpeed = s.PredatorSpeed;
            Predator.MaxForce = s.PredatorForce;

            int closest = ClosestBoid(Predator.Position, out float distance);
            Vector2 force = Vector2.zero;
            float budget = s.PredatorForce;
            Steering.Accumulate(ref force, ref budget, Steering.AvoidObstacles(Predator, Obstacles, s.AvoidLookAhead, s.BoidRadius * 2f) * s.AvoidanceWeight);
            Steering.Accumulate(ref force, ref budget, Steering.StayWithin(Predator, Bounds, s.WallMargin) * s.BoundsWeight);
            Steering.Accumulate(ref force, ref budget, closest >= 0 ? Steering.Pursuit(Predator, Boids[closest]) : Steering.Wander(Predator, random, 2f, 1f, 0.3f));
            Predator.Integrate(force, dt);
            Steering.KeepOutOfObstacles(Predator, Obstacles, s.BoidRadius * 2f);
            // pursuit aims where the prey will be, which can be past the edge: never leave the area
            Predator.Position = new Vector2(Mathf.Clamp(Predator.Position.x, Bounds.xMin, Bounds.xMax), Mathf.Clamp(Predator.Position.y, Bounds.yMin, Bounds.yMax));

            if (closest >= 0 && distance < s.CatchRadius + s.BoidRadius)
            {
                Catches++;
                Boids[closest] = SpawnAwayFrom(Predator.Position);
            }
        }

        SteeringAgent SpawnAwayFrom(Vector2 point)
        {
            SteeringAgent boid = Spawn();
            for (int tries = 0; tries < 10 && (boid.Position - point).sqrMagnitude < Settings.FleeRadius * Settings.FleeRadius * 4f; tries++)
                boid.Position = RandomPointInside(Settings.WallMargin);
            return boid;
        }

        /// <summary> Index of the boid closest to <paramref name="point"/>, or -1 when there are none </summary>
        public int ClosestBoid(Vector2 point, out float distance)
        {
            int best = -1;
            float bestSqr = float.PositiveInfinity;
            for (int i = 0; i < Boids.Count; i++)
            {
                float sqr = (Boids[i].Position - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = i;
                }
            }
            distance = best >= 0 ? Mathf.Sqrt(bestSqr) : float.PositiveInfinity;
            return best;
        }

        /// <summary> Puts the predator back in the middle and the counter at zero </summary>
        public void ResetPredator()
        {
            Predator.Position = Bounds.center;
            Predator.Velocity = Vector2.right * Settings.PredatorSpeed;
            Catches = 0;
        }

        /// <summary> Adds an obstacle at <paramref name="point"/>, or removes the one there </summary>
        public void ToggleObstacle(Vector2 point, float radius)
        {
            for (int i = 0; i < Obstacles.Count; i++)
            {
                if ((Obstacles[i].Center - point).sqrMagnitude <= Obstacles[i].Radius * Obstacles[i].Radius)
                {
                    Obstacles.RemoveAt(i);
                    return;
                }
            }
            Obstacles.Add(new Obstacle(point, radius));
        }
    }
}
