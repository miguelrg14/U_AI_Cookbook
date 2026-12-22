// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace AICookbook.DialogueRules
{
    public sealed class Traveller
    {
        public string Name;
        public float Health = 100f, Hunger, Tired;
        /// <summary> Only this one remembers it </summary>
        public readonly Dictionary<string, float> Memory = new Dictionary<string, float>();
        public float Hurt; // seconds since the last blow, for the drawing
    }

    public sealed class Spoken
    {
        public Traveller Who;
        public Rule Rule;
        public string Concept;
        public double At;
        public float Lasts;
        /// <summary> Its conditions did not hold when it was said </summary>
        public bool Wrong;
        public int Looked;
    }

    /// <summary>
    ///     Four travellers on a road that goes round eight places. Things happen, each one is offered to the rules, and
    ///     whoever has the most particular thing to say about it speaks.
    /// </summary>
    public sealed class Journey
    {
        public const float PlaceLength = 46f, Day = 200f, Gap = 0.45f;
        public static readonly string[] Places = { "meadow", "forest", "bridge", "village", "ruins", "marsh", "pass", "lake" };

        struct Event { public string Concept, Who, Item; public Traveller About; public double Until, From; public int Weight; }

        public readonly RuleBook Book;
        public readonly Traveller[] Party = { new Traveller { Name = "mara" }, new Traveller { Name = "odo" }, new Traveller { Name = "pip" }, new Traveller { Name = "sable" } };
        public readonly Dictionary<string, float> Memory = new Dictionary<string, float>(); // shared by all
        public readonly List<Spoken> Log = new List<Spoken>();
        public readonly Facts Query = new Facts();
        readonly List<Event> waiting = new List<Event>();
        readonly Random random;

        public double Time;
        public float Road, Food = 5f, Coins = 2f, Wet;
        public bool Raining, BridgeBroken, WolvesNear, Resting;
        public Spoken Now;
        public Traveller Asked; // whose facts are in the query
        public string AskedConcept;
        double quietSince, nextWeather = 45, wolvesUntil, nextChance = 14, restUntil;
        int place = -1;
        bool wasNight;
        Traveller lastSpeaker;

        public Journey(RuleBook book, int seed) { Book = book; random = new Random(seed); book.Forget(); }

        public float Hour => (float)((Time / Day * 24.0 + 8.0) % 24.0);
        public bool Night => Hour >= 21f || Hour < 6f;
        public string Place => Places[PlaceIndex];
        public int PlaceIndex => (int)(Road / PlaceLength) % Places.Length;
        public int Lap => (int)(Road / (PlaceLength * Places.Length));

        public Traveller Find(string name) => Array.Find(Party, t => t.Name == name);

        // ---------------------------------------------------------------- what happens

        public void Tell(string concept, string who = "any", Traveller about = null, string item = null, int weight = 1, float wait = 5f, float delay = 0f)
            => waiting.Add(new Event { Concept = concept, Who = who, About = about, Item = item, Weight = weight, From = Time + delay, Until = Time + delay + wait });

        public void Hit(Traveller who, float amount)
        {
            who.Health = Math.Max(5f, who.Health - amount);
            who.Hurt = 0.001f;
            Tell("hurt", who.Name, who, null, 3, 2f);
        }

        public void SetRain(bool on)
        {
            if (Raining == on) return;
            Raining = on;
            nextWeather = Time + 40 + random.NextDouble() * 60;
            Tell(on ? "rain" : "dry", weight: 2);
        }

        public void Howl() { WolvesNear = true; wolvesUntil = Time + 25; Tell("howl", weight: 3); }

        public void BreakBridge(bool broken)
        {
            BridgeBroken = broken;
            if (Place == "bridge") Tell("place", weight: 2);
        }

        public void Discover(string item)
        {
            if (item == "food") Food = Math.Min(10f, Food + 2f);
            if (item == "coins") Coins += 2f;
            Tell("find", item: item, weight: 2);
        }

        public void Step(float dt)
        {
            Time += dt;
            if (!Resting) Road += dt * (Place == "marsh" ? 1.3f : 1.7f);
            Wet = Math.Clamp(Wet + (Raining ? dt / 12f : -dt / 25f), 0f, 1f);
            foreach (var t in Party)
            {
                t.Hunger = Math.Min(1f, t.Hunger + dt / (t.Name == "odo" ? 130f : 200f));
                t.Tired = Resting ? Math.Max(0f, t.Tired - dt / 14f) : Math.Min(1f, t.Tired + dt / 190f);
                t.Health = Math.Min(100f, t.Health + dt * (Resting ? 1.2f : 0.06f));
                if (t.Hurt > 0f) t.Hurt += dt;
            }
            if (PlaceIndex != place)
            {
                place = PlaceIndex;
                Tell("place", weight: 2, wait: 9f, delay: 1.5f);
                if (place == 0 && Lap > 0) BridgeBroken = random.Next(2) == 0;
            }
            if (Night != wasNight) { wasNight = Night; Tell(Night ? "night" : "dawn", weight: 2); }
            if (Time > nextWeather) SetRain(!Raining);
            if (WolvesNear && Time > wolvesUntil) { WolvesNear = false; Tell("wolves_gone", weight: 2); }
            if (Time > nextChance) { nextChance = Time + 13 + random.NextDouble() * 16; Chance(); }
            Rest();
            Talk();
        }

        void Chance()
        {
            int dice = random.Next(10);
            if (dice < 2) Discover(random.Next(2) == 0 ? "food" : "coins");
            else if (dice < 3) Discover("bones");
            else if (dice < 5) Hit(Party[random.Next(4)], 14f + random.Next(24));
            else if (dice < 6 && Night && !WolvesNear) Howl();
            else if (dice < 8)
            {
                var hungry = Party[random.Next(4)];
                if (hungry.Hunger > 0.4f) Tell("hungry", hungry.Name, hungry);
            }
        }

        /// <summary> They stop at the village, or when somebody cannot go on </summary>
        void Rest()
        {
            float most = 0f;
            foreach (var t in Party) most = Math.Max(most, t.Tired);
            if (!Resting && most > 0.95f && !WolvesNear)
            {
                Resting = true;
                restUntil = Time + 17;
                Tell("rest", weight: 2);
            }
            else if (Resting && Time > restUntil)
            {
                Resting = false;
                if (Food >= 1f) { Food -= 1.5f; if (Food < 0f) Food = 0f; foreach (var t in Party) t.Hunger = Math.Max(0f, t.Hunger - 0.75f); }
                Tell("go_on", weight: 2);
            }
        }

        // ---------------------------------------------------------------- who speaks

        void Talk()
        {
            if (Now != null)
            {
                bool urgent = false;
                foreach (var e in waiting) urgent |= e.Weight >= 3 && Time - Now.At > 0.7;
                if (Time - Now.At < Now.Lasts && !urgent) return;
                Now = null;
                quietSince = Time;
            }
            waiting.RemoveAll(e => e.Until < Time);
            int next = -1;
            for (int i = 0; i < waiting.Count; i++)
                if (waiting[i].From <= Time && (next < 0 || waiting[i].Weight > waiting[next].Weight)) next = i;
            if (next >= 0 && (waiting[next].Weight >= 3 || Time - quietSince >= Gap))
            {
                var e = waiting[next];
                waiting.RemoveAt(next);
                Answer(e);
            }
            else if (next < 0 && waiting.Count == 0 && Time - quietSince > 5.0)
            {
                quietSince = Time;
                Answer(new Event { Concept = "quiet", Who = "any" });
            }
        }

        void Answer(Event e)
        {
            Rule best = null;
            Traveller speaker = null;
            int looked = 0, same = 0;
            float top = 0f;
            foreach (var t in Party)
            {
                if (e.Who != "any" && e.Who != t.Name) continue;
                Ask(t, e);
                var rule = Book.Find(e.Concept, t.Name, Query, Time, random);
                looked += Book.Looked;
                if (rule == null) continue;
                // Everybody is asked, and the one with the most particular thing to say speaks. Who has just spoken lets others
                float score = Book.Choice == Choice.MostSpecific ? rule.Score - (t == lastSpeaker ? 1.5f : 0f) : 0f;
                if (best == null || score > top) { best = rule; speaker = t; top = score; same = 1; }
                else if (score == top && random.Next(++same) == 0) { best = rule; speaker = t; }
            }
            if (best == null) return;
            Ask(speaker, e);
            Now = new Spoken { Who = speaker, Rule = best, Concept = e.Concept, At = Time, Lasts = 1.3f + best.Line.Length * 0.05f, Wrong = !best.Holds(Query), Looked = looked };
            Log.Add(Now);
            lastSpeaker = speaker;
            Book.Say(best, Time);
            foreach (var c in best.Changes)
            {
                if (c.Key == "coins") { Coins = Math.Max(0f, Coins + c.Value); Food = Math.Min(10f, Food + 1.5f); continue; } // they buy bread
                var memory = c.Key.StartsWith("my_") ? speaker.Memory : Memory;
                memory[c.Key] = (c.Adds && memory.TryGetValue(c.Key, out float before) ? before : 0f) + c.Value;
            }
            if (best.ThenConcept != null) Tell(best.ThenConcept, best.ThenWho, speaker, e.Item, 2, 4f, Now.Lasts);
        }

        /// <summary> All that this one knows, as one flat list: the rules do not care where a fact comes from </summary>
        void Ask(Traveller who, Event e)
        {
            Asked = who; AskedConcept = e.Concept;
            Query.Clear();
            foreach (var m in Memory) Query[m.Key] = m.Value;
            foreach (var m in who.Memory) Query[m.Key] = m.Value;
            Query.Set("at", Place);
            Query["hour"] = Hour;
            Query.Set("night", Night);
            Query.Set("rain", Raining);
            Query.Set("broken", BridgeBroken);
            Query.Set("wolves", WolvesNear);
            Query.Set("resting", Resting);
            Query["lap"] = Lap;
            Query["food"] = Food;
            Query["coins"] = Coins;
            Query["wet"] = Wet;
            Query["health"] = who.Health;
            Query["hunger"] = who.Hunger;
            Query["tired"] = who.Tired;
            if (e.Item != null) Query.Set("item", e.Item);
            if (e.About != null) Query.Set("about", e.About.Name);
            float worst = 100f; string weak = null;
            foreach (var t in Party) if (t != who && t.Health < worst) { worst = t.Health; weak = t.Name; }
            Query["friend_health"] = worst;
            if (weak != null) Query.Set("weakest", weak);
        }
    }
}
