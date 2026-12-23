# 27 · Village · Smart Objects

**Smart Objects** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Twelve people with needs in a village where each object says what it gives. Put a new one and they use it: nobody has to be told.](../media/clips/SO_Village.gif)

Twelve people with needs in a village where each object says what it gives. Put a new one and they use it: nobody has to be told.

## What to watch

The lines go from the chosen one to what was on offer: the wider, the more it was worth, in the colour of the need it fills. The panel splits each offer into the needs it is good for. Watch a bench get more attractive once somebody sits on it.

## What to try

Put a second pond next to the houses and see the first one empty. Take the well away. Then choose *Forgets the clock* and look at the green chart go down over the next two days.

## Controls

- Click on somebody, or Tab: what they were offered and what it was worth
- 1 to 8 and click: put something new · Right click: take it away
- P: pause · R: start again

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Each object carries adverts: what it gives in an hour for each need, for how long, what it costs and when it is open. A villager only ever sees that list. For each offer it works out how much better it would be afterwards, with a curve where the first bite matters more than the last, and divides by the hours it takes to walk there and to do it. The best one wins, or one nearly as good, so that not all go to the same place at once. Things with somebody already there give more company, so people gather by themselves. An advert for something nobody has seen before works the first day, without touching the villagers.

Four ways to choose, in the same village, over 10 days and 4 seeds:

| They choose | How well they are | Time with a need almost empty |
|---|---|---|
| Best per hour | 88.2% | 12.6% |
| The best, forgetting the time it takes | 82.6% | 23.0% |
| The nearest thing for the worst need | 74.3% | 39.2% |
| By lot | 48.2% | 87.0% |

Nobody has a timetable, but the bed gives far more in the dark: they sleep 9 hours a day, 83% of them between eight and eight.

[Utility AI (10)](10-rabbits-foxes.md) also gives each action a score, but there the actions belong to the animal. Here they belong to the object, and that is what lets the village grow without touching who lives in it.

## Tests

`AICookbook.SmartObjects.Tests`: Counting the time it takes is the best of the four ways, with at most 70% of the time in need of any other; an object of a kind nobody has seen is used the same day, and left when it goes; nobody shares a spot, spends what they do not have or stays behind a closed door, in four days of the four ways; they sleep at night though nobody tells them; the same offer is worth less further away and more the more it is needed; company calls for company; without the well, washing is what goes wrong; the same seed lives the same life.

## Code

- [`Proyecto/Assets/27_SmartObjects`](../../Proyecto/Assets/27_SmartObjects): scenes, scripts and tests of this demo (assembly `AICookbook.SmartObjects`).

## References

- Kenneth Forbus and Will Wright, "Some notes on programming objects in The Sims" (2001): objects that carry what can be done with them and advertise it.
- Dave Mark, "Behavioral Mathematics for Game AI" (2009): the curves that turn a need into a worth.

---

← [26 · Duel · Adaptive Opponent](26-duel-adaptive-opponent.md) · [All demos](README.md) · [28 · Ant Colony · Stigmergy](28-ant-colony.md) →
