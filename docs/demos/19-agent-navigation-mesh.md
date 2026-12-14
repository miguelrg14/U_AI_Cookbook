# 19 · Agent · Navigation Mesh

**Navigation Mesh** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A navigation mesh built from scratch: triangulate the free space, merge it into convex polygons, then A* and the funnel.](../media/clips/NavMesh_Agent.gif)

A navigation mesh built from scratch: triangulate the free space, merge it into convex polygons, then A* and the funnel.

## What to watch

The obstacles grow by the agent's radius, so its centre can be treated as a point. The free space is cut into triangles and merged into convex polygons; A* picks which polygons to cross and the funnel pulls the line through their shared edges tight. Compare it with the path through the middles and with the shortest of all.

## What to try

Click a goal and watch the path cross the convex polygons of the mesh and get pulled tight; drag and turn the obstacles and the mesh is rebuilt at once; compare with the path through the middles and the shortest path of all.

## Controls

- Left click: a new goal for the agent
- Drag an obstacle to move it  ·  Right click: turn it (the mesh is rebuilt at once)
- Right panel: triangles or polygons, Delaunay flips, the agent's radius, what to show
- G: AI debug view (the agent's polygon and corner)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Built from scratch, the way game engines let agents walk 3D levels instead of grids. The obstacles (convex shapes) are grown by the agent's radius, so its centre can be treated as a point. The free space around them is triangulated by ear clipping (each obstacle is first joined to the outer wall by a bridge to a corner it can see, so the floor becomes one polygon), the triangles are improved with Delaunay edge flips (no needless slivers), and then merged into convex polygons (Hertel–Mehlhorn: drop a shared edge whenever what is left is still convex). Inside a convex polygon any two points see each other, so A* only has to choose which polygons to cross, and the funnel algorithm pulls the line through their shared edges tight. A* can only estimate how far a path walks inside each polygon, so it sometimes goes round the wrong end of a wall: with one estimate the pulled path came out 1–3% longer than the true shortest path on average and at worst one and a half to nearly four times as long; measuring the walked distance pulled tight and searching with three different estimates, the result is within 0.2% on average, 95% of paths are exactly the shortest and the worst is 8% longer (400 random paths at each of three agent sizes, checked against the shortest path over the visibility graph). Building the mesh takes a few milliseconds and a path about one, so obstacles can be dragged and the mesh rebuilt every frame.

## Tests

`AICookbook.NavMesh.Tests`: Grown obstacles keep every point within the radius out; a square with a hole is triangulated exactly (area, orientation, triangle count); the default layout's mesh covers the free space exactly at three agent sizes, its polygons are convex and its triangles Delaunay; locating points; the funnel gives a straight line through wide portals and bends exactly at a corner; paths stay in the free space, are never longer than the path through the middles nor shorter than the shortest, and are within 1% of it on average; one estimate alone does worse than three; no path into an obstacle; going round the long wall by its nearer end; obstacles that would touch are rejected; the mesh is rebuilt after an obstacle moves.

## Code

- [`Proyecto/Assets/19_NavMesh`](../../Proyecto/Assets/19_NavMesh): scenes, scripts and tests of this demo (assembly `AICookbook.NavMesh`).

## References

- Mikko Mononen, "Simple Stupid Funnel Algorithm" (2010): the funnel that pulls paths tight in demo 19.
- Hertel and Mehlhorn, "Fast Triangulation of Simple Polygons" (1983): merging triangles into convex polygons in demo 19.
- David Eberly, "Triangulation by Ear Clipping" (Geometric Tools, 2002): ear clipping with holes joined by bridges in demo 19.

---

← [18 · Survivor · AI Director](18-survivor-ai-director.md) · [All demos](README.md) · [20 · Squad · Coordinated Tactics](20-squad-coordinated-tactics.md) →
