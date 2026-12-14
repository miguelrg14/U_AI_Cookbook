// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.UtilityAI
{
    public enum Species { Rabbit, Fox }

    public enum CreatureAction { Wander, Eat, Drink, Sleep, Flee, Hunt, Reproduce }

    public enum CauseOfDeath { None, Hunger, Thirst, Eaten }

    /// <summary>
    ///     An animal of the ecosystem: position, needs that grow over time and the action its reasoner picked.
    ///     Needs go from 0 (satisfied) to 1 (desperate).
    /// </summary>
    public class Creature
    {
        public readonly int Id;
        public readonly Species Species;
        public Vector2 Position;
        public Vector2 Heading = Vector2.right;

        public float Hunger;
        public float Thirst;
        public float Fatigue;
        /// <summary> Seconds until it can have offspring again </summary>
        public float ReproduceCooldown;
        public float Age;

        public CreatureAction Action = CreatureAction.Wander;
        /// <summary> Score of every action of its species in the last decision (for the panel) </summary>
        public float[] Scores;
        /// <summary> Where the current action takes it, if anywhere </summary>
        public Vector2? Target;
        /// <summary> Creature it is fleeing from or hunting </summary>
        public Creature Other;
        public float WanderAngle;

        public CauseOfDeath Death = CauseOfDeath.None;
        public bool Alive => Death == CauseOfDeath.None;

        /// <summary> Filled by the ecosystem before each decision (the "context" the considerations read) </summary>
        public Senses Senses;

        public Creature(int id, Species species, Vector2 position)
        {
            Id = id;
            Species = species;
            Position = position;
        }
    }

    /// <summary> What a creature perceives this step, normalised to [0, 1] for the considerations </summary>
    public struct Senses
    {
        /// <summary> Closest grass with food on it, if any is in sight </summary>
        public Vector2? Food;
        public float FoodDistance;
        /// <summary> Closest point of water </summary>
        public Vector2 Water;
        public float WaterDistance;
        /// <summary> Closest creature of the other species in sight (predator for a rabbit, prey for a fox) </summary>
        public Creature Other;
        public float OtherDistance;
        /// <summary> Another rabbit nearby that could be a partner </summary>
        public bool PartnerNear;
        /// <summary> Whether it is standing on its food or water </summary>
        public bool OnFood, OnWater;
    }
}
