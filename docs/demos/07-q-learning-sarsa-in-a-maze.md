# 07 · Q-Learning & SARSA in a Maze

**Reinforcement Learning** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Q-Learning, SARSA and two variants learn by trial and error which way to go; watch the values spread from the goal.](../media/clips/RL_GridWorld.gif)

Q-Learning, SARSA and two variants learn by trial and error which way to go; watch the values spread from the goal.

## What to watch

Each cell's colour is the value learned for it and the arrows are the best action found so far. The values spread backwards from the goal episode after episode until the cyan path is the shortest one. In 'Cliff walking', compare both algorithms: Q-Learning learns the risky path along the edge and SARSA a safer one, because it accounts for its own exploration. Expected SARSA learns the safe path faster; Double Q-Learning splits its estimates in two tables and learns more slowly.

## What to try

Draw walls, move the goal and watch the values spread from it.

## Controls

- Right panel: map, algorithm, parameters and speed
- Left click on a cell: wall on/off
- Right click: move the goal  ·  Shift + click: move the start

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Tabular Q-Learning, SARSA, Expected SARSA and Double Q-Learning on an editable grid, with a value heatmap, the greedy policy, a learning curve and live α/γ/ε controls. The cliff-walking map reproduces the textbook result (Sutton & Barto, example 6.6): Q-Learning learns the shortest path along the edge, while SARSA learns a safer route and earns more reward while it keeps exploring. Expected SARSA takes the same safe route but averages over the exploring policy instead of sampling one next action, so it learns it faster and with less noise. Double Q-Learning keeps two tables, one to pick the next action and one to value it, which removes the maximization bias of Q-Learning at the cost of learning more slowly.

## Tests

`AICookbook.ReinforcementLearning.Tests`: Grid world rules, the Q-Learning update, the shortest path through the maze, and the cliff-walking result; the Expected SARSA expectation under ε-greedy, its safe path on the cliff with more reward than Q-Learning; Double Q-Learning acting on the average of its two tables and finding the shortest way out of the maze.

## Code

- [`Proyecto/Assets/07_ReinforcementLearning`](../../Proyecto/Assets/07_ReinforcementLearning): scenes, scripts and tests of this demo (assembly `AICookbook.ReinforcementLearning`).

---

← [06 · Genetic Algorithm 2D · Launch to Target](06-genetic-algorithm-2d-launch-to-target.md) · [All demos](README.md) · [08 · Flocking Boids](08-flocking-boids.md) →
