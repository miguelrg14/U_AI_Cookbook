// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.SteeringBehaviours
{
    /// <summary>
    ///     A point with velocity that moves on a 2D plane the way Craig Reynolds' vehicles do:
    ///     steering behaviours produce forces, the forces change the velocity a little each step
    ///     (limited by <see cref="MaxForce"/>) and the velocity moves the agent (limited by <see cref="MaxSpeed"/>).
    ///     That limit on how fast it can turn is what makes the motion look smooth and alive.
    /// </summary>
    public class SteeringAgent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float MaxSpeed;
        public float MaxForce;

        /// <summary> Wander: angle of the target on the circle in front of the agent (radians) </summary>
        public float WanderAngle;

        public SteeringAgent(Vector2 position, Vector2 velocity, float maxSpeed, float maxForce)
        {
            Position = position;
            Velocity = velocity;
            MaxSpeed = maxSpeed;
            MaxForce = maxForce;
        }

        /// <summary> Direction it is moving in (right when stopped) </summary>
        public Vector2 Heading => Velocity.sqrMagnitude > 1e-8f ? Velocity.normalized : Vector2.right;

        /// <summary>
        ///     Applies <paramref name="force"/> (clamped to <see cref="MaxForce"/>) for <paramref name="dt"/> seconds
        ///     and moves the agent with the resulting velocity (clamped to <see cref="MaxSpeed"/>)
        /// </summary>
        public void Integrate(Vector2 force, float dt)
        {
            force = Vector2.ClampMagnitude(force, MaxForce);
            Velocity = Vector2.ClampMagnitude(Velocity + force * dt, MaxSpeed);
            Position += Velocity * dt;
        }
    }
}
