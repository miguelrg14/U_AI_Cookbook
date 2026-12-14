# AI Cookbook

[![CI](https://github.com/miguelrg14/U_AI_Cookbook/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_AI_Cookbook/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Twelve game AI demos implemented in Unity (C#), all in one project and all launched from one menu: behaviour trees, decision trees, state machines, procedural generation, adversarial search, a chess engine, genetic algorithms, reinforcement learning, steering behaviours, pathfinding, utility AI and neuroevolution.

### ▶ [Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/)

![The main menu: demos grouped by what their technique is for, with a preview of the one under the mouse](docs/media/menu.png)

## Demos

| # | Technique | Demo | What to try |
|---|-----------|------|-------------|
| 01 | Behaviour Trees | Zombie infection | Infect a citizen and watch each node of the trees succeed, fail or keep running as the outbreak spreads |
| 02 | Decision Trees | Predator & prey | Right click an agent to follow the yes/no path its tree takes every frame |
| 03 | Finite State Machines | Predator & prey | Same hunt as 02, with the live state diagram and the conditions of every transition |
| 04 | Noise · Cellular automata · Wave function collapse | Three map generators | Switch generator, turn its knobs and step it to see how each one builds a map |
| 05 | Minimax · Negamax α-β · Aspiration · game engine · MCTS | Connect Four | Pit the algorithms against each other, then give the engine a time budget and switch its techniques on and off; MCTS plays without an evaluation |
| 06 | Genetic Algorithms | Launch to target (2D) | The whole population fires at once; move the target or the wall and watch it adapt on the fitness map |
| 06 | Evolutionary Optimization | Optimizers 3D | Random search, a GA, differential evolution, particle swarm and CMA-ES race to aim a cannon in 3D, with wind and a walled yard; drag the wall and the yard, raise the wall or take the roof away |
| 07 | Q-Learning · SARSA · Expected SARSA · Double Q-Learning | Maze and cliff walking | Draw walls, move the goal and watch the values spread from it |
| 08 | Steering Behaviours | Flocking | Change the weight of each boid rule live, unleash a predator or lead the flock with the mouse |
| 09 | A* · Dijkstra · Greedy | Units crossing a 3D valley, and a 2D grid | Move the flag or drag the obstacles; the grid is rescanned and every unit finds a new path, follows it in curves and slows down at the end. On the 2D grid, draw walls and mud and compare how many cells each algorithm expands |
| 10 | Utility AI | Rabbits and foxes | Select an animal and watch its needs and dangers change the score of every action |
| 11 | Neuroevolution | Self-driving cars | Neural networks evolve until the cars complete laps; then try them on a new track |
| 12 | Game tree search | Chess engine | Play against the engine or watch two engines play; switch its techniques off and see how much shallower it searches, or set it against plain minimax, a greedy or a random player |
| 13 | Goal-Oriented Action Planning | Camper | Take the axe away, break the fishing rod or put out the fire and watch the camper plan a new way to stay warm, fed and rested; drag the sites to change what the walk costs |
| 14 | Flow fields · ORCA | Crowds | Hundreds of agents cross the map on flow fields; paint walls and mud and watch the crowd turn, and compare no avoidance, separation and ORCA |
| 15 | Perception · Occupancy maps | Guards | Sneak past guards that see, hear and remember (or let the autopilot do it); break their line of sight and watch them search the places you could be; throw a stone to send them the wrong way |
| 16 | Influence maps · Tactical queries | Skirmish | Switch between the influence, tension and vulnerability maps of two sides fighting over five points; select a unit to see the positions it weighed, wall off a route, or turn each use of the maps off |
| 17 | Hierarchical task networks | Kitchen | Order dishes, then empty the fridge, break the grill or smash the plates mid-order and watch the cook plan again; the tree shows every method the planner tried and which ones it gave up |
| 18 | AI director | Survivor | Watch the director build the enemies up to a peak and then let the survivor rest; make the survivor weak or strong and compare with a fixed timer, or hurt it and send a mob yourself |
| 19 | Navigation mesh · Funnel | Agent | Click a goal and watch the path cross the convex polygons of the mesh and get pulled tight; drag and turn the obstacles and the mesh is rebuilt at once; compare with the path through the middles and the shortest path of all |
| 20 | Squad tactics | Squad | Watch four soldiers take a position as one: support pins the defenders down while the flankers go round the sandbags; switch suppressing fire or bounding overwatch off, or let every soldier fight on its own, and fight 40 battles of each in the background to compare |

Every demo has a help panel (**H**) explaining what is happening and its controls, an AI debug view (**G**) showing each agent's current decision, detection ranges and target, and **Esc** to return to the menu.

| 01 · Behaviour trees | 02 · Decision trees |
|---|---|
| ![Zombies chase the citizens while the panel shows the behaviour tree of one of each](docs/media/01_behaviour_trees.png) | ![Hunters chase the prey while the panel highlights the path through each decision tree](docs/media/02_decision_trees.png) |
| **03 · Finite state machines** | **04 · Procedural generation** |
| ![The same hunt driven by state machines, with the live state diagrams in the panel](docs/media/03_state_machines.png) | ![A road network half built by wave function collapse](docs/media/04_procedural_generation.png) |
| **05 · Adversarial search** | **06 · Genetic algorithms** |
| ![Minimax and Negamax play Connect Four, with the cost of each decision in the panel](docs/media/05_adversarial_search.png) | ![A generation of shots arcs over the wall into the target, with the fitness map and chart in the panel](docs/media/06_genetic_algorithms.png) |
| **07 · Q-Learning and SARSA** | **08 · Steering behaviours** |
| ![The agent learns the maze and the values spread from the goal](docs/media/07_reinforcement_learning.gif) | ![Boids flock around the obstacles](docs/media/08_steering_behaviours.png) |
| **09 · Pathfinding** | **10 · Utility AI** |
| ![Five units follow their paths across the valley, over the bridges and through the gap in the wall](docs/media/09_pathfinding.png) | ![Rabbits and foxes choose what to do from their needs, with the AI debug view on](docs/media/10_utility_ai.png) |
| **11 · Neuroevolution** | **12 · Chess engine** |
| ![Evolved cars race around the circuit, showing their sensors and the network of the leader](docs/media/11_neuroevolution.png) | ![Two engines play the Caro-Kann, with the depth-by-depth search and the expected line in the panel](docs/media/12_chess.png) |

The reinforcement learning clip is sped up ×5.

## Highlights

- **Procedural generation (04).** Three generators on one panel, each written from scratch: fractal Perlin noise cut into biomes (every cell is computed alone), a cave-carving cellular automaton (every cell copies its neighbours) and wave function collapse with 16 road tiles (each choice rules out what can't fit next to it, so every road ends up connected). Tests check that WFC always finishes with a consistent map and that the automaton removes isolated cells.
- **Adversarial search (05).** Minimax, Negamax with alpha-beta pruning and aspiration windows share one board model and one symmetric evaluation function. Tests check that all three pick a move with the same value on random positions, and that alpha-beta searches far fewer positions to get it. Monte Carlo tree search (UCT) plays without any evaluation function: it learns from thousands of random games and grows its tree unevenly, deep along the promising columns; with 20,000 games per move it holds its own against Negamax at depth 6, and the panel shows how often it tried each column and how often it won from there.
  On top of them, a small game engine adds iterative deepening on a time budget, a Zobrist-hashed transposition table, move ordering (best move from the table, killer moves, history) and an opening book. The book was generated offline by the engine itself. The panel shows how its decision settles depth after depth. Tests check that it still matches plain Negamax and that each technique saves positions.
- **Chess engine (12).** Full chess rules (castling, en passant, promotion, check, every draw rule) on a mailbox board with Zobrist hashing, checked with perft against the standard counts. The engine is the same alpha-beta search scaled up: iterative deepening on a time budget, a transposition table, move ordering (table move, most valuable victim first, killer and history moves), a quiescence search over captures, check extensions and an opening book of main lines. It thinks on a background thread, except in WebGL. Turning move ordering off costs it about 30 times more positions at the same depth. Three simpler players measure it: random moves, a greedy player that looks one move ahead, and plain minimax with no pruning to a fixed depth, which looks at about 40 times more positions than the engine at depth 4 from the start position. Each one beats the one before it every game, and the engine beats them all.
- **Reinforcement learning (07).** Tabular Q-Learning, SARSA, Expected SARSA and Double Q-Learning on an editable grid, with a value heatmap, the greedy policy, a learning curve and live α/γ/ε controls. The cliff-walking map reproduces the textbook result (Sutton & Barto, example 6.6): Q-Learning learns the shortest path along the edge, while SARSA learns a safer route and earns more reward while it keeps exploring. Expected SARSA takes the same safe route but averages over the exploring policy instead of sampling one next action, so it learns it faster and with less noise. Double Q-Learning keeps two tables, one to pick the next action and one to value it, which removes the maximization bias of Q-Learning at the cost of learning more slowly.
- **Steering behaviours (08).** Reynolds' boids from scratch: seek, flee, arrive, pursuit, wander, obstacle avoidance and the three flocking rules. The weighted forces are added in order of priority until the boid's force runs out (obstacles and walls first, then the goal, then the flock), so a strong pull towards the mouse can't drown out the avoidance; and as a hard rule, a boid that still reaches an obstacle is put back on its edge and slides round it. A spatial grid keeps the neighbour search linear, so a few hundred boids run in the browser on the CPU. The debug view breaks down every force acting on the selected boid.
- **Pathfinding (09).** A*, Dijkstra and greedy best-first are one best-first search with a different priority, on a binary heap, run in a 3D valley. The grid is filled by scanning the scene with physics queries: a ray finds the ground or a bridge deck, and a capsule as wide as the units finds the obstacles, so dragging a rock only needs a new scan. Roads, grass, mud and slopes cost differently, cliffs and water are blocked, and the costs are blurred so paths keep away from walls. Units queue their path requests, keep only the turns of each path and follow it with turn boundaries, so they cut corners in curves and slow down before the goal. A second, 2D version shows the bare algorithms on a grid you draw yourself, expansion by expansion. Tests check against Dijkstra on random weighted grids that A* with an admissible heuristic always finds the cheapest path while expanding no more cells, that Manhattan with diagonals breaks that guarantee, and that every unit of the valley can reach the goal.
- **Crowds (14).** One Dijkstra search spreads from the goal over the whole map (the integration field) and every cell points to its cheapest neighbour; agents read their direction from the four nearest cells, blended, so they turn smoothly. A field costs about as much as one A* path, and then serves any number of agents: for 400 agents and two groups, the two fields search over ten times fewer cells than one A* per agent. Each agent then avoids the others with ORCA (optimal reciprocal collision avoidance): every neighbour rules out the velocities that would hit it within 3 s, each side taking half of the effort, and a small linear program picks the allowed velocity closest to the one the field asks for. With 400 agents, ORCA keeps on average under two pairs of agents sinking into each other, against hundreds with no avoidance; a 15% safety margin on the radius is what keeps it so when two crowds meet head-on.
- **GOAP (13).** The camper is given only twelve actions with preconditions, effects and costs; its most urgent need picks the goal, and an A* search over world states (facts as bits of one number, plus where the agent stands) finds the cheapest sequence of actions, the walk to each one included. Nobody wrote "take the axe, chop wood, light the fire": the planner chains them, and finds another way when the world changes (no axe: gather branches; fire lit and a rod at hand: fish and cook instead of picking berries). Before each action the camper checks its preconditions again and plans anew if they no longer hold. The heuristic (cheapest action that sets a missing goal fact, plus the straight walk to it) never overestimates, so A* finds the same plan as uniform cost search while expanding up to about 40% fewer states.
- **Perception and stealth (15).** Each guard sees in a cone, cut by walls and by bushes (someone inside a bush is only seen from close by), feels anyone right next to it, and hears footsteps: running and gravel are loud, and walls halve how far a sound carries. What it senses fills its awareness, faster up close or when the intruder runs, and the awareness drives a state machine: patrol, suspicious (go and look), chase (and call the others, who take its last sighting as theirs) and search. Searching uses an occupancy map (Isla, 2006): the probability of where the intruder is starts at the last sighting, spreads to the neighbouring cells every moment because it may have moved, drops to zero wherever a guard looks and finds nothing, and is scaled back up so it still adds up to one; each guard heads for the likeliest cell, discounted by distance and away from where the others are going, so the search goes into the rooms nobody has checked. The intruder can be played, or left to an autopilot with tactics of its own: its paths go round what the guards can see (a threat map adds to their cost), it waits while the only way on is in plain view, and when chased it runs to the best hiding place nearby, a tactical query that scores cells by the distance to the guards, line of sight and cover.
- **Influence maps (16).** Every unit spreads its strength over the ground it can walk to, fading to nothing at a set walking distance, so influence goes round walls instead of through them; held points add a little of their own. Each update the map moves only part of the way to the new values (momentum), so it remembers where units were a moment ago. From the two sides' maps come influence (ours minus theirs: who holds the ground), tension (ours plus theirs: how much is going on) and vulnerability (tension minus |influence|: high only where both are strong), and the front line runs where influence changes sign. Both sides decide with them: the commander sends units back to a point the enemy closes in on, but only as many as it takes to match the enemy there (with no cap, both sides ended up defending forever), and leaves enemy strongholds alone while there is somewhere weaker to strike; paths pay extra for enemy ground; at a point each unit takes the position a tactical query rates best (cover, own ground, distance, allies already there); and wounded units that are outnumbered fall back to the safest place nearby. Each use can be switched off. I also measured them against a side that just goes to the nearest point it doesn't hold: in this game none of them gives a clear edge (taking firing positions comes closest), because with quick respawns heading for the nearest point is already close to the best plan, so the demo shows the maps rather than a contest.
- **HTN planning (17).** Where GOAP (13) searches for any chain of actions that reaches a goal, an HTN planner is told how each job is done. The root task, "run the kitchen", breaks down into serving an order, which breaks down into preparing the dish, which breaks down into having each ingredient, and so on until only actions are left. Each compound task lists its methods in order of preference (a patty is grilled; or the grill is cleaned first; or it is fried on the stove), and a method only applies when its condition holds in the state the planner has simulated so far. The planner decomposes the tasks in order on a copy of the kitchen, applying each action's effects as it goes, and when a method runs into a dead end further down it backs up and tries the next one: with the grill and the stove both broken, a burger order is given up and the planner moves on to the next order. The cook then carries the plan out, checks each step against the real kitchen before doing it, and plans again when a step can no longer be done or the kitchen changes (a new order, an empty fridge, a broken grill). A plan takes a millisecond or two, and the panel draws the whole decomposition: the method chosen for each task, the ones tried and given up, and the ones whose condition didn't hold.
- **AI director (18).** A survivor bot walks a corridor while enemies rush at it from out of sight, and a director decides when they come, in the way Valve described the director of Left 4 Dead. What the survivor goes through is summed up in its intensity: damage and kills up close raise it, and it falls once nothing has threatened the survivor for a few seconds. The director goes round a cycle: build up (send waves until the intensity peaks), peak (hold off a few seconds), fade (send nothing until the intensity is low and the last enemy is dead) and relax (a quiet stretch, ended by time or by distance walked, with a health kit ahead if the survivor needs one). Two rules of my own size the waves to the survivor: each wave is a little bigger than the last if it cost under 20 health and 30% smaller if it cost more, and a badly hurt survivor gets a rest instead of another wave. Against a timer that sends four enemies every 10 s (and a health kit every 45 s), measured over 16 ten-minute runs at each skill: with a weak survivor the timer averaged 16 deaths and the director under 1; with an average or strong one the timer never pushed the intensity up at all, while the director took every survivor from calm to intense about 12 times in ten minutes, with more kills the better it fought.
- **Navigation mesh (19).** Built from scratch, the way game engines let agents walk 3D levels instead of grids. The obstacles (convex shapes) are grown by the agent's radius, so its centre can be treated as a point. The free space around them is triangulated by ear clipping (each obstacle is first joined to the outer wall by a bridge to a corner it can see, so the floor becomes one polygon), the triangles are improved with Delaunay edge flips (no needless slivers), and then merged into convex polygons (Hertel–Mehlhorn: drop a shared edge whenever what is left is still convex). Inside a convex polygon any two points see each other, so A* only has to choose which polygons to cross, and the funnel algorithm pulls the line through their shared edges tight. A* can only estimate how far a path walks inside each polygon, so it sometimes goes round the wrong end of a wall: with one estimate the pulled path came out 1–3% longer than the true shortest path on average and at worst one and a half to nearly four times as long; measuring the walked distance pulled tight and searching with three different estimates, the result is within 0.2% on average, 95% of paths are exactly the shortest and the worst is 8% longer (400 random paths at each of three agent sizes, checked against the shortest path over the visibility graph). Building the mesh takes a few milliseconds and a path about one, so obstacles can be dragged and the mesh rebuilt every frame.
- **Squad tactics (20).** Four attackers against three defenders behind sandbags, in a village of houses (which hide) and low walls (which only protect a soldier crouched right behind them, against fire coming over the wall). The squad reads the ground the same way the defenders' fire does: a danger map counts, for every cell, how many defenders could shoot at it (less if it is behind cover from them or they are pinned), and every spot is marked as cover to fire from or as a flank, where the sandbags don't protect the defenders. It moves up in formation (each soldier takes the slot that makes the squad walk least), then splits: the support pair bounds forward from cover to cover, one moving while the other covers it, and keeps every defender's head down with suppressing fire (three times the shots, barely aimed). Only then do the flankers go round, by the least dangerous path, and shoot the defenders past their sandbags. Over 200 battles the coordinated squad took the position every time without losing anyone, in 32 s on average; the same four soldiers each fighting on its own (nearest cover, shoot what you can) won 47% of the time, lost about one soldier per battle and took more than three times as long. Taking parts away shows what each is worth: without suppressing fire the squad won 3% of the battles and lost nearly everyone, without bounding overwatch it won 38%. With the defenders shooting three times as well, the coordinated squad still won 97% of battles and the soldiers on their own 8%.
- **Utility AI (10).** Each action is a set of considerations (an input through a response curve) multiplied into a score, with the compensation factor for actions with many considerations and inertia against dithering. The panel shows why the selected animal does what it does.
- **Genetic algorithms (06).** A problem-independent real-coded GA (tournament, roulette or truncation selection, blend or uniform crossover, gaussian mutation, elitism) learns to lob a ball over a wall and under a roof. The panel maps the whole search space with the population on it, so selection, convergence and lost diversity are visible. A 3D version puts five black-box optimizers behind one ask/tell interface and races them on the same cannon, now aimed in turn, elevation and speed, with wind and a yard whose walls and roof leave only a thin band of good shots: random search as the baseline, the GA, differential evolution (DE/rand/1/bin), particle swarm and CMA-ES (Hansen's default settings, Jacobi eigendecomposition). Tests check that every optimizer stays inside the search space and never loses its best, that differential evolution never replaces a member with a worse one, that every learner beats random search, and that CMA-ES solves a rotated ill-conditioned valley the GA and the swarm cannot.
- **Neuroevolution (11).** A small feed-forward network (6-6-2, tanh) drives each car from five distance sensors; a genetic algorithm with elitism, tournament selection, uniform crossover and gaussian mutation evolves the weights. No training data and no gradients.
- **Shared agent architecture (01–03).** The three agent demos are built from the same pieces: stats, a two-range target detector with hysteresis so agents don't flicker between behaviours, a motor and a wander routine. Only the decision layer changes between them (behaviour tree, decision tree or state machine), and each one draws its decision live in the panel: the result of every behaviour tree node, the path through the decision tree, the state diagram with the conditions of each transition.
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
| `AICookbook.Chess.Tests` | Perft counts of six standard positions; make/unmake and the incremental hash; FEN and algebraic notation; checkmate, stalemate, repetition, fifty moves and insufficient material; the engine finds mates and avoids losing captures thanks to the quiescence search; ordering and the table save positions; two engines finish a legal game; random, greedy and minimax players: legal moves, mate in one, greedy falls for a defended pawn that minimax avoids, minimax looks at the whole tree, greedy beats random and minimax beats greedy |
| `AICookbook.Minimax.Tests` | Connect Four rules and turns; every AI takes wins and blocks losses without touching the real board; search beats random play; Minimax, Negamax, Aspiration and the engine agree; alpha-beta, the transposition table and move ordering each visit fewer positions; the engine keeps its time budget; the opening book answers mirrored positions; MCTS takes wins and blocks, plays the column it tried most, favours the centre, beats random play and gets stronger with more games |
| `AICookbook.GeneticAlgorithms.Tests` | Population, selection, crossover (including a BLX-α regression test), mutation ranges, a full run that must improve the population; ask/tell contract of the five optimizers, CMA-ES on a rotated ellipsoid, every target spot of the 3D cannon reachable and hit by every learner; no shot goes through a wall or the roof between two steps; the obstacles can be moved, resized and removed |
| `AICookbook.ReinforcementLearning.Tests` | Grid world rules, the Q-Learning update, the shortest path through the maze, and the cliff-walking result; the Expected SARSA expectation under ε-greedy, its safe path on the cliff with more reward than Q-Learning; Double Q-Learning acting on the average of its two tables and finding the shortest way out of the maze |
| `AICookbook.Pathfinding.Tests` | Binary heap, blocked cells and costs, cost blur, corner cutting, nearest free cell, path validity, no-path cases, A* and Dijkstra agree on random weighted grids, path simplification, turn boundaries and path following, every unit of the valley can reach the goal, what each preset map of the 2D grid is meant to show |
| `AICookbook.FlowFields.Tests` | Integration equals the octile distance on open ground; following the field from any cell reaches the goal downhill and never into a wall; enclosed cells, corner cutting, mud; A* finds the same cost as the field; ORCA: two agents pass head-on without touching and keep their velocity when nothing is in the way; on every map ORCA leaves fewer overlaps than separation and separation fewer than none, every group arrives and nobody ends in a wall; one field per group against one A* per agent |
| `AICookbook.Stealth.Tests` | The level is closed and every coin, the exit and every patrol waypoint can be reached; paths keep clear of walls and go round costly cells; line of sight through walls and bushes; the vision cone, the sense of touch and hiding in a bush; awareness fills faster up close and passes through suspicion; running is heard, walking is not, walls muffle; a guard that spots the intruder calls the others; the occupancy map spreads without losing probability or entering walls, drops what is seen and renormalises the rest; the search finds an intruder hidden in a room, and gives up in time; being caught; the autopilot collects every coin and escapes, and gets past the guards in a full game |
| `AICookbook.InfluenceMaps.Tests` | The field is mirrored and every point can be reached from both bases; influence fades with walking distance, ends at its reach and goes round walls; influence, tension, vulnerability and the front line of two equal forces; momentum moves the map part of the way and lets a trace fade; safe paths spend under half the time on enemy ground for a longer walk; the tactical query picks cover inside the point and spreads units out; a wounded, outnumbered unit falls back to its own ground; the commander defends a threatened point with just enough units and goes round a stronghold; points are only taken uncontested; a full skirmish is fought, points change hands and no unit ends in a wall |
| `AICookbook.Htn.Tests` | The planner takes the first method that applies, backs up to the next one when a method fails further down, reports failure and stops at its decomposition limit, and works on a copy of the state; the burger plan comes out in order; the cook restocks an empty fridge, cleans a dirty grill, fries when the grill is broken, washes a plate when none is clean and uses what it already holds; soup needs two tomatoes; an order that can't be cooked is skipped for the next one; the most urgent order goes first; with no orders it tidies up and then waits; a shift serves its orders end to end, and the cook plans again when the grill breaks or the fridge is emptied under it |
| `AICookbook.Squad.Tests` | Houses block sight and low walls don't; a low wall covers only whoever is right behind it, from the front; paths go round every box; the safest path is longer but less dangerous than the shortest; the danger map is high in the open, low behind cover and nil out of sight; spots tell cover from flank; formations turn with their heading and slots go to whoever walks least; suppression pins at 1 and releases only much later; cover and suppression make hits rarer; battles are repeatable; the squad goes through its plan in order, never moves both support soldiers at once while bounding, and its flankers end up where the sandbags don't help; over 20 battles it beats the soldiers on their own at two levels of defender aim, and falls apart without suppressing fire or without bounding |
| `AICookbook.NavMesh.Tests` | Grown obstacles keep every point within the radius out; a square with a hole is triangulated exactly (area, orientation, triangle count); the default layout's mesh covers the free space exactly at three agent sizes, its polygons are convex and its triangles Delaunay; locating points; the funnel gives a straight line through wide portals and bends exactly at a corner; paths stay in the free space, are never longer than the path through the middles nor shorter than the shortest, and are within 1% of it on average; one estimate alone does worse than three; no path into an obstacle; going round the long wall by its nearer end; obstacles that would touch are rejected; the mesh is rebuilt after an obstacle moves |
| `AICookbook.Director.Tests` | The corridor's length and positions; enemies always appear out of sight, ahead or behind; intensity rises with damage and falls only after a calm spell; the survivor fights off a small group and walks on, is overwhelmed by a mob and gets back up, picks up kits and starts again at the end; the director goes round its phases in order and sends nothing while the survivor rests, makes its waves smaller for a weak survivor and as big as they get for a strong one, and rests a badly hurt survivor with a kit; the timer sends a group every interval; over ten minutes the director keeps the same rises and falls for weak and strong survivors, while the timer overwhelms the weak one and never stretches the strong one |
| `AICookbook.Goap.Tests` | Preconditions and effects; the planner chains actions, takes the cheapest plan rather than the shortest, counts the walk, fails when the goal can't be reached; A* matches uniform cost search with fewer states; the camp's plans with and without the axe, the rod and the fire, and after moving a site; replanning when the world changes under the camper; a long run where no need maxes out |
| `AICookbook.UtilityAI.Tests` | Response curves, scoring with veto and compensation, inertia, the decisions of rabbits and foxes, needs, deaths, hunting and a long run where the rabbits survive |
| `AICookbook.Neuroevolution.Tests` | Network maths and genome layout, elitism, mutation rate, evolution on a toy problem, track geometry and sensors, and a race where later generations drive further |
| `AICookbook.SteeringBehaviours.Tests` | Each steering behaviour and flocking rule, force and speed limits, forces added by priority, boids never entering an obstacle in any mode (even pulled straight at one by the mouse), the spatial grid against brute force, and whole-flock runs (stays in its area, aligns, the predator catches boids, same seed gives the same result) |

## Project structure

```
Proyecto/                       Unity project
  Assets/
    _Menu/                      Main menu, demo catalog, help panel and navigation
    _Shared/                    Code and art reused by several demos
      Scripts/Camera/           Free camera
      Scripts/DecisionSystem/   Actions, conditions and decision trees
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
AICookbook.FiniteStateMachines    ─┤
AICookbook.Minimax                ─┼─►  AICookbook.Shared
AICookbook.ReinforcementLearning  ─┤
AICookbook.SteeringBehaviours     ─┤
AICookbook.Pathfinding            ─┤
AICookbook.UtilityAI              ─┤
AICookbook.Neuroevolution         ─┤
AICookbook.ProceduralGeneration   ─┤
AICookbook.GeneticAlgorithms      ─┤
AICookbook.Chess                  ─┤
AICookbook.Goap                   ─┤
AICookbook.FlowFields             ─┤
AICookbook.Stealth                ─┤
AICookbook.InfluenceMaps          ─┤
AICookbook.Htn                    ─┤
AICookbook.Director               ─┤
AICookbook.NavMesh                ─┤
AICookbook.Squad                  ─┘
```

**Adding a demo:** create its folder with its own `.asmdef` (referencing `AICookbook.Shared` if needed), add its scene to the Build Profile scene list and register it in `Assets/_Menu/Scripts/DemoCatalog.cs`.

## Background

These demos started as assignments for the game AI course of my degree in game design and development. For this portfolio I merged them into one project and reworked them:

- Rewrote Connect Four from scratch: rules, players and the drawn board, and a search that simulates the opponent's replies with a symmetric evaluation function (the original did neither).
- Replaced the framework and assets the course provided with my own code and assets.
- Rebuilt the procedural generation demo (originally a single Perlin noise mesh) as three generators compared side by side, and the genetic algorithm demo as a general GA with a visible population, a fitness map and live operators.
- Rebuilt the zombie infection demo on a real behaviour tree, and made demos 01 to 03 draw their decisions live in the panel.
- Fixed decision tree bugs: a hunter condition that always returned false, and the wrong prey being removed after a kill.
- Ported the reinforcement learning assignment from a console application to an interactive Unity demo and added SARSA next to Q-Learning.
- Extracted the code the demos had in common into a shared assembly, and added the menu, help panels, debug view, tests and CI.

## References

- Craig Reynolds, [Steering Behaviors For Autonomous Characters](https://www.red3d.com/cwr/steer/) (GDC 1999): the steering forces and flocking rules of demo 08.
- Maxim Gumin, [WaveFunctionCollapse](https://github.com/mxgmn/WaveFunctionCollapse) (2016): the algorithm behind the road generator of demo 04 (the implementation here is my own, with simple tiles).
- Hart, Nilsson and Raphael, "A Formal Basis for the Heuristic Determination of Minimum Cost Paths" (1968): A* in demo 09.
- van den Berg, Guy, Lin and Manocha, "Reciprocal n-Body Collision Avoidance" (2011): ORCA in demo 14.
- Elijah Emerson, "Crowd Pathfinding and Steering Using Flow Field Tiles" (Game AI Pro, 2013): flow fields in demo 14.
- Damián Isla, "Probabilistic Target Tracking and Search Using Occupancy Maps" (AI Game Programming Wisdom 3, 2006): the guards' search in demo 15.
- Amanatides and Woo, "A Fast Voxel Traversal Algorithm for Ray Tracing" (1987): line of sight over the grid in demo 15.
- Paul Tozour, "Influence Mapping" (Game Programming Gems 2, 2001): influence, tension and vulnerability maps in demo 16.
- Dana Nau, Yue Cao, Amnon Lotem and Héctor Muñoz-Avila, "SHOP: Simple Hierarchical Ordered Planner" (IJCAI 1999): the ordered, forward task decomposition of demo 17.
- Jeff Orkin, "Three States and a Plan: The A.I. of F.E.A.R." (GDC 2006): squad behaviours such as suppressing fire and flanking, in demo 20.
- Remco Straatman, William van der Sterren and Arjen Beij, "Killzone's AI: Dynamic Procedural Combat Tactics" (GDC 2005): reading cover and danger from the ground, in demo 20.
- Mikko Mononen, "Simple Stupid Funnel Algorithm" (2010): the funnel that pulls paths tight in demo 19.
- Hertel and Mehlhorn, "Fast Triangulation of Simple Polygons" (1983): merging triangles into convex polygons in demo 19.
- David Eberly, "Triangulation by Ear Clipping" (Geometric Tools, 2002): ear clipping with holes joined by bridges in demo 19.
- Michael Booth, "The AI Systems of Left 4 Dead" (AIIDE 2009): the director's intensity and its build up, peak, fade and relax cycle in demo 18.
- Jeff Orkin, "Three States and a Plan: The AI of F.E.A.R." (GDC 2006): goal-oriented action planning, demo 13.
- Dave Mark, "Building a Better Centaur: AI at Massive Scale" (GDC 2015): considerations, response curves and the compensation factor of demo 10.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).


## Publishing to itch.io

`.github/workflows/publish-itch.yml` uploads the game to itch.io with [butler](https://itch.io/docs/butler/) on every push to main (the GitHub Pages web build) and for releases, if you make any (or by hand from **Actions > Publish to itch.io**). Every file of the release goes to its channel (web build -> `html5`, Windows -> `windows`, Linux -> `linux`, APK -> `android`).

One-time setup in **Settings > Secrets and variables > Actions**:

- Secret `BUTLER_API_KEY`: an API key from https://itch.io/user/settings/api-keys
- Variable `ITCH_GAME`: the itch.io page as `user/game`, e.g. `miguel-rg14/ai-cookbook`

