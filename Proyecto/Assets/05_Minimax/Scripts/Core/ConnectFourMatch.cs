// Miguel Rodríguez Gallego
using System.Collections.Generic;

namespace AICookbook.Minimax
{
    public enum MatchState { Playing, Won, Draw }

    /// <summary>
    ///     A game of Connect Four: the board, whose turn it is and how it ended. Pure C#, so the demo and the tests
    ///     share it. Uses <see cref="ConnectFourRules"/> (board[column, row], row 0 at the top, players 1 and 2).
    /// </summary>
    public class ConnectFourMatch
    {
        public const int DefaultColumns = 7, DefaultRows = 6;

        public int[,] Board { get; }
        public int Columns => ConnectFourRules.Columns(Board);
        public int Rows => ConnectFourRules.Rows(Board);

        public int CurrentPlayer { get; private set; } = 1;
        public MatchState State { get; private set; } = MatchState.Playing;
        /// <summary> Player who connected four, 0 if nobody did (yet) </summary>
        public int Winner { get; private set; }
        /// <summary> The cells (column, row) of the winning line, empty until somebody wins </summary>
        public List<(int column, int row)> WinningLine { get; } = new List<(int, int)>();
        /// <summary> Every move played, as (column, row) </summary>
        public List<(int column, int row)> Moves { get; } = new List<(int, int)>();

        public ConnectFourMatch(int columns = DefaultColumns, int rows = DefaultRows)
        {
            Board = new int[columns, rows];
        }

        public bool CanPlay(int column) => State == MatchState.Playing && ConnectFourRules.IsValidMove(Board, column);

        /// <summary> Drops a piece of the current player, checks the end of the game and passes the turn </summary>
        /// <returns> The row where the piece landed, or -1 if the move is not legal </returns>
        public int Play(int column)
        {
            if (!CanPlay(column)) return -1;

            int player = CurrentPlayer;
            int row = ConnectFourRules.Drop(Board, column, player);
            Moves.Add((column, row));

            if (FindLine(column, row, player))
            {
                State = MatchState.Won;
                Winner = player;
            }
            else if (ConnectFourRules.IsFull(Board))
            {
                State = MatchState.Draw;
            }
            else
            {
                CurrentPlayer = ConnectFourRules.Opponent(player);
            }
            return row;
        }

        /// <summary> Looks for four in line through the last piece and stores it in <see cref="WinningLine"/> </summary>
        bool FindLine(int column, int row, int player)
        {
            var directions = new[] { (1, 0), (0, 1), (1, 1), (1, -1) };
            foreach (var (dc, dr) in directions)
            {
                WinningLine.Clear();
                // walk back to the first piece of the run, then forwards along it
                int c = column, r = row;
                while (IsPlayer(c - dc, r - dr, player)) { c -= dc; r -= dr; }
                while (IsPlayer(c, r, player)) { WinningLine.Add((c, r)); c += dc; r += dr; }
                if (WinningLine.Count >= ConnectFourRules.Connect) return true;
            }
            WinningLine.Clear();
            return false;
        }

        bool IsPlayer(int column, int row, int player)
            => column >= 0 && column < Columns && row >= 0 && row < Rows && Board[column, row] == player;
    }
}
