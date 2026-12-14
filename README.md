# AI Cookbook

[![CI](https://github.com/miguelrg14/U_AI_Cookbook/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_AI_Cookbook/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Eleven classic game AI techniques implemented in Unity (C#), all in one project and all launched from one menu: behaviour trees, decision trees, state machines, procedural generation, adversarial search, genetic algorithms, reinforcement learning, steering behaviours, pathfinding, utility AI and neuroevolution.

### ▶ [Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/)

![The main menu and a few seconds of each demo](docs/media/menu.gif)

## Demos

| # | Technique | Demo | What to try |
|---|-----------|------|-------------|
| 01 | Behaviour Trees | Zombie infection | Click a citizen to infect it and watch the infection spread |
| 02 | Decision Trees | Predator & prey | Watch the prey's stamina decide between fleeing, watching and resting |
| 03 | Finite State Machines | Predator & prey | Same scenario as 02, driven by states and transitions instead |
| 04 | Procedural Generation | Perlin noise terrain | A terrain mesh built vertex by vertex at runtime |
| 05 | Minimax · Negamax α-β · Aspiration | Connect Four | Pit the algorithms against each other and press **G** to compare positions searched and time |
| 06 | Genetic Algorithms | Launch to target | Shots evolve through selection, crossover and mutation until they hit |
| 07 | Q-Learning · SARSA | Maze and cliff walking | Draw walls, move the goal and watch the values spread from it |
| 08 | Steering Behaviours | Flocking | Change the weight of each boid rule live, unleash a predator or lead the flock with the mouse |
| 09 | A* · Dijkstra · Greedy | Grid pathfinding | Draw walls and mud, then compare how many cells each algorithm expands and what its path costs |
| 10 | Utility AI | Rabbits and foxes | Select an animal and watch its needs and dangers change the score of every action |
| 11 | Neuroevolution | Self-driving cars | Neural networks evolve until the cars complete laps; then try them on a new track |

Every demo has a help panel (**H**) explaining what is happening and its controls, an AI debug view (**G**) showing each agent's current decision, detection ranges and target, and **Esc** to return to the menu.

| 01 · Behaviour trees | 02 · Decision trees |
|---|---|
| ![Zombies chase the citizens and the infection spreads](docs/media/01_behaviour_trees.gif) | ![A hunter chases the prey, which flees or rests depending on its stamina](docs/media/02_decision_trees.gif) |
| **03 · Finite state machines** | **04 · Procedural generation** |
| ![The same predator and prey scenario driven by state machines](docs/media/03_state_machines.gif) | ![A terrain mesh generated with Perlin noise](docs/media/04_procedural_generation.jpg) |
| **05 · Minimax, Negamax α-β, Aspiration** | **06 · Genetic algorithms** |
| ![Two search algorithms play Connect Four against each other](docs/media/05_minimax.gif) | ![Generations of shots evolve until they hit the target](docs/media/06_genetic_algorithms.gif) |
| **07 · Q-Learning and SARSA** | **08 · Steering behaviours** |
| ![The agent learns the maze and the values spread from the goal](docs/media/07_reinforcement_learning.gif) | ![Boids flock around the obstacles](docs/media/08_steering_behaviours.png) |
| **09 · A\*, Dijkstra and Greedy** | **10 · Utility AI** |
| ![A* finds the way around a cup-shaped wall, with the expanded cells in blue](docs/media/09_pathfinding.png) | ![Rabbits and foxes choose what to do from their needs, with the AI debug view on](docs/media/10_utility_ai.png) |
| **11 · Neuroevolution** | |
| ![Evolved cars race around the circuit, showing their sensors and the network of the leader](docs/media/11_neuroevolution.png) | |

The longer demos are sped up: Connect Four ×4, genetic algorithms ×3 and reinforcement learning ×5.

## Highlights

- **Adversarial search (05).** Minimax, Negamax with alpha-beta pruning and aspiration windows share one board model and one symmetric evaluation function. Tests check that all three pick a move with the same value on random positions, and that alpha-beta searches far fewer positions to get it.
- **Reinforcement learning (07).** Tabular Q-Learning and SARSA on an editable grid, with a value heatmap, the greedy policy, a learning curve and live α/γ/ε controls. The cliff-walking map reproduces the textbook result (Sutton & Barto, example 6.6): Q-Learning learns the shortest path along the edge, while SARSA learns a safer route and earns more reward while it keeps exploring.
- **Steering behaviours (08).** Reynolds' boids from scratch: seek, flee, arrive, pursuit, wander, obstacle avoidance and the three flocking rules, combined as weighted forces. A spatial grid keeps the neighbour search linear, so a few hundred boids run in the browser on the CPU. The debug view breaks down every force acting on the selected boid.
- **Pathfinding (09).** A*, Dijkstra and greedy best-first are one best-first search with a different priority, on a binary heap. The search can be animated one expansion at a time, and tests check against Dijkstra on random grids that A* with an admissible heuristic always finds the cheapest path while expanding no more cells, and that Manhattan with diagonals breaks that guarantee.
- **Utility AI (10).** Each action is a set of considerations (an input through a response curve) multiplied into a score, with the compensation factor for actions with many considerations and inertia against dithering. The panel shows why the selected animal does what it does.
- **Neuroevolution (11).** A small feed-forward network (6-6-2, tanh) drives each car from five distance sensors; a genetic algorithm with elitism, tournament selection, uniform crossover and gaussian mutation evolves the weights. No training data and no gradients.
- **Shared agent architecture (01–03).** The three agent demos are built from the same pieces: stats, a two-range target detector with hysteresis so agents don't flicker between behaviours, a motor and a wander routine. Only the decision layer changes between them (behaviour tree, decision tree or state machine).
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace. Demos only depend on `AICookbook.Shared`, never on each other.
- **Tested and built automatically.** EditMode tests run on every push with GitHub Actions ([GameCI](https://game.ci)), and pushes to `main` build the WebGL player and publish it to GitHub Pages.

## How to run

**In the browser:** [miguelrg14.github.io/U_AI_Cookbook](https://miguelrg14.github.io/U_AI_Cookbook/) (desktop browser, keyboard and mouse).

**In Unity:**

1. Open the `Proyecto/` folder with Unity Hub (Unity 6000.7.0f1).
2. Open `Assets/_Menu/Scenes/MainMenu.unity` and press Play.

## Tests

Window → General → Test Runner → EditMode → Run All.

| Assembly | Covers |
|----------|--------|
| `AICookbook.Shared.Tests` | Target detection ranges and hysteresis with real colliders, agent movement |
| `AICookbook.Minimax.Tests` | Connect Four rules; the search takes wins and blocks losses; Minimax, Negamax and Aspiration agree; alpha-beta visits fewer positions |
| `AICookbook.GeneticAlgorithms.Tests` | Population, selection, crossover (including a BLX-α regression test), mutation ranges, and a full run that must improve the population |
| `AICookbook.ReinforcementLearning.Tests` | Grid world rules, the Q-Learning update, the shortest path through the maze, and the cliff-walking result |
| `AICookbook.Pathfinding.Tests` | Binary heap, corner cutting, path validity, no-path cases, A* and Dijkstra agree on random grids, what each preset map is meant to show |
| `AICookbook.UtilityAI.Tests` | Response curves, scoring with veto and compensation, inertia, the decisions of rabbits and foxes, needs, deaths, hunting and a long run where the rabbits survive |
| `AICookbook.Neuroevolution.Tests` | Network maths and genome layout, elitism, mutation rate, evolution on a toy problem, track geometry and sensors, and a race where later generations drive further |
| `AICookbook.SteeringBehaviours.Tests` | Each steering behaviour and flocking rule, force and speed limits, the spatial grid against brute force, and whole-flock runs (stays in its area, aligns, the predator catches boids, same seed gives the same result) |

## Project structure

```
Proyecto/                       Unity project
  Assets/
    _Menu/                      Main menu, demo catalog, help panel and navigation
    _Shared/                    Code and art reused by several demos
      Scripts/Camera/           Free camera
      Scripts/DecisionSystem/   Actions, conditions, decision trees and state machines
      Scripts/Agents/           EntityStats, TargetDetectorBase, TwoRangeTargetDetector, AgentMotor, WanderRoutine
      Scripts/Debug/            AI debug view (G) and GL line drawing
      Scripts/UI/               Resolution-independent scale for IMGUI overlays
    01_BehaviourTrees/ ...      One folder per demo: scenes, scripts, prefabs, art and tests
Documentacion/                  Original course reports (Spanish) and the original console version of 07
.github/workflows/ci.yml        Tests, WebGL build and GitHub Pages deploy
```

```
AICookbook.Menu                   ─┐
AICookbook.BehaviourTrees         ─┤
AICookbook.DecisionTrees          ─┤
AICookbook.FiniteStateMachines    ─┼─►  AICookbook.Shared
AICookbook.Minimax                ─┤
AICookbook.ReinforcementLearning  ─┤
AICookbook.SteeringBehaviours     ─┤
AICookbook.Pathfinding            ─┤
AICookbook.UtilityAI              ─┤
AICookbook.Neuroevolution         ─┘

AICookbook.ProceduralGeneration, AICookbook.GeneticAlgorithms: standalone
```

**Adding a demo:** create its folder with its own `.asmdef` (referencing `AICookbook.Shared` if needed), add its scene to the Build Profile scene list and register it in `Assets/_Menu/Scripts/DemoCatalog.cs`.

## Background

These demos started as assignments for the game AI course of my degree in game design and development. For this portfolio I merged them into one project and reworked them:

- Rewrote the Connect Four search. The original never simulated the opponent's replies, and its evaluation function was not symmetric between players.
- Fixed a bug in the BLX-α crossover interval of the genetic algorithm.
- Fixed decision tree bugs: a hunter condition that always returned false, and the wrong prey being removed after a kill.
- Ported the reinforcement learning assignment from a console application to an interactive Unity demo and added SARSA next to Q-Learning.
- Extracted the code the demos had in common into a shared assembly, and added the menu, help panels, debug view, tests and CI.

## Credits

- **Decision system** (`_Shared/Scripts/DecisionSystem`): framework provided by the course for the decision tree and state machine assignments.
- **Connect Four base** (board and game manager): Martín Pérez Villabrille, as credited in the source files.
- **[SimpleJSON](https://github.com/Bunny83/SimpleJSON)** by Markus Göbel (Bunny83), MIT License.
- **Steering behaviours (08)**: inspired by [Sebastian Lague's Boids](https://github.com/SebLague/Boids) (MIT) and Craig Reynolds' [Steering Behaviors For Autonomous Characters](https://www.red3d.com/cwr/steer/). The implementation is my own.
- **Utility AI (10)**: considerations, response curves and the compensation factor follow Dave Mark's talks ("Building a Better Centaur", GDC 2015). The scenario is inspired by Sebastian Lague's Ecosystem project; the implementation is my own.
- **Kenvector Future font** by [Kenney](https://kenney.nl), CC0.
- **Sound effects** (06) from [SoundBible.com](https://soundbible.com): "40 Smith Wesson 8x Gunshot" by Mike Koenig and "Battle Axe Swing".

Everything else: Miguel Rodríguez Gallego, [MIT License](LICENSE).


## Publishing to itch.io

`.github/workflows/publish-itch.yml` uploads the game to itch.io with [butler](https://itch.io/docs/butler/) on every push to main (the GitHub Pages web build) and for releases, if you make any (or by hand from **Actions > Publish to itch.io**). Every file of the release goes to its channel (web build -> `html5`, Windows -> `windows`, Linux -> `linux`, APK -> `android`).

One-time setup in **Settings > Secrets and variables > Actions**:

- Secret `BUTLER_API_KEY`: an API key from https://itch.io/user/settings/api-keys
- Variable `ITCH_GAME`: the itch.io page as `user/game`, e.g. `miguel-rg14/ai-cookbook`

