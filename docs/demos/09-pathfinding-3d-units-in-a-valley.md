# 09 · Pathfinding 3D · Units in a Valley

**Pathfinding** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Five units cross a valley of roads, mud, hills and a river. Move the flag or the obstacles and watch them find a new way.](../media/clips/PF_GridPathfinding.gif)

Five units cross a valley of roads, mud, hills and a river. Move the flag or the obstacles and watch them find a new way.

## What to watch

The grid is built by scanning the scene, so dragging a rock changes it. The Cost view shows why the units stick to roads and keep away from walls; Search shows how much A* explores compared with Dijkstra. Raise the turn distance and the units cut their corners in curves.

## What to try

Move the flag or drag the obstacles; the grid is rescanned and every unit finds a new path, follows it in curves and slows down at the end. On the 2D grid, draw walls and mud and compare how many cells each algorithm expands.

## Controls

- Left click: move the flag (drag it to keep moving)
- Left drag a rock, tree or wall: move it  ·  Click a unit: select it
- Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom
- Right panel: view, algorithm, unit radius, cost blur, slope limit and turn distance
- G: AI debug view (cost and g, h and f of the cell under the mouse)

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

← [08 · Flocking Boids](08-flocking-boids.md) · [All demos](README.md) · [09 · Pathfinding 2D · A* · Dijkstra · Greedy](09-pathfinding-2d-a-dijkstra-greedy.md) →
