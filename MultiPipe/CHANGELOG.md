# Changelog

## 0.3.5 (2027-01-02)

- Changed: pipes, inputs and outputs are deconstructed in 5 seconds of work, half the building time, like the game's own. It was 30 seconds.
- Fixed: the deconstruct icon went away from a pipe, input, output or connector when the duplicant was called away before it was done.

## 0.3.4 (2027-01-01)

- Fixed: the drops ran backwards in a branch of the pipe when the supply paused and another branch was in use. Only the picture was wrong, not the flow itself.

## 0.3.3 (2027-01-01)

- The text on a pipe tells that the amounts are for the whole line, how much there is room for, and what comes in and goes out per second.
- Inputs, outputs and connectors show how much they move themselves.

## 0.3.2 (2027-01-01)

- The drawing of pipes and flow now only uses parts of Unity that the game uses itself. Others can be missing in the game of some players, which then gives the error "Method not found".

## 0.3.1 (2027-01-01)

- Building a copy of an input, output or connector keeps its channel, both with the game's copy button and with the mod Blueprints Expanded.

## 0.3.0 (2026-12-31)

- Find Small Pipe, a button on a pipe that is held back: moves the camera to the smaller pipes on the line, one place after the other.
- Upgrade Small Pipes: orders the size of the selected pipe on top of all smaller ones on the line at once. The contents stay.
- The status tells how many smaller pipes hold a pipe back.

## 0.2.0 (2026-12-31)

- Connector for liquid and gas: built directly on the input or output of a building, so it needs no ordinary pipe. It finds the direction by itself, also on the ports of buildings from other mods.
- A connector delivers as much as the Multi-Pipe can move: up to 40 kg/s of liquid or 4 kg/s of gas.
- Sort, a new choice on inputs and connectors: mixed contents, like the oxygen and hydrogen from one output, are split into a channel each.
- Inputs and connectors say when their channel is full.
- Cheaper pipes: 100 kg for a Multi-Pipe, 40 kg steel for a Large one (was refined metal) and 80 kg steel for a Huge one. All were 200 kg.

## 0.1.0 (2026-12-30)

- First version: Multi-Pipe, input and output for liquids, four channels.
- New inputs and outputs are closed until a channel is picked, and the channel can be picked on the blueprint.
- Own graphics: a pipe with four coloured lanes, and inputs and outputs in the colour of their channel. The Multi-Pipe lights up in the plumbing overlay.
- Large and Huge Multi-Pipe with two and four times the flow. They can be built on top of a smaller pipe and keep its contents.
- Gas Multi-Pipes in the same three sizes, with their own input and output.
- The flow is shown as drops in the colour of the contents, gliding from inputs to outputs. More flow gives more drops.
- Pointing at a Multi-Pipe, input or output shows its contents, also in the pipe overlays.
