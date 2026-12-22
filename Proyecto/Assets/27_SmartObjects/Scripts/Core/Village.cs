// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.SmartObjects
{
    public enum Need { Food, Energy, Fun, Company, Wash, Purse }

    /// <summary> How a villager picks among what is on offer </summary>
    public enum Way { PerHour, NoClock, WorstNeed, Lots }

    /// <summary> Something an object offers: what it gives in an hour, for how long and when. It is all a villager ever knows of the object </summary>
    public sealed class Advert
    {
        public string Name;
        /// <summary> For each need, in an hour. Those of the purse are coins </summary>
        public readonly float[] Gives = new float[6];
        public float Hours = 1f, Cost, Open = 0f, Close = 24f;
        /// <summary> Better with more people: what it gives of company depends on who is there </summary>
        public bool Shared;
        /// <summary> Sleeping: gives more in the dark, and the other needs wait </summary>
        public bool Sleep;

        public Advert(string name, float hours, params (Need need, float rate)[] gives) { Name = name; Hours = hours; foreach (var (n, r) in gives) Gives[(int)n] = r; }

        /// <summary> The need it is for: the one that it fills soonest </summary>
        public Need Main { get { int best = 0; float most = 0f; for (int i = 0; i < 6; i++) { float g = i == 5 ? Gives[i] / Village.FullPurse : Gives[i]; if (g > most) { most = g; best = i; } } return (Need)best; } }
    }

    public sealed class Kind
    {
        public string Name; public int Slots; public Advert[] Adverts;
        public Kind(string name, int slots, params Advert[] adverts) { Name = name; Slots = slots; Adverts = adverts; }

        public static readonly Kind
            House = new Kind("House", 2, new Advert("Sleep", 10f, (Need.Energy, 0.12f)) { Sleep = true }, new Advert("Porridge", 0.7f, (Need.Food, 0.45f)) { Cost = 1f }),
            Bakery = new Kind("Bakery", 5, new Advert("Fresh bread", 0.5f, (Need.Food, 1.6f)) { Cost = 3f, Open = 6f, Close = 21f }),
            Tavern = new Kind("Tavern", 8, new Advert("Supper in company", 1.5f, (Need.Food, 0.65f), (Need.Company, 0.6f), (Need.Fun, 0.35f)) { Cost = 4f, Open = 11f, Close = 24f, Shared = true }),
            Well = new Kind("Well", 4, new Advert("Wash", 0.4f, (Need.Wash, 2.4f))),
            Field = new Kind("Field", 8, new Advert("Work the field", 3f, (Need.Purse, 4f), (Need.Energy, -0.04f), (Need.Wash, -0.08f), (Need.Fun, -0.03f)) { Open = 6f, Close = 20f }),
            Smithy = new Kind("Smithy", 3, new Advert("Work the forge", 3f, (Need.Purse, 7f), (Need.Energy, -0.07f), (Need.Wash, -0.12f), (Need.Fun, -0.03f)) { Open = 7f, Close = 19f }),
            Stage = new Kind("Stage", 10, new Advert("Music", 1f, (Need.Fun, 0.55f), (Need.Company, 0.35f)) { Open = 17f, Close = 23f, Shared = true }),
            Bench = new Kind("Bench", 4, new Advert("Chat", 1f, (Need.Company, 0.5f), (Need.Fun, 0.06f)) { Open = 7f, Close = 23f, Shared = true }),
            Pond = new Kind("Pond", 4, new Advert("Fish", 1.5f, (Need.Fun, 0.4f), (Need.Food, 0.1f)) { Open = 5f, Close = 21f });
    }

    public sealed class Place
    {
        public Kind Kind; public Vector2 At; public Villager[] Taken;
        public bool Gone;
        public int Here { get { int n = 0; foreach (var v in Taken) if (v != null && v.Busy) n++; return n; } }
        public int Free { get { for (int i = 0; i < Taken.Length; i++) if (Taken[i] == null) return i; return -1; } }

        /// <summary> Where each one stands </summary>
        public Vector2 Spot(int i)
        {
            if (Kind == Kind.House) return At + new Vector2(0f, -0.62f);
            if (Kind == Kind.Field) return At + new Vector2(-1.05f + 0.7f * (i % 4), 0.3f - 0.65f * (i / 4));
            if (Kind == Kind.Stage) return At + new Vector2(-1f + 0.5f * (i % 5), -0.85f - 0.45f * (i / 5));
            if (Kind == Kind.Bench) return At + new Vector2(-0.45f + 0.9f * (i % 2), i < 2 ? -0.08f : -0.62f);
            if (Kind == Kind.Tavern) return At + new Vector2((i / 4 * 2 - 1) * 0.75f + (i % 2 * 2 - 1) * 0.32f, -0.8f - 0.36f * (i % 4 / 2));
            if (Kind == Kind.Bakery) return At + new Vector2(-0.8f + 0.4f * i, -0.78f);
            if (Kind == Kind.Smithy) return At + new Vector2(-0.5f + 0.5f * i, -0.75f);
            float a = (i + 0.5f) * Mathf.PI * 2f / Taken.Length;
            return At + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f) * (Kind == Kind.Pond ? 1.25f : 0.62f);
        }
    }

    public struct Offer { public Place Place; public Advert Advert; public float Score, Hours, Walk; public float[] Part; }

    public sealed class Villager
    {
        public string Name; public int Id; public Place Home;
        public Vector2 At, To;
        public readonly float[] Needs = new float[6];
        /// <summary> How much each need matters to them, and how fast it goes </summary>
        public readonly float[] Cares = new float[6], Wears = new float[6];
        public float Coins;
        public Place Place; public int Slot; public Advert Doing; public float Done, Planned;
        public bool Busy;
        public float Wellbeing;
        /// <summary> What was on offer the last time, best first </summary>
        public readonly List<Offer> Offers = new List<Offer>();
        public bool Walking => !Busy;
        public bool Asleep => Busy && Doing != null && Doing.Sleep;
    }

    /// <summary> People with needs among objects that say what they give. One step is one minute </summary>
    public sealed class Village
    {
        public const float FullPurse = 24f, Pace = 0.32f, Out = 0.1f;
        public static readonly string[] Names = { "Ada", "Bruno", "Cora", "Dino", "Elsa", "Fermin", "Greta", "Hugo", "Iris", "Jonas", "Kira", "Leo" };
        static readonly float[] Fades = { 0.09f, 0.045f, 0.07f, 0.063f, 0.056f, 0f };

        public readonly List<Place> Places = new List<Place>();
        public readonly List<Villager> People = new List<Villager>();
        public Way Way; public int Minute; readonly System.Random random;

        // What has been measured since the start
        public double Sum; public long Counted, Trouble, Walked, Decisions;
        public readonly Dictionary<Kind, int> Visits = new Dictionary<Kind, int>();

        public float Hour => Minute % 1440 / 60f;
        public int Day => Minute / 1440 + 1;
        public static bool Dark(float hour) => hour >= 21f || hour < 7f;
        public double Average => Counted == 0 ? 0 : Sum / Counted;
        public double TroubleShare => Counted == 0 ? 0 : Trouble / (double)Counted;

        public Village(int seed, Way way = Way.PerHour, bool built = true)
        {
            random = new System.Random(seed); Way = way; Minute = 7 * 60;
            if (!built) return;
            foreach (var p in new[] { new Vector2(-4.9f, 4.9f), new Vector2(-1.7f, 5.2f), new Vector2(1.7f, 5.2f), new Vector2(4.9f, 4.9f), new Vector2(-5.1f, 1.9f), new Vector2(5.1f, 1.9f) }) Build(Kind.House, p);
            Build(Kind.Bakery, new Vector2(-2.3f, 2.4f)); Build(Kind.Tavern, new Vector2(2.2f, 2.5f)); Build(Kind.Well, new Vector2(0f, 0.55f)); Build(Kind.Stage, new Vector2(0.1f, -1.5f));
            Build(Kind.Bench, new Vector2(-3.1f, -0.6f)); Build(Kind.Field, new Vector2(-4.1f, -3.9f)); Build(Kind.Smithy, new Vector2(4.8f, -1.2f)); Build(Kind.Pond, new Vector2(3.4f, -4.4f));
            for (int i = 0; i < Names.Length; i++) Settle(Names[i], Places[i / 2]);
        }

        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();

        public Place Build(Kind kind, Vector2 at) { var p = new Place { Kind = kind, At = at, Taken = new Villager[kind.Slots] }; Places.Add(p); return p; }

        public Villager Settle(string name, Place home)
        {
            var v = new Villager { Name = name, Id = People.Count, Home = home, At = home.Spot(0), Coins = R(8f, 16f) };
            for (int i = 0; i < 6; i++) { v.Needs[i] = R(0.5f, 0.9f); v.Cares[i] = i == 0 || i == 1 ? R(1.1f, 1.4f) : R(0.5f, 1.3f); v.Wears[i] = R(0.85f, 1.15f); }
            v.To = v.At; People.Add(v);
            return v;
        }

        public void Remove(Place place)
        {
            place.Gone = true; Places.Remove(place);
            foreach (var v in People) if (v.Place == place) Leave(v);
        }

        /// <summary> Is there anything in the way of building here? </summary>
        public bool Clear(Vector2 at) { foreach (var p in Places) if ((p.At - at).magnitude < 1.7f) return false; return Mathf.Abs(at.x) < 5.7f && Mathf.Abs(at.y) < 5.3f; }

        static void Leave(Villager v) { if (v.Place != null && v.Place.Taken[v.Slot] == v) v.Place.Taken[v.Slot] = null; v.Place = null; v.Doing = null; v.Busy = false; v.Done = 0f; }

        // ───────────────────────────── Deciding ─────────────────────────────

        /// <summary> How well one is with a need at a level: the last bite matters less than the first </summary>
        public static float Ease(float level) { float left = 1f - Mathf.Clamp01(level); return 1f - left * left * left; }

        float Rate(Advert a, int need, float hour, int others)
        {
            float g = a.Gives[need];
            if (need == (int)Need.Energy && a.Sleep) g *= Dark(hour) ? 1f : 0.05f;
            if (need == (int)Need.Company && a.Shared && g > 0f) g *= 0.15f + 0.85f * Mathf.Min(1f, others / 3f);
            return g;
        }

        /// <summary> What an offer is worth to somebody now: how much better they would be, for each hour it takes to go and to do it </summary>
        public Offer Weigh(Villager v, Place place, Advert a)
        {
            float walk = (place.At - v.At).magnitude / Pace / 60f, there = Hour + walk;
            var o = new Offer { Place = place, Advert = a, Walk = walk, Part = new float[6] };
            float hour = there % 24f;
            if (v.Coins < a.Cost || hour < a.Open || hour >= a.Close) return o;
            int main = (int)a.Main, others = place.Here;
            float rate = Rate(a, main, hour, others), left = main == 5 ? FullPurse - v.Coins : 1f - v.Needs[main];
            o.Hours = Mathf.Min(a.Hours, Mathf.Min(a.Close - hour, Mathf.Max(0.2f, left / Mathf.Max(0.01f, rate))));
            float sum = 0f;
            for (int i = 0; i < 6; i++)
            {
                float now = i == 5 ? v.Coins / FullPurse : v.Needs[i], gain = Rate(a, i, hour, others) * o.Hours;
                if (i == 5) gain = (gain - a.Cost) / FullPurse;
                if (gain == 0f) continue;
                o.Part[i] = v.Cares[i] * (Ease(now + gain) - Ease(now)); sum += o.Part[i];
            }
            o.Score = Mathf.Max(0f, Way == Way.PerHour ? sum / (walk + o.Hours) : sum);
            return o;
        }

        public void Look(Villager v)
        {
            v.Offers.Clear();
            foreach (var p in Places)
            {
                if (p.Kind == Kind.House && p != v.Home || p.Free < 0) continue;
                foreach (var a in p.Kind.Adverts) { var o = Weigh(v, p, a); if (o.Score > 0f) v.Offers.Add(o); }
            }
            v.Offers.Sort((a, b) => b.Score.CompareTo(a.Score));
        }

        void Decide(Villager v)
        {
            Decisions++;
            Look(v);
            if (v.Offers.Count == 0) { v.To = new Vector2(R(-4f, 4f), R(-3f, 3f)); return; }
            var pick = v.Offers[0];
            if (Way == Way.Lots) pick = v.Offers[random.Next(v.Offers.Count)];
            else if (Way == Way.WorstNeed)
            {
                // The need that hurts most, and whatever is nearest that fills it
                float worst = float.MaxValue; bool any = false;
                foreach (var o in v.Offers)
                {
                    int m = (int)o.Advert.Main; float level = m == 5 ? v.Coins / FullPurse : v.Needs[m];
                    if (level < worst - 1e-4f || Mathf.Abs(level - worst) <= 1e-4f && o.Walk < pick.Walk || !any) { worst = level; pick = o; any = true; }
                }
            }
            else
            {
                // Nearly as good is as good: otherwise all would go to the same place at once
                float best = -1f;
                foreach (var o in v.Offers) { float s = o.Score * R(0.88f, 1f); if (s > best) { best = s; pick = o; } }
            }
            v.Place = pick.Place; v.Doing = pick.Advert; v.Slot = pick.Place.Free; v.Place.Taken[v.Slot] = v; v.To = v.Place.Spot(v.Slot); v.Done = 0f; v.Planned = pick.Hours;
        }

        // ───────────────────────────── Living ─────────────────────────────

        public void Step()
        {
            Minute++;
            float hour = Hour; const float dt = 1f / 60f;
            foreach (var v in People)
            {
                float sum = 0f, care = 0f; bool trouble = false;
                for (int i = 0; i < 5; i++)
                {
                    float fade = Fades[i] * v.Wears[i];
                    if (v.Asleep) fade *= i == 1 ? 0f : 0.45f; else if (i == 1 && Dark(hour)) fade *= 1.8f;
                    v.Needs[i] = Mathf.Max(0f, v.Needs[i] - fade * dt);
                }
                if (!v.Busy)
                {
                    if (v.Place == null && (v.To - v.At).magnitude < 0.05f) Decide(v);
                    v.At = Vector2.MoveTowards(v.At, v.To, Pace * (v.Needs[1] < Out ? 0.6f : 1f)); Walked++;
                    if (v.Place != null && (v.To - v.At).sqrMagnitude < 1e-5f)
                    {
                        // Things may have changed on the way
                        if (v.Coins < v.Doing.Cost || hour < v.Doing.Open || hour >= v.Doing.Close) Leave(v);
                        else { v.Busy = true; v.Coins -= v.Doing.Cost; Visits.TryGetValue(v.Place.Kind, out int n); Visits[v.Place.Kind] = n + 1; }
                    }
                }
                else
                {
                    v.Done += dt;
                    for (int i = 0; i < 6; i++)
                    {
                        float g = Rate(v.Doing, i, hour, v.Place.Here - 1) * dt;
                        if (i == 5) v.Coins = Mathf.Min(FullPurse, v.Coins + g); else v.Needs[i] = Mathf.Clamp01(v.Needs[i] + g);
                    }
                    int main = (int)v.Doing.Main; bool urgent = false;
                    for (int i = 0; i < 5; i++) if (v.Needs[i] < Out && v.Doing.Gives[i] <= 0f && v.Done > 0.3f && !(v.Asleep && i > 0)) urgent = true;
                    bool full = main == 5 ? v.Coins >= FullPurse : v.Needs[main] >= 0.995f;
                    if (full || urgent || hour >= v.Doing.Close || hour < v.Doing.Open || v.Done >= v.Planned && !(v.Asleep && Dark(hour))) Leave(v);
                }
                v.Needs[5] = Mathf.Clamp01(v.Coins / FullPurse);
                for (int i = 0; i < 6; i++) { sum += v.Cares[i] * Ease(v.Needs[i]); care += v.Cares[i]; if (i < 5 && v.Needs[i] < Out) trouble = true; }
                v.Wellbeing = sum / care;
                Sum += v.Wellbeing; Counted++; if (trouble) Trouble++;
            }
        }

        public void Run(int days) { for (int i = 0; i < days * 1440; i++) Step(); }
    }
}
