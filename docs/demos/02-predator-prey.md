# 02 · Predator & Prey

**Decision Trees** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Hunters and prey answer a tree of yes/no questions every frame: see the path each one takes, live.](../media/clips/DT_Hunting.gif)

Hunters and prey answer a tree of yes/no questions every frame: see the path each one takes, live.

## What to watch

The panel highlights the questions asked this frame, their answers and the action they lead to; the icon above each agent is that action. Watch the stamina bars: an agent that runs out of stamina must rest until it is full again, which gives the prey a chance to escape.

## What to try

Right click an agent to follow the yes/no path its tree takes every frame.

## Controls

- Right click an agent: show its tree in the panel
- G: AI debug view (detection ranges, targets and current decision)
- Space: toggle free camera (WASD + mouse, Shift to go faster)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

The three agent demos are built from the same pieces: stats, a two-range target detector with hysteresis so agents don't flicker between behaviours, a motor and a wander routine. Only the decision layer changes between them (behaviour tree, decision tree or state machine), and each one draws its decision live in the panel: the result of every behaviour tree node, the path through the decision tree, the state diagram with the conditions of each transition.

## Code

- [`Proyecto/Assets/02_DecisionTrees`](../../Proyecto/Assets/02_DecisionTrees): scenes, scripts and tests of this demo (assembly `AICookbook.DecisionTrees`).

---

← [01 · Zombie Infection](01-zombie-infection.md) · [All demos](README.md) · [03 · Predator & Prey](03-predator-prey.md) →
