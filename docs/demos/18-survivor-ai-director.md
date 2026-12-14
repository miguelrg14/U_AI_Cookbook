# 18 · Survivor · AI Director

**AI Director** · [▶ Play it in the browser](https://miguelrg14.github.io/U_AI_Cookbook/) · [All demos](README.md)

![A director paces the enemies by the survivor's intensity: build up to a peak, then a rest, whatever the survivor's skill.](../media/clips/Director_Run.gif)

A director paces the enemies by the survivor's intensity: build up to a peak, then a rest, whatever the survivor's skill.

## What to watch

Damage and close kills raise the survivor's intensity; calm lowers it. The director sends waves out of sight until it peaks, then sends nothing until the survivor has rested, and sizes the next wave by what the last one cost. Set the skill low, then high, with each pacer: the timer overwhelms one and bores the other.

## What to try

Watch the director build the enemies up to a peak and then let the survivor rest; make the survivor weak or strong and compare with a fixed timer, or hurt it and send a mob yourself.

## Controls

- Right panel: AI director or fixed timer, the survivor's skill and the director's knobs
- Right panel: hurt the survivor or send a mob, and watch the director answer
- G: AI debug view (the phase, intensity and health)

Every demo also has a help panel (**H**) and the AI debug view (**G**); **Esc** goes back to the menu.

## How it works

A survivor bot walks a corridor while enemies rush at it from out of sight, and a director decides when they come, in the way Valve described the director of Left 4 Dead. What the survivor goes through is summed up in its intensity: damage and kills up close raise it, and it falls once nothing has threatened the survivor for a few seconds. The director goes round a cycle: build up (send waves until the intensity peaks), peak (hold off a few seconds), fade (send nothing until the intensity is low and the last enemy is dead) and relax (a quiet stretch, ended by time or by distance walked, with a health kit ahead if the survivor needs one). Two rules of my own size the waves to the survivor: each wave is a little bigger than the last if it cost under 20 health and 30% smaller if it cost more, and a badly hurt survivor gets a rest instead of another wave. Against a timer that sends four enemies every 10 s (and a health kit every 45 s), measured over 16 ten-minute runs at each skill: with a weak survivor the timer averaged 16 deaths and the director under 1; with an average or strong one the timer never pushed the intensity up at all, while the director took every survivor from calm to intense about 12 times in ten minutes, with more kills the better it fought.

## Tests

`AICookbook.Director.Tests`: The corridor's length and positions; enemies always appear out of sight, ahead or behind; intensity rises with damage and falls only after a calm spell; the survivor fights off a small group and walks on, is overwhelmed by a mob and gets back up, picks up kits and starts again at the end; the director goes round its phases in order and sends nothing while the survivor rests, makes its waves smaller for a weak survivor and as big as they get for a strong one, and rests a badly hurt survivor with a kit; the timer sends a group every interval; over ten minutes the director keeps the same rises and falls for weak and strong survivors, while the timer overwhelms the weak one and never stretches the strong one.

## Code

- [`Proyecto/Assets/18_Director`](../../Proyecto/Assets/18_Director): scenes, scripts and tests of this demo (assembly `AICookbook.Director`).

## References

- Michael Booth, "The AI Systems of Left 4 Dead" (AIIDE 2009): the director's intensity and its build up, peak, fade and relax cycle in demo 18.

---

← [17 · Kitchen · HTN Planning](17-kitchen-htn-planning.md) · [All demos](README.md) · [19 · Agent · Navigation Mesh](19-agent-navigation-mesh.md) →
