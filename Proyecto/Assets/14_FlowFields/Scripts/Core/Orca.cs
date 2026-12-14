// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.FlowFields
{
    /// <summary> Half-plane of allowed velocities: those on the left of the line through Point along Direction </summary>
    public struct OrcaLine
    {
        public Vector2 Point;
        public Vector2 Direction;
    }

    /// <summary>
    ///     Optimal reciprocal collision avoidance (van den Berg, Guy, Lin and Manocha, 2011). Every neighbour forbids a
    ///     half-plane of velocities that would collide with it within <c>timeHorizon</c> seconds, assuming the neighbour
    ///     takes half of the effort to avoid it. The new velocity is the one closest to the preferred velocity that every
    ///     half-plane allows, found with a small linear program; when the crowd is so dense that none is allowed, the
    ///     velocity that breaks the half-planes the least is used instead.
    /// </summary>
    public static class Orca
    {
        const float Epsilon = 1e-5f;

        static float Det(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        /// <summary> Half-plane that agent a (position, velocity, radius) must keep to so as not to hit agent b </summary>
        public static OrcaLine Line(Vector2 positionA, Vector2 velocityA, float radiusA, Vector2 positionB, Vector2 velocityB, float radiusB,
                                    float timeHorizon, float timeStep)
        {
            Vector2 relativePosition = positionB - positionA;
            Vector2 relativeVelocity = velocityA - velocityB;
            float distanceSquared = relativePosition.LengthSquared();
            float combinedRadius = radiusA + radiusB;
            float combinedRadiusSquared = combinedRadius * combinedRadius;
            Vector2 u;
            var line = new OrcaLine();

            if (distanceSquared > combinedRadiusSquared)
            {
                // Not touching: the forbidden velocities form a truncated cone
                float invTimeHorizon = 1f / timeHorizon;
                Vector2 w = relativeVelocity - invTimeHorizon * relativePosition; // from the centre of the cut-off circle
                float wLengthSquared = w.LengthSquared();
                float dot1 = Vector2.Dot(w, relativePosition);

                if (dot1 < 0f && dot1 * dot1 > combinedRadiusSquared * wLengthSquared)
                {
                    // Closest to the cut-off circle at the tip of the cone
                    float wLength = MathF.Sqrt(wLengthSquared);
                    Vector2 unitW = w / wLength;
                    line.Direction = new Vector2(unitW.Y, -unitW.X);
                    u = (combinedRadius * invTimeHorizon - wLength) * unitW;
                }
                else
                {
                    // Closest to one of the legs of the cone
                    float leg = MathF.Sqrt(distanceSquared - combinedRadiusSquared);
                    if (Det(relativePosition, w) > 0f)
                        line.Direction = new Vector2(relativePosition.X * leg - relativePosition.Y * combinedRadius,
                                                     relativePosition.X * combinedRadius + relativePosition.Y * leg) / distanceSquared;
                    else
                        line.Direction = -new Vector2(relativePosition.X * leg + relativePosition.Y * combinedRadius,
                                                      -relativePosition.X * combinedRadius + relativePosition.Y * leg) / distanceSquared;
                    float dot2 = Vector2.Dot(relativeVelocity, line.Direction);
                    u = dot2 * line.Direction - relativeVelocity;
                }
            }
            else
            {
                // Already overlapping: get apart within one time step
                float invTimeStep = 1f / timeStep;
                Vector2 w = relativeVelocity - invTimeStep * relativePosition;
                float wLength = w.Length();
                Vector2 unitW = wLength > Epsilon ? w / wLength : new Vector2(1f, 0f);
                line.Direction = new Vector2(unitW.Y, -unitW.X);
                u = (combinedRadius * invTimeStep - wLength) * unitW;
            }

            // Each agent takes half of the change
            line.Point = velocityA + 0.5f * u;
            return line;
        }

        /// <summary> Velocity within <paramref name="maxSpeed"/> closest to <paramref name="preferred"/> that every line allows </summary>
        public static Vector2 Solve(List<OrcaLine> lines, float maxSpeed, Vector2 preferred)
        {
            Vector2 result = Vector2.Zero;
            int failed = LinearProgram2(lines, maxSpeed, preferred, false, ref result);
            if (failed < lines.Count) LinearProgram3(lines, failed, maxSpeed, ref result);
            return result;
        }

        /// <summary> Best point on line <paramref name="lineNo"/> that the lines before it allow, inside the speed circle </summary>
        static bool LinearProgram1(List<OrcaLine> lines, int lineNo, float radius, Vector2 optimal, bool directionOptimal, ref Vector2 result)
        {
            OrcaLine line = lines[lineNo];
            float dot = Vector2.Dot(line.Point, line.Direction);
            float discriminant = dot * dot + radius * radius - line.Point.LengthSquared();
            if (discriminant < 0f) return false; // the line misses the speed circle

            float sqrtDiscriminant = MathF.Sqrt(discriminant);
            float tLeft = -dot - sqrtDiscriminant, tRight = -dot + sqrtDiscriminant;

            for (int i = 0; i < lineNo; i++)
            {
                float denominator = Det(line.Direction, lines[i].Direction);
                float numerator = Det(lines[i].Direction, line.Point - lines[i].Point);
                if (MathF.Abs(denominator) <= Epsilon)
                {
                    if (numerator < 0f) return false; // parallel and on the wrong side
                    continue;
                }
                float t = numerator / denominator;
                if (denominator >= 0f) tRight = MathF.Min(tRight, t);
                else tLeft = MathF.Max(tLeft, t);
                if (tLeft > tRight) return false;
            }

            if (directionOptimal)
            {
                result = line.Point + (Vector2.Dot(optimal, line.Direction) > 0f ? tRight : tLeft) * line.Direction;
            }
            else
            {
                float t = Vector2.Dot(line.Direction, optimal - line.Point);
                result = line.Point + Math.Clamp(t, tLeft, tRight) * line.Direction;
            }
            return true;
        }

        /// <summary> Adds the lines one at a time; returns the index of the first one that can't be met, or the count </summary>
        static int LinearProgram2(List<OrcaLine> lines, float radius, Vector2 optimal, bool directionOptimal, ref Vector2 result)
        {
            if (directionOptimal) result = optimal * radius;
            else if (optimal.LengthSquared() > radius * radius) result = Vector2.Normalize(optimal) * radius;
            else result = optimal;

            for (int i = 0; i < lines.Count; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - result) <= 0f) continue; // already allowed
                Vector2 previous = result;
                if (!LinearProgram1(lines, i, radius, optimal, directionOptimal, ref result))
                {
                    result = previous;
                    return i;
                }
            }
            return lines.Count;
        }

        /// <summary> No velocity meets every line: minimise the largest distance by which one is broken </summary>
        static void LinearProgram3(List<OrcaLine> lines, int beginLine, float radius, ref Vector2 result)
        {
            float distance = 0f;
            var projected = new List<OrcaLine>();
            for (int i = beginLine; i < lines.Count; i++)
            {
                if (Det(lines[i].Direction, lines[i].Point - result) <= distance) continue;

                projected.Clear();
                for (int j = 0; j < i; j++)
                {
                    var line = new OrcaLine();
                    float determinant = Det(lines[i].Direction, lines[j].Direction);
                    if (MathF.Abs(determinant) <= Epsilon)
                    {
                        if (Vector2.Dot(lines[i].Direction, lines[j].Direction) > 0f) continue; // same direction
                        line.Point = 0.5f * (lines[i].Point + lines[j].Point);
                    }
                    else
                    {
                        line.Point = lines[i].Point + Det(lines[j].Direction, lines[i].Point - lines[j].Point) / determinant * lines[i].Direction;
                    }
                    line.Direction = Vector2.Normalize(lines[j].Direction - lines[i].Direction);
                    projected.Add(line);
                }

                Vector2 previous = result;
                if (LinearProgram2(projected, radius, new Vector2(-lines[i].Direction.Y, lines[i].Direction.X), true, ref result) < projected.Count)
                    result = previous; // can only happen through rounding: keep the last result
                distance = Det(lines[i].Direction, lines[i].Point - result);
            }
        }
    }
}
