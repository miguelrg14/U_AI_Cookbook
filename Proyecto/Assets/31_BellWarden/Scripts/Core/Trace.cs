// Miguel Rodríguez Gallego
using System;

namespace AICookbook.BellWarden
{
    /// <summary> The last twenty seconds of the tree, a frame per tick, in rings made once </summary>
    public sealed class Trace
    {
        public const int Frames = 20 * Fight.Second;
        public readonly Tree Tree;
        readonly byte[] marks, cooling;
        readonly float[] board;
        readonly Move[] started = new Move[Frames];
        readonly int nodes, keys;
        public int Count { get; private set; }

        public Trace(Tree tree)
        {
            Tree = tree;
            nodes = tree.Nodes.Length; keys = tree.Board.Count;
            marks = new byte[Frames * nodes];
            cooling = new byte[Frames * nodes];
            board = new float[Frames * keys];
        }

        public void Clear() => Count = 0;

        /// <summary> Oldest frame still kept </summary>
        public int First => Math.Max(0, Count - Frames);

        public void Record(Move begun)
        {
            int at = Count % Frames;
            for (int i = 0; i < nodes; i++)
            {
                var n = Tree.Nodes[i];
                marks[at * nodes + i] = (byte)n.Mark;
                cooling[at * nodes + i] = n is Cooldown c ? (byte)(c.Left(Tree.Time) * 255f + 0.99f) : (byte)0;
            }
            for (int k = 0; k < keys; k++) board[at * keys + k] = Tree.Board[k];
            started[at] = begun;
            Count++;
        }

        public Mark MarkAt(int frame, int node) => (Mark)marks[frame % Frames * nodes + node];
        public float CoolingAt(int frame, int node) => cooling[frame % Frames * nodes + node] / 255f;
        public float BoardAt(int frame, int key) => board[frame % Frames * keys + key];
        public Move StartedAt(int frame) => started[frame % Frames];
    }
}
