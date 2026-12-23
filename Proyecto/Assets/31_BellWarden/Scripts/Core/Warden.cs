// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> What the boss decides with </summary>
    public static class Key
    {
        public const int Phase = 0, PhaseDue = 1, Reeling = 2, Busy = 3, Distance = 4, Behind = 5, Drinking = 6, Ready = 7, Room = 8, HeavyRoom = 9,
            Side = 10, Early = 11, Greed = 12, Tempo = 13;
        public static readonly string[] Names = { "phase", "next phase", "reeling", "swinging", "distance", "at its back", "drinking", "breathed", "gap", "heavy gap",
            "roll side", "early rolls", "greed", "tempo" };
    }

    /// <summary> The mind of the boss: a behaviour tree, the leaves that move its body and what it remembers of the hero </summary>
    public sealed class Warden
    {
        public const float Near = 4.3f;

        readonly Fight fight;
        public readonly Dice Dice;
        public readonly Habits Habits = new Habits();
        /// <summary> The thinking tree and, for comparison, one that picks an attack at random </summary>
        public readonly Tree Full, Plain;
        public Tree Tree => fight.On.Random ? Plain : Full;
        readonly Trace fullTrace, plainTrace;
        /// <summary> The last twenty seconds of the tree in use </summary>
        public Trace Trace => fight.On.Random ? plainTrace : fullTrace;
        /// <summary> Off while the lab runs hundreds of fights </summary>
        public bool Tracing = true;

        int breathe, walkUntil, strafe = 1;
        Move lastMove, begun;
        Hazard hazard;
        V lean;
        float longer;
        bool hadBlocked;
        /// <summary> Why the current aim is not straight at the hero, for the panel </summary>
        public string Trick { get; private set; }

        public Warden(Fight fight, int seed)
        {
            this.fight = fight;
            Dice = new Dice(seed);
            Full = Grow(); Plain = GrowPlain();
            fullTrace = new Trace(Full); plainTrace = new Trace(Plain);
        }

        public void Reset(int seed, bool keepHabits)
        {
            Dice.Reset(seed * 31 + 7);
            if (keepHabits) Habits.NewFight(); else Habits.Forget();
            Full.Reset(); Plain.Reset(); fullTrace.Clear(); plainTrace.Clear();
            breathe = 40; walkUntil = 0; strafe = 1; lastMove = begun = Move.None; hazard = null; Trick = null;
        }

        /// <summary> Makes the tree start over from the root, after a node is forced or forbidden </summary>
        public void Rethink()
        {
            Full.Interrupt(); Plain.Interrupt();
            fight.Cancel();
            breathe = fight.Tick;
        }

        public void Tick()
        {
            var tree = Tree;
            var b = tree.Board;
            var boss = fight.Boss;
            begun = Move.None;
            Habits.Watch(fight);
            if (fight.Perceived.Blocking) hadBlocked = true;
            // These cannot wait for the next look around
            b[Key.Phase] = boss.Phase;
            b[Key.PhaseDue] = boss.Phase < 3 && boss.Hp < Boss.MaxHp * (3 - boss.Phase) / 3f ? 1f : 0f;
            b[Key.Reeling] = boss.Reel > 0 ? 1f : 0f;
            b[Key.Busy] = boss.Move != Move.None || boss.Change > 0 ? 1f : 0f;
            tree.Tick();
            if (Tracing) Trace.Record(begun);
        }

        // ---------------------------------------------------------------- services

        void Look(Tree t)
        {
            var b = t.Board;
            var seen = fight.Perceived;
            V d = seen.Pos - fight.Boss.Pos;
            float dist = d.Length;
            b[Key.Distance] = (float)Math.Round(dist * 4f) / 4f;
            b[Key.Behind] = dist < 3.6f && V.Angle(fight.Boss.Face, d) > 105f ? 1f : 0f;
            b[Key.Drinking] = seen.State == HeroState.Heal ? 1f : 0f;
            b[Key.Ready] = fight.Tick >= breathe ? 1f : 0f;
            bool budget = fight.On.Budget;
            // Nothing new while something announced has not landed, and more room still before a heavy one
            b[Key.Room] = !budget || !fight.Pending && fight.Tick - fight.LastBlow >= 14 ? 1f : 0f;
            b[Key.HeavyRoom] = !budget || !fight.Pending && fight.Tick - fight.LastBlow >= 24 && fight.Tick - fight.LastHeavy >= 100 ? 1f : 0f;
        }

        void Recall(Tree t)
        {
            var b = t.Board;
            b[Key.Side] = (float)Math.Round(Habits.Side, 2);
            b[Key.Early] = (float)Math.Round(Habits.Early, 2);
            b[Key.Greed] = (float)Math.Round(Habits.Greed, 2);
            if (fight.On.Director)
            {
                // A nudge inside the fight: ahead of the plan, it presses; behind, it lingers
                float lead = fight.Perceived.Hp / Hero.MaxHp - fight.Boss.Hp / Boss.MaxHp;
                Pace = Math.Max(0f, Math.Min(1f, fight.Tempo + 0.25f * lead));
            }
            else Pace = fight.Tempo;
            b[Key.Tempo] = (float)Math.Round(Pace, 2);
        }

        /// <summary> The tempo in use </summary>
        public float Pace { get; private set; } = 0.5f;

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // ---------------------------------------------------------------- the trees

        static Guard When(string label, Aborts mode, Func<Blackboard, bool> condition, Node child, params int[] keys) => new Guard(label, mode, condition, keys, child);
        static Cooldown Every(float seconds, Node child) => new Cooldown((int)(seconds * Fight.Second), child);

        Node Attack(Move m)
        {
            var leaf = new Leaf(MoveDef.Of(m).Name, t => Swing(m), t => Begin(m), (t, aborted) => { if (aborted) fight.Cancel(); });
            return MoveDef.Of(m).Heavy
                ? When("room for a heavy one", Aborts.None, b => b[Key.HeavyRoom] > 0f, leaf, Key.HeavyRoom)
                : (Node)When("a gap to answer", Aborts.None, b => b[Key.Room] > 0f, leaf, Key.Room);
        }

        Node Interrupts(Node rest)
        {
            var reel = new Leaf("Reel", t => fight.Boss.Reel > 0 ? Status.Running : Status.Success, t => fight.Cancel());
            var change = new Leaf("Ring the helm", t => fight.Boss.Change > 0 ? Status.Running : Status.Success, t => NextPhase());
            var all = new Selector("Warden",
                When("next phase", Aborts.Lower, b => b[Key.PhaseDue] > 0f, change, Key.PhaseDue),
                When("staggered", Aborts.Lower, b => b[Key.Reeling] > 0f, reel, Key.Reeling),
                rest);
            return all.With(new Service("look", 4, Look), new Service("recall", 30, Recall));
        }

        Tree GrowPlain()
        {
            var any = new Selector("Any attack",
                Attack(Move.Jab), Attack(Move.Sweep), Attack(Move.Backhand), Attack(Move.Toll), Attack(Move.Leap),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Attack(Move.Ring), Key.Phase),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Attack(Move.Chain), Key.Phase),
                When("phase 3", Aborts.None, b => b[Key.Phase] >= 3f, Attack(Move.Whirl), Key.Phase),
                When("phase 3", Aborts.None, b => b[Key.Phase] >= 3f, Attack(Move.Bells), Key.Phase));
            any.Weight = i => 1f;
            var wait = new Leaf("Wait", t => t.Time >= walkUntil ? Status.Success : Status.Running, t => walkUntil = t.Time + 20);
            var rest = new Selector("Turn", When("breathed", Aborts.Lower, b => b[Key.Ready] > 0f, any, Key.Ready), wait);
            return new Tree(Interrupts(rest), new Blackboard(Key.Names), Dice);
        }

        Tree Grow()
        {
            // Punish a drink: only when the body is free, never by cutting its own swing
            var drink = new Selector("Punish",
                When("far off", Aborts.None, b => b[Key.Distance] >= Near, new Selector("Afar", Attack(Move.Chain), Attack(Move.Leap)), Key.Distance),
                Attack(Move.Jab));

            var close = new Selector("Close",
                Attack(Move.Jab), Attack(Move.Sweep), Attack(Move.Toll), Every(5f, Attack(Move.Backhand)), Every(9f, Attack(Move.Leap)),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Every(10f, Attack(Move.Ring)), Key.Phase),
                When("phase 3", Aborts.None, b => b[Key.Phase] >= 3f, Every(11f, Attack(Move.Whirl)), Key.Phase),
                Every(8f, new Sequence("Combo", Attack(Move.Jab), Attack(Move.Sweep))),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Every(9f, new Repeat(2, Attack(Move.Jab))), Key.Phase));
            var closeMoves = new[] { Move.Jab, Move.Sweep, Move.Toll, Move.Backhand, Move.Leap, Move.Ring, Move.Whirl, Move.Sweep, Move.Jab };
            close.Weight = i => i < 7 ? Want(closeMoves[i]) : Want(closeMoves[i]) * 0.35f;

            var far = new Selector("Reach",
                Every(4f, Attack(Move.Leap)),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Every(5f, Attack(Move.Chain)), Key.Phase),
                When("phase 2", Aborts.None, b => b[Key.Phase] >= 2f, Every(7f, Attack(Move.Ring)), Key.Phase));
            var farMoves = new[] { Move.Leap, Move.Chain, Move.Ring };
            far.Weight = i => Want(farMoves[i]);

            var attack = new Selector("Attack",
                When("phase 3", Aborts.None, b => b[Key.Phase] >= 3f, Every(13f, Attack(Move.Bells)), Key.Phase),
                When("at its back", Aborts.None, b => b[Key.Behind] > 0f, Every(3f, Attack(Move.Backhand)), Key.Behind),
                When("near", Aborts.None, b => b[Key.Distance] < Near, close, Key.Distance),
                When("far", Aborts.None, b => b[Key.Distance] >= Near * 0.8f, far, Key.Distance));

            var face = new Leaf("Face the hero", t => { Turn(fight.Perceived.Pos, 3.5f); return Status.Running; });
            var feet = new Selector("Footwork",
                When("out of reach", Aborts.Self | Aborts.Lower, b => b[Key.Distance] > 3.4f,
                    new Leaf("Close in", t => Walk(t, false), t => walkUntil = t.Time + 30), Key.Distance),
                new Leaf("Circle", t => Walk(t, true), t => { walkUntil = t.Time + 30; if (Dice.Chance(0.3f)) strafe = -strafe; }));

            var rest = new Selector("Turn",
                Every(6f, When("drinking", Aborts.Lower, b => b[Key.Drinking] > 0f && b[Key.Busy] == 0f, drink, Key.Drinking, Key.Busy)),
                When("breathed", Aborts.Lower, b => b[Key.Ready] > 0f, attack, Key.Ready),
                new Parallel("Stalk", true, face, feet));
            return new Tree(Interrupts(rest), new Blackboard(Key.Names), Dice);
        }

        /// <summary> How much it wants an attack now: less the one just used, more what answers the hero's habits </summary>
        float Want(Move m)
        {
            float w = m == Move.Toll ? 0.8f : m == Move.Backhand ? 0.45f : m == Move.Ring ? 0.8f : m == Move.Whirl ? 2.6f : m == Move.Chain ? 1.8f : 1f;
            if (m == Move.Leap && (fight.Perceived.Pos - fight.Boss.Pos).Length < Near) w = 0.5f;
            if (m == lastMove) w *= 0.25f;
            if (!fight.On.Learns) return w;
            if (Habits.Turtle > 0.3f && MoveDef.Of(m).Heavy) w *= 1.8f;
            float drink = Habits.HealDistance;
            // They are about where they like to drink, and hurt: be ready to reach them there
            if (drink > 0f && fight.Perceived.Flasks > 0 && fight.Perceived.Hp < 55f && Math.Abs(fight.Boss.Pos.X - fight.Perceived.Pos.X) + Math.Abs(fight.Boss.Pos.Y - fight.Perceived.Pos.Y) > drink - 1f
                && (m == Move.Chain || m == Move.Leap)) w *= 1.7f;
            if (Habits.Early > 0.7f && m == Move.Toll) w *= 1.3f;
            return w;
        }

        // ---------------------------------------------------------------- leaves

        void NextPhase()
        {
            fight.Cancel();
            foreach (var h in fight.Hazards) h.Live = false;
            fight.Boss.Phase++;
            fight.Boss.Change = 130;
            fight.Boss.Posture = 0f;
            V away = (fight.Hero.Pos - fight.Boss.Pos).Unit;
            if ((fight.Hero.Pos - fight.Boss.Pos).Length < 5f) fight.Hero.Pos = fight.Boss.Pos + away * 5f;
            breathe = fight.Tick + 160;
            fight.Say(Happening.Phase, fight.Boss.Pos, fight.Boss.Phase, Move.None);
        }

        void Turn(V at, float degrees)
        {
            ref var boss = ref fight.Boss;
            V want = (at - boss.Pos).Unit;
            float a = (float)Math.Atan2(V.Cross(boss.Face, want), V.Dot(boss.Face, want)), most = degrees * (float)Math.PI / 180f;
            boss.Face = boss.Face.Turned(Math.Max(-most, Math.Min(most, a)));
        }

        Status Walk(Tree t, bool around)
        {
            ref var boss = ref fight.Boss;
            V d = fight.Perceived.Pos - boss.Pos;
            float speed = Boss.Walk * (0.8f + 0.25f * boss.Phase) * Lerp(0.75f, 1.2f, Pace);
            V step = around ? d.Unit.Turned(1.35f * strafe) * 0.55f : d.Unit;
            if (d.Length > 2.4f || around) boss.Pos += step * speed;
            return t.Time >= walkUntil ? Status.Success : Status.Running;
        }

        void Begin(Move m)
        {
            ref var boss = ref fight.Boss;
            var def = MoveDef.Of(m);
            bool learns = fight.On.Learns && !fight.On.Random;
            int wind = (int)(def.Wind * Lerp(1.18f, 0.86f, Pace));
            boss.Delayed = false;
            Trick = null;
            lean = default; longer = 0f;
            if (learns && Habits.Early > 0.7f && (m == Move.Toll || m == Move.Jab || m == Move.Leap || m == Move.Chain) && Dice.Chance(0.65f))
            {
                wind += 20;
                boss.Delayed = true; Trick = "holds the blow: you roll early";
            }
            if (learns && Math.Abs(Habits.Side) > 0.45f && Dice.Chance(0.75f))
            {
                V toBoss = (boss.Pos - fight.Perceived.Pos).Unit;
                // Their left, seen from them
                lean = toBoss.Turned((float)Math.PI / 2f) * (Habits.Side > 0f ? 1.45f : -1.45f);
                Trick = Habits.Side > 0f ? "aims to your left: you roll there" : "aims to your right: you roll there";
            }
            else if (learns && Habits.Away > 0.55f && Dice.Chance(0.7f))
            {
                longer = 1.6f; Trick = "reaches further: you roll away";
            }
            if (!fight.On.Telegraphs) wind = 9;
            int recover = (int)(def.Recover * Lerp(1.4f, 0.55f, Pace));
            if (learns && Habits.Greed > 0.45f && Dice.Chance(0.6f)) recover = (int)(recover * 0.65f);
            boss.Move = m; boss.T = 0; boss.Wind = wind; boss.Length = wind + def.Active + (fight.On.Budget ? recover : 0);
            boss.LeapFrom = boss.LeapTo = boss.Pos;
            lastMove = begun = m;
            fight.Record.Used[(int)m]++;
            hazard = null;
            if (m == Move.Bells) Drop(wind);
            else
            {
                hazard = fight.Announce(m, boss.Pos, boss.Face, wind);
                if (hazard != null) { hazard.Range += longer; if (lean.Length > 0f && hazard.Shape == Shape.Line) hazard.Half += 0.45f; Aim(); }
            }
            hadBlocked = fight.Perceived.Blocking;
        }

        /// <summary> Four bells: on the hero and where the hero tends to go, one after another </summary>
        void Drop(int wind)
        {
            V at = fight.Perceived.Pos, back = (at - fight.Boss.Pos).Unit, side = back.Turned((float)Math.PI / 2f);
            V habit = fight.On.Learns && lean.Length > 0f ? lean * 2.2f : side * (Dice.Chance(0.5f) ? 3.2f : -3.2f);
            for (int i = 0; i < 4; i++)
            {
                V p = i == 0 ? at : i == 1 ? at + habit : i == 2 ? at + back * 3.4f : at + new V(Dice.Range(-4f, 4f), Dice.Range(-4f, 4f));
                if (p.Length > Fight.Arena) p = p.Unit * Fight.Arena;
                var h = fight.Announce(Move.Bells, p, new V(0f, 1f), wind + i * 30);
                if (h != null) h.Aimed = true;
            }
        }

        /// <summary> Follows the hero with the body and the marked ground, until the aim locks </summary>
        void Aim()
        {
            ref var boss = ref fight.Boss;
            var m = boss.Move;
            V at = fight.Perceived.Pos + lean;
            if (m == Move.Backhand || m == Move.Whirl || m == Move.Ring) { hazard.From = boss.Pos; Turn(at, 3f); hazard.Along = boss.Face; return; }
            if (m == Move.Leap)
            {
                V to = at + (at - boss.Pos).Unit * longer;
                if (to.Length > Fight.Arena - 1f) to = to.Unit * (Fight.Arena - 1f);
                boss.LeapTo = to; hazard.From = to; Turn(to, 6f);
                return;
            }
            Turn(at, boss.T < 2 ? 200f : 4.5f);
            hazard.From = boss.Pos; hazard.Along = boss.Face;
        }

        Status Swing(Move m)
        {
            ref var boss = ref fight.Boss;
            if (boss.Move == m)
            {
                if (hazard != null && hazard.Live && hazard.Move == m)
                {
                    if (fight.Tick < hazard.LockAt) Aim();
                    else hazard.Aimed = true;
                    if (m == Move.Whirl && boss.T > boss.Wind && boss.T < boss.Wind + MoveDef.Of(m).Active)
                    {
                        boss.Pos += (fight.Perceived.Pos - boss.Pos).Unit * Hazard.WhirlSpeed;
                        hazard.From = boss.Pos;
                    }
                }
                if (boss.T < boss.Length - 1) return Status.Running;
                boss.Move = Move.None;
            }
            Habits.Closed(hadBlocked);
            hazard = null;
            // Time to breathe, shorter the faster the tempo
            breathe = fight.Tick + (fight.On.Budget ? (int)(Lerp(105f, 0f, Pace) * Dice.Range(0.7f, 1.3f) * (boss.Phase == 3 ? 0.7f : 1f)) : 0);
            Tree.Board[Key.Ready] = 0f;
            return Status.Success;
        }
    }
}
