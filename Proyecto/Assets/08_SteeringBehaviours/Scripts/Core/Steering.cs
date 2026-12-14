// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.SteeringBehaviours
{
    /// <summary>
    ///     Circular obstacle on the plane
    /// </summary>
    public readonly struct Obstacle
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public Obstacle(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    /// <summary>
    ///     Craig Reynolds' steering behaviours. Each one returns a steering force:
    ///     the velocity the agent would like to have ("desired velocity") minus the velocity it has.
    ///     They are pure functions, so they can be weighted and added together freely.
    /// </summary>
    public static class Steering
    {
        const float Epsilon = 1e-6f;

        /// <summary> Go towards <paramref name="target"/> at full speed </summary>
        public static Vector2 Seek(SteeringAgent agent, Vector2 target)
        {
            Vector2 toTarget = target - agent.Position;
            if (toTarget.sqrMagnitude < Epsilon) return Vector2.zero;
            return toTarget.normalized * agent.MaxSpeed - agent.Velocity;
        }

        /// <summary>
        ///     Run away from <paramref name="threat"/> at full speed, but only while it is closer than <paramref name="panicRadius"/>
        /// </summary>
        public static Vector2 Flee(SteeringAgent agent, Vector2 threat, float panicRadius)
        {
            Vector2 away = agent.Position - threat;
            float sqrDistance = away.sqrMagnitude;
            if (sqrDistance > panicRadius * panicRadius) return Vector2.zero;
            Vector2 direction = sqrDistance < Epsilon ? agent.Heading : away.normalized;
            return direction * agent.MaxSpeed - agent.Velocity;
        }

        /// <summary>
        ///     Like <see cref="Seek"/>, but slowing down inside <paramref name="slowingRadius"/> to stop right on the target
        /// </summary>
        public static Vector2 Arrive(SteeringAgent agent, Vector2 target, float slowingRadius)
        {
            Vector2 toTarget = target - agent.Position;
            float distance = toTarget.magnitude;
            if (distance < Epsilon) return -agent.Velocity;
            float speed = agent.MaxSpeed * Mathf.Min(1f, distance / Mathf.Max(slowingRadius, Epsilon));
            return toTarget / distance * speed - agent.Velocity;
        }

        /// <summary>
        ///     Seek where <paramref name="quarry"/> will be, not where it is: its position plus its velocity
        ///     times the time it would take to get there
        /// </summary>
        public static Vector2 Pursuit(SteeringAgent agent, SteeringAgent quarry)
        {
            float distance = Vector2.Distance(agent.Position, quarry.Position);
            float lookAhead = distance / Mathf.Max(agent.MaxSpeed, Epsilon);
            return Seek(agent, quarry.Position + quarry.Velocity * lookAhead);
        }

        /// <summary>
        ///     Random but smooth wandering: the agent seeks a point on a circle in front of it,
        ///     and that point moves a little along the circle every step
        /// </summary>
        public static Vector2 Wander(SteeringAgent agent, System.Random random, float distance, float radius, float jitter)
        {
            agent.WanderAngle += ((float)random.NextDouble() * 2f - 1f) * jitter;
            Vector2 heading = agent.Heading;
            Vector2 circleCenter = agent.Position + heading * distance;
            float angle = Mathf.Atan2(heading.y, heading.x) + agent.WanderAngle;
            Vector2 target = circleCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            return Seek(agent, target);
        }

        // ---------------------------------------------------------------- flocking (Reynolds' boids)

        /// <summary>
        ///     Separation: move away from neighbours closer than <paramref name="radius"/>, more strongly the closer they are
        /// </summary>
        public static Vector2 Separation(SteeringAgent agent, IReadOnlyList<SteeringAgent> neighbours, float radius)
        {
            Vector2 push = Vector2.zero;
            float sqrRadius = radius * radius;
            foreach (var other in neighbours)
            {
                Vector2 away = agent.Position - other.Position;
                float sqrDistance = away.sqrMagnitude;
                if (sqrDistance > sqrRadius || sqrDistance < Epsilon) continue;
                push += away / sqrDistance; // 1 / distance, in the direction away from the neighbour
            }
            if (push.sqrMagnitude < Epsilon) return Vector2.zero;
            return push.normalized * agent.MaxSpeed - agent.Velocity;
        }

        /// <summary> Alignment: steer to fly in the same direction as the neighbours </summary>
        public static Vector2 Alignment(SteeringAgent agent, IReadOnlyList<SteeringAgent> neighbours)
        {
            if (neighbours.Count == 0) return Vector2.zero;
            Vector2 headings = Vector2.zero;
            foreach (var other in neighbours)
                headings += other.Heading;
            if (headings.sqrMagnitude < Epsilon) return Vector2.zero;
            return headings.normalized * agent.MaxSpeed - agent.Velocity;
        }

        /// <summary> Cohesion: seek the centre of the neighbours </summary>
        public static Vector2 Cohesion(SteeringAgent agent, IReadOnlyList<SteeringAgent> neighbours)
        {
            if (neighbours.Count == 0) return Vector2.zero;
            Vector2 centre = Vector2.zero;
            foreach (var other in neighbours)
                centre += other.Position;
            return Seek(agent, centre / neighbours.Count);
        }

        // ---------------------------------------------------------------- environment

        /// <summary>
        ///     Looks <paramref name="lookAhead"/> units ahead along its heading. If an obstacle crosses that path
        ///     (widened by <paramref name="agentRadius"/>), steers sideways away from the closest one. An agent that is
        ///     already touching an obstacle steers straight out of it.
        /// </summary>
        public static Vector2 AvoidObstacles(SteeringAgent agent, IReadOnlyList<Obstacle> obstacles, float lookAhead, float agentRadius)
        {
            foreach (var obstacle in obstacles)
            {
                Vector2 outwards = agent.Position - obstacle.Center;
                float touching = obstacle.Radius + agentRadius;
                if (outwards.sqrMagnitude >= touching * touching) continue;
                Vector2 direction = outwards.sqrMagnitude > Epsilon ? outwards.normalized : -agent.Heading;
                return direction * agent.MaxSpeed - agent.Velocity;
            }

            Vector2 forward = agent.Heading;
            Vector2 side = new Vector2(-forward.y, forward.x);

            float closestAhead = float.PositiveInfinity;
            float closestLateral = 0f;
            bool found = false;

            foreach (var obstacle in obstacles)
            {
                Vector2 local = obstacle.Center - agent.Position;
                float ahead = Vector2.Dot(local, forward);
                float lateral = Vector2.Dot(local, side);
                float reach = obstacle.Radius + agentRadius;

                if (ahead < -reach || ahead > lookAhead + reach) continue; // behind or too far
                if (Mathf.Abs(lateral) >= reach) continue;               // the path goes past it
                if (local.sqrMagnitude > (lookAhead + reach) * (lookAhead + reach)) continue;

                if (ahead < closestAhead)
                {
                    closestAhead = ahead;
                    closestLateral = lateral;
                    found = true;
                }
            }

            if (!found) return Vector2.zero;

            // Turn to the side the obstacle is not on, harder the closer it is
            float sign = closestLateral > 0f ? -1f : 1f;
            float urgency = 1f + Mathf.Clamp01(1f - closestAhead / Mathf.Max(lookAhead, Epsilon));
            Vector2 desired = (forward + side * sign * urgency).normalized * agent.MaxSpeed;
            return desired - agent.Velocity;
        }

        /// <summary>
        ///     The hard rule behind the soft forces: an agent that has moved into an obstacle anyway (the forces only turn
        ///     it so fast) is put back on its edge and loses the part of its velocity that points inwards, so it slides
        ///     round. Returns whether it had to.
        /// </summary>
        public static bool KeepOutOfObstacles(SteeringAgent agent, IReadOnlyList<Obstacle> obstacles, float agentRadius)
        {
            bool moved = false;
            // Twice, in case pushing it out of one obstacle put it into another
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var obstacle in obstacles)
                {
                    Vector2 outwards = agent.Position - obstacle.Center;
                    float touching = obstacle.Radius + agentRadius;
                    float sqrDistance = outwards.sqrMagnitude;
                    if (sqrDistance >= touching * touching) continue;
                    Vector2 normal = sqrDistance > Epsilon ? outwards / Mathf.Sqrt(sqrDistance) : -agent.Heading;
                    agent.Position = obstacle.Center + normal * touching;
                    float inwards = Vector2.Dot(agent.Velocity, normal);
                    if (inwards < 0f) agent.Velocity -= normal * inwards;
                    moved = true;
                }
            }
            return moved;
        }

        /// <summary>
        ///     Adds <paramref name="force"/> to <paramref name="total"/> while <paramref name="budget"/> lasts, cutting
        ///     it short when it runs out. Called in order of priority, so when the forces disagree the important ones
        ///     (obstacles, walls) are not drowned out by the rest, as they are in a weighted sum that is clamped
        ///     afterwards (Reynolds' prioritised acceleration allocation)
        /// </summary>
        public static void Accumulate(ref Vector2 total, ref float budget, Vector2 force)
        {
            if (budget <= 0f) return;
            float magnitude = force.magnitude;
            if (magnitude <= budget)
            {
                total += force;
                budget -= magnitude;
                return;
            }
            total += force / magnitude * budget;
            budget = 0f;
        }

        /// <summary>
        ///     Soft walls: within <paramref name="margin"/> of the edge of <paramref name="bounds"/>,
        ///     steers back towards the inside
        /// </summary>
        public static Vector2 StayWithin(SteeringAgent agent, Rect bounds, float margin)
        {
            Vector2 p = agent.Position;
            Vector2 desired = agent.Velocity;
            bool outside = false;

            if (p.x < bounds.xMin + margin) { desired.x = agent.MaxSpeed; outside = true; }
            else if (p.x > bounds.xMax - margin) { desired.x = -agent.MaxSpeed; outside = true; }
            if (p.y < bounds.yMin + margin) { desired.y = agent.MaxSpeed; outside = true; }
            else if (p.y > bounds.yMax - margin) { desired.y = -agent.MaxSpeed; outside = true; }

            if (!outside) return Vector2.zero;
            return desired.normalized * agent.MaxSpeed - agent.Velocity;
        }
    }
}
