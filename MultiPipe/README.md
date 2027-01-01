# Multi-Pipe (Oxygen Not Included)

One pipe with four separate channels (red, blue, green, yellow), each with its own liquid or gas. Get it on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867040461), or from the releases here.

| Size | Liquid per channel | Gas per channel | Material | Research (liquid / gas) |
|---|---|---|---|---|
| Multi-Pipe | 10 kg/s | 1 kg/s | 100 kg, same as a Liquid Pipe | `ImprovedLiquidPiping` / `ImprovedGasPiping` |
| Large Multi-Pipe | 20 kg/s | 2 kg/s | 40 kg steel | `LiquidTemperature` / `HVAC` |
| Huge Multi-Pipe | 40 kg/s | 4 kg/s | 80 kg steel | `HighTempForging` |

- **Input**: moves liquid or gas from an ordinary pipe in the same cell to a channel.
- **Output**: moves it from a channel to an ordinary pipe in the same cell.
- **Connector**: built on the pipe input or output of a building, on top of a Multi-Pipe. Joins the building directly to a channel, with no ordinary pipe. It finds out by itself which way to move the contents. It delivers as much as the Multi-Pipe can move, so one is enough for a Huge one; taking from a building goes at the speed of an ordinary pipe. The cell must be free of ordinary pipes.

Pick the channel by selecting the input, output or connector, also while it is still a blueprint. It stays closed until a channel is picked. Copy Settings works between inputs and outputs, and between connectors, also as blueprints. Building a copy keeps the channel, also with the mod Blueprints Expanded.

**Sort** is for mixed contents, like a building that sends both oxygen and hydrogen out of one output. An input or connector on Sort gives each kind its own channel: one that already holds it, or else a free one. It keeps the channel when it runs empty. Point at it to see which colour each kind got; pick Sort again to start over.

## Rules

- Neighbouring Multi-Pipes join by themselves, in any size. The smallest pipe decides the flow of the channel.
- Liquid and gas Multi-Pipes are separate, and can cross in the same cell. Both can share a cell with ordinary pipes, wires and buildings.
- An output never gives an ordinary pipe more than it has room for. To use a flow of 40 kg/s, build four inputs and four outputs on the channel.
- Another size can be built on top of a pipe. The contents stay.
- When smaller pipes hold a line back, select a larger one: "Find Small Pipe" moves the camera to each place with a smaller pipe, and "Upgrade Small Pipes" orders the larger size on top of all of them at once.
- A channel is one shared tank: the contents are available everywhere in the pipe at once. Each pipe has room for one second of flow.
- A channel holds one liquid or gas at a time. Another one waits outside until the channel is empty.
- The contents do not exchange heat with the surroundings.
- Drops in each lane show the contents and which way they run. More flow gives more drops, and they stand still when nothing moves.
- Deconstructing a pipe spills what was in it.
- Empty and deconstruct the pipes before removing the mod from a save.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the network without game types; `tests/` runs it without the game.
The graphics are drawn by `python art/make_art.py [preview.png]`, which writes `anim/assets`.
