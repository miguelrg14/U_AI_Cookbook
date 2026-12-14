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
            new DemoInfo("09", "A* · Dijkstra · Greedy", "Pathfinding",
                "Watch three search algorithms explore a grid you can edit, and compare how much work each one does.",
                "PF_GridPathfinding",
                new[] { "Right panel: map, algorithm, heuristic, diagonals and animation",
                        "Left drag: walls  ·  Shift + left drag: mud  ·  Right drag: erase",
                        "Drag the green and yellow cells: move start and goal",
                        "G: AI debug view (g, h and f of the cell under the mouse)" },
                "The three algorithms are the same loop with a different priority: Dijkstra expands the cheapest cell so far, " +
                "Greedy the one that looks closest to the goal and A* adds both. In 'Swamp' Greedy wades through the mud; " +
                "in 'Trap' compare how many cells A* and Dijkstra expand to find the same path."),

            new DemoInfo("01", "Zombie Infection", "Behaviour Trees",
                "Citizens flee and zombies chase the closest target they detect. Click a citizen to infect it.",
                "BT_ZombieInfection",
                new[] { "Left click on a citizen: infect it", DebugView, FreeCamera },
                "Zombies chase the closest citizen in range and citizens run away from the closest zombie. " +
                "With nobody around, both wander. Every citizen a zombie touches becomes a zombie too."),

            new DemoInfo("03", "Predator & Prey", "Finite State Machines",
                "The same scenario driven by state machines, with visual feedback of the current state of each agent.",
                "FSM_Hunting",
                new[] { DebugView, FreeCamera },
                "The icon above each agent is its current state. Compare it with demo 02: here behaviour only changes " +
                "through explicit transitions. Prey also watch each other, so when one escapes nearby ones panic."),

            new DemoInfo("10", "Rabbits & Foxes", "Utility AI",
                "Animals score every action from their hunger, thirst, tiredness and danger, and do the best one.",
                "UAI_Ecosystem",
                new[] { "Right panel: needs and action scores of the selected animal, population and settings",
                        "Left click: select an animal",
                        "G: AI debug view (where every animal is going)" },
                "Nothing is scripted: each action has considerations (inputs passed through response curves) that are multiplied " +
                "into a score. Select a rabbit and watch drinking overtake eating as its thirst grows, or fleeing win the moment " +
                "a fox appears. Raise the metabolism or add foxes to see the population react."),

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
                "Hunters and prey decide whether to chase, flee, wander or rest depending on stamina and distance.",
                "DT_Hunting",
                new[] { DebugView, FreeCamera },
                "The icon above each agent is the action its decision tree picked this frame. " +
                "Watch the stamina bars: an agent that runs out of stamina must rest until it is full again, " +
                "which gives the prey a chance to escape."),

            new DemoInfo("05", "Connect Four · Minimax, Negamax, Aspiration", "Adversarial Search",
                "Choose human or AI players and pit the search algorithms against each other.",
                "Minimax_ConnectFour",
                new[] { "Right panel: human or AI for each side, search depth and the cost of every decision", "Left click on a column: drop a piece (human player)",
                        "G: AI debug view (chosen column, score, positions searched and time)" },
                "The three AIs search the same game tree and reach the same decisions; what changes is the cost. " +
                "Minimax explores every move, Negamax with alpha-beta skips branches that cannot change the result " +
                "(it searches deeper with far fewer positions) and Aspiration bets on a narrow score window. " +
                "Press G during an AI vs AI game to compare how many positions each one visits."),

            new DemoInfo("11", "Self-Driving Cars", "Neuroevolution",
                "Cars driven by small neural networks learn to race around a circuit through selection, crossover and mutation.",
                "NE_SelfDrivingCars",
                new[] { "Right panel: generation, network of the leader, evolution settings and speed",
                        "New track: test the population on a circuit it has never seen",
                        "G: AI debug view (the sensors of every car)" },
                "The first generation drives at random and crashes. The networks of the cars that got furthest are crossed and " +
                "mutated to make the next one, and within a few generations they complete laps. Watch the leader's network: " +
                "its inputs are the five sensors and its outputs the steering and the throttle."),

            new DemoInfo("07", "Q-Learning & SARSA in a Maze", "Reinforcement Learning",
                "Q-Learning and SARSA learn by trial and error which way to go; watch the values spread from the goal.",
                "RL_GridWorld",
                new[] { "Right panel: map, algorithm, parameters and speed", "Left click on a cell: wall on/off",
                        "Right click: move the goal  ·  Shift + click: move the start" },
                "Each cell's colour is the value learned for it and the arrows are the best action found so far. " +
                "The values spread backwards from the goal episode after episode until the cyan path is the shortest one. " +
                "In 'Cliff walking', compare both algorithms: Q-Learning learns the risky path along the edge and " +
                "SARSA a safer one, because it accounts for its own exploration."),

            new DemoInfo("06", "Launch to Target", "Genetic Algorithms",
                "A population of shots evolves through selection, crossover and mutation until it hits the target.",
                "GA_LaunchTarget",
                new[] { "Space: shoot with the best individual found so far" },
                "Every shot is an individual: two angles and a strength. After each generation the best ones are selected, " +
                "crossed and mutated, so shots land closer and closer to the target."),

            new DemoInfo("04", "Perlin Noise Terrain", "Procedural Generation",
                "A terrain mesh generated at runtime using Perlin noise.",
                "PCG_ProceduralGeneration",
                new[] { FreeCamera },
                "The mesh is built vertex by vertex when the scene starts: a grid whose heights come from Perlin noise, " +
                "joined into triangles. Fly close to see its shape."),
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
            "Pathfinding" or "Steering Behaviours" => "Moving",
            "Behaviour Trees" or "Finite State Machines" or "Utility AI" or "Decision Trees" => "Deciding",
            "Adversarial Search" or "Reinforcement Learning" or "Genetic Algorithms" or "Neuroevolution" => "Searching & learning",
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
