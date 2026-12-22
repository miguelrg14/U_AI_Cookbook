# 23 · Hex · Monte Carlo Tree Search

**Game Tree Search** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A player that only knows the rules of Hex finishes the game at random thousands of times and plays what wins most.](../media/clips/MCTS_Hex.gif)

A player that only knows the rules of Hex finishes the game at random thousands of times and plays what wins most.

## What to watch

Red joins left and right, Blue joins top and bottom. The strip below the board is the tree: each block is a move, as wide as the games spent on it, with the replies under it and the colour of who is winning. See how it narrows as the search makes up its mind.

## What to try

Give RAVE 1,000 games per move and UCT ten times more: RAVE still wins two games out of three. Then click on a cell and try to beat it, first with its advice on the board and then without it.

## Controls

- Click on a cell: play there, taking over the side to move
- Right panel: who plays each colour, games per move and size of the board
- T: where it looks · E: the game it expects · V: who ends up with each cell
- U: undo · P: pause · R: new game

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Hex is easy to try at random: a full board always has exactly one winner, and the order of the moves does not matter to who it is, so a random game is just dealing the empty cells between both sides (100,000 to 300,000 games per second on one core). *Random* spends the same number of games on each move. *UCT* grows a tree and picks at each step the move with the best results plus a bonus for those tried little. *RAVE* gets much more out of each game: every cell a side holds at the end counts as if it had played there now, and that shared clue weighs less as the move gathers results of its own. With 1,000 games per move on a 9 x 9 board, UCT beats Random in 94% of 200 games and RAVE beats UCT in 98%, taking the first move in turns and drawing the opening. With 10,000 games on 11 x 11 RAVE still wins 75% of 40. Four times more games are worth a lot to UCT (93%) and little to RAVE (57%): the clue already gave it most of what they would find. After a move, the part of the tree under it is kept and packed at the front of the arrays, without making any garbage.

## Tests

`AICookbook.MonteCarloTreeSearch.Tests`: A full board has exactly one winner; what touches and what does not; the winning chain has no gaps; each method takes the winning move, and those with a tree block the losing one; visits add up; following a move keeps exactly what was learned under it and the tree stays sound; a full tree keeps searching; the same seed thinks the same; UCT beats random games and RAVE beats UCT with the same number of games.

## Code

- [`Proyecto/Assets/23_MonteCarloTreeSearch`](../../Proyecto/Assets/23_MonteCarloTreeSearch): scenes, scripts and tests of this demo (assembly `AICookbook.MonteCarloTreeSearch`).

## References

- Kocsis and Szepesvári, "Bandit based Monte-Carlo Planning" (2006): UCT, in demo 23.
- Gelly and Silver, "Monte-Carlo tree search and rapid action value estimation in computer Go" (Artificial Intelligence, 2011): RAVE, in demo 23.

---

← [22 · Rocket Landing · PPO](22-rocket-landing-ppo.md) · [All demos](README.md) · [24 · Warehouse Robots](24-warehouse-robots.md) →
