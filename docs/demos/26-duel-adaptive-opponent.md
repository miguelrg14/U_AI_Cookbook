# 26 · Duel · Adaptive Opponent

**Player Modelling** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A fencer that learns your habits as you fight, plays against them, and can hold back to keep the fight even.](../media/clips/AO_Duel.gif)

A fencer that learns your habits as you fight, plays against them, and can hold back to keep the fight even.

## What to watch

Under the bridge there is a column for each exchange: what each one did, who won, and how much the act of the left was expected. The line is one third, which is knowing nothing. See the bars turn yellow as it gets to know somebody.

## What to try

Fight it yourself with what it expects hidden, and look at the share it wins after 50 exchanges: people find it hard to be random. Then choose *Changing* at full speed and see the bars fall every 60 exchanges and grow back.

## Controls

- A, S, D: strike, parry or feint
- Right panel: who fights on the left, and how good the opponent wants to be
- V: show or hide what it expects · P: pause · R: start again

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Eight simple habits guess the next act at once: the favourite one, what came after the last one, two, three or four acts, the answer to what the opponent did, and what follows winning or losing. Each one counts what happened the other times that things looked the same, and old times fade. A habit that gave more than a third to what really happened gains trust, and trust fades too, so it has to keep being right (multiplicative weights). The opponent plays what beats the weighted guess, or at random when the guess is worth nothing: that way nobody can use its own habits against it. It decides before seeing. Share of the decided exchanges that it wins, over 60 duels of 600, against players that do something at random 15% of the time:

| On the left | It wins | In the first 40 |
|---|---|---|
| Random | 50% | 52% |
| Striker | 75% | 69% |
| Thinker | 78% | 69% |
| One song | 92% | 78% |
| Stubborn | 92% | 83% |
| Copycat | 95% | 89% |
| Changing | 71% | 69% |

Against somebody who changes, forgetting matters: remembering everything it wins 64%. To give an even fight it moves its skill a little after each exchange, down to losing on purpose if needed; asked to let the left win 35%, 50% or 65%, it gives that within one point against every style with a habit. Against somebody random it cannot: there is nothing to learn, and nothing to hold back.

## Tests

`AICookbook.AdaptiveOpponent.Tests`: Each act beats one and loses to another; guesses and trust add up to one; each habit is found, with a minimum share of wins; nobody wins against chance; forgetting helps against whoever changes; forty exchanges are enough to notice; it holds back to give the share of wins asked for; it decides before seeing.

## Code

- [`Proyecto/Assets/26_AdaptiveOpponent`](../../Proyecto/Assets/26_AdaptiveOpponent): scenes, scripts and tests of this demo (assembly `AICookbook.AdaptiveOpponent`).

## References

- Freund and Schapire, "A Decision-Theoretic Generalization of On-Line Learning" (1997): the trust in each habit of demo 26.
- Dan Egnor, "Iocaine Powder" (ICGA Journal, 2000): a player of rock, paper, scissors that weighs several predictors, the idea behind demo 26.

---

← [25 · Travellers · Rule-Based Dialogue](25-travellers-dialogue-rules.md) · [All demos](README.md) · [27 · Village · Smart Objects](27-village-smart-objects.md) →
