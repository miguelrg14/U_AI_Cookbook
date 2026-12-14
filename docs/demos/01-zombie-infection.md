# 01 · Zombie Infection

**Behaviour Trees** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Citizens and zombies decide with behaviour trees: watch each node succeed, fail or keep running as the outbreak spreads.](../media/clips/BT_ZombieInfection.gif)

Citizens and zombies decide with behaviour trees: watch each node succeed, fail or keep running as the outbreak spreads.

## What to watch

Citizens run from zombies until they are out of breath; then the Escape branch fails and they stop to recover, which is when zombies catch them. A zombie that loses a citizen goes to where it last saw it before wandering again. In the panel, the higher a branch is in its tree, the sooner it gets its chance.

## What to try

Infect a citizen and watch each node of the trees succeed, fail or keep running as the outbreak spreads.

## Controls

- Left click a citizen: infect it
- Right click an agent: show its tree in the panel
- G: AI debug view (detection ranges, targets and current decision)
- Space: toggle free camera (WASD + mouse, Shift to go faster)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

The three agent demos are built from the same pieces: stats, a two-range target detector with hysteresis so agents don't flicker between behaviours, a motor and a wander routine. Only the decision layer changes between them (behaviour tree, decision tree or state machine), and each one draws its decision live in the panel: the result of every behaviour tree node, the path through the decision tree, the state diagram with the conditions of each transition.

## Code

- [`Proyecto/Assets/01_BehaviourTrees`](../../Proyecto/Assets/01_BehaviourTrees): scenes, scripts and tests of this demo (assembly `AICookbook.BehaviourTrees`).

---

[All demos](README.md) · [02 · Predator & Prey](02-predator-prey.md) →
