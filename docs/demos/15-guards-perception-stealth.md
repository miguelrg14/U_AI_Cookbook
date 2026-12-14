# 15 · Guards · Perception & Stealth

**Perception** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Guards that see, hear and remember hunt an intruder, then share a map of where it could be hiding and search it.](../media/clips/Stealth_Guards.gif)

Guards that see, hear and remember hunt an intruder, then share a map of where it could be hiding and search it.

## What to watch

A guard is not sure at once: seeing you fills its awareness, faster up close or when you run, and it goes from patrolling to suspicious to chasing, calling the others. Break the line of sight and the purple map shows where you could be: it spreads every moment and is wiped wherever a guard looks, so the search goes to the places nobody has checked. Hide in a bush, or throw a stone to send them the wrong way.

## What to try

Sneak past guards that see, hear and remember (or let the autopilot do it); break their line of sight and watch them search the places you could be; throw a stone to send them the wrong way.

## Controls

- WASD or arrows: take control of the intruder (Shift to run)
- Left click: throw a stone to draw the guards
- Right panel: autopilot, the guards' senses, search time and what to show
- G: AI debug view (the state and awareness of the first guard)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Each guard sees in a cone, cut by walls and by bushes (someone inside a bush is only seen from close by), feels anyone right next to it, and hears footsteps: running and gravel are loud, and walls halve how far a sound carries. What it senses fills its awareness, faster up close or when the intruder runs, and the awareness drives a state machine: patrol, suspicious (go and look), chase (and call the others, who take its last sighting as theirs) and search. Searching uses an occupancy map (Isla, 2006): the probability of where the intruder is starts at the last sighting, spreads to the neighbouring cells every moment because it may have moved, drops to zero wherever a guard looks and finds nothing, and is scaled back up so it still adds up to one; each guard heads for the likeliest cell, discounted by distance and away from where the others are going, so the search goes into the rooms nobody has checked. The intruder can be played, or left to an autopilot with tactics of its own: its paths go round what the guards can see (a threat map adds to their cost), it waits while the only way on is in plain view, and when chased it runs to the best hiding place nearby, a tactical query that scores cells by the distance to the guards, line of sight and cover.

## Tests

`AICookbook.Stealth.Tests`: The level is closed and every coin, the exit and every patrol waypoint can be reached; paths keep clear of walls and go round costly cells; line of sight through walls and bushes; the vision cone, the sense of touch and hiding in a bush; awareness fills faster up close and passes through suspicion; running is heard, walking is not, walls muffle; a guard that spots the intruder calls the others; the occupancy map spreads without losing probability or entering walls, drops what is seen and renormalises the rest; the search finds an intruder hidden in a room, and gives up in time; being caught; the autopilot collects every coin and escapes, and gets past the guards in a full game.

## Code

- [`Proyecto/Assets/15_Stealth`](../../Proyecto/Assets/15_Stealth): scenes, scripts and tests of this demo (assembly `AICookbook.Stealth`).

## References

- Damián Isla, "Probabilistic Target Tracking and Search Using Occupancy Maps" (AI Game Programming Wisdom 3, 2006): the guards' search in demo 15.
- Amanatides and Woo, "A Fast Voxel Traversal Algorithm for Ray Tracing" (1987): line of sight over the grid in demo 15.

---

← [14 · Crowds · Flow Fields & ORCA](14-crowds-flow-fields-orca.md) · [All demos](README.md) · [16 · Skirmish · Influence Maps](16-skirmish-influence-maps.md) →
