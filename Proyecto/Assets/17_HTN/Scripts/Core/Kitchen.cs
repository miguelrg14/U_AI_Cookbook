// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AICookbook.Htn
{
    public enum Station { Pass, Counter, Fridge, Pantry, Board, Grill, Stove, Sink, Shelf }

    public enum Dish { Burger, Salad, Soup }

    public class Order
    {
        public int Id;
        public Dish Dish;
        public float Patience;
    }

    /// <summary> Everything the cook's plans depend on. The planner works on copies of it </summary>
    public class KitchenState : IHtnState<KitchenState>
    {
        public Station At = Station.Counter;
        public List<string> Hands = new List<string>();
        public Dictionary<string, int> Fridge = new Dictionary<string, int>();
        public int CleanPlates = 3, DirtyPlates;
        /// <summary> Patties grilled since the grill was last cleaned; at <see cref="Kitchen.GrillDirtyAfter"/> it is dirty </summary>
        public int GrillUses;
        public bool GrillBroken, StoveBroken;
        public List<Order> Orders = new List<Order>();

        public bool GrillDirty => GrillUses >= Kitchen.GrillDirtyAfter;
        public bool Holding(string item) => Hands.Contains(item);
        public int Stock(string item) => Fridge.TryGetValue(item, out int n) ? n : 0;

        public KitchenState Clone() => new KitchenState
        {
            At = At,
            Hands = new List<string>(Hands),
            Fridge = new Dictionary<string, int>(Fridge),
            CleanPlates = CleanPlates,
            DirtyPlates = DirtyPlates,
            GrillUses = GrillUses,
            GrillBroken = GrillBroken,
            StoveBroken = StoveBroken,
            Orders = new List<Order>(Orders),
        };
    }

    /// <summary> What the executor needs for an operator: where it happens and how long it takes there </summary>
    public class Step
    {
        public Station Station;
        public float Seconds;
        /// <summary> A walk: the time comes from the distance </summary>
        public bool Walk;
        /// <summary> Hands a dish over: an order is served </summary>
        public bool Delivers;
    }

    /// <summary>
    ///     A small kitchen run by one cook who plans with an HTN. The domain says how each job is done, in order of
    ///     preference: an ingredient comes from the fridge, or from the pantry after restocking the fridge; a patty is
    ///     grilled, or the grill cleaned first, or the patty fried on the stove when the grill is broken; a plate is taken
    ///     from the shelf, or a dirty one washed. The root task serves the most urgent order it can, then tidies up, then
    ///     restocks, then waits. The cook carries out the plan step by step, checks each step's precondition on the real
    ///     kitchen before doing it, and plans again when one fails or the kitchen changes.
    /// </summary>
    public class Kitchen
    {
        public const int GrillDirtyAfter = 3;
        public const int FridgeCapacity = 3;
        public static readonly string[] Ingredients = { "bun", "patty", "lettuce", "tomato" };

        public static readonly Dictionary<Station, Vector2> Places = new Dictionary<Station, Vector2>
        {
            [Station.Pass] = new Vector2(7f, 0f),
            [Station.Counter] = new Vector2(3.5f, 0f),
            [Station.Fridge] = new Vector2(-6f, 3f),
            [Station.Pantry] = new Vector2(-7f, -3f),
            [Station.Board] = new Vector2(-2.5f, 3f),
            [Station.Grill] = new Vector2(0.5f, 3f),
            [Station.Stove] = new Vector2(3.5f, 3f),
            [Station.Sink] = new Vector2(-2.5f, -3f),
            [Station.Shelf] = new Vector2(0.5f, -3f),
        };

        public readonly KitchenState State = new KitchenState();
        public readonly HtnPlanner<KitchenState> Planner = new HtnPlanner<KitchenState>();
        public HtnPlan<KitchenState> Plan { get; private set; }
        public int StepIndex { get; private set; }
        public float StepProgress { get; private set; }
        public Vector2 CookPosition = Places[Station.Counter];
        public float CookSpeed = 3f;
        public float OrderPatience = 90f;
        public bool AutoOrders = true;
        public float OrderInterval = 30f;

        // Statistics
        public int Served, Failed, Plans, Replans;
        public string LastReplanReason = "";

        readonly Random random;
        readonly List<float> platesComingBack = new List<float>();
        float orderTimer = 3f;
        int nextOrderId = 1;
        bool kitchenChanged = true;

        public Kitchen(int seed = 0)
        {
            random = new Random(seed);
            foreach (string item in Ingredients) State.Fridge[item] = FridgeCapacity;
        }

        // ---------------------------------------------------------------- the domain

        /// <summary> Be at a station: nothing to do if the cook is there already, otherwise walk </summary>
        static CompoundTask<KitchenState> Go(Station to) => new CompoundTask<KitchenState>($"Be at the {Name(to)}",
            new Method<KitchenState>("Already there", s => s.At == to),
            new Method<KitchenState>("Walk there", null,
                new Operator<KitchenState>($"Walk to the {Name(to)}", null, s => s.At = to, new Step { Station = to, Walk = true })));

        static Operator<KitchenState> Do(string name, Station at, float seconds, Func<KitchenState, bool> pre, Action<KitchenState> effect) =>
            new Operator<KitchenState>(name, s => s.At == at && (pre == null || pre(s)), effect, new Step { Station = at, Seconds = seconds });

        public static string Name(Station s) => s switch
        {
            Station.Pass => "pass",
            Station.Board => "chopping board",
            _ => s.ToString().ToLowerInvariant(),
        };

        static void Swap(KitchenState s, string from, string to)
        {
            s.Hands.Remove(from);
            s.Hands.Add(to);
        }

        /// <summary> Get <paramref name="item"/> into the cook's hands, by whichever method applies first </summary>
        public static CompoundTask<KitchenState> Have(string item)
        {
            var methods = new List<Method<KitchenState>> { new Method<KitchenState>("Already holding it", s => s.Holding(item)) };
            switch (item)
            {
                case "bun":
                case "patty":
                case "lettuce":
                case "tomato":
                    methods.Add(new Method<KitchenState>("Take it from the fridge", s => s.Stock(item) > 0,
                        Go(Station.Fridge),
                        Take(item)));
                    methods.Add(new Method<KitchenState>("Fill the fridge with the groceries in hand", s => s.Holding("groceries"),
                        Go(Station.Fridge), FillFridge(), Take(item)));
                    methods.Add(new Method<KitchenState>("Restock the fridge from the pantry first", null,
                        Go(Station.Pantry),
                        Do("Restock the fridge", Station.Pantry, 3f, null, s => s.Hands.Add("groceries")),
                        Go(Station.Fridge),
                        FillFridge(),
                        Take(item)));
                    break;

                case "chopped lettuce":
                case "chopped tomato":
                    string raw = item.Substring("chopped ".Length);
                    methods.Add(new Method<KitchenState>("Chop one", null,
                        Have(raw),
                        Go(Station.Board),
                        Do($"Chop the {raw}", Station.Board, 2f, s => s.Holding(raw), s => Swap(s, raw, item))));
                    break;

                case "cooked patty":
                    methods.Add(new Method<KitchenState>("Grill it", s => !s.GrillBroken && !s.GrillDirty,
                        Have("patty"), Go(Station.Grill), Grill()));
                    methods.Add(new Method<KitchenState>("Clean the grill, then grill it", s => !s.GrillBroken,
                        Have("patty"), Go(Station.Grill),
                        Do("Clean the grill", Station.Grill, 3f, null, s => s.GrillUses = 0),
                        Grill()));
                    methods.Add(new Method<KitchenState>("Fry it on the stove", s => !s.StoveBroken,
                        Have("patty"), Go(Station.Stove),
                        Do("Fry the patty", Station.Stove, 6f, s => s.Holding("patty") && !s.StoveBroken, s => Swap(s, "patty", "cooked patty"))));
                    break;

                case "soup pot":
                    methods.Add(new Method<KitchenState>("Boil it on the stove", s => !s.StoveBroken,
                        Have("chopped tomato"), Have2("chopped tomato"), Go(Station.Stove),
                        Do("Boil the soup", Station.Stove, 5f, s => s.Hands.Count(h => h == "chopped tomato") >= 2 && !s.StoveBroken, s =>
                        {
                            s.Hands.Remove("chopped tomato");
                            s.Hands.Remove("chopped tomato");
                            s.Hands.Add("soup pot");
                        })));
                    break;

                case "plate":
                    methods.Add(new Method<KitchenState>("Take a clean one from the shelf", s => s.CleanPlates > 0,
                        Go(Station.Shelf),
                        Do("Take a plate", Station.Shelf, 0.5f, s => s.CleanPlates > 0, s =>
                        {
                            s.CleanPlates--;
                            s.Hands.Add("plate");
                        })));
                    methods.Add(new Method<KitchenState>("Wash a dirty one", s => s.DirtyPlates > 0,
                        Go(Station.Sink),
                        Do("Wash a plate", Station.Sink, 2.5f, s => s.DirtyPlates > 0, s =>
                        {
                            s.DirtyPlates--;
                            s.Hands.Add("plate");
                        })));
                    break;
            }
            return new CompoundTask<KitchenState>($"Have a {item}", methods.ToArray());
        }

        /// <summary> A second one of something already held (the soup needs two chopped tomatoes) </summary>
        static CompoundTask<KitchenState> Have2(string item) => new CompoundTask<KitchenState>($"Have a second {item}",
            new Method<KitchenState>("Already holding two", s => s.Hands.Count(h => h == item) >= 2),
            new Method<KitchenState>("Chop another", null,
                Have(item.Substring("chopped ".Length)), Go(Station.Board),
                Do($"Chop the {item.Substring("chopped ".Length)}", Station.Board, 2f, s => s.Holding(item.Substring("chopped ".Length)),
                    s => Swap(s, item.Substring("chopped ".Length), item))));

        static Operator<KitchenState> Take(string item) => Do($"Take a {item}", Station.Fridge, 0.6f, s => s.Stock(item) > 0, s =>
        {
            s.Fridge[item]--;
            s.Hands.Add(item);
        });

        static Operator<KitchenState> FillFridge() => Do("Fill the fridge", Station.Fridge, 1.5f, s => s.Holding("groceries"), s =>
        {
            s.Hands.Remove("groceries");
            foreach (string i in Ingredients) s.Fridge[i] = FridgeCapacity;
        });

        static Operator<KitchenState> Grill() => Do("Grill the patty", Station.Grill, 4f,
            s => s.Holding("patty") && !s.GrillBroken && !s.GrillDirty,
            s =>
            {
                Swap(s, "patty", "cooked patty");
                s.GrillUses++;
            });

        public static string[] Components(Dish dish) => dish switch
        {
            Dish.Burger => new[] { "bun", "cooked patty", "chopped lettuce", "plate" },
            Dish.Salad => new[] { "chopped lettuce", "chopped tomato", "plate" },
            _ => new[] { "soup pot", "plate" },
        };

        public static string ItemOf(Dish dish) => dish.ToString().ToLowerInvariant();

        /// <summary> Cook the dish: gather every component, then put it together on the counter </summary>
        public static CompoundTask<KitchenState> Prepare(Dish dish)
        {
            string item = ItemOf(dish);
            var subtasks = new List<HtnTask<KitchenState>>();
            foreach (string component in Components(dish)) subtasks.Add(Have(component));
            subtasks.Add(Go(Station.Counter));
            subtasks.Add(Do($"Put the {item} together", Station.Counter, 1.5f, s => Components(dish).All(s.Holding), s =>
            {
                foreach (string component in Components(dish)) s.Hands.Remove(component);
                s.Hands.Add(item);
            }));
            return new CompoundTask<KitchenState>($"Prepare a {item}",
                new Method<KitchenState>("Already made", s => s.Holding(item)),
                new Method<KitchenState>("Cook it", null, subtasks.ToArray()));
        }

        public static CompoundTask<KitchenState> Serve(Order order)
        {
            string item = ItemOf(order.Dish);
            Operator<KitchenState> handOver = Do($"Hand over the {item}", Station.Pass, 0.5f, s => s.Holding(item) && s.Orders.Any(o => o.Id == order.Id), s =>
            {
                s.Hands.Remove(item);
                s.Orders.RemoveAll(o => o.Id == order.Id);
            });
            ((Step)handOver.Data).Delivers = true;
            return new CompoundTask<KitchenState>($"Serve order #{order.Id} ({item})",
                new Method<KitchenState>("Prepare it and take it to the pass", null, Prepare(order.Dish), Go(Station.Pass), handOver));
        }

        /// <summary>
        ///     The root: one method per order, most urgent first, so if one can't be cooked right now the planner backs up
        ///     and tries the next; then tidying up, restocking, and waiting
        /// </summary>
        public static CompoundTask<KitchenState> Work() => new CompoundTask<KitchenState>("Run the kitchen", s =>
        {
            var methods = new List<Method<KitchenState>>();
            foreach (Order order in s.Orders.OrderBy(o => o.Patience))
                methods.Add(new Method<KitchenState>($"Serve order #{order.Id}: {ItemOf(order.Dish)}", null, Serve(order)));
            methods.Add(new Method<KitchenState>("Tidy up", t => t.GrillDirty && !t.GrillBroken || t.DirtyPlates > 0 || t.Holding("groceries"), t =>
            {
                var tasks = new List<HtnTask<KitchenState>>();
                if (t.Holding("groceries"))
                {
                    tasks.Add(Go(Station.Fridge));
                    tasks.Add(FillFridge());
                }
                if (t.GrillDirty && !t.GrillBroken)
                {
                    tasks.Add(Go(Station.Grill));
                    tasks.Add(Do("Clean the grill", Station.Grill, 3f, null, k => k.GrillUses = 0));
                }
                if (t.DirtyPlates > 0)
                {
                    tasks.Add(Go(Station.Sink));
                    tasks.Add(Do("Wash the dishes", Station.Sink, 2f + t.DirtyPlates, k => k.DirtyPlates > 0, k =>
                    {
                        k.CleanPlates += k.DirtyPlates;
                        k.DirtyPlates = 0;
                    }));
                }
                return tasks;
            }));
            methods.Add(new Method<KitchenState>("Restock the fridge", t => Ingredients.Any(i => t.Stock(i) == 0),
                Go(Station.Pantry),
                Do("Restock the fridge", Station.Pantry, 3f, null, k => k.Hands.Add("groceries")),
                Go(Station.Fridge),
                FillFridge()));
            methods.Add(new Method<KitchenState>("Wait for orders", null,
                new Operator<KitchenState>("Wait", null, null, new Step { Station = s.At, Seconds = 1f })));
            return methods;
        });

        // ---------------------------------------------------------------- the world

        public Order AddOrder(Dish dish)
        {
            var order = new Order { Id = nextOrderId++, Dish = dish, Patience = OrderPatience };
            State.Orders.Add(order);
            Changed("a new order came in");
            return order;
        }

        /// <summary> Something changed that the plan may not have counted on </summary>
        public void Changed(string why)
        {
            kitchenChanged = true;
            LastReplanReason = why;
        }

        public void EmptyFridge()
        {
            foreach (string item in Ingredients) State.Fridge[item] = 0;
            Changed("the fridge was emptied");
        }

        public void DirtyGrill()
        {
            State.GrillUses = GrillDirtyAfter;
            Changed("the grill got dirty");
        }

        public void SetGrillBroken(bool broken)
        {
            State.GrillBroken = broken;
            Changed(broken ? "the grill broke" : "the grill was repaired");
        }

        public void SetStoveBroken(bool broken)
        {
            State.StoveBroken = broken;
            Changed(broken ? "the stove broke" : "the stove was repaired");
        }

        public void DropPlates()
        {
            State.CleanPlates = 0;
            Changed("the clean plates were smashed");
        }

        public void DropEverything()
        {
            State.Hands.Clear();
            Changed("the cook dropped everything");
        }

        // ---------------------------------------------------------------- the cook

        public Operator<KitchenState> CurrentStep => Plan != null && StepIndex < Plan.Steps.Count ? Plan.Steps[StepIndex] : null;

        void Replan()
        {
            Plan = Planner.Plan(State, Work());
            StepIndex = 0;
            StepProgress = 0f;
            Plans++;
            kitchenChanged = false;
        }

        public void Step(float dt)
        {
            // Orders: new ones come in, waiting ones lose patience
            if (AutoOrders)
            {
                orderTimer -= dt;
                if (orderTimer <= 0f)
                {
                    orderTimer = OrderInterval * (0.7f + 0.6f * (float)random.NextDouble());
                    AddOrder((Dish)random.Next(3));
                }
            }
            for (int i = State.Orders.Count - 1; i >= 0; i--)
            {
                State.Orders[i].Patience -= dt;
                if (State.Orders[i].Patience > 0f) continue;
                State.Orders.RemoveAt(i);
                Failed++;
                Changed("an order ran out of patience");
            }
            // Plates come back dirty a while after the dish went out
            for (int i = platesComingBack.Count - 1; i >= 0; i--)
            {
                platesComingBack[i] -= dt;
                if (platesComingBack[i] > 0f) continue;
                platesComingBack.RemoveAt(i);
                State.DirtyPlates++;
            }

            Operator<KitchenState> step = CurrentStep;
            bool idle = step == null || step.Name == "Wait";
            if (Plan == null || step == null || (kitchenChanged && (StepProgress == 0f || idle || ((Step)step.Data).Walk)))
            {
                if (Plan != null && step != null) Replans++;
                Replan();
                step = CurrentStep;
                if (step == null) return;
            }

            var data = (Step)step.Data;
            if (StepProgress == 0f && !step.Precondition(State))
            {
                // The world isn't as the plan expected: plan again from here
                Replans++;
                LastReplanReason = $"\"{step.Name}\" could no longer be done";
                Replan();
                return;
            }

            if (data.Walk)
            {
                Vector2 target = Places[data.Station];
                Vector2 to = target - CookPosition;
                float distance = to.Length();
                StepProgress += dt;
                if (distance > CookSpeed * dt)
                {
                    CookPosition += to / distance * CookSpeed * dt;
                    return;
                }
                CookPosition = target;
            }
            else
            {
                StepProgress += dt;
                if (StepProgress < data.Seconds) return;
            }

            // Done: the step's effect happens in the real kitchen
            step.Effect(State);
            if (data.Delivers)
            {
                Served++;
                platesComingBack.Add(8f);
            }
            StepIndex++;
            StepProgress = 0f;
        }
    }
}
