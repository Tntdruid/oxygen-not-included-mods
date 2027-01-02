# Oxygen Not Included mods

| Mod | What it does |
|---|---|
| [Multi-Pipe](MultiPipe) | One pipe with four separate channels, each with its own liquid or gas. Three sizes, up to 40 kg/s of liquid per channel, and connectors that join a building directly to a channel. Also on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867040461). |
| [Multi-Wire](MultiWire) | One cable with four separate circuits, with a limit you choose. Ports join ordinary wires to a colour, and plugs join a building directly. |
| [Storage Network](StorageNetwork) | Digital storage for solids, liquids and gases, with importers, exporters, terminals, autocrafting, its own machines and links between planetoids. Inspired by Refined Storage for Minecraft. |
| [Minimap](Minimap) | A light minimap of the whole planetoid. Click it to move the camera. Also on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867429201). |
| [Move Building](MoveBuilding) | Move a building with its contents and settings, without tearing it down. Also on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3868891596). |
| [Lag Meter](LagMeter) | Shows what makes the game slow: the time of each mod and each part of the game, and what caused every stutter. |

**Multi-Pipe**

![Multi-Pipes in three sizes for liquid and gas](MultiPipe/art/preview.png)

**Storage Network**

![Controller, drives, terminal, importers and exporters](StorageNetwork/art/preview.png)

## Install

1. Download the zip of the mod from [Releases](https://github.com/Tntdruid/oxygen-not-included-mods/releases).
2. Close the game, and unpack the zip in `Documents\Klei\OxygenNotIncluded\mods\Local` (create `Local` if it is missing), so you get `mods\Local\MultiPipe\mod.yaml`.
3. Start the game and turn the mod on under Mods.

Made for game build 766861 or newer. The mods are early versions: keep a copy of your save, and read the rules in the README of each mod before removing it from a save.

## Development

Each mod has its own folder with source, tests, graphics, README and changelog. `install.ps1` tests, builds and installs it; change `$target` in it, and `GameManaged` in the `.csproj`, if your folders are elsewhere. Needs the .NET SDK and the game.

Each mod has its own version and release, tagged `<Mod>-v<version>`.

`python tools/steam_text.py <Mod>` writes the change notes and the "What's new" section for the Steam Workshop from the changelog of the mod; `python tools/test_steam_text.py` tests it.

## License

[MIT](LICENSE). Not affiliated with Klei Entertainment.
