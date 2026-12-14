# 06 · Optimizers 3D · GA · DE · PSO · CMA-ES

**Evolutionary Optimization** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Five optimizers race to aim a cannon at a target in a walled yard, learning only how close each shot got.](../media/clips/GA_Optimizers3D.gif)

Five optimizers race to aim a cannon at a target in a walled yard, learning only how close each shot got.

## What to watch

All five get the same number of shots per round. Random search rarely hits; the genetic algorithm gets close fast; differential evolution and the swarm keep improving; CMA-ES reshapes its cloud of shots to the narrow band that scores. Move the target or the wall, raise the wall or take the roof away, and watch who adapts and who has to start over.

## What to try

Random search, a GA, differential evolution, particle swarm and CMA-ES race to aim a cannon in 3D, with wind and a walled yard; drag the wall and the yard, raise the wall or take the roof away.

## Controls

- Left drag: move the yard with the target, or the high wall  ·  Left click on the far side: put the target there
- Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom
- Right panel: the race, each optimizer's settings, the obstacles, wind, shots per round and speed
- G: AI debug view (the selected optimizer's best shot)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A problem-independent real-coded GA (tournament, roulette or truncation selection, blend or uniform crossover, gaussian mutation, elitism) learns to lob a ball over a wall and under a roof. The panel maps the whole search space with the population on it, so selection, convergence and lost diversity are visible. A 3D version puts five black-box optimizers behind one ask/tell interface and races them on the same cannon, now aimed in turn, elevation and speed, with wind and a yard whose walls and roof leave only a thin band of good shots: random search as the baseline, the GA, differential evolution (DE/rand/1/bin), particle swarm and CMA-ES (Hansen's default settings, Jacobi eigendecomposition). Tests check that every optimizer stays inside the search space and never loses its best, that differential evolution never replaces a member with a worse one, that every learner beats random search, and that CMA-ES solves a rotated ill-conditioned valley the GA and the swarm cannot.

## Tests

`AICookbook.GeneticAlgorithms.Tests`: Population, selection, crossover (including a BLX-α regression test), mutation ranges, a full run that must improve the population; ask/tell contract of the five optimizers, CMA-ES on a rotated ellipsoid, every target spot of the 3D cannon reachable and hit by every learner; no shot goes through a wall or the roof between two steps; the obstacles can be moved, resized and removed.

## Code

- [`Proyecto/Assets/06_GeneticAlgorithms`](../../Proyecto/Assets/06_GeneticAlgorithms): scenes, scripts and tests of this demo (assembly `AICookbook.GeneticAlgorithms`).

---

← [05 · Connect Four · Minimax to a Game Engine](05-connect-four-minimax-to-a-game-engine.md) · [All demos](README.md) · [06 · Genetic Algorithm 2D · Launch to Target](06-genetic-algorithm-2d-launch-to-target.md) →
