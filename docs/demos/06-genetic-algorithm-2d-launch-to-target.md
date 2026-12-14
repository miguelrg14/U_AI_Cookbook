# 06 · Genetic Algorithm 2D · Launch to Target

**Genetic Algorithms** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A whole population of shots fires at once and evolves, generation after generation, until it lands in the target.](../media/clips/GA_LaunchTarget.gif)

A whole population of shots fires at once and evolves, generation after generation, until it lands in the target.

## What to watch

Each shot is two genes, angle and speed. The wall stops the flat shots and the roof the high ones, so only a narrow band of arcs gets in. Watch the white dots on the search-space map gather on the green band, and the diversity fall as they do. Move the target and the population has to find its way again.

## What to try

The whole population fires at once; move the target or the wall and watch it adapt on the fitness map.

## Controls

- Left click: move the target
- Right click: move and resize the wall
- Panel: operators, mutation, population, wind

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A problem-independent real-coded GA (tournament, roulette or truncation selection, blend or uniform crossover, gaussian mutation, elitism) learns to lob a ball over a wall and under a roof. The panel maps the whole search space with the population on it, so selection, convergence and lost diversity are visible. A 3D version puts five black-box optimizers behind one ask/tell interface and races them on the same cannon, now aimed in turn, elevation and speed, with wind and a yard whose walls and roof leave only a thin band of good shots: random search as the baseline, the GA, differential evolution (DE/rand/1/bin), particle swarm and CMA-ES (Hansen's default settings, Jacobi eigendecomposition). Tests check that every optimizer stays inside the search space and never loses its best, that differential evolution never replaces a member with a worse one, that every learner beats random search, and that CMA-ES solves a rotated ill-conditioned valley the GA and the swarm cannot.

## Tests

`AICookbook.GeneticAlgorithms.Tests`: Population, selection, crossover (including a BLX-α regression test), mutation ranges, a full run that must improve the population; ask/tell contract of the five optimizers, CMA-ES on a rotated ellipsoid, every target spot of the 3D cannon reachable and hit by every learner; no shot goes through a wall or the roof between two steps; the obstacles can be moved, resized and removed.

## Code

- [`Proyecto/Assets/06_GeneticAlgorithms`](../../Proyecto/Assets/06_GeneticAlgorithms): scenes, scripts and tests of this demo (assembly `AICookbook.GeneticAlgorithms`).

---

← [06 · Optimizers 3D · GA · DE · PSO · CMA-ES](06-optimizers-3d-ga-de-pso-cma-es.md) · [All demos](README.md) · [07 · Q-Learning & SARSA in a Maze](07-q-learning-sarsa-in-a-maze.md) →
