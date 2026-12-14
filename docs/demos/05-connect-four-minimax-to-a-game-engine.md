# 05 · Connect Four · Minimax to a Game Engine

**Adversarial Search** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Choose human or AI players and pit the search algorithms against each other.](../media/clips/Minimax_ConnectFour.gif)

Choose human or AI players and pit the search algorithms against each other.

## What to watch

The three AIs search the same game tree and reach the same decisions; what changes is the cost. Minimax explores every move, Negamax with alpha-beta skips branches that cannot change the result (it searches deeper with far fewer positions) and Aspiration bets on a narrow score window. The Engine adds what game engines use: iterative deepening on a time budget, a transposition table, move ordering and an opening book, and shows how its decision settles depth after depth.

## What to try

Pit the algorithms against each other, then give the engine a time budget and switch its techniques on and off; MCTS plays without an evaluation.

## Controls

- Right panel: human or AI for each side, search depth or time per move and the cost of every decision
- Engine: switch the transposition table, move ordering and opening book on and off
- Left click on a column: drop a piece (human player)
- G: AI debug view (chosen column, score, positions searched and time)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Minimax, Negamax with alpha-beta pruning and aspiration windows share one board model and one symmetric evaluation function. Tests check that all three pick a move with the same value on random positions, and that alpha-beta searches far fewer positions to get it. Monte Carlo tree search (UCT) plays without any evaluation function: it learns from thousands of random games and grows its tree unevenly, deep along the promising columns; with 20,000 games per move it holds its own against Negamax at depth 6, and the panel shows how often it tried each column and how often it won from there.

On top of them, a small game engine adds iterative deepening on a time budget, a Zobrist-hashed transposition table, move ordering (best move from the table, killer moves, history) and an opening book. The book was generated offline by the engine itself. The panel shows how its decision settles depth after depth. Tests check that it still matches plain Negamax and that each technique saves positions.

## Tests

`AICookbook.Minimax.Tests`: Connect Four rules and turns; every AI takes wins and blocks losses without touching the real board; search beats random play; Minimax, Negamax, Aspiration and the engine agree; alpha-beta, the transposition table and move ordering each visit fewer positions; the engine keeps its time budget; the opening book answers mirrored positions; MCTS takes wins and blocks, plays the column it tried most, favours the centre, beats random play and gets stronger with more games.

## Code

- [`Proyecto/Assets/05_Minimax`](../../Proyecto/Assets/05_Minimax): scenes, scripts and tests of this demo (assembly `AICookbook.Minimax`).

---

← [04 · Three Map Generators](04-three-map-generators.md) · [All demos](README.md) · [06 · Optimizers 3D · GA · DE · PSO · CMA-ES](06-optimizers-3d-ga-de-pso-cma-es.md) →
