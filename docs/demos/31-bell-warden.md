# 31 · The Bell Warden · Behaviour Trees

**Behaviour Trees** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![The Bell Warden raises its hammer over the hero while the tree beside them shows the branch that is running.](../media/31_bell_warden.png)

A final boss that is hard and fair, and its behaviour tree seen while it thinks.

## What to watch

A bot plays the hero. The lit branch is what the boss is doing; a ring beside a node is its cooldown running out. Under the tree are what was refused and why, what the boss knows, and its decisions of the last 20 seconds.

## What to try

Press Tab and take the sword. Roll always to the same side and the boss starts to aim there. Switch off wind-ups or the attack budget and see the fight stop being fair. Click a node to force it and right click to forbid it.

## Controls

- WASD: move · Space: roll · J or left click: light blow · K or right click: heavy blow
- L or Shift: block, and parry if it is just in time · E: drink
- Tab: who plays · P: pause · , and . : one tick back and on · R: again
- T: tree · B: lab · Drag the strip: go back in time

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

**The tree** has selectors, sequences, parallels, and decorators for cooldowns, repeats and guards. A guard watches its condition while a lower branch runs, and cuts that branch off in the same tick when the condition changes. That is how the boss drops a stroll to punish somebody who drinks.

**What makes it fair** are five rules, and each one is a switch:

| Rule | What it does |
|---|---|
| Wind-ups | Every attack is announced by the pose and by a mark on the ground |
| Budget | No two heavy threats without a gap in which to answer |
| Delay | It sees the hero as they were 13 ticks (217 ms) ago |
| Learning | It counts habits, such as the side of the roll, and leans on them within a limit |
| Director | It changes the tempo, never the damage, to bring wins near one half |

**The lab** plays 60 fights for each cell:

| Boss | Novice wins | Regular wins | Expert wins | Blows that land on a hero with a habit |
|---|---|---|---|---|
| Bell Warden | 17 % | 70 % | 92 % | 52 % |
| Picks at random | 8 % | 67 % | 97 % | 28 % |
| No learning | 17 % | 68 % | 97 % | 33 % |
| No attack budget | 0 % | 0 % | 0 % | 41 % |
| No human delay | 20 % | 63 % | 97 % | 51 % |
| No wind-ups | 0 % | 0 % | 0 % | 98 % |
| With director | 53 % | 52 % | 50 % | 47 % |

Two things are worth reading in it. Taking the delay away changes little here: with clear wind-ups, the reaction of the boss is not what decides. And the director is off at the start, so a beginner should turn it on.

A limit: two attacks, the jab and the sweep, make up over half of all it does, and the chain bell and the whirl are seldom seen.

## Tests

`AICookbook.BellWarden.Tests`: Random trees give the same results as a small evaluator written apart; a guard cuts off a running branch in the same tick; cooldowns hold; an ideal player with 250 ms of reaction can avoid every attack; the budget is never broken in long fights; nothing is decided from input newer than the delay; learning helps against a habit and not against chance; the director brings three levels near half of wins; the same seed gives the same fight; a tick makes no garbage; the strip of decisions replays equal.

## Code

- [`Proyecto/Assets/31_BellWarden`](../../Proyecto/Assets/31_BellWarden): scenes, scripts and tests of this demo (assembly `AICookbook.BellWarden`).

## References

- D. Isla, "Handling Complexity in the Halo 2 AI" (GDC, 2005): behaviour trees in games.

---

← [30 · Chess Problems · A Composer of Mates](30-chess-problems.md) · [All demos](README.md)
