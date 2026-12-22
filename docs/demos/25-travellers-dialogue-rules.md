# 25 · Travellers · Rule-Based Dialogue

**Dialogue Rules** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![Four travellers talk about what happens to them. Each line has conditions, and the most particular one that fits is heard.](../media/clips/DR_Travellers.gif)

Four travellers talk about what happens to them. Each line has conditions, and the most particular one that fits is heard.

## What to watch

The panel opens the last line: what the speaker knew that mattered, and the lines that lost, with the conditions that held in green and those that did not in red. Nobody chooses the special lines: they win because they ask for more.

## What to try

Break the bridge before they reach it, once on the first lap and once after they have crossed it. Hurt somebody at night with wolves around. Then choose *Only the event*, as many games do, and count how often they say something out of place.

## Controls

- Click on a traveller: ouch
- 1: rain · 2: wolves · 3: break or mend the bridge · 4, 5, 6: find food, coins or bones
- Right panel: who wins, the facts behind the last line and the lines that lost
- P: pause · R: start again

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Every line is a rule in a text file: what happens and who speaks, the conditions, the words, what is remembered and what follows. `place mara | at=bridge broken crossed>0 | It held for eighty years. Last time was its last. | waded+1 | pip:guilty` needs no code. When something happens, the world, the health of the speaker, the event and the memory are put in one flat list of facts, all of them numbers, so every condition is an interval. Each traveller is asked, and the rule with most conditions among those that hold wins; whoever has spoken last lets others go first, and a line rests 260 seconds after being heard. Rules are kept on shelves by event and speaker, the most demanding first, so the first that holds is the best: with 20,000 made-up rules it looks at 28 of them and takes 1.3 microseconds, against 180 for asking every rule. In half an hour of walking they say some 320 lines, 134 of them different, and none out of place. Choosing by the event alone, 46% do not fit what is going on. The answers are what makes it sound like talk: a line can ask somebody else to react to it, and that reaction is chosen with the same rules.

## Tests

`AICookbook.DialogueRules.Tests`: Conditions, changes and answers are read from the text, and a broken line is reported; the most particular line wins, then the next while it rests; shelves find the same as asking 10,000 rules one by one; every answer has somebody to give it; nothing out of place is said in half an hour, unless conditions are ignored; lines do not repeat before their rest and nobody is left silent; what is said is remembered, and private memories stay private; a blow interrupts; the same seed tells the same story.

## Code

- [`Proyecto/Assets/25_DialogueRules`](../../Proyecto/Assets/25_DialogueRules): scenes, scripts and tests of this demo (assembly `AICookbook.DialogueRules`).
- [`Lines.txt`](../../Proyecto/Assets/25_DialogueRules/Resources/Lines.txt): everything they can say. Add a line and it works.

## References

- Elan Ruskin, "AI-driven Dynamic Dialog through Fuzzy Pattern Matching" (GDC 2012): the rules, facts and scores of demo 25.

---

← [24 · Warehouse Robots](24-warehouse-robots.md) · [All demos](README.md) · [26 · Duel · Adaptive Opponent](26-duel-adaptive-opponent.md) →
