// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace AICookbook.DeepReinforcementLearning
{
    public enum Ending { Flying, Landed, Crashed, Missed, Lost, OutOfTime }

    /// <summary>
    ///     A rocket that has to land on a pad with a main engine and two small side ones. This is all the "world" the agent
    ///     learns from: it sees <see cref="Observe"/>, picks one of four actions and gets a reward.
    /// </summary>
    public class Rocket
    {
        public const int Observations = 7, Actions = 4;
        public const int Nothing = 0, Main = 1, TurnLeft = 2, TurnRight = 3;

        public const float Step = 1f / 15f; // seconds between decisions
        const int Substeps = 4;
        public const float HalfWidth = 12f, Ceiling = 16f, PadHalfWidth = 1.5f, MaxTime = 24f;
        const float Gravity = 2.4f, Thrust = 5.6f, Turn = 2.6f, SideThrust = 0.5f, SpinDrag = 0.35f;
        public const float SoftLanding = 1.7f, SoftDrift = 1f, SoftTilt = 0.3f;

        public Vector2 Position, Velocity;
        public float Angle, Spin; // radians, positive to the left
        public float Pad;
        public float Time;
        public int Action;
        public Ending Ending;
        /// <summary> Push of the wind, in m/s². The agent isn't told about it </summary>
        public float Wind;

        public Vector2 Up => new Vector2(-Mathf.Sin(Angle), Mathf.Cos(Angle));

        /// <summary> A new flight from somewhere in the sky to a pad anywhere </summary>
        public void Reset(System.Random random)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Pad = R(-7f, 7f);
            Position = new Vector2(R(-9f, 9f), R(8f, 13f));
            Velocity = new Vector2(R(-2f, 2f), R(-2f, 0.5f));
            Angle = R(-0.5f, 0.5f);
            Spin = R(-0.5f, 0.5f);
            Time = 0f;
            Action = Nothing;
            Ending = Ending.Flying;
        }

        public void Observe(float[] state) => Observe(state, Position.x - Pad, Position.y, Velocity, Angle, Spin);

        /// <summary> What the agent sees, in numbers of about the same size: networks learn badly from anything else </summary>
        public static void Observe(float[] state, float side, float height, Vector2 velocity, float angle, float spin)
        {
            state[0] = side / 8f;
            state[1] = height / 8f - 0.8f;
            state[2] = velocity.x / 3f;
            state[3] = velocity.y / 3f;
            state[4] = Mathf.Sin(angle) * 1.5f;
            state[5] = Mathf.Cos(angle);
            state[6] = spin;
        }

        /// <summary>
        ///     How good the situation looks. The reward of a step is how much this has grown: it guides the first attempts
        ///     without changing which way of flying is best (potential-based shaping).
        /// </summary>
        float Promise() => -0.25f * new Vector2(Position.x - Pad, Position.y).magnitude - 0.2f * Velocity.magnitude - 0.8f * Mathf.Abs(Mathf.Sin(Angle * 0.5f)) * 2f;

        /// <summary> Flies until the next decision and returns the reward </summary>
        public float Advance(int action)
        {
            Action = action;
            float before = Promise(), dt = Step / Substeps;
            for (int i = 0; i < Substeps && Ending == Ending.Flying; i++)
            {
                Vector2 push = new Vector2(Wind, -Gravity);
                if (action == Main) push += Up * Thrust;
                else if (action == TurnLeft) { Spin += Turn * dt; push -= new Vector2(Up.y, -Up.x) * SideThrust; }
                else if (action == TurnRight) { Spin -= Turn * dt; push += new Vector2(Up.y, -Up.x) * SideThrust; }
                Spin *= 1f - SpinDrag * dt;
                Velocity += push * dt;
                Position += Velocity * dt;
                Angle += Spin * dt;
                Time += dt;
                Check();
            }
            float reward = Promise() - before;
            reward -= 0.02f; // time: otherwise hovering for ever is safer than trying to land
            if (action == Main) reward -= 0.005f; // fuel
            switch (Ending)
            {
                case Ending.Flying: return reward;
                case Ending.Landed: return reward + 6f;
                case Ending.OutOfTime: return reward - 3f;
                default: return reward - 3f;
            }
        }

        void Check()
        {
            if (Position.y <= 0f)
            {
                Position.y = 0f;
                bool soft = Velocity.y > -SoftLanding && Mathf.Abs(Velocity.x) < SoftDrift && Mathf.Abs(Angle) < SoftTilt;
                Ending = !soft ? Ending.Crashed : Mathf.Abs(Position.x - Pad) > PadHalfWidth ? Ending.Missed : Ending.Landed;
            }
            else if (Mathf.Abs(Position.x) > HalfWidth + 2f || Position.y > Ceiling + 2f) Ending = Ending.Lost;
            else if (Time >= MaxTime) Ending = Ending.OutOfTime;
        }
    }
}
