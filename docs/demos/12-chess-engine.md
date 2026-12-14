# 12 · Chess Engine

**Game Tree Search** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Play chess against an engine that thinks in real time, or watch two engines play each other.](../media/clips/Chess_Engine.gif)

Play chess against an engine that thinks in real time, or watch two engines play each other.

## What to watch

The engine is the Minimax of demo 05 made fast enough for chess: it searches deeper and deeper until its time runs out, remembers positions it has already seen, tries the most promising moves first and keeps looking at captures past its depth limit. The panel shows how its choice changes depth after depth; switch a technique off and watch how much shallower it searches in the same time.

## What to try

Play against the engine or watch two engines play; switch its techniques off and see how much shallower it searches, or set it against plain minimax, a greedy or a random player.

## Controls

- Left click a piece, then a marked square: move it (human player)
- Right panel: human or engine for each side, time per move, the engine's techniques on and off
- Take back, flip the board, new game
- G: AI debug view (the engine's last decision and the line it expects)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Full chess rules (castling, en passant, promotion, check, every draw rule) on a mailbox board with Zobrist hashing, checked with perft against the standard counts. The engine is the same alpha-beta search scaled up: iterative deepening on a time budget, a transposition table, move ordering (table move, most valuable victim first, killer and history moves), a quiescence search over captures, check extensions and an opening book of main lines. It thinks on a background thread, except in WebGL. Turning move ordering off costs it about 30 times more positions at the same depth. Three simpler players measure it: random moves, a greedy player that looks one move ahead, and plain minimax with no pruning to a fixed depth, which looks at about 40 times more positions than the engine at depth 4 from the start position. Each one beats the one before it every game, and the engine beats them all.

## Tests

`AICookbook.Chess.Tests`: Perft counts of six standard positions; make/unmake and the incremental hash; FEN and algebraic notation; checkmate, stalemate, repetition, fifty moves and insufficient material; the engine finds mates and avoids losing captures thanks to the quiescence search; ordering and the table save positions; two engines finish a legal game; random, greedy and minimax players: legal moves, mate in one, greedy falls for a defended pawn that minimax avoids, minimax looks at the whole tree, greedy beats random and minimax beats greedy.

## Code

- [`Proyecto/Assets/12_Chess`](../../Proyecto/Assets/12_Chess): scenes, scripts and tests of this demo (assembly `AICookbook.Chess`).

---

← [11 · Self-Driving Cars](11-self-driving-cars.md) · [All demos](README.md) · [13 · Camper · Goal-Oriented Action Planning](13-camper-goal-oriented-action-planning.md) →
