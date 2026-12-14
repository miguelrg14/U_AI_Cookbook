# 14 · Crowds · Flow Fields & ORCA

**Flow Fields** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Hundreds of agents cross the map on flow fields and keep out of each other's way with ORCA.](../media/clips/FF_Crowds.gif)

Hundreds of agents cross the map on flow fields and keep out of each other's way with ORCA.

## What to watch

One search from the goal costs as much as one A* path, and then every agent on the map knows its way: press 'Compare' to see how much 400 A* searches would cost. Paint a wall across the crowd and it turns at once. Switch the avoidance: with none the agents walk through each other, with separation they jostle, with ORCA they slip past each other and queue at the door.

## What to try

Hundreds of agents cross the map on flow fields; paint walls and mud and watch the crowd turn, and compare no avoidance, separation and ORCA.

## Controls

- Left drag: paint walls, mud or open ground (choose the brush in the panel)
- Right click: move the goal of the group shown
- Right panel: map, avoidance, number of agents, speed and what to show
- G: AI debug view (what one agent wants and what it does)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

One Dijkstra search spreads from the goal over the whole map (the integration field) and every cell points to its cheapest neighbour; agents read their direction from the four nearest cells, blended, so they turn smoothly. A field costs about as much as one A* path, and then serves any number of agents: for 400 agents and two groups, the two fields search over ten times fewer cells than one A* per agent. Each agent then avoids the others with ORCA (optimal reciprocal collision avoidance): every neighbour rules out the velocities that would hit it within 3 s, each side taking half of the effort, and a small linear program picks the allowed velocity closest to the one the field asks for. With 400 agents, ORCA keeps on average under two pairs of agents sinking into each other, against hundreds with no avoidance; a 15% safety margin on the radius is what keeps it so when two crowds meet head-on.

## Tests

`AICookbook.FlowFields.Tests`: Integration equals the octile distance on open ground; following the field from any cell reaches the goal downhill and never into a wall; enclosed cells, corner cutting, mud; A* finds the same cost as the field; ORCA: two agents pass head-on without touching and keep their velocity when nothing is in the way; on every map ORCA leaves fewer overlaps than separation and separation fewer than none, every group arrives and nobody ends in a wall; one field per group against one A* per agent.

## Code

- [`Proyecto/Assets/14_FlowFields`](../../Proyecto/Assets/14_FlowFields): scenes, scripts and tests of this demo (assembly `AICookbook.FlowFields`).

## References

- van den Berg, Guy, Lin and Manocha, "Reciprocal n-Body Collision Avoidance" (2011): ORCA in demo 14.
- Elijah Emerson, "Crowd Pathfinding and Steering Using Flow Field Tiles" (Game AI Pro, 2013): flow fields in demo 14.

---

← [13 · Camper · Goal-Oriented Action Planning](13-camper-goal-oriented-action-planning.md) · [All demos](README.md) · [15 · Guards · Perception & Stealth](15-guards-perception-stealth.md) →
