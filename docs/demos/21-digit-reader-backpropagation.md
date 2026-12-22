# 21 · Digit Reader · Backpropagation

**Neural Networks** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A network written from scratch learns to read digits in front of you by backpropagation. Then draw one yourself.](../media/clips/NN_Backpropagation.gif)

A network written from scratch learns to read digits in front of you by backpropagation. Then draw one yourself.

## What to watch

It starts answering at random and reads 9 out of 10 digits after a few seconds. The small pictures are what each neuron of the first layer looks for; the blue and orange map under the canvas shows which strokes convinced it. In Points, watch the straight borders of the first layer combine into curves in the next ones.

## What to try

Draw digits in your own handwriting until it fails. In Points, try the spirals with a single layer of 3 neurons and then with 8 · 8.

## Controls

- Left drag on the canvas: draw a digit · Right click or C: clear it
- Right panel: digits or points, network, activation, optimiser, learning rate and speed
- In Points, left or right drag: add orange or blue points
- P: pause · R: restart with other weights

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A fully connected network, its backpropagation and three optimisers (SGD, momentum and Adam) written without any library, and a check that matters more than any other: every gradient is compared with the slope measured by moving that weight a little. There is no data set either: each digit is a way of writing it, as strokes, that gets slanted, turned, stretched and shaken before it is drawn on a 16 × 16 grid, so no two are the same and the network can't learn them by heart. What you draw is centred and scaled in the same way. With 40 and 24 neurons (11,514 weights) it reads about 97% of new digits after 6,000 examples and over 99% after 25,000. Those are its own synthetic digits; a person's handwriting is harder. Pulling the weights a little towards zero (weight decay) keeps the same accuracy and makes the pictures of the first layer half as noisy, enough to recognise strokes in them. The map under the canvas is the same backward pass taken one step further, down to the pixels: which ones would make it surer of its answer. In Points, the same code splits a square into two colours, and each neuron shows what it answers over the whole of it.

## Tests

`AICookbook.NeuralNetworks.Tests`: Every gradient, of weights, biases and inputs, against the measured slope for the three activations; gradients of several examples add up and a step clears them; softmax with huge numbers; the limit on the length of a step; every optimiser learns every pattern of points; a network without hidden layers can't split the rings; digits of another seed are read after training and not before; drawings are centred whatever their size; digits stay inside the grid.

## Code

- [`Proyecto/Assets/21_NeuralNetworks`](../../Proyecto/Assets/21_NeuralNetworks): scenes, scripts and tests of this demo (assembly `AICookbook.NeuralNetworks`).

## References

- Rumelhart, Hinton and Williams, "Learning representations by back-propagating errors" (Nature, 1986): backpropagation, in demo 21.
- Kingma and Ba, "Adam: A Method for Stochastic Optimization" (2014), and Loshchilov and Hutter, "Decoupled Weight Decay Regularization" (2017): the optimiser of demos 21 and 22.

---

← [20 · Squad · Coordinated Tactics](20-squad-coordinated-tactics.md) · [All demos](README.md) · [22 · Rocket Landing · PPO](22-rocket-landing-ppo.md) →
