// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Numerics;

namespace AICookbook.Squad
{
    /// <summary>
    ///     The squad fights as one: it moves up in formation out of the defenders' reach, then splits in two. The
    ///     support pair bounds forward from cover to cover, one moving while the other covers it, and once in place
    ///     keeps every defender's head down. Only then does the flanking pair go round, by the safest way there is,
    ///     to a place where the sandbags don't protect the defenders, and shoots them from the side
    /// </summary>
    public class CoordinatedSquad : ISquadMind
    {
        public static readonly Vector2 Staging = new Vector2(6.5f, 11f);
        /// <summary> Support fire is "established" once this share of the defenders is pinned, or after this long </summary>
        public const float PinnedShareToGo = 0.5f, WaitAtMost = 6f;

        enum Stage { Advance, Bound, Suppress, Flank, Crossfire }

        public Formation Formation = Formation.Wedge;
        /// <summary> Each part of the coordination can be switched off, to see what it is worth </summary>
        public bool SuppressingFire = true, Bounding = true;
        public string Name => "Coordinated squad";
        public string Phase { get; private set; } = "";

        Stage stage = Stage.Advance;
        bool started;

        // Moving up: a point walks the path and the soldiers keep their slots around it
        List<Vector2> anchorPath = new List<Vector2>();
        int anchorNext;
        Vector2 anchor, heading = Vector2.UnitX;
        float reassignTimer, repathTimer;
        public readonly List<Vector2> Slots = new List<Vector2>();
        readonly Dictionary<Soldier, int> slotOf = new Dictionary<Soldier, int>();

        // The assault
        public readonly List<Soldier> Support = new List<Soldier>(), Flankers = new List<Soldier>();
        /// <summary> Where each soldier has been sent, for the drawing </summary>
        public readonly Dictionary<Soldier, Vector2> Posts = new Dictionary<Soldier, Vector2>();
        Soldier mover;
        bool flankersGone;
        float establishedAt = -1f;
        List<Spot> spots;
        int spotsFor = -1;
        public float[] Danger { get; private set; }

        public void Think(Battle battle, float dt)
        {
            if (!started) Begin(battle);
            foreach (Soldier s in battle.Alive(battle.Attackers))
            {
                s.Target = null;
                s.Suppressing = false;
            }
            switch (stage)
            {
                case Stage.Advance: Advance(battle, dt); break;
                case Stage.Bound: Bound(battle); break;
                case Stage.Suppress: WaitForFire(battle); break;
                case Stage.Flank:
                case Stage.Crossfire: Flank(battle); break;
            }
            if (stage != Stage.Advance) AimSupport(battle);
            foreach (Soldier s in battle.Alive(battle.Attackers))
                if (s.Pinned) s.Status = "pinned down";
        }

        void Begin(Battle battle)
        {
            started = true;
            Danger = Tactics.Danger(battle);
            anchor = Centre(battle);
            anchorPath = battle.Map.FindPath(anchor, Staging, Danger);
            anchorNext = 1;
            Phase = $"Moving up in a {Formation.ToString().ToLowerInvariant()}, out of the defenders' reach";
            battle.Note("Squad moves up");
        }

        static Vector2 Centre(Battle battle)
        {
            Vector2 sum = Vector2.Zero;
            int n = 0;
            foreach (Soldier s in battle.Alive(battle.Attackers))
            {
                sum += s.Position;
                n++;
            }
            return n == 0 ? Vector2.Zero : sum / n;
        }

        // ---------------------------------------------------------------- moving up in formation

        void Advance(Battle battle, float dt)
        {
            var alive = new List<Soldier>(battle.Alive(battle.Attackers));
            Map map = battle.Map;

            // The point slows down if someone has fallen behind his slot
            float lag = 0f;
            foreach (Soldier s in alive)
                if (slotOf.TryGetValue(s, out int k) && k < Slots.Count) lag = MathF.Max(lag, Vector2.Distance(s.Position, Slots[k]));
            float step = Soldier.Speed * (lag < 2f ? 0.8f : 0.25f) * dt;
            while (step > 0f && anchorNext < anchorPath.Count)
            {
                Vector2 target = anchorPath[anchorNext];
                float distance = Vector2.Distance(anchor, target);
                if (distance > 1e-4f) heading = Vector2.Lerp(heading, (target - anchor) / distance, 0.15f);
                if (distance > step)
                {
                    anchor += (target - anchor) / distance * step;
                    break;
                }
                anchor = target;
                step -= distance;
                anchorNext++;
            }

            Slots.Clear();
            foreach (Vector2 slot in Tactics.Slots(Formation, anchor, heading)) Slots.Add(map.NearestFree(slot));

            reassignTimer -= dt;
            if (reassignTimer <= 0f || slotOf.Count != alive.Count)
            {
                reassignTimer = 0.5f;
                var positions = new List<Vector2>();
                foreach (Soldier s in alive) positions.Add(s.Position);
                int[] assignment = Tactics.AssignSlots(positions, Slots);
                slotOf.Clear();
                for (int i = 0; i < alive.Count; i++) slotOf[alive[i]] = assignment[i];
            }

            repathTimer -= dt;
            bool repath = repathTimer <= 0f;
            if (repath) repathTimer = 0.5f;
            bool together = anchorNext >= anchorPath.Count;
            foreach (Soldier s in alive)
            {
                Vector2 slot = Slots[slotOf[s]];
                Posts[s] = slot;
                s.Status = "in formation";
                if (Vector2.Distance(s.Position, slot) > 0.8f) together = false;
                if (Vector2.Distance(s.Position, slot) < 0.05f) s.Stop();
                else if (map.Walkable(s.Position, slot)) s.Walk(new List<Vector2> { s.Position, slot });
                else if (repath || !s.Moving) s.Walk(map.FindPath(s.Position, slot));
            }
            if (together) PlanAssault(battle);
        }

        // ---------------------------------------------------------------- splitting up

        List<Spot> CurrentSpots(Battle battle)
        {
            int alive = battle.Count(battle.Defenders);
            if (spots == null || spotsFor != alive)
            {
                spots = Tactics.Spots(battle);
                spotsFor = alive;
            }
            return spots;
        }

        void PlanAssault(Battle battle)
        {
            Map map = battle.Map;
            Danger = Tactics.Danger(battle);
            List<Spot> all = CurrentSpots(battle);

            // The flank: the spots that see the most defenders past their cover, not too near nor too far; of those,
            // the one with the safest way there
            int most = 0;
            foreach (Spot spot in all)
                if (spot.Nearest >= 6f && spot.Nearest <= 16f) most = Math.Max(most, spot.Flanks);
            var candidates = all.FindAll(spot => most > 0 && spot.Flanks == most && spot.Nearest >= 6f && spot.Nearest <= 16f);
            candidates.Sort((a, b) => MathF.Abs(a.Nearest - 9f).CompareTo(MathF.Abs(b.Nearest - 9f)));
            if (candidates.Count > 16) candidates.RemoveRange(16, candidates.Count - 16);
            Vector2 flankA = Staging, flankB = Staging;
            float bestCost = float.MaxValue;
            foreach (Spot spot in candidates)
            {
                List<Vector2> path = map.FindPath(Staging, spot.Position, Danger);
                if (path.Count == 0) continue;
                float cost = Tactics.PathCost(path, Danger, map);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    flankA = spot.Position;
                }
            }
            float bestGap = float.MaxValue;
            foreach (Spot spot in all)
            {
                float gap = Vector2.Distance(spot.Position, flankA);
                if (spot.Flanks < Math.Max(1, most - 1) || gap < 1.5f || MathF.Abs(gap - 2f) >= bestGap) continue;
                bestGap = MathF.Abs(gap - 2f);
                flankB = spot.Position;
            }

            // The two nearest the flank go round; the others give covering fire
            var alive = new List<Soldier>(battle.Alive(battle.Attackers));
            alive.Sort((a, b) => Vector2.Distance(a.Position, flankA).CompareTo(Vector2.Distance(b.Position, flankA)));
            Support.Clear();
            Flankers.Clear();
            for (int i = 0; i < alive.Count; i++)
            {
                if (i < 2 && alive.Count > 2)
                {
                    alive[i].Role = Role.Flanker;
                    Flankers.Add(alive[i]);
                    Posts[alive[i]] = i == 0 ? flankA : flankB;
                }
                else
                {
                    alive[i].Role = Role.Support;
                    Support.Add(alive[i]);
                    Posts[alive[i]] = alive[i].Position;
                }
                alive[i].Stop();
            }
            Slots.Clear();
            stage = Stage.Bound;
            battle.Note("Squad splits: support and flankers");
        }

        // ---------------------------------------------------------------- the support pair: bounding overwatch

        /// <summary>
        ///     The next cover forward for one soldier of the support pair: a spot behind a low wall from every
        ///     defender that can see it, from where it can shoot at least one, 3 to 10 m nearer the enemy than now
        /// </summary>
        Vector2? NextBound(Battle battle, Soldier s) => NextBound(battle, s, s.Position);

        Vector2? NextBound(Battle battle, Soldier s, Vector2 from)
        {
            Vector2 centre = Tactics.EnemyCentre(battle);
            float now = Vector2.Distance(from, centre);
            Vector2? best = null;
            float bestDistance = float.MaxValue;
            foreach (Spot spot in CurrentSpots(battle))
            {
                if (!spot.Covered || spot.Sees == 0 || spot.Nearest < 6f) continue;
                float d = Vector2.Distance(spot.Position, centre);
                if (d > now - 3f || d < now - 10f) continue;
                bool crowded = false;
                foreach (Soldier other in Support)
                    if (other != s && other.Alive && (Vector2.Distance(Posts[other], spot.Position) < 1.5f || Vector2.Distance(other.Position, spot.Position) < 1.5f))
                        crowded = true;
                if (crowded) continue;
                float score = d + 0.3f * Vector2.Distance(from, spot.Position);
                if (score < bestDistance)
                {
                    bestDistance = score;
                    best = spot.Position;
                }
            }
            return best;
        }

        void Bound(Battle battle)
        {
            Support.RemoveAll(s => !s.Alive);
            Flankers.RemoveAll(s => !s.Alive);
            if (Support.Count == 0)
            {
                StartFlank(battle);
                return;
            }
            foreach (Soldier f in Flankers) f.Status = "waiting for covering fire";
            if (!Bounding && mover == null)
            {
                // Everyone in the support runs at once to the last cover forward
                foreach (Soldier s in Support)
                {
                    Vector2? last = null;
                    Vector2 at = s.Position;
                    for (Vector2? b = NextBound(battle, s, at); b != null; b = NextBound(battle, s, at)) at = (last = b).Value;
                    if (last != null)
                    {
                        Posts[s] = last.Value;
                        s.Walk(battle.Map.FindPath(s.Position, last.Value, Tactics.Danger(battle)));
                    }
                    s.Status = "running to cover";
                }
                mover = Support[0];
                Phase = "Support running forward all at once";
                return;
            }
            if (!Bounding)
            {
                foreach (Soldier s in Support)
                    if (s.Moving) return;
                stage = Stage.Suppress;
                establishedAt = battle.Time;
                Phase = "Support in place, keeping the defenders' heads down; flankers wait";
                battle.Note("Support fire established");
                return;
            }
            if (mover != null && mover.Alive && mover.Moving)
            {
                foreach (Soldier s in Support) s.Status = s == mover ? "bounding to cover" : "covering the move";
                return;
            }

            // Whoever is not moving and has a cover further forward goes next, the other covers it
            Soldier next = null;
            Vector2 to = default;
            var order = new List<Soldier>(Support);
            if (mover != null) order.Sort((a, b) => (a == mover).CompareTo(b == mover)); // the last mover goes last
            foreach (Soldier s in order)
            {
                Vector2? bound = NextBound(battle, s);
                if (bound == null) continue;
                next = s;
                to = bound.Value;
                break;
            }
            if (next == null)
            {
                stage = Stage.Suppress;
                establishedAt = battle.Time;
                Phase = "Support in place, keeping the defenders' heads down; flankers wait";
                battle.Note("Support fire established");
                return;
            }
            Danger = Tactics.Danger(battle);
            mover = next;
            Posts[next] = to;
            next.Walk(battle.Map.FindPath(next.Position, to, Danger));
            Phase = "Support bounding forward: one moves while the other covers";
        }

        void WaitForFire(Battle battle)
        {
            Support.RemoveAll(s => !s.Alive);
            Flankers.RemoveAll(s => !s.Alive);
            int alive = 0, pinned = 0;
            foreach (Soldier d in battle.Alive(battle.Defenders))
            {
                alive++;
                if (d.Pinned) pinned++;
            }
            foreach (Soldier f in Flankers) f.Status = "waiting for covering fire";
            if (Support.Count == 0 || pinned >= PinnedShareToGo * alive || battle.Time - establishedAt > WaitAtMost) StartFlank(battle);
        }

        // ---------------------------------------------------------------- the flanking pair

        void StartFlank(Battle battle)
        {
            stage = Stage.Flank;
            if (!flankersGone) SendFlankers(battle);
            Phase = "Flankers going round by the safest way, under covering fire";
        }

        void SendFlankers(Battle battle)
        {
            flankersGone = true;
            Danger = Tactics.Danger(battle);
            foreach (Soldier f in Flankers) f.Walk(battle.Map.FindPath(f.Position, Posts[f], Danger));
            battle.Note("Flankers move");
        }

        void Flank(Battle battle)
        {
            Flankers.RemoveAll(s => !s.Alive);
            bool arrived = true;
            foreach (Soldier f in Flankers)
            {
                if (f.Moving)
                {
                    arrived = false;
                    f.Status = "going round";
                    continue;
                }
                // Shoot whoever its position flanks, the easiest of them first
                Soldier target = null;
                float best = 0f;
                foreach (Soldier d in battle.Alive(battle.Defenders))
                {
                    float p = battle.HitChance(f, d) * (battle.Map.Covered(f.Position, d.Position) ? 0.5f : 1f);
                    if (p > best)
                    {
                        best = p;
                        target = d;
                    }
                }
                f.Target = target;
                f.Status = target == null ? "in position" : $"flanking defender {target.Id + 1}";
            }
            if (arrived && stage == Stage.Flank && Flankers.Count > 0)
            {
                stage = Stage.Crossfire;
                Phase = "Crossfire: support pins them down, the flankers shoot past the sandbags";
                battle.Note("Flankers in position");
            }
            if (Flankers.Count == 0) Phase = "Flankers lost: the support fights on alone";
        }

        /// <summary> The support pair spreads its fire to keep every defender it can see pinned: the least pinned first </summary>
        void AimSupport(Battle battle)
        {
            Support.RemoveAll(s => !s.Alive);
            foreach (Soldier s in Support)
            {
                if (s.Moving) continue;
                Soldier target = null;
                float least = float.MaxValue;
                foreach (Soldier d in battle.Alive(battle.Defenders))
                {
                    if (!battle.CanSuppress(s.Position, d.Position)) continue;
                    if (d.Suppression < least)
                    {
                        least = d.Suppression;
                        target = d;
                    }
                }
                s.Target = target;
                s.Suppressing = target != null && SuppressingFire;
                if (stage != Stage.Bound) s.Status = target == null ? "in cover" : $"suppressing defender {target.Id + 1}";
                else if (s != mover) s.Status = target == null ? "waiting in cover" : $"covering, at defender {target.Id + 1}";
            }
        }
    }

    /// <summary>
    ///     The same four soldiers without a plan: each runs to the nearest cover from which it can shoot, by the
    ///     shortest way, and fires at whichever defender it is most likely to hit. Sensible for one soldier, not for a squad
    /// </summary>
    public class SoloSquad : ISquadMind
    {
        public string Name => "Every soldier on its own";
        public string Phase => "Each soldier runs to the nearest cover it can shoot from, and shoots what it can";

        public readonly Dictionary<Soldier, Vector2> Posts = new Dictionary<Soldier, Vector2>();
        readonly Dictionary<Soldier, float> idle = new Dictionary<Soldier, float>();
        List<Spot> spots;
        int spotsFor = -1;

        public void Think(Battle battle, float dt)
        {
            int defenders = battle.Count(battle.Defenders);
            if (spots == null || spotsFor != defenders)
            {
                spots = Tactics.Spots(battle);
                spotsFor = defenders;
            }
            foreach (Soldier s in battle.Alive(battle.Attackers))
            {
                bool canShoot = false;
                foreach (Soldier d in battle.Alive(battle.Defenders)) canShoot |= battle.CanShoot(s.Position, d.Position);
                idle[s] = s.Moving || canShoot ? 0f : (idle.TryGetValue(s, out float t) ? t : 0f) + dt;
                if (!Posts.ContainsKey(s) || idle[s] > 3f)
                {
                    Vector2 post = Choose(s, battle);
                    Posts[s] = post;
                    idle[s] = 0f;
                    s.Walk(battle.Map.FindPath(s.Position, post));
                }
                s.Status = s.Pinned ? "pinned down" : s.Moving ? "running to cover" : canShoot ? "firing from cover" : "looking for a target";
            }
        }

        Vector2 Choose(Soldier s, Battle battle)
        {
            Vector2 best = Tactics.EnemyCentre(battle);
            float bestScore = float.MaxValue;
            foreach (bool needCover in new[] { true, false })
            {
                foreach (Spot spot in spots)
                {
                    if (spot.Sees == 0 || spot.Nearest < 6f || needCover && !spot.Covered) continue;
                    if (Vector2.Distance(spot.Position, s.Position) < 0.5f && idle.TryGetValue(s, out float t) && t > 3f) continue;
                    bool taken = false;
                    foreach (var pair in Posts)
                        if (pair.Key != s && pair.Key.Alive && Vector2.Distance(pair.Value, spot.Position) < 1.5f) taken = true;
                    if (taken) continue;
                    float score = Vector2.Distance(s.Position, spot.Position);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = spot.Position;
                    }
                }
                if (bestScore < float.MaxValue) break;
            }
            return best;
        }
    }
}
