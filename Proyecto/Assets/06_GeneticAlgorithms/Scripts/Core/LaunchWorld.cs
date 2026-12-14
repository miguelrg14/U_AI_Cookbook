// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary> Flight of one shot: the points it went through and how close it got </summary>
    public class Shot
    {
        public readonly List<float> X = new List<float>();
        public readonly List<float> Y = new List<float>();
        /// <summary> Closest distance between the ball and the centre of the target </summary>
        public float Miss;
        public bool Hit;
        public bool HitWall;
        /// <summary> Seconds of flight, one point every <see cref="LaunchWorld.TimeStep"/> </summary>
        public float Duration => (X.Count - 1) * LaunchWorld.TimeStep;
    }

    /// <summary>
    ///     A cannon, a wall and a target under a roof, seen from the side. A shot is two genes: launch angle and
    ///     launch speed. The wall stops the flat shots and the roof the high lobs, so only a narrow band of arcs gets
    ///     in, and shots that hit the roof right above the target are a trap: close, but never in.
    /// </summary>
    public class LaunchWorld
    {
        public const float TimeStep = 0.02f;
        public const float MinAngle = 5f, MaxAngle = 85f;
        public const float MinSpeed = 6f, MaxSpeed = 30f;

        public float Gravity = 9.81f;
        /// <summary> Horizontal acceleration of the wind (positive pushes towards the target) </summary>
        public float Wind;

        public float Width = 44f;
        public float CannonX = 2f, CannonY = 0.6f;
        public float TargetX = 34f, TargetY = 5f, TargetRadius = 0.8f;
        /// <summary> A roof over the target: the highest lobs hit it, so only a narrow window of arcs gets in </summary>
        public float RoofX = 34f, RoofY = 8f, RoofWidth = 4f, RoofThickness = 0.6f;
        public float WallX = 17f, WallWidth = 1.2f, WallHeight = 10f;

        public static float Angle(float[] genes) => MinAngle + genes[0] * (MaxAngle - MinAngle);
        public static float Speed(float[] genes) => MinSpeed + genes[1] * (MaxSpeed - MinSpeed);

        public Shot Fire(float[] genes) => Fire(Angle(genes), Speed(genes));

        public Shot Fire(float angleDegrees, float speed)
        {
            var shot = new Shot();
            double radians = angleDegrees * Math.PI / 180.0;
            float vx = (float)(Math.Cos(radians) * speed), vy = (float)(Math.Sin(radians) * speed);
            float x = CannonX, y = CannonY;
            float closest = float.MaxValue;
            shot.X.Add(x);
            shot.Y.Add(y);

            var wall = new Block(new Vector3(WallX, WallHeight * 0.5f, 0f), new Vector3(WallWidth * 0.5f, WallHeight * 0.5f, 1f));
            var roof = new Block(new Vector3(RoofX, RoofY + RoofThickness * 0.5f, 0f), new Vector3(RoofWidth * 0.5f, RoofThickness * 0.5f, 1f));

            for (int i = 0; i < 2000; i++)
            {
                float px = x, py = y;
                vx += Wind * TimeStep;
                vy -= Gravity * TimeStep;
                x += vx * TimeStep;
                y += vy * TimeStep;

                if (y < 0f) // reaches the ground: end there
                {
                    float back = y / (vy * TimeStep);
                    x -= vx * TimeStep * back;
                    y = 0f;
                }

                // The whole step is tested, so a fast ball can't jump over the thin roof between two points
                var from = new Vector3(px, py, 0f);
                var to = new Vector3(x, y, 0f);
                float first = float.MaxValue;
                if (wall.Intersects(from, to, out float t)) first = t;
                if (roof.Intersects(from, to, out t)) first = Math.Min(first, t);
                if (first <= 1f)
                {
                    to = Vector3.Lerp(from, to, first);
                    x = to.X;
                    y = to.Y;
                    shot.HitWall = true;
                }

                shot.X.Add(x);
                shot.Y.Add(y);

                // Closest approach along the whole step
                Vector3 target = new Vector3(TargetX, TargetY, 0f), step = to - from;
                float along = step.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector3.Dot(target - from, step) / step.LengthSquared(), 0f, 1f);
                float distance = Vector3.Distance(target, from + step * along);
                if (distance < closest) closest = distance;
                // Inside the target the ball keeps flying, so the score still rewards passing through the centre
                if (distance <= TargetRadius) shot.Hit = true;
                bool leftTarget = shot.Hit && Vector3.Distance(to, target) > TargetRadius;

                if (shot.HitWall || leftTarget || y <= 0f || x > Width + 4f || x < -4f) break;
            }

            shot.Miss = closest;
            return shot;
        }

        public bool InsideWall(float x, float y) => x >= WallX - WallWidth * 0.5f && x <= WallX + WallWidth * 0.5f && y <= WallHeight;
        public bool InsideRoof(float x, float y) => x >= RoofX - RoofWidth * 0.5f && x <= RoofX + RoofWidth * 0.5f && y >= RoofY && y <= RoofY + RoofThickness;

        /// <summary> 1 through the bullseye, falling towards 0 the further the shot passed from the centre </summary>
        public static float Fitness(Shot shot) => 1f / (1f + 0.3f * shot.Miss);

        public float Fitness(float[] genes) => Fitness(Fire(genes));
    }
}
