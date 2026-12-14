# 10 · Rabbits & Foxes

**Utility AI** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Animals score every action from their hunger, thirst, tiredness and danger, and do the best one.](../media/clips/UAI_Ecosystem.gif)

Animals score every action from their hunger, thirst, tiredness and danger, and do the best one.

## What to watch

Nothing is scripted: each action has considerations (inputs passed through response curves) that are multiplied into a score. Select a rabbit and watch drinking overtake eating as its thirst grows, or fleeing win the moment a fox appears. Raise the metabolism or add foxes to see the population react.

## What to try

Select an animal and watch its needs and dangers change the score of every action.

## Controls

- Right panel: needs and action scores of the selected animal, population and settings
- Left click: select an animal
- G: AI debug view (where every animal is going)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Each action is a set of considerations (an input through a response curve) multiplied into a score, with the compensation factor for actions with many considerations and inertia against dithering. The panel shows why the selected animal does what it does.

## Tests

`AICookbook.UtilityAI.Tests`: Response curves, scoring with veto and compensation, inertia, the decisions of rabbits and foxes, needs, deaths, hunting and a long run where the rabbits survive.

## Code

- [`Proyecto/Assets/10_UtilityAI`](../../Proyecto/Assets/10_UtilityAI): scenes, scripts and tests of this demo (assembly `AICookbook.UtilityAI`).

## References

- Dave Mark, "Building a Better Centaur: AI at Massive Scale" (GDC 2015): considerations, response curves and the compensation factor of demo 10.

---

← [09 · Pathfinding 2D · A* · Dijkstra · Greedy](09-pathfinding-2d-a-dijkstra-greedy.md) · [All demos](README.md) · [11 · Self-Driving Cars](11-self-driving-cars.md) →
