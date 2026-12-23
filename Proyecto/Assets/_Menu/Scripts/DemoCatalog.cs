// Miguel Rodríguez Gallego
namespace AICookbook.Menu
{
    /// <summary>
    ///     Data shown for each demo in the main menu and in its in-demo help panel.
    /// </summary>
    public readonly struct DemoInfo
    {
        public readonly string Number;
        public readonly string Title;
        public readonly string Technique;
        public readonly string Description;
        public readonly string Scene;
        /// <summary> Controls available in the demo, one per line </summary>
        public readonly string[] Controls;
        /// <summary> What the viewer should pay attention to </summary>
        public readonly string WhatToWatch;

        public DemoInfo(string number, string title, string technique, string description, string scene,
                        string[] controls, string whatToWatch)
        {
            Number = number;
            Title = title;
            Technique = technique;
            Description = description;
            Scene = scene;
            Controls = controls;
            WhatToWatch = whatToWatch;
        }
    }

    /// <summary>
    ///     Single place to register the demos. Scene names must match the scenes in Build Profiles.
    /// </summary>
    public static class DemoCatalog
    {
        public const string MenuScene = "MainMenu";

        const string FreeCamera = "Space: toggle free camera (WASD + mouse, Shift to go faster)";
        const string DebugView = "G: AI debug view (detection ranges, targets and current decision)";

        public static readonly DemoInfo[] Demos =
        {
            // Ordered by importance: the techniques games use every day first, then search and learning methods
            new DemoInfo("09", "Pathfinding 3D · Units in a Valley", "Pathfinding",
                "Five units cross a valley of roads, mud, hills and a river. Move the flag or the obstacles and watch them find a new way.",
                "PF_GridPathfinding",
                new[] { "Left click: move the flag (drag it to keep moving)",
                        "Left drag a rock, tree or wall: move it  ·  Click a unit: select it",
                        "Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom",
                        "Right panel: view, algorithm, unit radius, cost blur, slope limit and turn distance",
                        "G: AI debug view (cost and g, h and f of the cell under the mouse)" },
                "The grid is built by scanning the scene, so dragging a rock changes it. The Cost view shows why the units " +
                "stick to roads and keep away from walls; Search shows how much A* explores compared with Dijkstra. " +
                "Raise the turn distance and the units cut their corners in curves."),

            new DemoInfo("09", "Pathfinding 2D · A* · Dijkstra · Greedy", "Pathfinding",
                "Watch three search algorithms explore a grid you can edit, and compare how much work each one does.",
                "PF_Grid2D",
                new[] { "Right panel: map, algorithm, heuristic, diagonals and animation",
                        "Left drag: walls  ·  Shift + left drag: mud  ·  Right drag: erase",
                        "Drag the green and yellow cells: move start and goal",
                        "G: AI debug view (g, h and f of the cell under the mouse)" },
                "The three algorithms are the same loop with a different priority: Dijkstra expands the cheapest cell so far, " +
                "Greedy the one that looks closest to the goal and A* adds both. In 'Swamp' Greedy wades through the mud; " +
                "in 'Trap' compare how many cells A* and Dijkstra expand to find the same path."),

            new DemoInfo("01", "Zombie Infection", "Behaviour Trees",
                "Citizens and zombies decide with behaviour trees: watch each node succeed, fail or keep running as the outbreak spreads.",
                "BT_ZombieInfection",
                new[] { "Left click a citizen: infect it", "Right click an agent: show its tree in the panel", DebugView, FreeCamera },
                "Citizens run from zombies until they are out of breath; then the Escape branch fails and they stop to recover, " +
                "which is when zombies catch them. A zombie that loses a citizen goes to where it last saw it before wandering again. " +
                "In the panel, the higher a branch is in its tree, the sooner it gets its chance."),

            new DemoInfo("03", "Predator & Prey", "Finite State Machines",
                "The same hunt driven by state machines: watch the state diagram of a hunter and a prey change live.",
                "FSM_Hunting",
                new[] { "Right click an agent: show its state machine in the panel", DebugView, FreeCamera },
                "The filled circle is the current state and the bright arrows are the transitions it checks this frame; " +
                "under the diagram, each condition turns green when it holds. Compare it with demo 02: here behaviour only " +
                "changes through explicit transitions. Prey also watch each other, so when one flees nearby ones panic."),

            new DemoInfo("10", "Rabbits & Foxes", "Utility AI",
                "Animals score every action from their hunger, thirst, tiredness and danger, and do the best one.",
                "UAI_Ecosystem",
                new[] { "Right panel: needs and action scores of the selected animal, population and settings",
                        "Left click: select an animal",
                        "G: AI debug view (where every animal is going)" },
                "Nothing is scripted: each action has considerations (inputs passed through response curves) that are multiplied " +
                "into a score. Select a rabbit and watch drinking overtake eating as its thirst grows, or fleeing win the moment " +
                "a fox appears. Raise the metabolism or add foxes to see the population react."),

            new DemoInfo("13", "Camper · Goal-Oriented Action Planning", "GOAP",
                "A camper plans its own way to stay warm, fed and rested from actions with preconditions, effects and costs.",
                "GOAP_Camp",
                new[] { "Right panel: needs, current plan, the search behind it and buttons that change the world",
                        "Left drag: move a site (walking is part of every plan's cost)",
                        "G: AI debug view (what the camper is doing)" },
                "Nobody wrote the sequence 'take the axe, chop wood, light the fire'. A* finds it by chaining actions whose " +
                "effects meet the next one's preconditions. Take the axe away and the camper gathers branches instead; break the " +
                "rod and it picks berries; let the rain put the fire out and it plans again from where it stands."),

            new DemoInfo("14", "Crowds · Flow Fields & ORCA", "Flow Fields",
                "Hundreds of agents cross the map on flow fields and keep out of each other's way with ORCA.",
                "FF_Crowds",
                new[] { "Left drag: paint walls, mud or open ground (choose the brush in the panel)",
                        "Right click: move the goal of the group shown",
                        "Right panel: map, avoidance, number of agents, speed and what to show",
                        "G: AI debug view (what one agent wants and what it does)" },
                "One search from the goal costs as much as one A* path, and then every agent on the map knows its way: press " +
                "'Compare' to see how much 400 A* searches would cost. Paint a wall across the crowd and it turns at once. " +
                "Switch the avoidance: with none the agents walk through each other, with separation they jostle, with ORCA " +
                "they slip past each other and queue at the door."),

            new DemoInfo("15", "Guards · Perception & Stealth", "Perception",
                "Guards that see, hear and remember hunt an intruder, then share a map of where it could be hiding and search it.",
                "Stealth_Guards",
                new[] { "WASD or arrows: take control of the intruder (Shift to run)",
                        "Left click: throw a stone to draw the guards",
                        "Right panel: autopilot, the guards' senses, search time and what to show",
                        "G: AI debug view (the state and awareness of the first guard)" },
                "A guard is not sure at once: seeing you fills its awareness, faster up close or when you run, and it goes from " +
                "patrolling to suspicious to chasing, calling the others. Break the line of sight and the purple map shows where " +
                "you could be: it spreads every moment and is wiped wherever a guard looks, so the search goes to the places " +
                "nobody has checked. Hide in a bush, or throw a stone to send them the wrong way."),

            new DemoInfo("16", "Skirmish · Influence Maps", "Influence Maps",
                "Two sides fight over five points and decide with influence maps: who controls each cell, where the front runs, where to stand.",
                "IM_Skirmish",
                new[] { "Left click: select a unit (its path and the positions it weighed)",
                        "Right drag: build or knock down walls",
                        "Right panel: the map shown, its reach and momentum, and each use of it",
                        "G: AI debug view (what the selected unit is doing)" },
                "Switch between influence, tension and vulnerability: the first shows who holds the ground, the last only lights " +
                "up where both sides are strong. Select a unit near a point to see the cells its tactical query scored. Wall off " +
                "a route and watch the influence and the paths go round. Turn off safe paths and units walk across enemy ground."),

            new DemoInfo("17", "Kitchen · HTN Planning", "HTN",
                "A cook plans with a hierarchical task network: each job breaks down into smaller ones until only actions are left.",
                "HTN_Kitchen",
                new[] { "Right panel: add orders, then empty the fridge, break the grill or smash the plates",
                        "Right panel: the plan, step by step, and every method the planner tried to find it",
                        "G: AI debug view (the cook's current step)" },
                "The cook knows how each job is done, in order of preference: a patty is grilled, or the grill cleaned first, " +
                "or it is fried on the stove. Break the grill mid-order and the next step fails its check, so the cook plans " +
                "again and fries it. In the tree, red methods were tried and given up: the planner backed up to the next one."),

            new DemoInfo("18", "Survivor · AI Director", "AI Director",
                "A director paces the enemies by the survivor's intensity: build up to a peak, then a rest, whatever the survivor's skill.",
                "Director_Run",
                new[] { "Right panel: AI director or fixed timer, the survivor's skill and the director's knobs",
                        "Right panel: hurt the survivor or send a mob, and watch the director answer",
                        "G: AI debug view (the phase, intensity and health)" },
                "Damage and close kills raise the survivor's intensity; calm lowers it. The director sends waves out of sight " +
                "until it peaks, then sends nothing until the survivor has rested, and sizes the next wave by what the last one " +
                "cost. Set the skill low, then high, with each pacer: the timer overwhelms one and bores the other."),

            new DemoInfo("19", "Agent · Navigation Mesh", "Navigation Mesh",
                "A navigation mesh built from scratch: triangulate the free space, merge it into convex polygons, then A* and the funnel.",
                "NavMesh_Agent",
                new[] { "Left click: a new goal for the agent",
                        "Drag an obstacle to move it  ·  Right click: turn it (the mesh is rebuilt at once)",
                        "Right panel: triangles or polygons, Delaunay flips, the agent's radius, what to show",
                        "G: AI debug view (the agent's polygon and corner)" },
                "The obstacles grow by the agent's radius, so its centre can be treated as a point. The free space is cut " +
                "into triangles and merged into convex polygons; A* picks which polygons to cross and the funnel pulls the " +
                "line through their shared edges tight. Compare it with the path through the middles and with the shortest of all."),

            new DemoInfo("20", "Squad · Coordinated Tactics", "Squad Tactics",
                "Four soldiers take a position as one: support pins the defenders down while the flankers go round the sandbags.",
                "Squad_Assault",
                new[] { "Right panel: coordinated squad or every soldier on its own",
                        "Switch suppressing fire or bounding overwatch off to see what each is worth",
                        "Show the danger map and the spots the squad reads from the ground",
                        "Fight 40 battles of each in the background and compare",
                        "G: AI debug view (what each soldier is doing)" },
                "The squad moves up in formation out of reach, then splits. The support pair bounds forward from cover to " +
                "cover, one moving while the other covers, and keeps every defender's head down with suppressing fire. Only " +
                "then do the flankers go round, by the least dangerous way, to where the sandbags no longer protect them."),

            new DemoInfo("25", "Travellers · Rule-Based Dialogue", "Dialogue Rules",
                "Four travellers talk about what happens to them. Each line has conditions, and the most particular one that fits is heard.",
                "DR_Travellers",
                new[] { "Click on a traveller: ouch",
                        "1: rain  ·  2: wolves  ·  3: break or mend the bridge  ·  4, 5, 6: find food, coins or bones",
                        "Right panel: who wins, the facts behind the last line and the lines that lost",
                        "P: pause  ·  R: start again",
                        "G: AI debug view (how many lines were looked at)" },
                "Nobody chooses the special lines: they win because they ask for more. Break the bridge before they reach it, or hurt " +
                "somebody at night with wolves around, and see what they say. Then choose Only the event, as many games do, and count " +
                "how often they say something out of place."),

            new DemoInfo("26", "Duel · Adaptive Opponent", "Player Modelling",
                "A fencer that learns your habits as you fight, plays against them, and can hold back to keep the fight even.",
                "AO_Duel",
                new[] { "A, S, D: strike, parry or feint",
                        "Right panel: who fights on the left, and how good the opponent wants to be",
                        "V: show or hide what it expects  ·  P: pause  ·  R: start again",
                        "G: AI debug view (what it expects and what that is worth)" },
                "Several simple habits guess what comes next, and those that were right lately are listened to. Watch the yellow bars " +
                "below the bridge grow as it gets to know somebody. Then fight it yourself: people find it hard to be random. " +
                "Changing is the hard one, since it must forget what it had learned."),

            new DemoInfo("27", "Village · Smart Objects", "Smart Objects",
                "Twelve people with needs in a village where each object says what it gives. Put a new one and they use it: nobody has to be told.",
                "SO_Village",
                new[] { "Click on somebody, or Tab: what they were offered and what it was worth",
                        "1 to 8 and click: put something new  ·  Right click: take it away",
                        "P: pause  ·  R: start again",
                        "G: AI debug view (what the chosen one is doing)" },
                "Nobody has a timetable, and yet they sleep at night, work when the purse is light and gather where there is somebody already. " +
                "Take the well away and see who suffers. Then make them forget the clock when they choose and watch how well they are " +
                "go down: a good thing far away is not such a good thing."),

            new DemoInfo("28", "Ant Colony · Stigmergy", "Swarm Intelligence",
                "Hundreds of ants find food and agree on the shortest way with nothing but the scent they leave on the floor.",
                "ACO_Ants",
                new[] { "1 to 4 and left drag: food, wall, dig, wipe  ·  Wheel: size",
                        "Right drag: wipe the scent  ·  Tab: what one ant smells",
                        "T: ants that cannot smell  ·  V: hide the scents",
                        "P: pause  ·  R: start again",
                        "G: AI debug view (what the chosen ant is doing)" },
                "Each ant smells three spots ahead and turns to the strongest. In Two bridges they start on both and in half a minute they are all on the short one. Build a wall across it: the road fades, and another one grows on the long bridge. Then make them unable to smell and see how little comes home."),

            new DemoInfo("29", "Round the World · Routes on a Planet", "Pathfinding on a Sphere",
                "Shortest ways on a round world: from hexagon to hexagon, and then a string pulled tight. Forty ships live on it, and somebody works out where to dig a canal.",
                "PR_Planet",
                new[] { "Click: go there  ·  Right click: start here  ·  Drag: turn the world  ·  Wheel: nearer",
                        "1, 2, 3: route, dig, raise land",
                        "C: where would a canal help the most?",
                        "V: what the search looked at  ·  L: lanes  ·  Tab: follow a ship",
                        "R: another world  ·  G: AI debug view (where the chosen ship goes)" },
                "The white line goes from cell to cell and the orange one is the same way pulled tight: it touches the coast only at its corners. Change what the search goes by and see how little of the world it needs to look at. Then ask for a canal and watch the ships find out."),

            new DemoInfo("30", "Chess Problems · A Composer of Mates", "Problem Composition",
                "A program that invents chess problems. It moves men about until White has one way, and only one, to force mate, and then keeps looking for something more beautiful. Solve what it finds, or see how far a knight can go.",
                "CP_Problems",
                new[] { "Drag a man, or click it and click where it goes",
                        "1, 2, 3: mate in one, two or three  ·  N: next  ·  C: compose a new one",
                        "I: hint  ·  Z: take back  ·  S: solution",
                        "Tab: the knight page  ·  Click a square: block it or put a guard  ·  T: knight's tour",
                        "G: AI debug view (the threat, or what the composer is trying)" },
                "Ask it to compose and watch the board: most of what it tries is worthless, then a position has a single solution, and from there it only gets better. Then try the obvious move in a problem and see how Black gets out."),

            new DemoInfo("31", "The Bell Warden", "Behaviour Trees",
                "A duel against a great keeper of bells whose behaviour tree you watch thinking: what it does, what it refused and why, and what it has noticed about you.",
                "BW_Warden",
                new[] { "WASD: move  ·  Space: roll  ·  J / left click: light blow  ·  K / right click: heavy",
                        "L or Shift: block (just in time: parry)  ·  E: drink",
                        "Tab: who plays (you or a bot)  ·  P: pause  ·  , and . : step  ·  R: again",
                        "Click a node: force it  ·  Right click: forbid it  ·  Drag the strip: go back",
                        "T: tree panel  ·  B: lab  ·  G: AI debug view (what the boss sees)" },
                "The bot plays; watch the lit branch move and the rings of the cooldowns run out. Switch off Wind-ups or Budget and see the fight stop being fair. Press Tab to take the sword, roll always to one side and it starts aiming there. The lab runs thousands of fights and shows what each of these is worth."),

            new DemoInfo("08", "Flocking Boids", "Steering Behaviours",
                "Boids that only see their neighbours form a flock. Tune each rule live, unleash a predator or lead them with the mouse.",
                "SB_Flocking",
                new[] { "Right panel: mode, weight of each rule, speed and number of boids",
                        "Left click: select a boid  ·  Right click: obstacle on/off",
                        "G: AI debug view (neighbours and every force acting on the selected boid)" },
                "Nobody leads the flock: each boid adds up three forces, separation (keep its distance), alignment " +
                "(fly like its neighbours) and cohesion (stay with them). Set one weight to zero to see what it contributes. " +
                "In Predator mode the hunter aims where its prey will be, not where it is, and the flock splits and joins again."),

            new DemoInfo("02", "Predator & Prey", "Decision Trees",
                "Hunters and prey answer a tree of yes/no questions every frame: see the path each one takes, live.",
                "DT_Hunting",
                new[] { "Right click an agent: show its tree in the panel", DebugView, FreeCamera },
                "The panel highlights the questions asked this frame, their answers and the action they lead to; the icon " +
                "above each agent is that action. Watch the stamina bars: an agent that runs out of stamina must rest " +
                "until it is full again, which gives the prey a chance to escape."),

            new DemoInfo("05", "Connect Four · Minimax to a Game Engine", "Adversarial Search",
                "Choose human or AI players and pit the search algorithms against each other.",
                "Minimax_ConnectFour",
                new[] { "Right panel: human or AI for each side, search depth or time per move and the cost of every decision",
                        "Engine: switch the transposition table, move ordering and opening book on and off",
                        "Left click on a column: drop a piece (human player)",
                        "G: AI debug view (chosen column, score, positions searched and time)" },
                "The three AIs search the same game tree and reach the same decisions; what changes is the cost. " +
                "Minimax explores every move, Negamax with alpha-beta skips branches that cannot change the result " +
                "(it searches deeper with far fewer positions) and Aspiration bets on a narrow score window. " +
                "The Engine adds what game engines use: iterative deepening on a time budget, a transposition table, " +
                "move ordering and an opening book, and shows how its decision settles depth after depth."),

            new DemoInfo("12", "Chess Engine", "Game Tree Search",
                "Play chess against an engine that thinks in real time, or watch two engines play each other.",
                "Chess_Engine",
                new[] { "Left click a piece, then a marked square: move it (human player)",
                        "Right panel: human or engine for each side, time per move, the engine's techniques on and off",
                        "Take back, flip the board, new game",
                        "G: AI debug view (the engine's last decision and the line it expects)" },
                "The engine is the Minimax of demo 05 made fast enough for chess: it searches deeper and deeper until its time " +
                "runs out, remembers positions it has already seen, tries the most promising moves first and keeps looking at " +
                "captures past its depth limit. The panel shows how its choice changes depth after depth; switch a technique " +
                "off and watch how much shallower it searches in the same time."),

            new DemoInfo("11", "Self-Driving Cars", "Neuroevolution",
                "Cars driven by small neural networks learn to race around a circuit through selection, crossover and mutation.",
                "NE_SelfDrivingCars",
                new[] { "Right panel: generation, network of the leader, evolution settings and speed",
                        "New track: test the population on a circuit it has never seen",
                        "G: AI debug view (the sensors of every car)" },
                "The first generation drives at random and crashes. The networks of the cars that got furthest are crossed and " +
                "mutated to make the next one, and within a few generations they complete laps. Watch the leader's network: " +
                "its inputs are the five sensors and its outputs the steering and the throttle."),

            new DemoInfo("21", "Digit Reader · Backpropagation", "Neural Networks",
                "A network written from scratch learns to read digits in front of you by backpropagation. Then draw one yourself.",
                "NN_Backpropagation",
                new[] { "Left drag on the canvas: draw a digit  ·  Right click or C: clear it",
                        "Right panel: digits or points, network, activation, optimiser, learning rate and speed",
                        "In Points, left or right drag: add orange or blue points",
                        "P: pause  ·  R: restart with other weights" },
                "It starts answering at random and reads 9 out of 10 digits after a few seconds. The small pictures are what each " +
                "neuron of the first layer looks for; the blue and orange map under the canvas shows which strokes convinced it. " +
                "In Points, watch the straight borders of the first layer combine into curves in the next ones."),

            new DemoInfo("22", "Rocket Landing · PPO", "Deep Reinforcement Learning",
                "Rockets learn to land by trial and error with an actor and a critic, both neural networks written from scratch.",
                "DRL_RocketLanding",
                new[] { "Click on the ground: move the pad",
                        "F: fly one yourself (arrows or WAD: engine and turn)",
                        "Right panel: algorithm, wind and training time",
                        "V: what the critic expects from each place  ·  P: stop training  ·  R: restart",
                        "G: AI debug view (speed of each rocket and how sure it is)" },
                "At first they fall like stones. Within a minute or so most of them land, and the sky shows what the critic has " +
                "learned: green where it expects a landing. Then add wind: they don't know about it and miss, until they learn again. " +
                "Compare PPO with the two simpler algorithms it comes from."),

            new DemoInfo("23", "Hex · Monte Carlo Tree Search", "Game Tree Search",
                "A player that only knows the rules of Hex finishes the game at random thousands of times and plays what wins most.",
                "MCTS_Hex",
                new[] { "Click on a cell: play there, taking over the side to move",
                        "Right panel: who plays each colour, games per move and size of the board",
                        "T: where it looks  ·  E: the game it expects  ·  V: who ends up with each cell",
                        "U: undo  ·  P: pause  ·  R: new game",
                        "G: AI debug view (games spent on each cell and size of the tree)" },
                "Red joins left and right, Blue joins top and bottom. The strip below the board is the tree: each block is a move, " +
                "as wide as the games spent on it, with the replies under it. See how it narrows as the search makes up its mind. " +
                "Then click on a cell and try to beat it."),

            new DemoInfo("24", "Warehouse Robots", "Multi-Agent Pathfinding",
                "Up to 220 robots share corridors one robot wide. Compare each one for itself, booked routes and robots that push.",
                "MAPF_Warehouse",
                new[] { "1, 2, 3: how the robots agree", "Click on a robot: follow it and see its route",
                        "Right mouse: turn the view  ·  Wheel: zoom",
                        "V: where they wait  ·  L: every route  ·  P: pause  ·  R: restart",
                        "G: AI debug view (what the robot is doing and who pushes whom)" },
                "Start with each one for itself and see the jams grow until nothing moves. Then change to pushing: the same robots in " +
                "the same jam get out of it. With 100 robots booking routes delivers most; with 200 there is no room to plan and " +
                "pushing wins."),

            new DemoInfo("07", "Q-Learning & SARSA in a Maze", "Reinforcement Learning",
                "Q-Learning, SARSA and two variants learn by trial and error which way to go; watch the values spread from the goal.",
                "RL_GridWorld",
                new[] { "Right panel: map, algorithm, parameters and speed", "Left click on a cell: wall on/off",
                        "Right click: move the goal  ·  Shift + click: move the start" },
                "Each cell's colour is the value learned for it and the arrows are the best action found so far. " +
                "The values spread backwards from the goal episode after episode until the cyan path is the shortest one. " +
                "In 'Cliff walking', compare both algorithms: Q-Learning learns the risky path along the edge and " +
                "SARSA a safer one, because it accounts for its own exploration. Expected SARSA learns the safe path faster; " +
                "Double Q-Learning splits its estimates in two tables and learns more slowly."),

            new DemoInfo("06", "Optimizers 3D · GA · DE · PSO · CMA-ES", "Evolutionary Optimization",
                "Five optimizers race to aim a cannon at a target in a walled yard, learning only how close each shot got.",
                "GA_Optimizers3D",
                new[] { "Left drag: move the yard with the target, or the high wall  ·  Left click on the far side: put the target there",
                        "Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom",
                        "Right panel: the race, each optimizer's settings, the obstacles, wind, shots per round and speed",
                        "G: AI debug view (the selected optimizer's best shot)" },
                "All five get the same number of shots per round. Random search rarely hits; the genetic algorithm gets close fast; " +
                "differential evolution and the swarm keep improving; CMA-ES reshapes its cloud of shots to the narrow band that scores. " +
                "Move the target or the wall, raise the wall or take the roof away, and watch who adapts and who has to start over."),

            new DemoInfo("06", "Genetic Algorithm 2D · Launch to Target", "Genetic Algorithms",
                "A whole population of shots fires at once and evolves, generation after generation, until it lands in the target.",
                "GA_LaunchTarget",
                new[] { "Left click: move the target", "Right click: move and resize the wall", "Panel: operators, mutation, population, wind" },
                "Each shot is two genes, angle and speed. The wall stops the flat shots and the roof the high ones, so only " +
                "a narrow band of arcs gets in. Watch the white dots on the search-space map gather on the green band, and " +
                "the diversity fall as they do. Move the target and the population has to find its way again."),
        };

        /// <summary>
        ///     Groups shown in the menu, in order. Each demo goes in the group of its technique.
        /// </summary>
        public static readonly string[] Categories = { "Moving", "Deciding", "Searching & learning", "Generating" };

        /// <summary> One line under each group name in the menu </summary>
        public static string CategoryBlurb(string category) => category switch
        {
            "Moving" => "How agents find their way and move together",
            "Deciding" => "How an agent chooses what to do next",
            "Searching & learning" => "Planning ahead and learning from experience",
            _ => "Building the world itself",
        };

        public static string CategoryOf(DemoInfo demo) => demo.Technique switch
        {
            "Pathfinding" or "Multi-Agent Pathfinding" or "Steering Behaviours" or "Flow Fields" or "Navigation Mesh" or "Swarm Intelligence" or "Pathfinding on a Sphere" => "Moving",
            "Behaviour Trees" or "Finite State Machines" or "Utility AI" or "Decision Trees" or "GOAP" or "Perception" or "Influence Maps" or "HTN" or "AI Director" or "Squad Tactics" or "Dialogue Rules" or "Player Modelling" or "Smart Objects" => "Deciding",
            "Adversarial Search" or "Game Tree Search" or "Reinforcement Learning" or "Genetic Algorithms" or "Evolutionary Optimization" or "Neuroevolution" or "Neural Networks" or "Deep Reinforcement Learning" or "Problem Composition" => "Searching & learning",
            _ => "Generating",
        };

        /// <summary>
        ///     Demo registered for <paramref name="scene"/>, if any
        /// </summary>
        public static bool TryGet(string scene, out DemoInfo demo)
        {
            foreach (var d in Demos)
            {
                if (d.Scene == scene)
                {
                    demo = d;
                    return true;
                }
            }
            demo = default;
            return false;
        }
    }
}
