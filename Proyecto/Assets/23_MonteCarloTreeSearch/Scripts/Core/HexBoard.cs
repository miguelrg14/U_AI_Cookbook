// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace AICookbook.MonteCarloTreeSearch
{
    public enum Side : byte { None = 0, Red = 1, Blue = 2 }

    /// <summary>
    ///     A board of Hex: Red joins left and right, Blue joins top and bottom. A full board always has exactly one winner,
    ///     which is what makes it so good for trying random games.
    /// </summary>
    public sealed class HexBoard
    {
        public readonly int Size, Cells;
        public readonly Side[] Stones;
        public readonly List<int> Moves = new List<int>();

        // The neighbours of each cell, six places per cell, -1 when there is none
        public readonly int[] Neighbours;
        readonly int[] stack;
        readonly bool[] seen;
        static readonly int[] RowStep = { 0, -1, -1, 0, 1, 1 }, ColumnStep = { 1, 1, 0, -1, -1, 0 };

        public HexBoard(int size)
        {
            Size = size; Cells = size * size;
            Stones = new Side[Cells];
            Neighbours = new int[Cells * 6];
            stack = new int[Cells];
            seen = new bool[Cells];
            for (int cell = 0; cell < Cells; cell++)
                for (int k = 0; k < 6; k++)
                {
                    int r = cell / size + RowStep[k], c = cell % size + ColumnStep[k];
                    Neighbours[cell * 6 + k] = r >= 0 && c >= 0 && r < size && c < size ? r * size + c : -1;
                }
        }

        public Side Turn => Moves.Count % 2 == 0 ? Side.Red : Side.Blue;
        public int Last => Moves.Count == 0 ? -1 : Moves[Moves.Count - 1];
        public static Side Other(Side side) => side == Side.Red ? Side.Blue : Side.Red;

        public void Play(int cell) { Stones[cell] = Turn; Moves.Add(cell); }

        public void Undo()
        {
            Stones[Last] = Side.None;
            Moves.RemoveAt(Moves.Count - 1);
        }

        /// <summary> Letter for the column and number for the row, as Hex games are written down </summary>
        public string Name(int cell) => $"{(char)('a' + cell % Size)}{cell / Size + 1}";

        public Side Winner() => Joined(Stones, Side.Red) ? Side.Red : Joined(Stones, Side.Blue) ? Side.Blue : Side.None;

        public bool Joined(Side[] stones, Side side)
        {
            System.Array.Clear(seen, 0, Cells);
            int top = 0;
            for (int i = 0; i < Size; i++)
            {
                int cell = side == Side.Red ? i * Size : i;
                if (stones[cell] == side) { seen[cell] = true; stack[top++] = cell; }
            }
            while (top > 0)
            {
                int cell = stack[--top];
                if ((side == Side.Red ? cell % Size : cell / Size) == Size - 1) return true;
                for (int k = cell * 6, end = k + 6; k < end; k++)
                {
                    int next = Neighbours[k];
                    if (next < 0 || seen[next] || stones[next] != side) continue;
                    seen[next] = true;
                    stack[top++] = next;
                }
            }
            return false;
        }

        /// <summary> The shortest chain of the winner from edge to edge, or an empty list while nobody has won </summary>
        public List<int> WinningChain()
        {
            var chain = new List<int>();
            Side side = Winner();
            if (side == Side.None) return chain;
            var from = new int[Cells];
            for (int i = 0; i < Cells; i++) from[i] = -2;
            var queue = new Queue<int>();
            for (int i = 0; i < Size; i++)
            {
                int cell = side == Side.Red ? i * Size : i;
                if (Stones[cell] == side) { from[cell] = -1; queue.Enqueue(cell); }
            }
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                if ((side == Side.Red ? cell % Size : cell / Size) == Size - 1)
                {
                    for (int c = cell; c >= 0; c = from[c]) chain.Add(c);
                    chain.Reverse();
                    return chain;
                }
                for (int k = 0; k < 6; k++)
                {
                    int next = Neighbours[cell * 6 + k];
                    if (next < 0 || from[next] != -2 || Stones[next] != side) continue;
                    from[next] = cell;
                    queue.Enqueue(next);
                }
            }
            return chain;
        }
    }
}
