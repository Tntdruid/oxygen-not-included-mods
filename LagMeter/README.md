# Lag Meter (Oxygen Not Included)

Finds out what makes the game slow. It does not make the game faster by itself.

1. Load the save, and press **Shift+L**. The game pauses for a moment while the meter prepares.
2. Play for a few minutes at the speed where it is slow.
3. Press **Shift+L** again. The report is written to `Documents\Klei\OxygenNotIncluded\LagMeter`.

The report has the time per frame for each mod and each part of the game, and a list of the stutters: how long they took, what took the time in that very frame, and whether the game saved or cleaned up memory at the time.

## How to read it

- Every line is *own* time: what a part starts inside another part is only counted in the inner one.
- **Not measured** is everything outside the code that is timed: drawing, layout of the interface, the cleaning of memory, and waiting for the screen. With a 60 Hz screen a fast frame still takes 16.7 ms, and the rest of it is waiting.
- **On other threads** does not delay a frame directly.
- Measuring costs time too. The report says about how much.
- What a mod changes *inside* a method of the game (a transpiler) is counted as the game.
- Time while the game is paused is left out.

The mod adds nothing to the save, so it can be removed at any time. It does nothing until Shift+L is pressed. Restart the game after measuring to be rid of all of it.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the meter without game types (`tests/`), and `src/Hooks.cs` puts the clock into methods (`hooktests/`, run with the Harmony of the game).
