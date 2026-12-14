// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Pathfinding
{
    /// <summary> Turns the list of cells a search returns into something an agent can follow </summary>
    public static class PathSimplifier
    {
        /// <summary>
        ///     Keeps only the cells where the path changes direction, plus the first and the last one. A path along a
        ///     straight corridor of 20 cells becomes 2 waypoints, and the agent walks straight instead of cell by cell.
        /// </summary>
        public static List<Cell> Waypoints(IReadOnlyList<Cell> path)
        {
            var waypoints = new List<Cell>();
            if (path.Count == 0) return waypoints;

            waypoints.Add(path[0]);
            for (int i = 1; i < path.Count - 1; i++)
            {
                int inRow = path[i].Row - path[i - 1].Row, inColumn = path[i].Column - path[i - 1].Column;
                int outRow = path[i + 1].Row - path[i].Row, outColumn = path[i + 1].Column - path[i].Column;
                if (inRow != outRow || inColumn != outColumn) waypoints.Add(path[i]);
            }
            if (path.Count > 1) waypoints.Add(path[path.Count - 1]);
            return waypoints;
        }
    }

    /// <summary>
    ///     Path with a turn boundary before each waypoint, on the ground plane (x, z).
    ///     <para>
    ///         An agent heads for one waypoint at a time. Instead of reaching it and then turning on the spot, it starts
    ///         heading for the next one as soon as it crosses the boundary of the current one: a line across the path,
    ///         <see cref="TurnDistance"/> before the waypoint. Turning at a limited speed, it then cuts the corner in a curve.
    ///         The boundary of the last waypoint is on the waypoint itself, so crossing it means the agent has arrived.
    ///     </para>
    /// </summary>
    public class TurnPath
    {
        public readonly Vector2[] Points;
        /// <summary> Point of the boundary of each waypoint (index 0, the start, has none) </summary>
        public readonly Vector2[] BoundaryPoints;
        /// <summary> Direction the path arrives at each waypoint from: the boundary is crossed when moving past it this way </summary>
        public readonly Vector2[] Directions;
        public readonly float TurnDistance;
        /// <summary> Distance before the end where the agent starts slowing down </summary>
        public readonly float StoppingDistance;
        /// <summary> Length of the path from each waypoint to the end </summary>
        readonly float[] remaining;

        public int Last => Points.Length - 1;
        public float Length => remaining.Length > 0 ? remaining[0] : 0f;

        public TurnPath(IReadOnlyList<Vector2> points, float turnDistance, float stoppingDistance)
        {
            int count = points.Count;
            Points = new Vector2[count];
            BoundaryPoints = new Vector2[count];
            Directions = new Vector2[count];
            remaining = new float[count];
            TurnDistance = Mathf.Max(0f, turnDistance);
            StoppingDistance = Mathf.Max(0f, stoppingDistance);

            for (int i = 0; i < count; i++) Points[i] = points[i];
            for (int i = 1; i < count; i++)
            {
                Vector2 segment = Points[i] - Points[i - 1];
                float length = segment.magnitude;
                Directions[i] = length > 1e-5f ? segment / length : (i > 1 ? Directions[i - 1] : Vector2.up);
                // Never further back than the previous waypoint: on short segments the agent turns right away
                float back = i == count - 1 ? 0f : Mathf.Min(TurnDistance, length);
                BoundaryPoints[i] = Points[i] - Directions[i] * back;
            }
            for (int i = count - 2; i >= 0; i--)
                remaining[i] = remaining[i + 1] + Vector2.Distance(Points[i], Points[i + 1]);
        }

        /// <summary> Whether <paramref name="position"/> is past the boundary of waypoint <paramref name="index"/> </summary>
        public bool Crossed(int index, Vector2 position) => Vector2.Dot(position - BoundaryPoints[index], Directions[index]) > 0f;

        /// <summary> Distance left to walk when heading for waypoint <paramref name="index"/> from <paramref name="position"/> </summary>
        public float Remaining(int index, Vector2 position) => Vector2.Distance(position, Points[index]) + remaining[index];
    }

    /// <summary>
    ///     Moves an agent along a <see cref="TurnPath"/>: it always moves forwards, turns towards its current waypoint at a
    ///     limited speed, moves on to the next waypoint when it crosses a turn boundary, and slows down over the last
    ///     <see cref="TurnPath.StoppingDistance"/> so it stops on the goal instead of circling around it.
    /// </summary>
    public class PathFollower
    {
        public Vector2 Position;
        /// <summary> Unit vector the agent is facing </summary>
        public Vector2 Forward = Vector2.up;
        public float Speed = 4f;
        /// <summary> Degrees per second </summary>
        public float TurnSpeed = 240f;

        public TurnPath Path { get; private set; }
        /// <summary> Waypoint the agent is heading for </summary>
        public int Target { get; private set; }
        public bool Finished { get; private set; } = true;
        /// <summary> Speed of the last step as a fraction of <see cref="Speed"/> (lower while slowing down) </summary>
        public float SpeedFraction { get; private set; }

        public void Follow(TurnPath path)
        {
            Path = path;
            Target = 1;
            Finished = path == null || path.Points.Length < 2 || path.Length < 1e-3f;
            SpeedFraction = 0f;
        }

        public void Stop()
        {
            Finished = true;
            SpeedFraction = 0f;
        }

        /// <summary> Advances <paramref name="deltaTime"/> seconds. <paramref name="speedScale"/> slows the agent on bad ground. </summary>
        public void Step(float deltaTime, float speedScale = 1f)
        {
            if (Finished || Path == null) return;

            while (Target < Path.Last && Path.Crossed(Target, Position)) Target++;
            if (Target == Path.Last && Path.Crossed(Target, Position))
            {
                Stop();
                return;
            }

            float fraction = 1f;
            float remaining = Path.Remaining(Target, Position);
            if (Path.StoppingDistance > 0f && remaining < Path.StoppingDistance)
            {
                fraction = Mathf.Clamp01(remaining / Path.StoppingDistance);
                if (remaining < 0.05f)
                {
                    Stop();
                    return;
                }
                fraction = Mathf.Max(fraction, 0.15f);
            }

            Vector2 toTarget = Path.Points[Target] - Position;
            if (toTarget.sqrMagnitude > 1e-8f)
            {
                float angle = Vector2.SignedAngle(Forward, toTarget);
                float turn = Mathf.Clamp(angle, -TurnSpeed * deltaTime, TurnSpeed * deltaTime);
                Forward = Rotate(Forward, turn).normalized;
            }

            SpeedFraction = fraction;
            Position += Forward * (Speed * speedScale * fraction * deltaTime);
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
