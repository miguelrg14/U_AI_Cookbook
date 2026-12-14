// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Squad
{
    public enum Side { Attacker, Defender }

    public enum Role { None, Support, Flanker, Defender }

    public class Soldier
    {
        public const float MaxHealth = 100f, Speed = 3.2f;

        public int Id;
        public Side Side;
        public Role Role;
        public Vector2 Position;
        public float Health = MaxHealth;
        /// <summary> How much fire is coming its way, rising with every shot at it or next to it and falling off with time </summary>
        public float Suppression;
        /// <summary>
        ///     Keeping its head down: it doesn't shoot, and crawls at half speed. It goes down at a suppression of 1 and
        ///     only looks up again once it has fallen to <see cref="Battle.PinRelease"/>
        /// </summary>
        public bool Pinned;
        public float Cooldown;
        /// <summary> Where it is walking to, and the next corner of that path </summary>
        public List<Vector2> Path = new List<Vector2>();
        public int Next;
        /// <summary> Whom its squad wants it to shoot at, if it can </summary>
        public Soldier Target;
        /// <summary>
        ///     Ordered to give suppressing fire at its target: three times as many shots, barely aimed, a little further
        ///     than it could aim. It hits little but keeps the target's head down
        /// </summary>
        public bool Suppressing;
        /// <summary> Whom it shot at last, for the drawing </summary>
        public Soldier LastTarget;
        public string Status = "";

        public bool Alive => Health > 0f;
        public bool Moving => Path.Count > 0 && Next < Path.Count;
        public Vector2 Destination => Path.Count > 0 ? Path[Path.Count - 1] : Position;

        public void Walk(List<Vector2> path)
        {
            Path = path ?? new List<Vector2>();
            Next = Path.Count > 1 ? 1 : Path.Count;
        }

        public void Stop()
        {
            Path = new List<Vector2>();
            Next = 0;
        }
    }

    /// <summary> A shot, kept a moment for the drawing </summary>
    public struct Shot
    {
        public Vector2 From, To;
        public bool Hit;
        public Side By;
        public float Time;
    }

    /// <summary> Gives the attackers their orders each step </summary>
    public interface ISquadMind
    {
        string Name { get; }
        /// <summary> What the squad as a whole is doing, for the panel </summary>
        string Phase { get; }
        void Think(Battle battle, float dt);
    }

    /// <summary>
    ///     A fight between a squad of four attackers and three defenders dug in behind sandbags. Everything happens on
    ///     a fixed step with a seeded random generator, so a battle can be replayed exactly
    /// </summary>
    public class Battle
    {
        public const float Range = 22f, SuppressRange = 28f, Damage = 34f, TimeLimit = 150f;
        public const float SuppressionPerShot = 0.3f, SuppressionNearby = 0.15f, NearbyRadius = 2.5f, SuppressionDecay = 0.35f, PinRelease = 0.4f;

        public readonly Map Map;
        public readonly List<Soldier> Attackers = new List<Soldier>(), Defenders = new List<Soldier>();
        public readonly ISquadMind Mind;
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<(float time, string text)> Log = new List<(float, string)>();
        readonly Random random;

        /// <summary> How well the defenders shoot, as a multiple of the attackers' aim </summary>
        public float DefenderAim = 1f;

        public float Time;
        public int AttackerShots, AttackerHits, DefenderShots, DefenderHits;
        /// <summary> Seconds summed over the defenders while they were alive and pinned / alive at all </summary>
        public float DefenderPinnedTime, DefenderAliveTime;

        public Battle(ISquadMind mind, int seed, Map map = null)
        {
            Map = map ?? Map.Village();
            Mind = mind;
            random = new Random(seed);
            for (int i = 0; i < Map.AttackerStarts.Length; i++)
                Attackers.Add(new Soldier { Id = i, Side = Side.Attacker, Position = Map.AttackerStarts[i] });
            for (int i = 0; i < Map.DefenderPosts.Length; i++)
                Defenders.Add(new Soldier { Id = i, Side = Side.Defender, Role = Role.Defender, Position = Map.DefenderPosts[i] });
        }

        public IEnumerable<Soldier> Alive(List<Soldier> side)
        {
            foreach (Soldier s in side)
                if (s.Alive) yield return s;
        }

        public int Count(List<Soldier> side)
        {
            int n = 0;
            foreach (Soldier s in side)
                if (s.Alive) n++;
            return n;
        }

        public bool Over => Count(Attackers) == 0 || Count(Defenders) == 0 || Time >= TimeLimit;
        public bool Won => Count(Defenders) == 0;
        public string Outcome => Won ? "Position taken" : Count(Attackers) == 0 ? "Squad wiped out" : Over ? "Stalemate" : "Fighting";

        public void Note(string text) => Log.Add((Time, text));

        /// <summary> The chance that a shot from one soldier hits another, 0 if it can't see it or it's out of range </summary>
        public float HitChance(Soldier shooter, Soldier target) => HitChance(shooter.Position, target, shooter.Suppression >= 0.5f);

        public float HitChance(Vector2 from, Soldier target, bool shaken = false)
        {
            float distance = Vector2.Distance(from, target.Position);
            if (distance > Range || !Map.Sees(from, target.Position)) return 0f;
            float p = 0.35f * (1f - 0.6f * distance / Range);
            if (Map.Covered(from, target.Position)) p *= target.Pinned ? 0.05f : 0.2f;
            if (target.Moving) p *= 0.7f;
            if (shaken) p *= 0.5f;
            if (target.Side == Side.Attacker) p *= DefenderAim;
            return MathF.Min(p, 0.95f);
        }

        public bool CanShoot(Vector2 from, Vector2 at) => Vector2.Distance(from, at) <= Range && Map.Sees(from, at);
        public bool CanSuppress(Vector2 from, Vector2 at) => Vector2.Distance(from, at) <= SuppressRange && Map.Sees(from, at);

        public void Step(float dt)
        {
            if (Over) return;
            Mind.Think(this, dt);
            Time += dt;

            foreach (Soldier s in Alive(Attackers)) Move(s, dt);

            var everyone = new List<Soldier>(Attackers);
            everyone.AddRange(Defenders);
            foreach (Soldier s in everyone)
            {
                if (!s.Alive) continue;
                s.Suppression = MathF.Max(0f, s.Suppression - SuppressionDecay * dt);
                if (s.Suppression >= 1f) s.Pinned = true;
                else if (s.Suppression <= PinRelease) s.Pinned = false;
                s.Cooldown -= dt;
            }
            foreach (Soldier s in Alive(Defenders))
            {
                DefenderAliveTime += dt;
                if (s.Pinned) DefenderPinnedTime += dt;
            }

            // Shooting, in a shuffled order so neither side always fires first
            for (int i = everyone.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (everyone[i], everyone[j]) = (everyone[j], everyone[i]);
            }
            foreach (Soldier s in everyone)
                if (s.Alive && !s.Moving && !s.Pinned && s.Cooldown <= 0f) Fire(s);

            Shots.RemoveAll(shot => Time - shot.Time > 0.25f);
            if (Over) Note(Outcome);
        }

        void Move(Soldier s, float dt)
        {
            if (!s.Moving) return;
            float step = Soldier.Speed * (s.Pinned ? 0.5f : 1f) * dt;
            while (step > 0f && s.Next < s.Path.Count)
            {
                Vector2 target = s.Path[s.Next];
                float distance = Vector2.Distance(s.Position, target);
                if (distance > step)
                {
                    s.Position += (target - s.Position) / distance * step;
                    return;
                }
                s.Position = target;
                step -= distance;
                s.Next++;
            }
        }

        void Fire(Soldier s)
        {
            List<Soldier> enemies = s.Side == Side.Attacker ? Defenders : Attackers;
            Soldier target = null;
            bool suppressing = s.Suppressing && s.Target != null && s.Target.Alive && CanSuppress(s.Position, s.Target.Position);
            if (suppressing || s.Target != null && s.Target.Alive && CanShoot(s.Position, s.Target.Position)) target = s.Target;
            else
            {
                // Left to itself: the enemy it is most likely to hit
                float best = 0f;
                foreach (Soldier e in Alive(enemies))
                {
                    float p = HitChance(s, e);
                    if (p > best)
                    {
                        best = p;
                        target = e;
                    }
                }
            }
            if (target == null) return;

            float chance = HitChance(s, target) * (suppressing ? 0.3f : 1f);
            bool hit = random.NextDouble() < chance;
            s.Cooldown = (suppressing ? 0.15f : 0.45f) + (suppressing ? 0.07f : 0.2f) * (float)random.NextDouble();
            s.LastTarget = target;
            if (s.Side == Side.Attacker)
            {
                AttackerShots++;
                if (hit) AttackerHits++;
            }
            else
            {
                DefenderShots++;
                if (hit) DefenderHits++;
            }

            // Every shot makes its target and whoever is next to it keep their heads down, hit or miss
            target.Suppression = MathF.Min(2f, target.Suppression + SuppressionPerShot);
            if (target.Suppression >= 1f) target.Pinned = true;
            foreach (Soldier e in Alive(enemies))
                if (e != target && Vector2.Distance(e.Position, target.Position) < NearbyRadius)
                    e.Suppression = MathF.Min(2f, e.Suppression + SuppressionNearby);

            Vector2 to = target.Position;
            if (!hit)
            {
                // A miss lands somewhere near
                float angle = (float)(random.NextDouble() * Math.PI * 2.0);
                to += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (0.4f + 0.6f * (float)random.NextDouble());
            }
            Shots.Add(new Shot { From = s.Position, To = to, Hit = hit, By = s.Side, Time = Time });
            if (!hit) return;
            target.Health -= Damage;
            if (!target.Alive)
            {
                target.Stop();
                Note(target.Side == Side.Attacker ? $"Attacker {target.Id + 1} down" : $"Defender {target.Id + 1} down");
            }
        }

        /// <summary> Runs a whole battle with no drawing </summary>
        public static Battle Simulate(ISquadMind mind, int seed, float defenderAim = 1f, float dt = 0.05f)
        {
            var battle = new Battle(mind, seed) { DefenderAim = defenderAim };
            while (!battle.Over) battle.Step(dt);
            return battle;
        }
    }
}
