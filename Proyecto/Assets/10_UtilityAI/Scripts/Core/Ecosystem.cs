// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.UtilityAI
{
    /// <summary> Tunable values of the ecosystem (the demo panel edits some of them live) </summary>
    public class EcosystemSettings
    {
        public float RabbitSpeed = 2.6f;
        public float FoxSpeed = 2.8f;
        /// <summary> Speed multiplier when fleeing or hunting </summary>
        public float Sprint = 1.5f;
        public float RabbitSight = 5f;
        public float FoxSight = 7f;

        /// <summary> Multiplies how fast every need grows </summary>
        public float Metabolism = 1f;
        public float HungerRate = 0.015f;
        public float ThirstRate = 0.02f;
        public float FatigueRate = 0.012f;
        public float SprintFatigueRate = 0.06f;
        /// <summary> Foxes get hungry slower than rabbits: they eat big meals </summary>
        public float FoxHungerFactor = 0.6f;

        public float EatRate = 0.3f;
        public float DrinkRate = 0.4f;
        public float SleepRate = 0.12f;
        public float GrassBite = 0.4f;
        public float GrassRegrowth = 0.04f;
        public float MealFromRabbit = 0.7f;

        public float CatchRadius = 0.45f;
        public float ReachRadius = 0.35f;
        public int MaxRabbits = 40;
        public int Foxes = 2;
        public float ReproduceCooldown = 25f;
        public float AdultAge = 8f;
    }

    public readonly struct Pond
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public Pond(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    /// <summary>
    ///     Rabbits and foxes on a meadow with grass and ponds. Every step each animal senses its surroundings,
    ///     its species' <see cref="Reasoner{TContext,TAction}"/> scores every action from its needs and senses,
    ///     and it carries out the winner. Nothing is scripted: hunger, thirst, tiredness and danger compete.
    /// </summary>
    public class Ecosystem
    {
        public readonly Rect Bounds;
        public readonly EcosystemSettings Settings;
        public readonly List<Creature> Creatures = new List<Creature>();
        public readonly List<Pond> Ponds = new List<Pond>();
        public readonly List<Vector2> Grass = new List<Vector2>();
        public readonly List<float> GrassFood = new List<float>();

        public readonly Reasoner<Creature, CreatureAction> RabbitBrain;
        public readonly Reasoner<Creature, CreatureAction> FoxBrain;

        public float Time { get; private set; }
        public int Births { get; private set; }
        public readonly Dictionary<CauseOfDeath, int> Deaths = new Dictionary<CauseOfDeath, int>
        {
            { CauseOfDeath.Hunger, 0 }, { CauseOfDeath.Thirst, 0 }, { CauseOfDeath.Eaten, 0 },
        };

        /// <summary> Rabbits alive, sampled every second (last <see cref="HistoryLength"/> seconds) </summary>
        public readonly List<int> RabbitHistory = new List<int>();
        public const int HistoryLength = 180;

        readonly System.Random random;
        int nextId;
        float historyTimer;
        float foxRespawnTimer;
        float rabbitRespawnTimer;

        public Ecosystem(Rect bounds, int seed = 0, EcosystemSettings settings = null, int rabbits = 24)
        {
            Bounds = bounds;
            Settings = settings ?? new EcosystemSettings();
            random = new System.Random(seed);
            RabbitBrain = CreateRabbitBrain();
            FoxBrain = CreateFoxBrain();

            Ponds.Add(new Pond(bounds.center + new Vector2(-bounds.width * 0.22f, bounds.height * 0.15f), 1.8f));
            Ponds.Add(new Pond(bounds.center + new Vector2(bounds.width * 0.25f, -bounds.height * 0.2f), 1.4f));
            Ponds.Add(new Pond(bounds.center + new Vector2(bounds.width * 0.05f, -bounds.height * 0.3f), 1f));

            const float spacing = 2.4f;
            for (float x = bounds.xMin + spacing * 0.5f; x < bounds.xMax; x += spacing)
                for (float y = bounds.yMin + spacing * 0.5f; y < bounds.yMax; y += spacing)
                {
                    var p = new Vector2(x + Jitter(0.5f), y + Jitter(0.5f));
                    if (InWater(p, 0.6f)) continue;
                    Grass.Add(p);
                    GrassFood.Add(0.5f + (float)random.NextDouble() * 0.5f);
                }

            for (int i = 0; i < rabbits; i++) Spawn(Species.Rabbit, RandomLand(), adult: true);
            for (int i = 0; i < Settings.Foxes; i++) Spawn(Species.Fox, RandomLand(), adult: true);
        }

        // ---------------------------------------------------------------- the brains

        /// <summary> Closeness in [0, 1]: 1 on top of it, 0 at <paramref name="range"/> or farther </summary>
        static float Closeness(float distance, float range) => 1f - Mathf.Clamp01(distance / range);

        Reasoner<Creature, CreatureAction> CreateRabbitBrain()
        {
            var s = Settings;
            float worldSize = Mathf.Max(Bounds.width, Bounds.height);
            return new Reasoner<Creature, CreatureAction>()
                .Add(CreatureAction.Flee, new UtilityAction<Creature>("Flee", 1.3f)
                    .Consider("Danger", c => c.Senses.Other != null ? Closeness(c.Senses.OtherDistance, s.RabbitSight) : 0f, ResponseCurve.Logistic(12f, 0.3f)))
                .Add(CreatureAction.Drink, new UtilityAction<Creature>("Drink")
                    .Consider("Thirst", c => c.Thirst, ResponseCurve.Power(1.5f))
                    .Consider("Water nearby", c => 0.6f + 0.4f * Closeness(c.Senses.WaterDistance, worldSize), ResponseCurve.Linear()))
                .Add(CreatureAction.Eat, new UtilityAction<Creature>("Eat")
                    .Consider("Hunger", c => c.Hunger, ResponseCurve.Power(1.5f))
                    .Consider("Food in sight", c => c.Senses.Food.HasValue ? Closeness(c.Senses.FoodDistance, s.RabbitSight * 1.5f) : 0f, ResponseCurve.Power(0.4f)))
                .Add(CreatureAction.Sleep, new UtilityAction<Creature>("Sleep")
                    .Consider("Tiredness", c => c.Fatigue, ResponseCurve.Logistic(10f, 0.6f))
                    .Consider("Safety", c => c.Senses.Other != null ? Closeness(c.Senses.OtherDistance, s.RabbitSight) : 0f, ResponseCurve.Power(0.5f, inverted: true)))
                .Add(CreatureAction.Reproduce, new UtilityAction<Creature>("Reproduce", 0.8f)
                    .Consider("Well fed", c => 1f - Mathf.Max(c.Hunger, c.Thirst), ResponseCurve.Power(2f))
                    .Consider("Ready", c => CanReproduce(c) ? 1f : 0f, ResponseCurve.Linear()))
                .Add(CreatureAction.Wander, new UtilityAction<Creature>("Wander", 0.15f)
                    .Consider("Always", c => 1f, ResponseCurve.Linear()));
        }

        Reasoner<Creature, CreatureAction> CreateFoxBrain()
        {
            float worldSize = Mathf.Max(Bounds.width, Bounds.height);
            var s = Settings;
            return new Reasoner<Creature, CreatureAction>()
                .Add(CreatureAction.Hunt, new UtilityAction<Creature>("Hunt")
                    .Consider("Hunger", c => c.Hunger, ResponseCurve.Logistic(8f, 0.4f))
                    .Consider("Prey in sight", c => c.Senses.Other != null ? Closeness(c.Senses.OtherDistance, s.FoxSight * 1.2f) : 0f, ResponseCurve.Power(0.4f))
                    .Consider("Energy", c => 1f - c.Fatigue, ResponseCurve.Power(0.5f)))
                .Add(CreatureAction.Drink, new UtilityAction<Creature>("Drink")
                    .Consider("Thirst", c => c.Thirst, ResponseCurve.Power(1.5f))
                    .Consider("Water nearby", c => 0.6f + 0.4f * Closeness(c.Senses.WaterDistance, worldSize), ResponseCurve.Linear()))
                .Add(CreatureAction.Sleep, new UtilityAction<Creature>("Sleep")
                    .Consider("Tiredness", c => c.Fatigue, ResponseCurve.Logistic(10f, 0.55f)))
                .Add(CreatureAction.Wander, new UtilityAction<Creature>("Wander", 0.15f)
                    .Consider("Always", c => 1f, ResponseCurve.Linear()));
        }

        public Reasoner<Creature, CreatureAction> BrainOf(Creature c) => c.Species == Species.Fox ? FoxBrain : RabbitBrain;

        bool CanReproduce(Creature c) =>
            c.ReproduceCooldown <= 0f && c.Age >= Settings.AdultAge && c.Senses.PartnerNear && CountAlive(Species.Rabbit) < Settings.MaxRabbits;

        // ---------------------------------------------------------------- simulation

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            Time += dt;
            RegrowGrass(dt);

            for (int i = 0; i < Creatures.Count; i++)
            {
                var c = Creatures[i];
                if (!c.Alive) continue;
                UpdateNeeds(c, dt);
                if (!c.Alive) continue;

                Sense(c);
                var brain = BrainOf(c);
                if (c.Scores == null || c.Scores.Length != brain.Actions.Count) c.Scores = new float[brain.Actions.Count];
                c.Action = brain.Decide(c, c.Action, c.Scores);
                Act(c, dt);
            }

            Creatures.RemoveAll(c => !c.Alive);
            KeepPopulations(dt);

            historyTimer += dt;
            if (historyTimer >= 1f)
            {
                historyTimer -= 1f;
                RabbitHistory.Add(CountAlive(Species.Rabbit));
                if (RabbitHistory.Count > HistoryLength) RabbitHistory.RemoveAt(0);
            }
        }

        void RegrowGrass(float dt)
        {
            for (int i = 0; i < GrassFood.Count; i++)
                GrassFood[i] = Mathf.Min(1f, GrassFood[i] + Settings.GrassRegrowth * dt);
        }

        void UpdateNeeds(Creature c, float dt)
        {
            var s = Settings;
            bool sprinting = c.Action == CreatureAction.Flee || c.Action == CreatureAction.Hunt;
            float hungerRate = s.HungerRate * (c.Species == Species.Fox ? s.FoxHungerFactor : 1f);

            c.Age += dt;
            c.ReproduceCooldown = Mathf.Max(0f, c.ReproduceCooldown - dt);
            c.Hunger += hungerRate * s.Metabolism * dt;
            c.Thirst += s.ThirstRate * s.Metabolism * dt;
            if (c.Action != CreatureAction.Sleep)
                c.Fatigue = Mathf.Min(1f, c.Fatigue + (sprinting ? s.SprintFatigueRate : s.FatigueRate) * s.Metabolism * dt);

            if (c.Thirst >= 1f) Kill(c, CauseOfDeath.Thirst);
            else if (c.Hunger >= 1f) Kill(c, CauseOfDeath.Hunger);
        }

        void Kill(Creature c, CauseOfDeath cause)
        {
            if (!c.Alive) return;
            c.Death = cause;
            if (c.Species == Species.Rabbit) Deaths[cause]++;
        }

        /// <summary> Fills <see cref="Creature.Senses"/>: closest food, water, enemy and partner </summary>
        public void Sense(Creature c)
        {
            var s = Settings;
            var senses = new Senses();
            float sight = c.Species == Species.Fox ? s.FoxSight : s.RabbitSight;

            // Water: closest point of the closest pond's shore
            float bestWater = float.PositiveInfinity;
            foreach (var pond in Ponds)
            {
                Vector2 toCenter = pond.Center - c.Position;
                float distance = Mathf.Max(0f, toCenter.magnitude - pond.Radius);
                if (distance < bestWater)
                {
                    bestWater = distance;
                    senses.Water = pond.Center - toCenter.normalized * pond.Radius;
                }
            }
            senses.WaterDistance = bestWater;
            senses.OnWater = bestWater <= s.ReachRadius;

            if (c.Species == Species.Rabbit)
            {
                // Grass with enough food on it, within 1.5 times its sight (it remembers where the meadow is)
                float bestFood = s.RabbitSight * 1.5f;
                for (int i = 0; i < Grass.Count; i++)
                {
                    if (GrassFood[i] < 0.25f) continue;
                    float distance = Vector2.Distance(Grass[i], c.Position);
                    if (distance < bestFood)
                    {
                        bestFood = distance;
                        senses.Food = Grass[i];
                    }
                }
                senses.FoodDistance = bestFood;
                senses.OnFood = senses.Food.HasValue && bestFood <= s.ReachRadius;
            }

            Species other = c.Species == Species.Fox ? Species.Rabbit : Species.Fox;
            float bestOther = sight;
            foreach (var o in Creatures)
            {
                if (!o.Alive || o == c) continue;
                float distance = Vector2.Distance(o.Position, c.Position);
                if (o.Species == other && distance < bestOther)
                {
                    bestOther = distance;
                    senses.Other = o;
                }
                if (o.Species == Species.Rabbit && c.Species == Species.Rabbit && distance < 2f && o.Age >= s.AdultAge)
                    senses.PartnerNear = true;
            }
            senses.OtherDistance = bestOther;
            c.Senses = senses;
        }

        void Act(Creature c, float dt)
        {
            var s = Settings;
            float speed = c.Species == Species.Fox ? s.FoxSpeed : s.RabbitSpeed;
            c.Target = null;
            c.Other = null;

            switch (c.Action)
            {
                case CreatureAction.Eat:
                    if (!c.Senses.Food.HasValue) { Wander(c, speed * 0.6f, dt); break; }
                    c.Target = c.Senses.Food;
                    if (c.Senses.OnFood) EatGrass(c, dt);
                    else MoveTowards(c, c.Senses.Food.Value, speed, dt);
                    break;

                case CreatureAction.Drink:
                    c.Target = c.Senses.Water;
                    if (c.Senses.OnWater) c.Thirst = Mathf.Max(0f, c.Thirst - s.DrinkRate * dt);
                    else MoveTowards(c, c.Senses.Water, speed, dt);
                    break;

                case CreatureAction.Sleep:
                    c.Fatigue = Mathf.Max(0f, c.Fatigue - s.SleepRate * dt);
                    break;

                case CreatureAction.Flee:
                    if (c.Senses.Other == null) { Wander(c, speed * 0.6f, dt); break; }
                    c.Other = c.Senses.Other;
                    MoveTowards(c, c.Position + (c.Position - c.Other.Position).normalized * 3f, speed * s.Sprint, dt);
                    break;

                case CreatureAction.Hunt:
                    if (c.Senses.Other == null) { Wander(c, speed * 0.8f, dt); break; }
                    c.Other = c.Senses.Other;
                    c.Target = c.Other.Position;
                    MoveTowards(c, c.Other.Position, speed * s.Sprint * Mathf.Lerp(1f, 0.6f, c.Fatigue), dt);
                    if (Vector2.Distance(c.Position, c.Other.Position) <= s.CatchRadius)
                    {
                        Kill(c.Other, CauseOfDeath.Eaten);
                        c.Hunger = Mathf.Max(0f, c.Hunger - s.MealFromRabbit);
                    }
                    break;

                case CreatureAction.Reproduce:
                    if (CanReproduce(c))
                    {
                        c.ReproduceCooldown = s.ReproduceCooldown;
                        c.Hunger = Mathf.Min(1f, c.Hunger + 0.15f);
                        var baby = Spawn(Species.Rabbit, c.Position + new Vector2(Jitter(0.5f), Jitter(0.5f)), adult: false);
                        baby.ReproduceCooldown = s.ReproduceCooldown;
                        Births++;
                    }
                    break;

                default:
                    Wander(c, speed * 0.5f, dt);
                    break;
            }
        }

        void EatGrass(Creature c, float dt)
        {
            int index = Grass.IndexOf(c.Senses.Food.Value);
            if (index < 0) return;
            float bite = Mathf.Min(GrassFood[index], Settings.GrassBite * dt);
            GrassFood[index] -= bite;
            c.Hunger = Mathf.Max(0f, c.Hunger - Settings.EatRate * dt * (bite > 0f ? 1f : 0f));
        }

        void Wander(Creature c, float speed, float dt)
        {
            // WanderAngle is a turning rate that drifts randomly: smooth curves instead of zigzags
            c.WanderAngle = Mathf.Clamp(c.WanderAngle + Jitter(3f) * dt, -1.2f, 1.2f);
            Vector2 direction = Rotate(c.Heading, c.WanderAngle * dt);

            // Turn back towards the middle near the edges instead of sliding along them
            Rect inner = new Rect(Bounds.xMin + 1.5f, Bounds.yMin + 1.5f, Bounds.width - 3f, Bounds.height - 3f);
            if (!inner.Contains(c.Position))
                direction = (direction + (Bounds.center - c.Position).normalized * 0.5f).normalized;

            Move(c, direction, speed, dt);
        }

        void MoveTowards(Creature c, Vector2 target, float speed, float dt)
        {
            Vector2 toTarget = target - c.Position;
            float distance = toTarget.magnitude;
            if (distance < 1e-4f) return;
            Move(c, toTarget / distance, Mathf.Min(speed, distance / dt), dt);
        }

        /// <summary> Moves inside the meadow, sliding along its edges and around the ponds </summary>
        void Move(Creature c, Vector2 direction, float speed, float dt)
        {
            Vector2 p = c.Position + direction * speed * dt;
            p.x = Mathf.Clamp(p.x, Bounds.xMin + 0.2f, Bounds.xMax - 0.2f);
            p.y = Mathf.Clamp(p.y, Bounds.yMin + 0.2f, Bounds.yMax - 0.2f);
            foreach (var pond in Ponds)
            {
                Vector2 fromCenter = p - pond.Center;
                float min = pond.Radius + 0.1f;
                if (fromCenter.sqrMagnitude < min * min)
                    p = pond.Center + (fromCenter.sqrMagnitude > 1e-6f ? fromCenter.normalized : Vector2.up) * min;
            }
            Vector2 moved = p - c.Position;
            if (moved.sqrMagnitude > 1e-8f) c.Heading = Vector2.Lerp(c.Heading, moved.normalized, 0.25f).normalized;
            if (c.Heading.sqrMagnitude < 1e-6f) c.Heading = Vector2.right;
            c.Position = p;
        }

        /// <summary> New animals arrive when a species dies out, so the demo never stops </summary>
        void KeepPopulations(float dt)
        {
            if (CountAlive(Species.Fox) < Settings.Foxes)
            {
                foxRespawnTimer += dt;
                if (foxRespawnTimer >= 10f)
                {
                    foxRespawnTimer = 0f;
                    Spawn(Species.Fox, RandomEdge(), adult: true);
                }
            }
            else
            {
                foxRespawnTimer = 0f;
                while (CountAlive(Species.Fox) > Settings.Foxes) Creatures.Remove(Creatures.FindLast(c => c.Species == Species.Fox));
            }

            if (CountAlive(Species.Rabbit) == 0)
            {
                rabbitRespawnTimer += dt;
                if (rabbitRespawnTimer >= 5f)
                {
                    rabbitRespawnTimer = 0f;
                    for (int i = 0; i < 6; i++) Spawn(Species.Rabbit, RandomLand(), adult: true);
                }
            }
        }

        public Creature Spawn(Species species, Vector2 position, bool adult)
        {
            var c = new Creature(nextId++, species, position)
            {
                Hunger = 0.1f + (float)random.NextDouble() * 0.3f,
                Thirst = 0.1f + (float)random.NextDouble() * 0.3f,
                Fatigue = (float)random.NextDouble() * 0.3f,
                Age = adult ? Settings.AdultAge + (float)random.NextDouble() * 10f : 0f,
                ReproduceCooldown = adult ? (float)random.NextDouble() * Settings.ReproduceCooldown : 0f,
                Heading = Rotate(Vector2.right, (float)random.NextDouble() * Mathf.PI * 2f),
            };
            Creatures.Add(c);
            return c;
        }

        public int CountAlive(Species species)
        {
            int count = 0;
            foreach (var c in Creatures) if (c.Alive && c.Species == species) count++;
            return count;
        }

        bool InWater(Vector2 p, float margin)
        {
            foreach (var pond in Ponds)
                if ((p - pond.Center).sqrMagnitude < (pond.Radius + margin) * (pond.Radius + margin)) return true;
            return false;
        }

        Vector2 RandomLand()
        {
            for (int tries = 0; tries < 50; tries++)
            {
                var p = new Vector2(Mathf.Lerp(Bounds.xMin + 1f, Bounds.xMax - 1f, (float)random.NextDouble()),
                                    Mathf.Lerp(Bounds.yMin + 1f, Bounds.yMax - 1f, (float)random.NextDouble()));
                if (!InWater(p, 0.5f)) return p;
            }
            return Bounds.min + Vector2.one;
        }

        Vector2 RandomEdge()
        {
            float t = (float)random.NextDouble();
            return random.Next(2) == 0
                ? new Vector2(Mathf.Lerp(Bounds.xMin + 0.5f, Bounds.xMax - 0.5f, t), random.Next(2) == 0 ? Bounds.yMin + 0.5f : Bounds.yMax - 0.5f)
                : new Vector2(random.Next(2) == 0 ? Bounds.xMin + 0.5f : Bounds.xMax - 0.5f, Mathf.Lerp(Bounds.yMin + 0.5f, Bounds.yMax - 0.5f, t));
        }

        float Jitter(float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

        static Vector2 Rotate(Vector2 v, float radians)
        {
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
