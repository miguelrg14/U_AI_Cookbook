// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Director
{
    public class Enemy
    {
        public float S, Lateral, Speed;
        public float Health = Run.EnemyHealth;
        public bool Alive => Health > 0f;
    }

    public class HealthKit
    {
        public float S, Lateral;
    }

    /// <summary> One sample of the run, for the graph and the statistics </summary>
    public struct Sample
    {
        public float Time, Intensity, Health;
        public int Enemies;
        public string Phase;
    }

    /// <summary> Decides when and where enemies and supplies appear </summary>
    public interface IPacer
    {
        string Name { get; }
        string Phase { get; }
        void Reset();
        void Step(Run run, float dt);
    }

    /// <summary>
    ///     A survivor walks a corridor from end to end, over and over, while enemies appear and rush at it. The survivor
    ///     is a simple bot: it walks on, slows down to fight what it sees, shoots the nearest enemy and picks up the
    ///     health kits on its way. What it goes through is summed up in one number, its intensity: taking damage and
    ///     killing enemies up close raise it, and it falls once nothing has threatened the survivor for a few seconds.
    ///     A pacer, either the AI director or a fixed timer, decides when enemies come.
    /// </summary>
    public class Run
    {
        public const float ViewRange = 14f;
        public const float EnemyHealth = 20f;
        public const float WalkSpeed = 3f, FightSpeed = 0.8f, FightRange = 8f;
        public const float Dps = 26f, EnemyDps = 7f, ReachDistance = 0.9f;
        public const float KitHeal = 50f;
        /// <summary> Only so many enemies fit around the survivor to hit it; the rest crowd behind them </summary>
        public const int MaxAttackers = 4;
        public const float HistorySeconds = 180f, SampleEvery = 0.25f;

        public readonly Level Level;
        public IPacer Pacer;
        public readonly Random Random;

        /// <summary> How well the survivor fights: its damage per second is <see cref="Dps"/> times this </summary>
        public float Skill = 1f;

        // Survivor
        public float S;
        public float Health = 100f;
        public bool Threatened { get; private set; }
        public Enemy Target { get; private set; }

        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<HealthKit> Kits = new List<HealthKit>();

        // Intensity: how much the survivor is going through, from 0 to 1
        public float Intensity;
        public float DamageToIntensity = 1f / 50f, CloseKillIntensity = 0.05f, CloseKillRange = FightRange;
        public float CalmDelay = 3f, IntensityDecay = 0.08f;
        public float CalmTime { get; private set; }

        // Statistics
        public float Time;
        public int Deaths, Kills, Laps, Spawned, KitsPlaced;
        public float DamageTaken, TimeBelowQuarterHealth;
        /// <summary> Rises and falls: the intensity went from below 0.2 to over 0.7 this many times </summary>
        public int Swings;
        /// <summary> Time spent with the intensity high (over 0.7) and low (under 0.2) </summary>
        public float TimeHigh, TimeLow;
        bool high;
        /// <summary> Longest and current stretch with no enemy in sight </summary>
        public float LongestQuiet, Quiet;
        public readonly List<Sample> History = new List<Sample>();
        float sampleTimer;

        public Vector2 SurvivorPosition => Level.At(S);

        public Run(IPacer pacer, int seed = 0, Level level = null)
        {
            Level = level ?? Level.Snake();
            Pacer = pacer;
            Random = new Random(seed);
            Pacer?.Reset();
        }

        public int ActiveEnemies
        {
            get
            {
                int n = 0;
                foreach (Enemy e in Enemies) if (e.Alive) n++;
                return n;
            }
        }

        public bool Sees(Enemy e) => Math.Abs(e.S - S) <= ViewRange;

        /// <summary> Out of the survivor's sight: far enough along the corridor and in a straight line </summary>
        public bool OutOfSight(float s) =>
            Math.Abs(s - S) > ViewRange && Vector2.Distance(Level.At(s), SurvivorPosition) > ViewRange;

        /// <summary>
        ///     Send <paramref name="count"/> enemies from a spot the survivor can't see, ahead of it or behind it. Returns how
        ///     many came: none if there is no hidden spot on that side
        /// </summary>
        public int Spawn(int count, bool ahead)
        {
            float s = float.NaN;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float distance = ViewRange + 3f + (float)Random.NextDouble() * 12f;
                float candidate = ahead ? S + distance : S - distance;
                if (candidate < 0f || candidate > Level.Length || !OutOfSight(candidate)) continue;
                s = candidate;
                break;
            }
            if (float.IsNaN(s)) return 0;
            for (int i = 0; i < count; i++)
            {
                Enemies.Add(new Enemy
                {
                    S = Math.Clamp(s + ((float)Random.NextDouble() - 0.5f) * 4f, 0f, Level.Length),
                    Lateral = ((float)Random.NextDouble() * 2f - 1f) * Level.HalfWidth * 0.8f,
                    Speed = 4.2f + (float)Random.NextDouble() * 0.8f,
                });
            }
            Spawned += count;
            return count;
        }

        /// <summary> Leave a health kit on the way, out of sight ahead </summary>
        public bool PlaceKit()
        {
            float s = S + ViewRange + 6f;
            if (s > Level.Length - 2f) return false;
            Kits.Add(new HealthKit { S = s, Lateral = ((float)Random.NextDouble() * 2f - 1f) * Level.HalfWidth * 0.5f });
            KitsPlaced++;
            return true;
        }

        /// <summary> Hurt the survivor from outside (the demo's button) </summary>
        public void Hurt(float damage)
        {
            Damage(damage);
        }

        void Damage(float damage)
        {
            Health -= damage;
            DamageTaken += damage;
            Intensity = Math.Min(1f, Intensity + damage * DamageToIntensity);
        }

        public void Step(float dt)
        {
            Time += dt;
            Pacer?.Step(this, dt);

            // The survivor looks for the nearest enemy in sight
            Target = null;
            float nearest = float.MaxValue;
            foreach (Enemy e in Enemies)
            {
                if (!e.Alive || !Sees(e)) continue;
                float d = Math.Abs(e.S - S);
                if (d >= nearest) continue;
                nearest = d;
                Target = e;
            }
            Threatened = Target != null;

            // Shoots it
            if (Target != null)
            {
                Target.Health -= Dps * Skill * dt;
                if (!Target.Alive)
                {
                    Kills++;
                    if (nearest <= CloseKillRange) Intensity = Math.Min(1f, Intensity + CloseKillIntensity);
                }
            }

            // Walks on, slowly while it fights
            float speed = Threatened && nearest < FightRange ? FightSpeed : WalkSpeed;
            S = Math.Min(Level.Length, S + speed * dt);
            for (int i = Kits.Count - 1; i >= 0; i--)
            {
                if (Math.Abs(Kits[i].S - S) > 1f) continue;
                Health = Math.Min(100f, Health + KitHeal);
                Kits.RemoveAt(i);
            }

            // Enemies run at it and hit it when they reach it
            float damage = 0f;
            int attackers = 0;
            foreach (Enemy e in Enemies)
            {
                if (!e.Alive) continue;
                float d = S - e.S;
                if (Math.Abs(d) > ReachDistance) e.S += Math.Sign(d) * Math.Min(e.Speed * dt, Math.Abs(d) - ReachDistance * 0.5f);
                else if (attackers < MaxAttackers)
                {
                    attackers++;
                    damage += EnemyDps * dt;
                }
            }
            if (damage > 0f) Damage(damage);
            // The dead, and those left far behind, are gone
            Enemies.RemoveAll(e => !e.Alive || S - e.S > 45f);

            // Intensity falls once nothing has threatened the survivor for a while
            if (Threatened || damage > 0f) CalmTime = 0f;
            else CalmTime += dt;
            if (CalmTime > CalmDelay) Intensity = Math.Max(0f, Intensity - IntensityDecay * dt);

            if (Threatened) Quiet = 0f;
            else Quiet += dt;
            LongestQuiet = Math.Max(LongestQuiet, Quiet);
            if (Health < 25f) TimeBelowQuarterHealth += dt;
            if (Intensity >= 0.7f) TimeHigh += dt;
            if (Intensity <= 0.2f) TimeLow += dt;
            if (!high && Intensity >= 0.7f)
            {
                high = true;
                Swings++;
            }
            else if (high && Intensity <= 0.2f) high = false;

            if (Health <= 0f)
            {
                // Back on its feet where it fell, with the enemies around it gone
                Deaths++;
                Health = 100f;
                Enemies.Clear();
                Intensity = 1f;
            }
            if (S >= Level.Length)
            {
                // The end: start the corridor again
                Laps++;
                S = 0f;
                Enemies.Clear();
                Kits.Clear();
            }

            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = SampleEvery;
                History.Add(new Sample { Time = Time, Intensity = Intensity, Health = Health, Enemies = ActiveEnemies, Phase = Pacer?.Phase ?? "" });
                int max = (int)(HistorySeconds / SampleEvery);
                if (History.Count > max) History.RemoveRange(0, History.Count - max);
            }
        }
    }
}
