# 04 · Three Map Generators

**Procedural Generation** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![The same map made three ways: fractal noise, a cave-carving cellular automaton and wave function collapse.](../media/clips/PCG_ProceduralGeneration.gif)

The same map made three ways: fractal noise, a cave-carving cellular automaton and wave function collapse.

## What to watch

Noise decides every cell on its own from its coordinates; the automaton lets each cell copy its neighbours until caverns appear; wave function collapse fixes road tiles one at a time and rules out whatever can't fit next to them, so every road ends up connected.

## What to try

Switch generator, turn its knobs and step it to see how each one builds a map.

## Controls

- Panel: switch generator, change its parameters, step it
- Point at a cell: see its values

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

Three generators on one panel, each written from scratch: fractal Perlin noise cut into biomes (every cell is computed alone), a cave-carving cellular automaton (every cell copies its neighbours) and wave function collapse with 16 road tiles (each choice rules out what can't fit next to it, so every road ends up connected). Tests check that WFC always finishes with a consistent map and that the automaton removes isolated cells.

## Code

- [`Proyecto/Assets/04_ProceduralGeneration`](../../Proyecto/Assets/04_ProceduralGeneration): scenes, scripts and tests of this demo (assembly `AICookbook.ProceduralGeneration`).

## References

- Maxim Gumin, [WaveFunctionCollapse](https://github.com/mxgmn/WaveFunctionCollapse) (2016): the algorithm behind the road generator of demo 04 (the implementation here is my own, with simple tiles).

---

← [03 · Predator & Prey](03-predator-prey.md) · [All demos](README.md) · [05 · Connect Four · Minimax to a Game Engine](05-connect-four-minimax-to-a-game-engine.md) →
