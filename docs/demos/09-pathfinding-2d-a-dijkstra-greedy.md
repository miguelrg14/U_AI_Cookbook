# 09 · Pathfinding 2D · A* · Dijkstra · Greedy

**Pathfinding** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Watch three search algorithms explore a grid you can edit, and compare how much work each one does.](../media/clips/PF_Grid2D.gif)

Watch three search algorithms explore a grid you can edit, and compare how much work each one does.

## What to watch

The three algorithms are the same loop with a different priority: Dijkstra expands the cheapest cell so far, Greedy the one that looks closest to the goal and A* adds both. In 'Swamp' Greedy wades through the mud; in 'Trap' compare how many cells A* and Dijkstra expand to find the same path.

## What to try

Move the flag or drag the obstacles; the grid is rescanned and every unit finds a new path, follows it in curves and slows down at the end. On the 2D grid, draw walls and mud and compare how many cells each algorithm expands.

## Controls

- Right panel: map, algorithm, heuristic, diagonals and animation
- Left drag: walls  ·  Shift + left drag: mud  ·  Right drag: erase
- Drag the green and yellow cells: move start and goal
- G: AI debug view (g, h and f of the cell under the mouse)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A*, Dijkstra and greedy best-first are one best-first search with a different priority, on a binary heap, run in a 3D valley. The grid is filled by scanning the scene with physics queries: a ray finds the ground or a bridge deck, and a capsule as wide as the units finds the obstacles, so dragging a rock only needs a new scan. Roads, grass, mud and slopes cost differently, cliffs and water are blocked, and the costs are blurred so paths keep away from walls. Units queue their path requests, keep only the turns of each path and follow it with turn boundaries, so they cut corners in curves and slow down before the goal. A second, 2D version shows the bare algorithms on a grid you draw yourself, expansion by expansion. Tests check against Dijkstra on random weighted grids that A* with an admissible heuristic always finds the cheapest path while expanding no more cells, that Manhattan with diagonals breaks that guarantee, and that every unit of the valley can reach the goal.

## Tests

`AICookbook.Pathfinding.Tests`: Binary heap, blocked cells and costs, cost blur, corner cutting, nearest free cell, path validity, no-path cases, A* and Dijkstra agree on random weighted grids, path simplification, turn boundaries and path following, every unit of the valley can reach the goal, what each preset map of the 2D grid is meant to show.

## Code

- [`Proyecto/Assets/09_Pathfinding`](../../Proyecto/Assets/09_Pathfinding): scenes, scripts and tests of this demo (assembly `AICookbook.Pathfinding`).

## References

- Hart, Nilsson and Raphael, "A Formal Basis for the Heuristic Determination of Minimum Cost Paths" (1968): A* in demo 09.

---

← [09 · Pathfinding 3D · Units in a Valley](09-pathfinding-3d-units-in-a-valley.md) · [All demos](README.md) · [10 · Rabbits & Foxes](10-rabbits-foxes.md) →
