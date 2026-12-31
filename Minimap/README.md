# Minimap (Oxygen Not Included)

The whole planetoid in a small window, made to cost as little as possible. Get it on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867429201), or from the releases here.

- **Click or drag on the map**: moves the camera there.
- **White frame**: what the camera sees. **Yellow dots**: duplicants.
- **Drag the title bar**: moves the window. **Mouse wheel over the window**: changes its size.
- **- / +**: folds the window to its title bar. **Shift+M**: hides or shows it.

Buildings are coloured by their build menu category: yellow is power, light blue oxygen, blue plumbing, orange ventilation, green food, red refining. Tiles are grey, blueprints darker, and geysers and other features pink. Unexplored areas are black.

The mod adds nothing to the save, so it can be removed at any time.

## Why it is light

There is no second camera: the map is a picture with one pixel per cell, read from the game's own data. It is painted a few rows at a time, with a limit of about 0.25 ms per frame, and only sent to the graphics card when something changed. It rests half a second between rounds (two seconds while paused) and does nothing while hidden.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the painting and the layout without game types; `tests/` runs it without the game.
