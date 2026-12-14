# 13 · Camper · Goal-Oriented Action Planning

**GOAP** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A camper plans its own way to stay warm, fed and rested from actions with preconditions, effects and costs.](../media/clips/GOAP_Camp.gif)

A camper plans its own way to stay warm, fed and rested from actions with preconditions, effects and costs.

## What to watch

Nobody wrote the sequence 'take the axe, chop wood, light the fire'. A* finds it by chaining actions whose effects meet the next one's preconditions. Take the axe away and the camper gathers branches instead; break the rod and it picks berries; let the rain put the fire out and it plans again from where it stands.

## What to try

Take the axe away, break the fishing rod or put out the fire and watch the camper plan a new way to stay warm, fed and rested; drag the sites to change what the walk costs.

## Controls

- Right panel: needs, current plan, the search behind it and buttons that change the world
- Left drag: move a site (walking is part of every plan's cost)
- G: AI debug view (what the camper is doing)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

The camper is given only twelve actions with preconditions, effects and costs; its most urgent need picks the goal, and an A* search over world states (facts as bits of one number, plus where the agent stands) finds the cheapest sequence of actions, the walk to each one included. Nobody wrote "take the axe, chop wood, light the fire": the planner chains them, and finds another way when the world changes (no axe: gather branches; fire lit and a rod at hand: fish and cook instead of picking berries). Before each action the camper checks its preconditions again and plans anew if they no longer hold. The heuristic (cheapest action that sets a missing goal fact, plus the straight walk to it) never overestimates, so A* finds the same plan as uniform cost search while expanding up to about 40% fewer states.

## Tests

`AICookbook.Goap.Tests`: Preconditions and effects; the planner chains actions, takes the cheapest plan rather than the shortest, counts the walk, fails when the goal can't be reached; A* matches uniform cost search with fewer states; the camp's plans with and without the axe, the rod and the fire, and after moving a site; replanning when the world changes under the camper; a long run where no need maxes out.

## Code

- [`Proyecto/Assets/13_GOAP`](../../Proyecto/Assets/13_GOAP): scenes, scripts and tests of this demo (assembly `AICookbook.Goap`).

## References

- Jeff Orkin, "Three States and a Plan: The AI of F.E.A.R." (GDC 2006): goal-oriented action planning in demo 13, and squad behaviours such as suppressing fire and flanking in demo 20.

---

← [12 · Chess Engine](12-chess-engine.md) · [All demos](README.md) · [14 · Crowds · Flow Fields & ORCA](14-crowds-flow-fields-orca.md) →
