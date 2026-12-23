# 29 · Round the World · Routes on a Planet

**Pathfinding on a Sphere** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Shortest ways on a round world: from hexagon to hexagon, and then a string pulled tight.](../media/clips/PR_Planet.gif)

Shortest ways on a round world: from hexagon to hexagon, and then a string pulled tight.

## What to watch

The white line goes from cell to cell and the orange one is the same way pulled tight. The colour on the sea is what the search looked at, from green to pink. The pink dots are the canal it proposes.

## What to try

Change what the search goes by. Ask for a canal, dig it, and see the ships that were far from it change their course. Close a strait by raising land. Then let somebody go on foot across the mountains.

## Controls

- Click: go there · Right click: start here · Drag: turn the world · Wheel: nearer
- 1, 2, 3: route, dig, raise land · C: where would a canal help the most?
- V: what the search looked at · L: lanes · Tab: follow a ship
- R: another world

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

The ball is an icosahedron with each side cut in 40 parts. Each point is a cell with six neighbours, except the twelve corners, which have five. To know in which cell a point is, it walks from a nearby cell to the neighbour that is closest, until none is closer.

**The search** is A* from cell to cell. What changes is the guess of what is left:

| Guess | Cells looked at, between ports |
|---|---|
| None (Dijkstra) | about 5,600 |
| The arc in a straight line | about 1,400 |
| What the ports know | about 80 |

The last one is called *landmarks*. If a port is 5 from here and 9 from there, there are at least 4 between them, whatever is in the way. It never promises too much, so the way found is still the shortest. These are means of 30 searches in each of six worlds.

**The string.** A way made of hexagons zigzags. Every pair of cells on it is tried with an arc of a great circle, and the best set of corners is chosen; then each corner tries the cells around it. Between ports it takes off about 7%. For those who walk, an arc is worth the ground it crosses, so it does not cut over a mountain.

**The canal.** Every strip of land up to seven cells wide with the sea at both sides is a candidate. The distances from each port to both shores are known, so what it would save is a sum, without digging. In six worlds the best one saved between 1.8% and 10.6% of all the sailing, and once dug the real saving was the promised one.

## Tests

`AICookbook.PlanetRoutes.Tests`: The ball is hexagons and twelve pentagons, with the neighbours in order; every point is in its nearest cell; with nothing in the way the route is a great circle with no corners; the three guesses find ways of the same length and each looks at less than the one before; the pulled string is shorter and touches land at most at the very edge of a cell; those on foot go around a mountain; a canal saves what it promises; ships arrive, stay on the water and find a new way when the ground changes.

## Code

- [`Proyecto/Assets/29_PlanetRoutes`](../../Proyecto/Assets/29_PlanetRoutes): scenes, scripts and tests of this demo (assembly `AICookbook.PlanetRoutes`).

## References

- Andrew Goldberg and Chris Harrelson, "Computing the Shortest Path: A* Search Meets Graph Theory" (2005): the landmarks of demo 29.
- Sebastian Lague, "Sphere Pathfinding" (2019): the idea of finding ways on a planet. The code is our own.

---

← [28 · Ant Colony · Stigmergy](28-ant-colony.md) · [All demos](README.md) · [30 · Chess Problems · A Composer of Mates](30-chess-problems.md) →
