# 03 · Predator & Prey

**Finite State Machines** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![The same hunt driven by state machines: watch the state diagram of a hunter and a prey change live.](../media/clips/FSM_Hunting.gif)

The same hunt driven by state machines: watch the state diagram of a hunter and a prey change live.

## What to watch

The filled circle is the current state and the bright arrows are the transitions it checks this frame; under the diagram, each condition turns green when it holds. Compare it with demo 02: here behaviour only changes through explicit transitions. Prey also watch each other, so when one flees nearby ones panic.

## What to try

Same hunt as 02, with the live state diagram and the conditions of every transition.

## Controls

- Right click an agent: show its state machine in the panel
- G: AI debug view (detection ranges, targets and current decision)
- Space: toggle free camera (WASD + mouse, Shift to go faster)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

The three agent demos are built from the same pieces: stats, a two-range target detector with hysteresis so agents don't flicker between behaviours, a motor and a wander routine. Only the decision layer changes between them (behaviour tree, decision tree or state machine), and each one draws its decision live in the panel: the result of every behaviour tree node, the path through the decision tree, the state diagram with the conditions of each transition.

## Code

- [`Proyecto/Assets/03_FiniteStateMachines`](../../Proyecto/Assets/03_FiniteStateMachines): scenes, scripts and tests of this demo (assembly `AICookbook.FiniteStateMachines`).

---

← [02 · Predator & Prey](02-predator-prey.md) · [All demos](README.md) · [05 · Connect Four · Minimax to a Game Engine](05-connect-four-minimax-to-a-game-engine.md) →
