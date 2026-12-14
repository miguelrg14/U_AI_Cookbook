# 16 · Skirmish · Influence Maps

**Influence Maps** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Two sides fight over five points and decide with influence maps: who controls each cell, where the front runs, where to stand.](../media/clips/IM_Skirmish.gif)

Two sides fight over five points and decide with influence maps: who controls each cell, where the front runs, where to stand.

## What to watch

Switch between influence, tension and vulnerability: the first shows who holds the ground, the last only lights up where both sides are strong. Select a unit near a point to see the cells its tactical query scored. Wall off a route and watch the influence and the paths go round. Turn off safe paths and units walk across enemy ground.

## What to try

Switch between the influence, tension and vulnerability maps of two sides fighting over five points; select a unit to see the positions it weighed, wall off a route, or turn each use of the maps off.

## Controls

- Left click: select a unit (its path and the positions it weighed)
- Right drag: build or knock down walls
- Right panel: the map shown, its reach and momentum, and each use of it
- G: AI debug view (what the selected unit is doing)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Every unit spreads its strength over the ground it can walk to, fading to nothing at a set walking distance, so influence goes round walls instead of through them; held points add a little of their own. Each update the map moves only part of the way to the new values (momentum), so it remembers where units were a moment ago. From the two sides' maps come influence (ours minus theirs: who holds the ground), tension (ours plus theirs: how much is going on) and vulnerability (tension minus |influence|: high only where both are strong), and the front line runs where influence changes sign. Both sides decide with them: the commander sends units back to a point the enemy closes in on, but only as many as it takes to match the enemy there (with no cap, both sides ended up defending forever), and leaves enemy strongholds alone while there is somewhere weaker to strike; paths pay extra for enemy ground; at a point each unit takes the position a tactical query rates best (cover, own ground, distance, allies already there); and wounded units that are outnumbered fall back to the safest place nearby. Each use can be switched off. I also measured them against a side that just goes to the nearest point it doesn't hold: in this game none of them gives a clear edge (taking firing positions comes closest), because with quick respawns heading for the nearest point is already close to the best plan, so the demo shows the maps rather than a contest.

## Tests

`AICookbook.InfluenceMaps.Tests`: The field is mirrored and every point can be reached from both bases; influence fades with walking distance, ends at its reach and goes round walls; influence, tension, vulnerability and the front line of two equal forces; momentum moves the map part of the way and lets a trace fade; safe paths spend under half the time on enemy ground for a longer walk; the tactical query picks cover inside the point and spreads units out; a wounded, outnumbered unit falls back to its own ground; the commander defends a threatened point with just enough units and goes round a stronghold; points are only taken uncontested; a full skirmish is fought, points change hands and no unit ends in a wall.

## Code

- [`Proyecto/Assets/16_InfluenceMaps`](../../Proyecto/Assets/16_InfluenceMaps): scenes, scripts and tests of this demo (assembly `AICookbook.InfluenceMaps`).

## References

- Paul Tozour, "Influence Mapping" (Game Programming Gems 2, 2001): influence, tension and vulnerability maps in demo 16.

---

← [15 · Guards · Perception & Stealth](15-guards-perception-stealth.md) · [All demos](README.md) · [17 · Kitchen · HTN Planning](17-kitchen-htn-planning.md) →
