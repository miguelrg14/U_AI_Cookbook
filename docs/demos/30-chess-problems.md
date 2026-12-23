# 30 · Chess Problems · A Composer of Mates

**Problem Composition** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A program that invents chess problems: White has one way to force mate, and only one.](../media/clips/CP_Problems.gif)

A program that invents chess problems: White has one way to force mate, and only one.

## What to watch

While it composes, the board on the left changes all the time and the one on the right, the best so far, hardly ever. In a problem, the panel says what is beautiful in it and what is a flaw.

## What to try

Press the button for a tempting wrong move and see the only answer that saves Black. Then look at the solution and click its lines. On the knight page, put guards on the board until the far corner cannot be reached.

## Controls

- Drag a man, or click it and click where it goes
- 1, 2, 3: mate in one, two or three · N: next · C: compose a new one
- I: hint · Z: take back · S: solution
- Tab: the knight page · Click a square: block it or put a guard · T: tour

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

**The solver** goes through all the moves, without judging positions. White forces mate in *n* if some move leaves Black without a way out: after each legal answer, White must force mate in *n* - 1. To be fast it looks for mates in one before anything else, and it tries first the defence that beat the previous attempt, which often beats this one too.

| Problem | Moves made to find every solution (least, median, most) |
|---|---|
| Mate in 1 | 59, 98, 250 |
| Mate in 2 | 1,530, 3,416, 8,050 |
| Mate in 3 | 33,000, 91,000, 303,000 |

They are the 72 problems that come stored, all of them made by this program.

**The composer** is a local search. A step moves a man, adds one, takes one away, changes its kind or shifts the whole board. Positions without a solution are not all equal: it counts how few answers beat White's best try, and that shows the way. It accepts steps back now and then, as metal does while it cools, and starts again if it gets stuck.

**Beauty** is a sum. A quiet first move, a sacrifice, giving the king a square, different mates and *model* mates, in which each square around the king is denied just once, all add. A check or a capture on the first move, two answers to the same defence and men that do nothing take away. The weights are our own taste.

**The knight page** counts jumps to each square with a breadth first search. The tour that visits all 64 squares follows Warnsdorff's rule of 1823, always to where there are fewest ways on, and goes back when that fails.

Two limits. That a position could come from a real game is only partly checked: Black must have had a last move, and that is necessary but not enough. And these are honest problems, not masterpieces: many have defences with two answers.

## Tests

`AICookbook.ChessProblems.Tests`: On 300 random positions the solver finds the same solutions as a plain search without shortcuts; stalemate is not mate; every wrong try has an answer that saves Black; the longest defence lasts exactly the moves promised; every stored problem has one solution and no shorter mate; in a newly composed one no man can be taken away; the same seed composes the same problem; the knight reaches 1, 2, 9, 20, 21, 10 and 1 squares in 0 to 6 jumps from a corner; there is a tour from every square.

## Code

- [`Proyecto/Assets/30_ChessProblems`](../../Proyecto/Assets/30_ChessProblems): scenes, scripts and tests of this demo (assembly `AICookbook.ChessProblems`).

## References

- H. C. von Warnsdorff, "Des Rösselsprungs einfachste und allgemeinste Lösung" (1823): the rule for the tour of demo 30.
- Sebastian Lague, "Knight Jump Visualization" and "Mate in one Generator": the ideas behind demo 30. The code is our own.

---

← [29 · Round the World · Routes on a Planet](29-planet-routes.md) · [All demos](README.md) · [31 · The Bell Warden · Behaviour Trees](31-bell-warden.md) →
