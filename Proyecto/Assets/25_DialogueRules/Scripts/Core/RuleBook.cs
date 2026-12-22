// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Globalization;

namespace AICookbook.DialogueRules
{
    /// <summary> Words as numbers, so that every fact is a number and every question about it an interval </summary>
    public static class Words
    {
        static readonly Dictionary<string, int> codes = new Dictionary<string, int>();
        static readonly List<string> names = new List<string>();

        public static int Code(string word)
        {
            if (codes.TryGetValue(word, out int code)) return code;
            codes[word] = code = names.Count + 1000; // far from the small numbers that facts count with
            names.Add(word);
            return code;
        }

        public static bool IsWord(float value) => value >= 1000f && value < 1000f + names.Count && value == MathF.Floor(value);
        public static string Name(float value) => IsWord(value) ? names[(int)value - 1000] : value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary> What is known right now: the world, the one who speaks, what happened and what is remembered </summary>
    public sealed class Facts
    {
        public readonly Dictionary<int, float> Values = new Dictionary<int, float>();

        public float this[string key] { get => Get(Words.Code(key)); set => Values[Words.Code(key)] = value; }
        public float Get(int key) => Values.TryGetValue(key, out float value) ? value : 0f; // what nobody said is 0
        public void Set(string key, string word) => Values[Words.Code(key)] = Words.Code(word);
        public void Set(string key, bool on) => Values[Words.Code(key)] = on ? 1f : 0f;
        public void Clear() => Values.Clear();
    }

    /// <summary> One condition: a fact lies between two numbers </summary>
    public readonly struct Criterion
    {
        public readonly int Key;
        public readonly float Low, High;
        public readonly string Text;

        public Criterion(int key, float low, float high, string text) { Key = key; Low = low; High = high; Text = text; }
        public bool Holds(Facts facts) { float v = facts.Get(Key); return v >= Low && v <= High; }
    }

    /// <summary> Changes a fact that is remembered </summary>
    public readonly struct Change
    {
        public readonly string Key;
        public readonly float Value;
        public readonly bool Adds;
        public Change(string key, float value, bool adds) { Key = key; Value = value; Adds = adds; }
    }

    public sealed class Rule
    {
        public int Index;
        public string Concept, Who, Line;
        public Criterion[] Criteria;
        public Change[] Changes;
        /// <summary> Something else that happens after the line, and to whom ("any": whoever has most to say) </summary>
        public string ThenConcept, ThenWho;
        /// <summary> Said once and never again </summary>
        public bool Once;
        public double RestUntil;
        public int Said;

        public int Score => Criteria.Length;

        public bool Holds(Facts facts)
        {
            foreach (var c in Criteria) if (!c.Holds(facts)) return false;
            return true;
        }
    }

    public enum Choice { MostSpecific, AnyThatFits, OnlyTheEvent }

    /// <summary>
    ///     Every line anybody can say, with the conditions to say it. The rule that asks for most wins, so a writer only
    ///     adds lines: the special ones win over the general ones by themselves.
    /// </summary>
    public sealed class RuleBook
    {
        public readonly List<Rule> Rules = new List<Rule>();
        readonly Dictionary<(string, string), List<Rule>> shelves = new Dictionary<(string, string), List<Rule>>();
        readonly List<Rule> tied = new List<Rule>();

        /// <summary> Rules looked at in the last search </summary>
        public int Looked { get; private set; }
        public Choice Choice = Choice.MostSpecific;
        /// <summary> Seconds before a line may be heard again </summary>
        public float Rest = 260f;

        public void Add(Rule rule)
        {
            rule.Index = Rules.Count;
            Rules.Add(rule);
            var key = (rule.Concept, rule.Who);
            if (!shelves.TryGetValue(key, out var shelf)) shelves[key] = shelf = new List<Rule>();
            // The most demanding first: the first that fits is the best, and the rest needs no look
            int at = shelf.Count;
            while (at > 0 && shelf[at - 1].Score < rule.Score) at--;
            shelf.Insert(at, rule);
        }

        public IReadOnlyList<Rule> Shelf(string concept, string who) => shelves.TryGetValue((concept, who), out var s) ? s : (IReadOnlyList<Rule>)Array.Empty<Rule>();

        static bool Rested(Rule rule, double now) => rule.RestUntil <= now && !(rule.Once && rule.Said > 0);

        /// <summary> What this one would say about what has happened; null to keep quiet </summary>
        public Rule Find(string concept, string who, Facts facts, double now, Random random)
        {
            Looked = 0;
            tied.Clear();
            if (!shelves.TryGetValue((concept, who), out var shelf)) return null;
            foreach (var rule in shelf)
            {
                if (Choice == Choice.MostSpecific && tied.Count > 0 && rule.Score < tied[0].Score) break;
                Looked++;
                if (!Rested(rule, now)) continue;
                if (Choice == Choice.OnlyTheEvent || rule.Holds(facts)) tied.Add(rule);
            }
            return tied.Count == 0 ? null : tied[random.Next(tied.Count)];
        }

        /// <summary> The same, asking every rule in the book: to compare </summary>
        public Rule FindSlowly(string concept, string who, Facts facts, double now)
        {
            Rule best = null;
            foreach (var rule in Rules)
                if (rule.Concept == concept && rule.Who == who && Rested(rule, now) && (best == null || rule.Score > best.Score) && rule.Holds(facts)) best = rule;
            return best;
        }

        public void Say(Rule rule, double now) { rule.Said++; rule.RestUntil = now + Rest; }

        public void Forget() { foreach (var r in Rules) { r.Said = 0; r.RestUntil = 0; } }

        // ---------------------------------------------------------------- how they are written

        /// <summary>
        ///     One rule per line: what happens and who speaks | conditions | what they say | what is remembered | what follows.
        ///     "place pip | at=bridge broken crossed>0 | ... | warned+1 | mara:answer"
        /// </summary>
        public static RuleBook Read(string text)
        {
            var book = new RuleBook();
            int number = 0;
            foreach (string raw in text.Split('\n'))
            {
                number++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] parts = line.Split('|');
                string[] head = parts[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3 || head.Length != 2) throw new FormatException($"Line {number}: {line}");
                var rule = new Rule { Concept = head[0], Who = head[1], Line = parts[2].Trim(), Changes = Array.Empty<Change>() };
                var criteria = new List<Criterion>();
                foreach (string word in parts[1].Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                    if (word == "once") rule.Once = true;
                    else criteria.Add(ReadCriterion(word));
                rule.Criteria = criteria.ToArray();
                if (parts.Length > 3)
                {
                    var changes = new List<Change>();
                    foreach (string word in parts[3].Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int plus = word.IndexOf('+'), equals = word.IndexOf('=');
                        if (plus > 0) changes.Add(new Change(word.Substring(0, plus), Number(word.Substring(plus + 1)), true));
                        else if (equals > 0) changes.Add(new Change(word.Substring(0, equals), Number(word.Substring(equals + 1)), false));
                        else changes.Add(new Change(word, 1f, false));
                    }
                    rule.Changes = changes.ToArray();
                }
                if (parts.Length > 4 && parts[4].Trim().Length > 0)
                {
                    string[] then = parts[4].Trim().Split(':');
                    if (then.Length != 2) throw new FormatException($"Line {number}: who:what expected in {parts[4]}");
                    rule.ThenWho = then[0];
                    rule.ThenConcept = then[1];
                }
                book.Add(rule);
            }
            return book;
        }

        static float Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : Words.Code(text);

        static Criterion ReadCriterion(string word)
        {
            const float small = 1e-3f, big = float.MaxValue;
            if (word[0] == '!') return new Criterion(Words.Code(word.Substring(1)), 0f, 0f, "not " + word.Substring(1));
            int at = word.IndexOfAny(new[] { '=', '<', '>' });
            if (at < 0) return new Criterion(Words.Code(word), small, big, word);
            int key = Words.Code(word.Substring(0, at));
            float value = Number(word.Substring(at + 1));
            string shown = word.Substring(0, at) + " " + (word[at] == '=' ? "is" : word[at].ToString()) + " " + word.Substring(at + 1);
            return word[at] == '=' ? new Criterion(key, value, value, shown) : word[at] == '>' ? new Criterion(key, value + small, big, shown) : new Criterion(key, -big, value - small, shown);
        }
    }
}
