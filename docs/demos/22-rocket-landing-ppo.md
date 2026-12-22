# 22 · Rocket Landing · PPO

**Deep Reinforcement Learning** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Rockets learn to land by trial and error with an actor and a critic, both neural networks written from scratch.](../media/clips/DRL_RocketLanding.gif)

Rockets learn to land by trial and error with an actor and a critic, both neural networks written from scratch.

## What to watch

At first they fall like stones. Within a minute or so most of them land, and the sky shows what the critic has learned: green where it expects a landing. Then add wind: they don't know about it and miss, until they learn again. Compare PPO with the two simpler algorithms it comes from.

## What to try

Let them learn in calm air, add wind, wait until they land again and take the wind away: they have forgotten. Then restart with a different wind in each flight.

## Controls

- Click on the ground: move the pad
- F: fly one yourself (arrows or WAD: engine and turn)
- Right panel: algorithm, wind and training time
- V: what the critic expects from each place · P: stop training · R: restart

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Two small networks (7-24-24, tanh) from demo 21: the actor gives the chances of coasting, firing the engine or turning to either side, and the critic guesses how much reward is still to come. 48 rockets fly 64 decisions each; then the actions that turned out better than the critic expected become more likely. PPO learns five times from each set of flights, and leaves an action alone once its chances have changed by 20%. In five runs of each algorithm, PPO landed 80% of its training flights after 144,000 to 184,000 decisions, the actor-critic without that brake after 227,000 to 285,000, and REINFORCE, which has no critic, never did in 600,000. The first version of the reward taught them something else: running out of time cost less than crashing, so 99 out of 100 learned to hover for ever. Now every decision in the air costs a little. Wind shows the limits of what they learn: trained in calm air they land 95% of the time, and 0 to 4% with a wind of 0.5 m/s² they were never told about. They learn it if they keep training (98%), and forget calm air (32 to 49%). Training with a different wind in each flight keeps both: 98% or more in calm air, and 86% or more with wind from either side in two of three runs; the third still failed with wind from one side after 700,000 decisions.

## Tests

`AICookbook.DeepReinforcementLearning.Tests`: Coasting crashes and holding the engine gets lost; what counts as a landing by place, speed and tilt; side engines turn to their side; landing pays more than anything else and hovering less than crashing; what a rocket sees depends only on where the pad is from it; the same seed learns the same; REINFORCE leaves the critic alone; PPO learns to land from nothing, and its critic prefers being over the pad.

## Code

- [`Proyecto/Assets/22_DeepReinforcementLearning`](../../Proyecto/Assets/22_DeepReinforcementLearning): scenes, scripts and tests of this demo (assembly `AICookbook.DeepReinforcementLearning`).

## References

- Schulman et al., "Proximal Policy Optimization Algorithms" (2017) and "High-Dimensional Continuous Control Using Generalized Advantage Estimation" (2015): the learning of demo 22.
- Ng, Harada and Russell, "Policy invariance under reward transformations" (1999): guiding with rewards without changing what is best, in demo 22.

---

← [21 · Digit Reader · Backpropagation](21-digit-reader-backpropagation.md) · [All demos](README.md) · [23 · Hex · Monte Carlo Tree Search](23-hex-monte-carlo-tree-search.md) →
