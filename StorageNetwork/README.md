# Storage Network (Oxygen Not Included)

Digital storage for solids, liquids and gases, inspired by Refined Storage for Minecraft.

- **Storage Controller**: powers the network. 120 W, plus 20 W per drive (Large Disk Drive 40 W, Huge Disk Drive 80 W) and 10 W per importer, exporter or terminal. A second one is a backup.
- **Storage Cable**: joins neighbouring cables by itself. Can share a cell with buildings, pipes and wires. A building is connected when a cable runs through one of its cells. In the Conveyor Overlay a port icon shows where: blue when connected, grey when not.
- **Disk Drive**: 100 t. Duplicants and Auto-Sweepers can take items out of it, and deliver the items chosen in its filter. The network ignores that filter.
- **Autocrafter**: keeps 1-10,000 kg in stock of each chosen item by filling the queues of the machines on the network, also for ingredients that have to be made first.
- **Network Link** (steel and plastic): joins its network with those of all other Network Links on the same channel (1-10), also on other planetoids and in rockets. 480 W each.
- **Large Disk Drive** (steel) and **Huge Disk Drive** (steel and plastic): 400 t and 1600 t. Otherwise like the Disk Drive.
- **Storage Terminal**: pick-up point for duplicants. Its list shows and searches everything in the network. Keeps 1-1000 kg ready of each chosen item (20 t in all) and sends back what is no longer chosen.
- **Storage Importer**: built on top of a building. Moves its products, what duplicants may take out of it, and items on the floor in front of it into the Disk Drives. Without a building it is a drop-off: duplicants deliver the chosen items to it, and it takes items from the floor in its cell.
- **Storage Exporter**: built on top of a building. Keeps it supplied with fuel or other deliveries, ingredients for queued recipes, or the contents of a storage.
- **Liquid Drive** (25 t) and **Gas Drive** (5 t): hold any mix of liquids or gases, and keep their temperature. Contents of the same kind are mixed.
- **Liquid Importer** and **Gas Importer**: empty a pipe into the drives. They take everything that comes.
- **Liquid Exporter** and **Gas Exporter**: fill a pipe with what is chosen in their list. Several choices share the pipe.

All are in Conveyance and need Solid Management (`SolidManagement`); the two larger disk drives and the Network Link need `SolidSpace`.

## Rules

- Importers and exporters stand on top of the building they serve, or inside the floor, ceiling or wall right next to it. The cable must run through the cell of the importer or exporter.
- Importers and exporters move nothing until items are chosen in their filter.
- Priority: a Disk Drive with higher priority is filled first and emptied last. An exporter or importer with higher priority goes first when goods or space are scarce. Equal priorities share.
- Linked networks are one network: one powered controller runs them all, terminals show the goods of every base, and an Autocrafter uses all their machines. A controller in each base keeps both going if the link loses power. Items never get lost: they stay in the drive they are in.
- "Forbid Pickup" on a Disk Drive makes duplicants use the terminals. Items outside a terminal then do not count as available.
- 50 kg/s per importer or exporter. Countable items move whole.
- Items keep their temperature, germs and freshness, and exchange heat and rot in a Disk Drive as in an ordinary storage.
- An exporter only takes over a delivery when the network has the item; otherwise duplicants deliver as usual.
- "Disable delivery" on a building stops duplicants, not the exporter.
- An importer or exporter cannot be built in the cell of a conveyor port; use another cell of the same building.
- Deconstructing a Gas Drive lets the gas out, and a Liquid Drive drops bottles, as the game's own reservoirs do.
- Deconstructing a Disk Drive drops its contents. Do that before removing the mod from a save, or the contents are lost.

## Autocrafting

- A machine takes part when it has a Storage Importer; otherwise its products would never reach the network. A Storage Exporter brings the ingredients.
- Neither needs a filter. If the exporter has one, only recipes whose ingredients are all ticked are used: that is how to keep a rare ore out of the crusher.
- At most 5 batches of a recipe are queued at a time, and only when the ingredients are in the Disk Drives. Of several recipes, the one with the most plentiful ingredients is used.
- Recipes you queue yourself are left alone and counted. A queue that the Autocrafter needs comes back if you clear it; untick the item instead.
- Machines that need a duplicant still do. The list only shows items that have been discovered.
- An item with a piece weight, such as a suit, is kept in whole pieces, and at least one.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the network and `src/Planner.cs` the autocrafting, both without game types; `tests/` runs them without the game.
`art/make_art.py` draws the graphics and writes them to `anim/` in the game's format (`python art/make_art.py preview.png`; needs Edge).
`src/World.cs` finds what a building has and needs, `src/Components.cs` has the buildings' behaviour.
