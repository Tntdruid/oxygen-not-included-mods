# Multi-Wire (Oxygen Not Included)

One cable with four separate circuits (red, blue, green, yellow). The power version of [Multi-Pipe](../MultiPipe).

![Cables and ports](art/preview.png)

| Building | Material | Research |
|---|---|---|
| Multi-Wire | 100 kg refined metal | `PrettyGoodConductors` |
| Multi-Wire Port | 25 kg refined metal | `PrettyGoodConductors` |
| Multi-Wire Plug | 25 kg refined metal | `PrettyGoodConductors` |

1. Build a **Multi-Wire**. Neighbouring pieces join by themselves.
2. Build a **Multi-Wire Port** on it where an ordinary wire should join, in a cell with both the cable and the wire.
   Or build a **Multi-Wire Plug** right on the power plug of a machine, generator, battery or transformer. It needs no ordinary wire.
3. Select the port or plug and pick a channel, also while it is still a blueprint. It stays closed until then.

All ports and plugs on the same channel of the same cable are one circuit, as if their wires were joined. Power has no direction, so there is only one kind of port.

## Rules

- The game itself runs the circuits: generators, batteries, transformers and overload work as with ordinary wires.
- Select a piece of cable to choose how much each channel can carry, from 1 to 200 kW. The setting is for all Multi-Wires in all saves. Until you change it, it is the same as Conductive Wire: 2 kW, or what another mod makes of that.
- The limit is for the whole circuit on a channel. A weaker wire or bridge on the same circuit lowers it, and an overload can damage a port. A damaged port is cut off until it is repaired.
- Two ports of different colours on the same ordinary wire join those two channels into one circuit.
- The cable shares its cell with ordinary wires, pipes and buildings. A port can sit on the plug of a machine, but it needs a piece of ordinary wire there. A plug is that wire itself, so its cell must be free of ordinary wire.
- Copy Settings works between ports, also as blueprints. Building a copy keeps the channel, also with the mod Blueprints Expanded.
- A port does not work in the cell of a rocket's own power plug.
- Deconstruct the cables and ports before removing the mod from a save.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the cables and links without game types; `tests/` runs it without the game.
The ports use the game's own way of joining cells without a wire (`AddSemiVirtualLink`, made for rockets).
The graphics are drawn by `python art/make_art.py [preview.png]`, which writes `anim/assets`.
