# 08 · Flocking Boids

**Steering Behaviours** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Boids that only see their neighbours form a flock. Tune each rule live, unleash a predator or lead them with the mouse.](../media/clips/SB_Flocking.gif)

Boids that only see their neighbours form a flock. Tune each rule live, unleash a predator or lead them with the mouse.

## What to watch

Nobody leads the flock: each boid adds up three forces, separation (keep its distance), alignment (fly like its neighbours) and cohesion (stay with them). Set one weight to zero to see what it contributes. In Predator mode the hunter aims where its prey will be, not where it is, and the flock splits and joins again.

## What to try

Change the weight of each boid rule live, unleash a predator or lead the flock with the mouse.

## Controls

- Right panel: mode, weight of each rule, speed and number of boids
- Left click: select a boid  ·  Right click: obstacle on/off
- G: AI debug view (neighbours and every force acting on the selected boid)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Reynolds' boids from scratch: seek, flee, arrive, pursuit, wander, obstacle avoidance and the three flocking rules. The weighted forces are added in order of priority until the boid's force runs out (obstacles and walls first, then the goal, then the flock), so a strong pull towards the mouse can't drown out the avoidance; and as a hard rule, a boid that still reaches an obstacle is put back on its edge and slides round it. A spatial grid keeps the neighbour search linear, so a few hundred boids run in the browser on the CPU. The debug view breaks down every force acting on the selected boid.

## Tests

`AICookbook.SteeringBehaviours.Tests`: Each steering behaviour and flocking rule, force and speed limits, forces added by priority, boids never entering an obstacle in any mode (even pulled straight at one by the mouse), the spatial grid against brute force, and whole-flock runs (stays in its area, aligns, the predator catches boids, same seed gives the same result).

## Code

- [`Proyecto/Assets/08_SteeringBehaviours`](../../Proyecto/Assets/08_SteeringBehaviours): scenes, scripts and tests of this demo (assembly `AICookbook.SteeringBehaviours`).

## References

- Craig Reynolds, [Steering Behaviors For Autonomous Characters](https://www.red3d.com/cwr/steer/) (GDC 1999): the steering forces and flocking rules of demo 08.

---

← [07 · Q-Learning & SARSA in a Maze](07-q-learning-sarsa-in-a-maze.md) · [All demos](README.md) · [09 · Pathfinding 3D · Units in a Valley](09-pathfinding-3d-units-in-a-valley.md) →
