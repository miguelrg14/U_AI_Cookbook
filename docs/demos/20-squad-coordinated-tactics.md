# 20 · Squad · Coordinated Tactics

**Squad Tactics** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Four soldiers take a position as one: support pins the defenders down while the flankers go round the sandbags.](../media/clips/Squad_Assault.gif)

Four soldiers take a position as one: support pins the defenders down while the flankers go round the sandbags.

## What to watch

The squad moves up in formation out of reach, then splits. The support pair bounds forward from cover to cover, one moving while the other covers, and keeps every defender's head down with suppressing fire. Only then do the flankers go round, by the least dangerous way, to where the sandbags no longer protect them.

## What to try

Watch four soldiers take a position as one: support pins the defenders down while the flankers go round the sandbags; switch suppressing fire or bounding overwatch off, or let every soldier fight on its own, and fight 40 battles of each in the background to compare.

## Controls

- Right panel: coordinated squad or every soldier on its own
- Switch suppressing fire or bounding overwatch off to see what each is worth
- Show the danger map and the spots the squad reads from the ground
- Fight 40 battles of each in the background and compare
- G: AI debug view (what each soldier is doing)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Four attackers against three defenders behind sandbags, in a village of houses (which hide) and low walls (which only protect a soldier crouched right behind them, against fire coming over the wall). The squad reads the ground the same way the defenders' fire does: a danger map counts, for every cell, how many defenders could shoot at it (less if it is behind cover from them or they are pinned), and every spot is marked as cover to fire from or as a flank, where the sandbags don't protect the defenders. It moves up in formation (each soldier takes the slot that makes the squad walk least), then splits: the support pair bounds forward from cover to cover, one moving while the other covers it, and keeps every defender's head down with suppressing fire (three times the shots, barely aimed). Only then do the flankers go round, by the least dangerous path, and shoot the defenders past their sandbags. Over 200 battles the coordinated squad took the position every time without losing anyone, in 32 s on average; the same four soldiers each fighting on its own (nearest cover, shoot what you can) won 47% of the time, lost about one soldier per battle and took more than three times as long. Taking parts away shows what each is worth: without suppressing fire the squad won 3% of the battles and lost nearly everyone, without bounding overwatch it won 38%. With the defenders shooting three times as well, the coordinated squad still won 97% of battles and the soldiers on their own 8%.

## Tests

`AICookbook.Squad.Tests`: Houses block sight and low walls don't; a low wall covers only whoever is right behind it, from the front; paths go round every box; the safest path is longer but less dangerous than the shortest; the danger map is high in the open, low behind cover and nil out of sight; spots tell cover from flank; formations turn with their heading and slots go to whoever walks least; suppression pins at 1 and releases only much later; cover and suppression make hits rarer; battles are repeatable; the squad goes through its plan in order, never moves both support soldiers at once while bounding, and its flankers end up where the sandbags don't help; over 20 battles it beats the soldiers on their own at two levels of defender aim, and falls apart without suppressing fire or without bounding.

## Code

- [`Proyecto/Assets/20_Squad`](../../Proyecto/Assets/20_Squad): scenes, scripts and tests of this demo (assembly `AICookbook.Squad`).

## References

- Remco Straatman, William van der Sterren and Arjen Beij, "Killzone's AI: Dynamic Procedural Combat Tactics" (GDC 2005): reading cover and danger from the ground, in demo 20.
- Jeff Orkin, "Three States and a Plan: The AI of F.E.A.R." (GDC 2006): goal-oriented action planning in demo 13, and squad behaviours such as suppressing fire and flanking in demo 20.

---

← [19 · Agent · Navigation Mesh](19-agent-navigation-mesh.md) · [All demos](README.md) · [21 · Digit Reader · Backpropagation](21-digit-reader-backpropagation.md) →
