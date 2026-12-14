// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.GeneticAlgorithms
{
    /// <summary> Box that stops the ball: centre and half size, aligned with the axes </summary>
    public readonly struct Block
    {
        public readonly Vector3 Centre;
        public readonly Vector3 Half;
        /// <summary> Roofs are drawn as planks, walls as stone </summary>
        public readonly bool Roof;

        public Block(Vector3 centre, Vector3 half, bool roof = false)
        {
            Centre = centre;
            Half = half;
            Roof = roof;
        }

        public bool Contains(Vector3 p) =>
            Math.Abs(p.X - Centre.X) <= Half.X && Math.Abs(p.Y - Centre.Y) <= Half.Y && Math.Abs(p.Z - Centre.Z) <= Half.Z;
    }

    /// <summary> Flight of one shot in 3D: the points it went through and how close it got </summary>
    public class Shot3D
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        /// <summary> Closest distance between the ball and the centre of the target </summary>
        public float Miss;
        public bool Hit;
        public bool Blocked;
        public float Duration => (Points.Count - 1) * LaunchWorld3D.TimeStep;
    }

    /// <summary>
    ///     A cannon on one side of a field and a target inside a walled yard on the other, with a high wall in between and
    ///     wind. A shot is three values in 0..1: turn (left/right), elevation and speed. The high wall stops flat shots,
    ///     the roof over the yard stops the lobs that drop straight down, and the yard's walls stop shots that come in too
    ///     low: only arcs slipping in between the walls and the roof score, a thin, curved region of the three values.
    /// </summary>
    public class LaunchWorld3D
    {
        public const float TimeStep = 0.02f;
        public const float MinYaw = -50f, MaxYaw = 50f;
        public const float MinPitch = 5f, MaxPitch = 80f;
        public const float MinSpeed = 10f, MaxSpeed = 36f;
        public const float Gravity = 9.81f;
        public const float TargetRadius = 0.9f;

        /// <summary> Spots the target can be moved to, on the far side of the field </summary>
        public static readonly Vector2[] TargetSpots =
        {
            new Vector2(24f, 7f), new Vector2(26f, -9f), new Vector2(16f, 13f), new Vector2(30f, 2f), new Vector2(18f, -14f),
        };

        public readonly Vector3 Cannon = new Vector3(-26f, 1.2f, 0f);
        /// <summary> Horizontal acceleration of the wind (x, z) </summary>
        public Vector2 Wind;

        public Vector3 Target { get; private set; }
        public readonly List<Block> Blocks = new List<Block>();

        public const float YardHalf = 3.6f, YardHeight = 3.2f, RoofHeight = 6.2f;

        public LaunchWorld3D()
        {
            MoveTarget(TargetSpots[0]);
        }

        /// <summary> Puts the yard and its target at (x, z) on the ground </summary>
        public void MoveTarget(Vector2 spot)
        {
            Target = new Vector3(spot.X, 1.6f, spot.Y);
            Blocks.Clear();

            // High wall across the middle of the field
            Blocks.Add(new Block(new Vector3(-6f, 4.5f, 0f), new Vector3(0.8f, 4.5f, 18f)));

            // The yard: four walls around the target and, on four posts, a roof high above it
            float x = spot.X, z = spot.Y, h = YardHalf, wall = 0.3f;
            Blocks.Add(new Block(new Vector3(x - h, YardHeight * 0.5f, z), new Vector3(wall, YardHeight * 0.5f, h + wall)));
            Blocks.Add(new Block(new Vector3(x + h, YardHeight * 0.5f, z), new Vector3(wall, YardHeight * 0.5f, h + wall)));
            Blocks.Add(new Block(new Vector3(x, YardHeight * 0.5f, z - h), new Vector3(h, YardHeight * 0.5f, wall)));
            Blocks.Add(new Block(new Vector3(x, YardHeight * 0.5f, z + h), new Vector3(h, YardHeight * 0.5f, wall)));
            Blocks.Add(new Block(new Vector3(x, RoofHeight, z), new Vector3(h + wall, 0.15f, h + wall), roof: true));
            float postHalf = (RoofHeight - YardHeight) * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Blocks.Add(new Block(new Vector3(x + sx * h, YardHeight + postHalf, z + sz * h), new Vector3(0.15f, postHalf, 0.15f)));
        }

        public static float Yaw(float[] genes) => MinYaw + genes[0] * (MaxYaw - MinYaw);
        public static float Pitch(float[] genes) => MinPitch + genes[1] * (MaxPitch - MinPitch);
        public static float Speed(float[] genes) => MinSpeed + genes[2] * (MaxSpeed - MinSpeed);

        /// <summary> Direction the barrel points to: yaw turns it from +x towards +z, pitch raises it </summary>
        public static Vector3 Direction(float yawDegrees, float pitchDegrees)
        {
            double yaw = yawDegrees * Math.PI / 180.0, pitch = pitchDegrees * Math.PI / 180.0;
            return new Vector3((float)(Math.Cos(pitch) * Math.Cos(yaw)), (float)Math.Sin(pitch), (float)(Math.Cos(pitch) * Math.Sin(yaw)));
        }

        public Shot3D Fire(float[] genes) => Fire(Yaw(genes), Pitch(genes), Speed(genes));

        public Shot3D Fire(float yaw, float pitch, float speed)
        {
            var shot = new Shot3D();
            Vector3 velocity = Direction(yaw, pitch) * speed;
            Vector3 p = Cannon;
            float closest = float.MaxValue;
            shot.Points.Add(p);

            for (int i = 0; i < 1500; i++)
            {
                velocity += new Vector3(Wind.X, -Gravity, Wind.Y) * TimeStep;
                p += velocity * TimeStep;

                if (p.Y < 0f) // reaches the ground: end there
                {
                    float back = p.Y / (velocity.Y * TimeStep);
                    p -= velocity * TimeStep * back;
                    p.Y = 0f;
                }
                shot.Points.Add(p);

                float distance = Vector3.Distance(p, Target);
                if (distance < closest) closest = distance;
                // Inside the target the ball keeps flying, so the score still rewards passing through the centre
                if (distance <= TargetRadius) shot.Hit = true;
                else if (shot.Hit) break;

                bool blocked = false;
                foreach (Block block in Blocks)
                {
                    if (!block.Contains(p)) continue;
                    blocked = true;
                    break;
                }
                if (blocked)
                {
                    shot.Blocked = true;
                    break;
                }
                if (p.Y <= 0f || Math.Abs(p.X) > 60f || Math.Abs(p.Z) > 60f) break;
            }

            shot.Miss = closest;
            return shot;
        }

        /// <summary> 1 through the bullseye, falling towards 0 the further the shot passed from the centre </summary>
        public static float Fitness(Shot3D shot) => 1f / (1f + 0.3f * shot.Miss);

        public float Fitness(float[] genes) => Fitness(Fire(genes));
    }
}
