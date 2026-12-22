# 24 · Warehouse Robots

**Multi-Agent Pathfinding** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Up to 220 robots share corridors one robot wide. Compare each one for itself, booked routes and robots that push.](../media/clips/MAPF_Warehouse.gif)

Up to 220 robots share corridors one robot wide. Compare each one for itself, booked routes and robots that push.

## What to watch

Blue robots go for a box, orange ones take it to a station, and red ones have not moved for six beats. The floor turns red where they wait.

## What to try

Let each one go for itself until nothing moves, then change to pushing: the same robots get out of the same jam. Raise the number of robots with reservations and find the point where planning ahead stops paying.

## Controls

- 1, 2, 3: how the robots agree
- Click on a robot: follow it and see its route
- Right mouse: turn the view · Wheel: zoom
- V: where they wait · L: every route · P: pause · R: restart

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Everybody moves at once, one cell per beat, and two robots can never share a cell or swap places. *Each its own* follows the shortest way and waits. *Reservations* is cooperative A* with a window: robots plan one after another over cells and beats, booking each cell for the beat they will be in it, and everybody plans again every five beats in another order, those blocked first. *Pushing* is PIBT: only the next beat is decided; whoever has waited longest chooses first, and those in its way inherit its priority and have to move out, pushing others if needed. Boxes delivered in 1,000 beats, mean of four floors with 538 free cells:

| Robots | Each its own | Reservations | Pushing |
|---|---|---|---|
| 20 | 88 | 338 | 318 |
| 60 | 55 | 868 | 766 |
| 100 | 40 | 1209 | 1054 |
| 150 | 33 | 1013 | 1272 |
| 200 | 24 | 540 | 1378 |

Planning ahead wins while there is room. Beyond that, robots find no free way within their 16 beats, stay where they are and break the plans of the rest. Pushing never needed a move cancelled, and planning a beat for 200 robots took it 0.12 ms against 0.43.

## Tests

`AICookbook.MultiAgentPathfinding.Tests`: Every shelf and station can be reached; nobody crashes or swaps places with any planner; pushing never asks for a move that has to be cancelled; alone, everybody takes the shortest way; a train of robots moves at once and a swap stops those behind; agreeing delivers over five times more than each its own; reservations win with 100 robots and pushing with 200; pushing undoes a jam; robots can come and go.

## Code

- [`Proyecto/Assets/24_MultiAgentPathfinding`](../../Proyecto/Assets/24_MultiAgentPathfinding): scenes, scripts and tests of this demo (assembly `AICookbook.MultiAgentPathfinding`).

## References

- David Silver, "Cooperative Pathfinding" (AIIDE 2005): the reservations over space and time of demo 24.
- Okumura, Machida, Défago and Tamura, "Priority Inheritance with Backtracking for Iterative Multi-agent Path Finding" (2019): PIBT, the pushing of demo 24.

---

← [23 · Hex · Monte Carlo Tree Search](23-hex-monte-carlo-tree-search.md) · [All demos](README.md) · [25 · Travellers · Rule-Based Dialogue](25-travellers-dialogue-rules.md) →
