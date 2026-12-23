// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using AICookbook.Chess;

namespace AICookbook.ChessProblems
{
    public sealed class Problem
    {
        public string Fen; public int Moves; public Move Key; public Beauty Beauty; public int Seed;

        /// <summary> A stored position: the key and what is nice about it are worked out again, never read </summary>
        public static Problem From(string fen, int moves, MateSolver solver)
        {
            var p = new Position(fen); var keys = new List<Move>();
            solver.Clear(); solver.Keys(p, moves, keys, 1);
            return keys.Count == 0 ? null : new Problem { Fen = fen, Moves = moves, Key = keys[0], Beauty = Beauty.Of(p, moves, keys[0], solver) };
        }
    }

    /// <summary>
    ///     Invents problems by simulated annealing: change the position a little, ask the solver how far it is from having
    ///     exactly one key, and keep the change if it is not much worse. Once it is sound, the same loop makes it prettier.
    ///     One Step is one defence of one first move of one candidate (or one black reply while scoring it), so it never stops the screen.
    /// </summary>
    public sealed class Composer
    {
        enum Phase { Propose, Search, Spare, Score }
        const float Good = 40f;

        readonly Random random;
        readonly int moves, maxMen;
        readonly MateSolver solver = new MateSolver();
        readonly RootSearch search;
        readonly Position position = new Position();
        readonly int[] current = new int[64], without = new int[64];
        Phase phase; Beauty beauty; Move key; int spare, spares, stale;
        float energy = float.PositiveInfinity, runBest = float.PositiveInfinity;

        /// <summary> The candidate being looked at </summary>
        public readonly int[] Board = new int[64];
        public Problem Best;
        /// <summary> Every clean sound problem that was better than the one before </summary>
        public Action<Problem> Found;
        public int Tried, Sound, Restarts;
        /// <summary> Lower is better: 100 and more is far from a problem, negative is minus the score of a sound one </summary>
        public float Energy = float.PositiveInfinity;
        public bool Done { get; private set; }
        public long Nodes => solver.Nodes;
        public string Trying { get; private set; } = "";

        public Composer(int moves, int maxMen, int seed)
        {
            this.moves = moves; this.maxMen = maxMen; random = new Random(seed); Seed = seed;
            search = new RootSearch(solver);
            Restart();
        }

        public int Seed { get; }
        public void Stop() => Done = true;

        // ---------------------------------------------------------------- positions

        int Empty() { while (true) { int s = random.Next(64); if (Board[s] == 0) return s; } }

        /// <summary> Where one of the men stands, at random; -1 if there is none of the kind asked for </summary>
        int Man(bool kings)
        {
            int n = 0, chosen = -1;
            for (int s = 0; s < 64; s++)
                if (Board[s] != 0 && (kings || Piece.Type(Board[s]) != Piece.King) && random.Next(++n) == 0) chosen = s;
            return chosen;
        }

        static int Count(int[] board) { int n = 0; foreach (int p in board) if (p != 0) n++; return n; }

        int RandomMan() => (1 + random.Next(5)) * (random.Next(5) < 3 ? Piece.White : Piece.Black);

        void Restart()
        {
            var legal = new Position();
            do
            {
                Array.Clear(Board, 0, 64);
                Board[Empty()] = Piece.King; Board[Empty()] = -Piece.King;
                for (int i = 4 + random.Next(3); i > 0; i--) Board[Empty()] = RandomMan();
            } while (!Legality.Legal(Board, legal));
            Array.Copy(Board, current, 64);
            energy = runBest = float.PositiveInfinity; stale = 0; Restarts++; phase = Phase.Search;
            position.Set(Board, Piece.White); solver.Clear(); search.Begin(position, moves);
        }

        void Mutate()
        {
            Array.Copy(current, Board, 64);
            int roll = random.Next(100), s;
            if (roll < 25) { s = Man(true); int to = Empty(); Board[to] = Board[s]; Board[s] = 0; }
            else if (roll < 50)
            {
                s = Man(true); var near = Attacks.King[s]; int to = near[random.Next(near.Length)];
                if (Board[to] == 0) { Board[to] = Board[s]; Board[s] = 0; }
            }
            else if (roll < 72) { if (Count(Board) < maxMen) Board[Empty()] = RandomMan(); }
            else if (roll < 82) { if ((s = Man(false)) >= 0) Board[s] = 0; }
            else if (roll < 92) { if ((s = Man(false)) >= 0) Board[s] = RandomMan(); }
            else Shift();
        }

        void Shift()
        {
            int dx = random.Next(3) - 1, dy = random.Next(3) - 1;
            for (int s = 0; s < 64; s++)
                if (Board[s] != 0 && ((s & 7) + dx < 0 || (s & 7) + dx > 7 || (s >> 3) + dy < 0 || (s >> 3) + dy > 7)) return;
            Array.Clear(without, 0, 64);
            for (int s = 0; s < 64; s++) if (Board[s] != 0) without[s + dy * 8 + dx] = Board[s];
            Array.Copy(without, Board, 64);
        }

        // ---------------------------------------------------------------- one step

        /// <summary> A small piece of work; false once there is nothing more to do </summary>
        public bool Step()
        {
            if (Done) return false;
            switch (phase)
            {
                case Phase.Propose:
                    for (int i = 0; i < 40; i++)
                    {
                        Mutate(); Tried++;
                        if (!Legality.Legal(Board, position)) continue;
                        solver.Clear(); search.Begin(position, moves); phase = Phase.Search;
                        break;
                    }
                    break;
                case Phase.Search:
                    if (!search.Step()) break;
                    if (search.Short) Judge(200f, "there is a quicker mate");
                    else if (search.KeyCount > 3) Judge(130f, "more than three ways to do it");
                    else if (search.KeyCount == 0) { int f = Math.Min(search.FewestRefuters, 5); Judge(80f + 10f * f, f == 1 ? "no mate yet: the best try has one defence" : $"no mate yet: the best try has {f} defences"); }
                    else if (search.KeyCount > 1) Judge(50f + 15f * search.KeyCount, $"{search.KeyCount} keys: only one is allowed");
                    else { Sound++; key = search.Key; spare = -1; spares = 0; NextSpare(); }
                    break;
                case Phase.Spare:
                    if (!search.Step()) break;
                    if (search.Sound) spares++;
                    NextSpare();
                    break;
                case Phase.Score:
                    if (!beauty.Step()) break;
                    Keep();
                    float e = -beauty.Score + 7f * spares;
                    Judge(e, spares == 0 ? $"sound, score {beauty.Score:0}" : spares == 1 ? "sound, but one of its men does nothing" : $"sound, but {spares} of its men do nothing");
                    break;
            }
            return !Done;
        }

        // is there still exactly one key without this man? then it was not needed
        void NextSpare()
        {
            while (++spare < 64)
            {
                if (Board[spare] == 0 || Piece.Type(Board[spare]) == Piece.King) continue;
                Array.Copy(Board, without, 64); without[spare] = 0;
                if (!Legality.Legal(without, position)) continue;
                solver.Clear(); search.Begin(position, moves); phase = Phase.Spare;
                return;
            }
            position.Set(Board, Piece.White); solver.Clear();
            beauty = new Beauty(position, moves, key, solver); phase = Phase.Score;
        }

        void Keep()
        {
            if (spares > 0 || Best != null && beauty.Score <= Best.Beauty.Score || !Legality.HasLastMove(Board)) return;
            Best = new Problem { Fen = position.ToFen(), Moves = moves, Key = key, Beauty = beauty, Seed = Seed };
            Found?.Invoke(Best);
            if (beauty.Score >= (moves == 1 ? 45f : Good)) Done = true;
        }

        void Judge(float e, string why)
        {
            Energy = e; Trying = why;
            float temperature = energy > 0f && energy >= 50f ? 9f : 3f;
            if (e <= energy || random.NextDouble() < Math.Exp((energy - e) / temperature)) { Array.Copy(Board, current, 64); energy = e; }
            if (e < runBest) { runBest = e; stale = 0; } else stale++;
            if (stale > (moves == 3 ? 250 : 900)) Restart(); else phase = Phase.Propose;
        }
    }
}
