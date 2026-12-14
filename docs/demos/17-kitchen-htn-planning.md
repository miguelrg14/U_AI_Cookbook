# 17 · Kitchen · HTN Planning

**HTN** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A cook plans with a hierarchical task network: each job breaks down into smaller ones until only actions are left.](../media/clips/HTN_Kitchen.gif)

A cook plans with a hierarchical task network: each job breaks down into smaller ones until only actions are left.

## What to watch

The cook knows how each job is done, in order of preference: a patty is grilled, or the grill cleaned first, or it is fried on the stove. Break the grill mid-order and the next step fails its check, so the cook plans again and fries it. In the tree, red methods were tried and given up: the planner backed up to the next one.

## What to try

Order dishes, then empty the fridge, break the grill or smash the plates mid-order and watch the cook plan again; the tree shows every method the planner tried and which ones it gave up.

## Controls

- Right panel: add orders, then empty the fridge, break the grill or smash the plates
- Right panel: the plan, step by step, and every method the planner tried to find it
- G: AI debug view (the cook's current step)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Where GOAP (13) searches for any chain of actions that reaches a goal, an HTN planner is told how each job is done. The root task, "run the kitchen", breaks down into serving an order, which breaks down into preparing the dish, which breaks down into having each ingredient, and so on until only actions are left. Each compound task lists its methods in order of preference (a patty is grilled; or the grill is cleaned first; or it is fried on the stove), and a method only applies when its condition holds in the state the planner has simulated so far. The planner decomposes the tasks in order on a copy of the kitchen, applying each action's effects as it goes, and when a method runs into a dead end further down it backs up and tries the next one: with the grill and the stove both broken, a burger order is given up and the planner moves on to the next order. The cook then carries the plan out, checks each step against the real kitchen before doing it, and plans again when a step can no longer be done or the kitchen changes (a new order, an empty fridge, a broken grill). A plan takes a millisecond or two, and the panel draws the whole decomposition: the method chosen for each task, the ones tried and given up, and the ones whose condition didn't hold.

## Tests

`AICookbook.Htn.Tests`: The planner takes the first method that applies, backs up to the next one when a method fails further down, reports failure and stops at its decomposition limit, and works on a copy of the state; the burger plan comes out in order; the cook restocks an empty fridge, cleans a dirty grill, fries when the grill is broken, washes a plate when none is clean and uses what it already holds; soup needs two tomatoes; an order that can't be cooked is skipped for the next one; the most urgent order goes first; with no orders it tidies up and then waits; a shift serves its orders end to end, and the cook plans again when the grill breaks or the fridge is emptied under it.

## Code

- [`Proyecto/Assets/17_HTN`](../../Proyecto/Assets/17_HTN): scenes, scripts and tests of this demo (assembly `AICookbook.Htn`).

## References

- Dana Nau, Yue Cao, Amnon Lotem and Héctor Muñoz-Avila, "SHOP: Simple Hierarchical Ordered Planner" (IJCAI 1999): the ordered, forward task decomposition of demo 17.

---

← [16 · Skirmish · Influence Maps](16-skirmish-influence-maps.md) · [All demos](README.md) · [18 · Survivor · AI Director](18-survivor-ai-director.md) →
