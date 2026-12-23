# 28 · Ant Colony · Stigmergy

**Swarm Intelligence** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Hundreds of ants find food and agree on the shortest way with nothing but the scent they leave on the floor.](../media/clips/ACO_Ants.gif)

Hundreds of ants find food and agree on the shortest way with nothing but the scent they leave on the floor.

## What to watch

Blue is the way home and orange the way to food. In *Two bridges* they start on both, and in half a minute they are all on the short one. The ring marks one ant, and its three circles are what it smells.

## What to try

Build a wall across the short bridge. Wipe the scent in the middle of a road and see them mend it. Then press T to take away their sense of smell, or make the scent last three seconds: with so little memory there are no long roads.

## Controls

- 1 to 4 and left drag: food, wall, dig, wipe · Wheel: size
- Right drag: wipe the scent · Tab: what one ant smells
- T: ants that cannot smell · V: hide the scents
- P: pause · R: start again

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

There are two scents on a grid of 160 × 132. An ant that looks for food leaves *home*; one that carries some leaves *food*. The strength is e^(-t/24), where t is the seconds since it left the nest or the pile, and a spot keeps the strongest that anybody has left. Both fade by half in 22 seconds, so a road that nobody walks goes away by itself.

Each ant smells three spots, ahead and to either side, and turns to the strongest of the scent it needs. With none it wanders. It sees food only when it is within five cells and nothing is in the way.

That much was not enough when a road was cut: the last traces, too weak to mean anything, kept half of them in front of the wall for minutes. Two things mended it. There is a strength below which they smell nothing, and an ant that has been walking for more than half a minute stops believing its nose for five seconds out of every twelve, enough to leave a dead end.

Pieces brought home in two minutes by 300 ants, mean of three seeds:

| Ground | They smell | They do not |
|---|---|---|
| Open ground | 3012 | 185 |
| Maze | 657 | 9 |

With the short bridge cut, the colony goes back to between 335 and 380 pieces a minute by the long one within two and a half minutes.

## Tests

`AICookbook.AntColony.Tests`: With scents they bring over five times more food than without, in open ground and in a maze; at least 95% agree on the short bridge with five seeds; when it is cut they find the long one and go back to over 100 pieces a minute; no piece of food is lost or made up; nobody is ever inside a wall, even when walls are built on top of them; scents fade by half in the time said; the colony grows with what it eats; the same seed is the same colony.

## Code

- [`Proyecto/Assets/28_AntColony`](../../Proyecto/Assets/28_AntColony): scenes, scripts and tests of this demo (assembly `AICookbook.AntColony`).

## References

- Simon Goss, Serge Aron, Jean-Louis Deneubourg and Jacques Pasteels, "Self-organized shortcuts in the Argentine ant" (1989): the experiment of the two bridges.
- Marco Dorigo, Vittorio Maniezzo and Alberto Colorni, "Ant System: optimization by a colony of cooperating agents" (1996): the same idea used to solve problems.

---

← [27 · Village · Smart Objects](27-village-smart-objects.md) · [All demos](README.md) · [29 · Round the World · Routes on a Planet](29-planet-routes.md) →
