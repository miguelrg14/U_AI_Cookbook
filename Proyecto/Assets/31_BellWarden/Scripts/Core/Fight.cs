// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> What the hero's hands ask for this tick. Block is held; the others are presses </summary>
    public struct Orders
    {
        public V Move;
        public bool Roll, Light, Heavy, Block, Heal;
    }

    public enum HeroState { Free, Roll, Light, Heavy, Heal, Hurt, Dead }

    public struct Hero
    {
        public V Pos, Face, RollDir;
        public HeroState State;
        /// <summary> Ticks since the state began, and how many it lasts </summary>
        public int T, Length;
        public float Hp, Stamina;
        public int Flasks, BlockedSince, LastRaise;
        public bool Blocking;

        public const float MaxHp = 100f, Speed = 4.6f / 60f, RollSpeed = 8f / 60f;
        public const int RollTicks = 30, SafeFrom = 3, SafeTo = 23, LightHit = 11, LightTicks = 30, HeavyHit = 30, HeavyTicks = 60,
            HealAt = 48, HealTicks = 60, HurtTicks = 30, ParryWindow = 12;
        public bool Safe => State == HeroState.Roll && T >= SafeFrom && T <= SafeTo;
        public bool Attacking => State == HeroState.Light || State == HeroState.Heavy;
    }

    public struct Boss
    {
        public V Pos, Face;
        public float Hp, Posture;
        public int Phase;
        public Move Move;
        /// <summary> Ticks since the attack began; the blow lands at Wind and it is over at Length </summary>
        public int T, Wind, Length;
        /// <summary> Ticks still reeling, and still ringing its helm between phases </summary>
        public int Reel, Change;
        public bool Delayed;
        public V LeapFrom, LeapTo;

        public const float MaxHp = 520f, Radius = 0.95f, Walk = 2.5f / 60f;
    }

    /// <summary> What the boss knows of the hero: a picture taken a little while ago </summary>
    public struct Seen
    {
        public V Pos, Face, RollDir;
        public HeroState State;
        public int T;
        public float Hp;
        public int Flasks;
        public bool Blocking;
    }

    /// <summary> Each thing that makes the boss fair or good can be switched off, to measure what it is worth </summary>
    public struct Switches
    {
        public bool Telegraphs, Budget, Learns, Delay, Director, Random;
        public static Switches All => new Switches { Telegraphs = true, Budget = true, Learns = true, Delay = true, Director = false };
    }

    public enum Happening { Hit, Parry, Block, Dodged, Struck, Land, Slam, Phase, Stagger, Over }

    public struct Occurrence
    {
        public Happening Kind;
        public int Tick;
        public V At;
        public float Amount;
        public Move Move;
    }

    /// <summary> What one fight left behind </summary>
    public sealed class Record
    {
        public readonly int[] Used = new int[MoveDef.Count], Hits = new int[MoveDef.Count];
        public readonly float[] Damage = new float[MoveDef.Count];
        public int Landed, Unfair, Ticks, Parries, Dodges, Blocks;
        public float Taken, Dealt;
        public void Clear()
        {
            Array.Clear(Used, 0, Used.Length); Array.Clear(Hits, 0, Hits.Length); Array.Clear(Damage, 0, Damage.Length);
            Landed = Unfair = Ticks = Parries = Dodges = Blocks = 0; Taken = Dealt = 0f;
        }
    }

    /// <summary>
    ///     The duel itself, without scene objects: a hero, a boss and the ground that hurts, a tick at a time.
    ///     The boss is moved by <see cref="Warden"/>, which only ever reads old pictures of the hero.
    /// </summary>
    public sealed class Fight
    {
        public const float Arena = 11.5f;
        public const int Second = 60, ReactionTicks = 13, Longest = 240 * Second;

        public Hero Hero;
        public Boss Boss;
        public readonly Hazard[] Hazards = new Hazard[16];
        public readonly Warden Brain;
        public readonly Record Record = new Record();
        public Switches On = Switches.All;
        /// <summary> From 0, slow and patient, to 1, pressing: how long it breathes and lingers. Never the damage </summary>
        public float Tempo = 0.5f;
        public int Tick { get; private set; }
        /// <summary> 1 the hero won, -1 the boss, 0 not over </summary>
        public int Winner { get; private set; }

        /// <summary> Things that happened, for sparks and sounds: a ring, newest at (Happened - 1) % Length </summary>
        public readonly Occurrence[] Events = new Occurrence[64];
        public int Happened { get; private set; }

        readonly Seen[] pictures = new Seen[64];
        int nextId, lastAnswered = -1000, lastAnsweredId = -1;
        bool lightQueued, heavyQueued;

        /// <summary> Impact of the latest blow of any kind and of the latest heavy one </summary>
        public int LastBlow { get; private set; }
        public int LastHeavy { get; private set; }

        public Fight(int seed = 1)
        {
            for (int i = 0; i < Hazards.Length; i++) Hazards[i] = new Hazard();
            Brain = new Warden(this, seed);
            Reset(seed);
        }

        public void Reset(int seed, bool keepHabits = true)
        {
            Hero = new Hero { Pos = new V(0f, -5f), Face = new V(0f, 1f), Hp = Hero.MaxHp, Stamina = 100f, Flasks = 2, BlockedSince = -1000, LastRaise = -1000 };
            Boss = new Boss { Pos = new V(0f, 2.5f), Face = new V(0f, -1f), Hp = Boss.MaxHp, Phase = 1 };
            foreach (var h in Hazards) h.Live = false;
            Record.Clear();
            Tick = 0; Winner = 0; Happened = 0; nextId = 0; lastAnswered = -1000; lastAnsweredId = -1;
            LastBlow = LastHeavy = -1000;
            lightQueued = heavyQueued = false;
            var seen = Now();
            for (int i = 0; i < pictures.Length; i++) pictures[i] = seen;
            Brain.Reset(seed, keepHabits);
        }

        Seen Now() => new Seen { Pos = Hero.Pos, Face = Hero.Face, RollDir = Hero.RollDir, State = Hero.State, T = Hero.T, Hp = Hero.Hp, Flasks = Hero.Flasks, Blocking = Hero.Blocking };

        /// <summary> The only way the boss looks at the hero </summary>
        public Seen Perceived => pictures[(Tick - (On.Delay ? ReactionTicks : 0)) & 63];

        public void Step(in Orders orders)
        {
            if (Winner != 0) return;
            MoveHero(orders);
            Keep();
            pictures[Tick & 63] = Now();
            Brain.Tick();
            MoveBoss();
            Strike();
            Tick++;
            Record.Ticks = Tick;
            if (Hero.Hp <= 0f) End(-1);
            else if (Boss.Hp <= 0f) End(1);
            else if (Tick >= Longest) End(-1);
        }

        void End(int winner)
        {
            Winner = winner;
            if (winner < 0 && Hero.Hp <= 0f) { Hero.State = HeroState.Dead; Hero.T = 0; }
            Say(Happening.Over, Hero.Pos, winner, Move.None);
        }

        public void Say(Happening kind, V at, float amount, Move move)
            => Events[Happened++ % Events.Length] = new Occurrence { Kind = kind, Tick = Tick, At = at, Amount = amount, Move = move };

        // ---------------------------------------------------------------- the hero

        void Begin(HeroState state, int length)
        {
            Hero.State = state; Hero.T = 0; Hero.Length = length; Hero.Blocking = false;
        }

        void MoveHero(in Orders o)
        {
            if (Hero.State == HeroState.Dead) return;
            Hero.T++;
            V toBoss = (Boss.Pos - Hero.Pos).Unit;
            if (Hero.State != HeroState.Free && Hero.T >= Hero.Length) Begin(HeroState.Free, 0);
            // A blow asked for just before the last one ends is remembered
            if (Hero.Attacking && Hero.T > Hero.Length - 12) { lightQueued |= o.Light; heavyQueued |= o.Heavy; }

            // A roll can cut a blow that has already landed
            bool free = Hero.State == HeroState.Free;
            bool recovering = (Hero.State == HeroState.Light && Hero.T > Hero.LightHit + 5) || (Hero.State == HeroState.Heavy && Hero.T > Hero.HeavyHit + 12);
            if (o.Roll && (free || recovering) && Hero.Stamina >= 1f)
            {
                Hero.RollDir = o.Move.Length > 0.1f ? o.Move.Unit : toBoss * -1f;
                Hero.Stamina = Math.Max(0f, Hero.Stamina - 24f);
                Begin(HeroState.Roll, Hero.RollTicks);
                lightQueued = heavyQueued = false;
                free = false;
            }
            else if (free && o.Heal && Hero.Flasks > 0 && Hero.Hp < Hero.MaxHp) { Begin(HeroState.Heal, Hero.HealTicks); free = false; }
            else if (free && (o.Heavy || heavyQueued) && Hero.Stamina >= 1f)
            {
                Hero.Stamina = Math.Max(0f, Hero.Stamina - 26f); Begin(HeroState.Heavy, Hero.HeavyTicks); free = false; heavyQueued = lightQueued = false;
            }
            else if (free && (o.Light || lightQueued) && Hero.Stamina >= 1f)
            {
                Hero.Stamina = Math.Max(0f, Hero.Stamina - 12f); Begin(HeroState.Light, Hero.LightTicks); free = false; heavyQueued = lightQueued = false;
            }

            bool block = o.Block && free;
            if (block && !Hero.Blocking)
            {
                // Raising it again and again gives no parry
                Hero.BlockedSince = Tick - Hero.LastRaise > 20 ? Tick : -1000;
                Hero.LastRaise = Tick;
            }
            Hero.Blocking = block;

            V step = default;
            if (Hero.State == HeroState.Free)
            {
                if (o.Move.Length > 0.1f) step = o.Move.Unit * (Hero.Speed * (block ? 0.45f : 1f));
                Hero.Face = toBoss;
            }
            else if (Hero.State == HeroState.Roll) { step = Hero.RollDir * (Hero.RollSpeed * (Hero.T < 22 ? 1f : 0.35f)); Hero.Face = Hero.RollDir; }
            else if (Hero.State == HeroState.Heal) { if (o.Move.Length > 0.1f) step = o.Move.Unit * (Hero.Speed * 0.3f); }
            else if (Hero.Attacking)
            {
                if (Hero.T < 8) { Hero.Face = toBoss; if ((Boss.Pos - Hero.Pos).Length > Boss.Radius + 1f) step = toBoss * (2.6f / 60f); }
                if (Hero.T == (Hero.State == HeroState.Light ? Hero.LightHit : Hero.HeavyHit)) Blow();
            }
            Hero.Pos += step;
            if (!Hero.Blocking && Hero.State != HeroState.Roll) Hero.Stamina = Math.Min(100f, Hero.Stamina + (Hero.State == HeroState.Free ? 0.6f : 0.2f));
            if (Hero.State == HeroState.Heal && Hero.T == Hero.HealAt) { Hero.Flasks--; Hero.Hp = Math.Min(Hero.MaxHp, Hero.Hp + 42f); }
        }

        /// <summary> Keeps both inside the court and apart </summary>
        void Keep()
        {
            V d = Hero.Pos - Boss.Pos;
            float near = Boss.Radius + 0.35f;
            bool airborne = Boss.Move == Move.Leap && Boss.T > 14 && Boss.T < Boss.Wind;
            if (d.Length < near && !airborne && Hero.State != HeroState.Roll) Hero.Pos = Boss.Pos + d.Unit * near;
            if (Hero.Pos.Length > Arena) Hero.Pos = Hero.Pos.Unit * Arena;
            if (Boss.Pos.Length > Arena - 1f) Boss.Pos = Boss.Pos.Unit * (Arena - 1f);
        }

        void Blow()
        {
            bool heavy = Hero.State == HeroState.Heavy;
            V d = Boss.Pos - Hero.Pos;
            if (d.Length > Boss.Radius + (heavy ? 1.9f : 1.6f) || V.Angle(Hero.Face, d) > 75f || Boss.Change > 0) return;
            if (Boss.Move == Move.Leap && Boss.T > 14 && Boss.T < Boss.Wind) return;
            float damage = (heavy ? 22f : 8f) * (Boss.Reel > 0 ? 1.5f : 1f);
            Boss.Hp -= damage;
            Record.Dealt += damage;
            Posture(heavy ? 18f : 6f);
            Say(Happening.Struck, Boss.Pos - d.Unit * Boss.Radius, damage, Move.None);
        }

        void Posture(float amount)
        {
            if (Boss.Reel > 0) return;
            Boss.Posture += amount;
            if (Boss.Posture < 100f) return;
            Boss.Posture = 0f;
            Boss.Reel = 150;
            Say(Happening.Stagger, Boss.Pos, 0f, Move.None);
        }

        // ---------------------------------------------------------------- the boss

        public Hazard Announce(Move move, V from, V along, int wind)
        {
            var def = MoveDef.Of(move);
            Hazard free = null;
            foreach (var h in Hazards) if (!h.Live) { free = h; break; }
            if (free == null) return null;
            free.Live = true; free.Spent = false; free.Aimed = false; free.Id = nextId++; free.Move = move; free.Shape = def.Shape; free.Heavy = def.Heavy;
            free.Born = Tick; free.At = Tick + wind; free.LockAt = free.At - MoveDef.Lock; free.End = free.At + def.Active;
            free.From = from; free.Along = along; free.Range = def.Range; free.Half = def.Half; free.Damage = def.Damage;
            if (def.Shape == Shape.Wave) free.End = free.At + (int)(def.Range / Hazard.WaveSpeed);
            return free;
        }

        /// <summary> Whether anything already announced has not landed yet </summary>
        public bool Pending
        {
            get
            {
                for (int i = 0; i < Hazards.Length; i++) if (Hazards[i].Live && Tick < Hazards[i].At + (Hazards[i].Shape == Shape.Wave ? 40 : 0)) return true;
                return false;
            }
        }

        public void Cancel()
        {
            // What has not started yet is called off with the attack
            if (Boss.Move == Move.None) return;
            foreach (var h in Hazards) if (h.Live && h.Move == Boss.Move && (h.At > Tick || h.Move == Move.Whirl) && h.Move != Move.Bells) h.Live = false;
            Boss.Move = Move.None;
        }

        void MoveBoss()
        {
            Boss.Posture = Math.Max(0f, Boss.Posture - 4f / 60f);
            if (Boss.Change > 0) Boss.Change--;
            if (Boss.Reel > 0) { Boss.Reel--; return; }
            if (Boss.Move == Move.None) return;
            Boss.T++;
            var def = MoveDef.Of(Boss.Move);
            if (Boss.Move == Move.Leap && Boss.T > 14 && Boss.T <= Boss.Wind)
                Boss.Pos = V.Lerp(Boss.LeapFrom, Boss.LeapTo, (Boss.T - 14f) / (Boss.Wind - 14f));
            if (Boss.T == Boss.Wind)
            {
                LastBlow = Tick; if (def.Heavy) LastHeavy = Tick;
                if (Boss.Move == Move.Toll || Boss.Move == Move.Leap || Boss.Move == Move.Ring) Say(Happening.Slam, Boss.Move == Move.Toll ? Boss.Pos + Boss.Face * 3.6f : Boss.Pos, 1f, Boss.Move);
            }
            if (Boss.T >= Boss.Length) Boss.Move = Move.None;
        }

        void Strike()
        {
            foreach (var h in Hazards)
            {
                if (!h.Live) continue;
                if (Tick > h.End) { h.Live = false; continue; }
                if (Tick == h.At && h.Move == Move.Bells) { LastBlow = LastHeavy = Tick; Say(Happening.Land, h.From, 1f, h.Move); }
                if (h.Spent || Tick < h.At || !h.Covers(Hero.Pos, Tick)) continue;
                h.Spent = true;
                Resolve(h);
            }
        }

        void Resolve(Hazard h)
        {
            if (Hero.State == HeroState.Dead) return;
            // Answering one blow takes a moment: a second one inside it, or one with no warning, could not be answered
            bool unfair = (Tick - lastAnswered < 26 && lastAnsweredId != h.Id) || h.At - h.Born < 21;
            lastAnswered = Tick; lastAnsweredId = h.Id;
            if (Hero.Safe) { Record.Dodges++; Say(Happening.Dodged, Hero.Pos, 0f, h.Move); return; }
            V from = h.Shape == Shape.Disc || h.Shape == Shape.Wave ? h.From : Boss.Pos;
            // A blow from all round or from the sky meets the shield whichever way it looks
            bool facing = h.Shape == Shape.Wave || h.Shape == Shape.Disc || (from - Hero.Pos).Length < 0.8f || V.Angle(Hero.Face, from - Hero.Pos) < 100f;
            if (Hero.Blocking && facing && Tick - Hero.BlockedSince <= Hero.ParryWindow)
            {
                Record.Parries++;
                Say(Happening.Parry, Hero.Pos, 0f, h.Move);
                if (h.Move != Move.Bells && h.Move != Move.Ring) Posture(h.Heavy ? 26f : 34f);
                Hero.BlockedSince = -1000;
                return;
            }
            float damage = h.Damage;
            bool blocked = Hero.Blocking && facing;
            if (blocked)
            {
                Hero.Stamina -= damage * 2.2f;
                if (Hero.Stamina <= 0f) { Hero.Stamina = 0f; blocked = false; damage *= 0.7f; }
                else damage *= h.Heavy ? 0.55f : 0.2f;
            }
            Hero.Hp -= damage;
            Record.Taken += damage;
            Record.Damage[(int)h.Move] += damage;
            if (blocked) { Record.Blocks++; Say(Happening.Block, Hero.Pos, damage, h.Move); return; }
            Record.Hits[(int)h.Move]++;
            Record.Landed++;
            if (unfair) Record.Unfair++;
            Say(Happening.Hit, Hero.Pos, damage, h.Move);
            Begin(HeroState.Hurt, Hero.HurtTicks);
            lightQueued = heavyQueued = false;
            V push = (Hero.Pos - from).Unit;
            Hero.Pos += push * (h.Heavy ? 1.1f : 0.6f);
            Keep();
        }
    }
}
