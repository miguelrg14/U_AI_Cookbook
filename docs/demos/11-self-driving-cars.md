# 11 · Self-Driving Cars

**Neuroevolution** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Cars driven by small neural networks learn to race around a circuit through selection, crossover and mutation.](../media/clips/NE_SelfDrivingCars.gif)

Cars driven by small neural networks learn to race around a circuit through selection, crossover and mutation.

## What to watch

The first generation drives at random and crashes. The networks of the cars that got furthest are crossed and mutated to make the next one, and within a few generations they complete laps. Watch the leader's network: its inputs are the five sensors and its outputs the steering and the throttle.

## What to try

Neural networks evolve until the cars complete laps; then try them on a new track.

## Controls

- Right panel: generation, network of the leader, evolution settings and speed
- New track: test the population on a circuit it has never seen
- G: AI debug view (the sensors of every car)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A small feed-forward network (6-6-2, tanh) drives each car from five distance sensors; a genetic algorithm with elitism, tournament selection, uniform crossover and gaussian mutation evolves the weights. No training data and no gradients.

## Tests

`AICookbook.Neuroevolution.Tests`: Network maths and genome layout, elitism, mutation rate, evolution on a toy problem, track geometry and sensors, and a race where later generations drive further.

## Code

- [`Proyecto/Assets/11_Neuroevolution`](../../Proyecto/Assets/11_Neuroevolution): scenes, scripts and tests of this demo (assembly `AICookbook.Neuroevolution`).

---

← [10 · Rabbits & Foxes](10-rabbits-foxes.md) · [All demos](README.md) · [12 · Chess Engine](12-chess-engine.md) →
