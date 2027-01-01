# Storage Network (Oxygen Not Included)

Digital storage for solids, liquids and gases, inspired by Refined Storage for Minecraft.

- **Storage Controller**: powers the network. 120 W, plus 20 W per drive (Large ones 40 W, Huge ones 80 W, an External Storage 10 W) and 10 W per importer, exporter, terminal, sensor or machine. A Network Farm Tile takes 80 W more while it cools or heats, and a Network Deodorizer or Network Algae Terrarium 60 W while it works, a Network Item Sweeper, Network Liquid Sweeper or Network Air Purifier 120 W and a Network Carbon Skimmer or Network Cooler up to 240 W. A second one is a backup.
- **Storage Cable**: built from metal ore or refined metal. Joins neighbouring cables by itself. Can share a cell with buildings, pipes and wires. A building is connected when a cable runs through one of its cells. In the Conveyor Overlay a port icon shows where: blue when connected, grey when not.
- **Disk Drive**: 100 t. Duplicants and Auto-Sweepers can take items out of it, and deliver the items chosen in its filter. The network ignores that filter, unless "Gather Chosen" is on: then it moves the chosen items here from all other drives, 50 kg/s from each, and puts new ones here first, whatever the priority. Drives on linked planetoids give theirs too. Other items still go here as before. If several drives gather the same item, each keeps what it has. A storage with an External Storage keeps what is chosen in its own filter.
- **Autocrafter**: keeps 1-10,000 kg in stock of each chosen item by filling the queues of the machines on the network, also for ingredients that have to be made first. "Per Duplicant" multiplies the amount by the number of duplicants.
- **Network Smelter** (steel, 1600 W): makes the recipes of the Metal Refinery and the Kiln.
- **Network Crusher** (480 W): makes the recipes of the Rock Crusher.
- **Network Kitchen** (steel, 480 W): makes the recipes of the Microbe Musher, Electric Grill, Gas Range and Deep Fryer.
- **Network Workshop** (steel, 480 W): makes the recipes of the Crafting Station, Textile Loom, Exosuit Forge and Apothecary, such as suits, clothes and medicine.
- **Network Generator** (steel): burns the fuels chosen in its list from the drives, one at a time, with the numbers of the generator made for each: 600 W from 1 kg/s of Coal, 800 W from 100 g/s of Hydrogen or 90 g/s of Natural Gas, 2 kW from 2 kg/s of Petroleum, and so on, also for generators from other mods. Carbon Dioxide, Polluted Water and the like go to the drives, or into the room when there is no space for them. Starts when the batteries on its wire are below the chosen charge (50 %) and runs until they are at 95 %. It holds fuel for 100 seconds and runs on that while the network is down, so it can start the Storage Controller again. Its list only shows fuels, and can be used when it is built.
- **Network Water Purifier** (240 W): turns Polluted Water into Water, 10 kg/s, with 2 kg/s of sand or another filter material. Leaves 0.4 kg/s of Polluted Dirt.
- **Network Oil Well** (240 W): built on an Oil Reservoir, for the price of the game's Oil Well. Turns 1 kg/s of Water into 3.33 kg/s of Crude Oil and 33 g/s of Natural Gas, straight into the drives. No pressure to release.
- **Network Farm Tile**: a farm tile with a cable instead of a pipe. Brings what the plant asks for from the drives, and keeps the plant itself in the range where it grows: up to 4 kDTU/s, for 80 W on the Storage Controller while it works. No wire needed.
- **Network Deodorizer**: turns Polluted Oxygen up to 3 tiles away into Oxygen, 500 g/s, five times as fast as a Deodorizer and with the same amounts per kilogram: 667 g/s of sand or another filter material from the drives, and 717 g/s of Clay back. No wire needed: 60 W on the Storage Controller while it cleans. It uses the filter material there is most of, and only while the network has more of it than "Keep in Network" (500 kg to begin with).
- **Network Carbon Skimmer**: washes Carbon Dioxide up to 3 tiles away out of the air, 600 g/s, twice as fast as a Carbon Skimmer and with the same amounts per kilogram: up to 2 kg/s of Water from the drives, and as much Polluted Water back. No wire needed: up to 240 W on the Storage Controller, in proportion to what it washes out. Only uses water while the network has more of it than "Keep in Network" (500 kg to begin with).
- **Network Sensor**: sends an automation signal by how much the network holds of the chosen items, liquids and gases together. Green from the low limit until the high one is reached; "Green When High" turns it around. Red when the network is offline or nothing is chosen. Starts and stops anything with an automation port, such as a Network Oil Well.
- **Network Battery** (200 kg steel): a Smart Battery for 40 kJ. "Upgrade" makes it larger where it stands: 80 kJ for 200 kg more steel, then 160 kJ for 100 kg plastic. The material comes from the drives when they have it all, or else with duplicants. It keeps its charge, limits and wires, and works meanwhile. It loses 0.4, 0.8 and 1.6 kJ per cycle and gives off 0.5, 1 and 2 kDTU/s. Taken down, it gives all the material back. It works without a Storage Cable; with one it costs the controller 10 W, and the Network Monitor shows its charge.
- **Network Monitor**: "Show Window" opens a window with everything the network holds, how much comes or goes per cycle (over the last 3 cycles), and when it runs out. Click a heading to sort and use the wheel to scroll; the window can be moved and stays open while you play. Click an item, or tick it in the list of the building, to be warned when it runs out within the chosen number of cycles (5). The charge of all Network Batteries on the network has its own line, by the last minute; its warning comes below 20 %. The history of the items is saved with the game.
- **Network Cooler** (steel): cools the gases and liquids up to 4 tiles away to the chosen temperature (22 °C), up to 30 kDTU/s, and sends the heat to the Network Radiators on the network. Up to 240 W on the Storage Controller, by how much it moves; no wire needed. It never cools anything so far that it freezes or condenses. An automation signal can stop it.
- **Network Radiator**: gives off that heat, and 10 % more, to the gases and liquids up to 3 tiles away, up to 120 kDTU/s. Put it in a pool or a large cold room: it does not work in a vacuum, and heats nothing above 120 °C and no liquid to a boil. It can stand on a linked planetoid.
- **Network Algae Terrarium**: ten of the game's Algae Terrariums in one: 300 g/s of Algae and 3 kg/s of Water from the drives become 400 g/s of Oxygen, enough for four duplicants, and 2.9 kg/s of Polluted Water back in the drives. Rests when its upper half holds 1.8 kg of gas or more. "Oxygen to Network" puts the oxygen in the Gas Drives instead, for example for suit docks. Then it goes on until they are full: a Network Sensor on its automation port can stop it earlier. No wire needed: 60 W on the Storage Controller while it works. Only uses algae and water while the network has more of each than "Keep in Network" (500 kg to begin with).
- **Network Link** (steel and plastic): joins its network with those of all other Network Links on the same channel (1-10), also on other planetoids and in rockets. 480 W each.
- **Large Disk Drive** (steel) and **Huge Disk Drive** (steel and plastic): 400 t and 1600 t. Otherwise like the Disk Drive.
- **External Storage**: built on top of a storage building, refrigerator or reservoir, also from another mod, or in the floor or wall next to it. The network then uses that building as one of its drives, and nothing has to be moved or torn down.
- **Storage Terminal**: pick-up point for duplicants. Its list shows and searches everything in the network, also liquids and gases. Keeps 1-1000 kg ready of each chosen item (20 t in all) and sends back what is no longer chosen. It also brings what the building sites on its planetoid lack, without choosing it, up to 2 t of each material at a time, and the building menu counts what the network has. Liquids and gases come in bottles, which duplicants can use like those from a Pitcher Pump. The network needs a Disk Drive for the terminal to work. "Accept Deliveries" makes it a drop-off too: duplicants bring everything that lies loose, also bottles, and it goes to the right kind of drive. They leave eggs, suits and clothes, what is in other storages, and what the drives have no room for (less than 2 t).
- **Storage Importer**: built on top of a building. Moves its products, what duplicants may take out of it, and items on the floor in front of it into the Disk Drives. Without a building it is a drop-off: duplicants deliver the chosen items to it, and it takes items from the floor in its cell.
- **Storage Exporter**: built on top of a building. Keeps it supplied with fuel or other deliveries, ingredients for queued recipes, or the contents of a storage.
- **Liquid Drive** (25 t) and **Gas Drive** (5 t): hold any mix of liquids or gases, or only the ones chosen in their list, and keep their temperature. Contents of the same kind are mixed.
- **Large** and **Huge Liquid Drive** (100 t and 400 t), **Large** and **Huge Gas Drive** (20 t and 80 t): cost and use the same as the Disk Drives of those sizes.
- **Liquid Importer** and **Gas Importer**: empty a pipe into the drives. They take everything that comes.
- **Network Item Sweeper**: picks up the items chosen in its list that lie loose up to 4 tiles away, also bottles of liquid and gas, and puts them straight into the right drives, up to 50 kg/s. 120 W on the Storage Controller while it works. It leaves what is stored in buildings and what a duplicant is on the way to fetch, does not reach through walls and floors, and takes nothing until something is chosen. An automation signal can stop it.
- **Network Liquid Sweeper**: like an Auto-Sweeper, but for liquids. Sucks up the ones chosen in its list from the floor up to 4 tiles away, 5 kg/s in all, straight into the Liquid Drives. No wire needed: 120 W on the Storage Controller while it works. The smallest puddles go first. It does not reach through walls and floors, and takes nothing until a liquid is chosen. "Leave in Each Tile" (0-1000 kg) takes only what is above that amount.
- **Network Air Purifier**: the same for the air. Takes the gases chosen in its list out of the air up to 4 tiles away, 500 g/s in all, straight into the Gas Drives, and leaves the rest. 120 W on the Storage Controller while it works. Takes nothing until a gas is chosen, and stops when the drives have no room for it. Heavy gases such as Carbon Dioxide gather at the floor and light ones such as Hydrogen at the ceiling, so place it there. An automation signal can stop it.
- **Direct Liquid Importer** and **Direct Gas Importer**: built right on the pipe output of a building, for example a reservoir, also one from another mod. Empty it into the drives without a pipe, at the speed of one, or five times as fast from a reservoir (50 kg/s of liquid, 5 kg/s of gas). The cable must run through the same cell. Built over a pipe, it replaces the piece in its cell and cuts it off from the pipes around it. In a reservoir with several kinds they can take only the ones chosen in their list and leave the rest; the list shows what the reservoir holds. Without a choice they take everything that comes.
- **Direct Liquid Exporter** and **Direct Gas Exporter**: the same on the pipe input of a building, such as an Electrolyzer. Fill it from the drives without a pipe. Without a choice they bring what the building asks for, if that is one liquid or gas; otherwise choose in the list. Several choices take turns. What would damage the building is not sent. As on all buildings here with a list, the choice can be made on the blueprint.
- **Liquid Exporter** and **Gas Exporter**: fill a pipe with what is chosen in their list. Several choices share the pipe. "Keep in Network" lets out only what is above that amount: with a vent on the pipe it gets rid of surplus oxygen, for example.

All are in Conveyance and need Solid Management (`SolidManagement`); all Large and Huge drives and the Network Link need `SolidSpace`.

## Rules

- Importers and exporters stand on top of the building they serve, or inside the floor, ceiling or wall right next to it. The cable must run through the cell of the importer or exporter.
- Importers and exporters move nothing until items are chosen in their filter.
- Priority: a Disk Drive with higher priority is filled first and emptied last. An exporter or importer with higher priority goes first when goods or space are scarce. Equal priorities share.
- Linked networks are one network: one powered controller runs them all, terminals show the goods of every base, and an Autocrafter uses all their machines. A controller in each base keeps both going if the link loses power. Items never get lost: they stay in the drive they are in.
- "Forbid Pickup" on a Disk Drive makes duplicants use the terminals. Items outside a terminal then do not count as available, except in the building menu.
- 50 kg/s per importer or exporter. Countable items move whole.
- Items keep their temperature, germs and freshness, and exchange heat and rot in a Disk Drive as in an ordinary storage.
- An exporter only takes over a delivery when the network has the item; otherwise duplicants deliver as usual.
- "Disable delivery" on a building stops duplicants, not the exporter.
- An importer or exporter cannot be built in the cell of a conveyor port; use another cell of the same building.
- A drive that has the liquid or gas chosen is filled before one that takes anything. What is no longer chosen moves to another drive that takes it, and stays if there is none.
- "Delete Surplus" on a Liquid or Gas Drive deletes what comes in when it and all other drives that accept the same are full. Off by default. Choose what the drive accepts first: without a choice it deletes any kind.
- An External Storage puts in a storage building only what is chosen in the building's own list, up to the limit set there, and in a reservoir only what it has held since the External Storage was built. "Only Take Out" makes the network put nothing in, and "Empty Storage" moves everything to the other drives. One per building. Do not combine it with importers or exporters of the same network on the same building: they would only move the goods in circles.
- "Empty Drive" on any drive moves its contents to the other drives, 50 kg/s. Use it before replacing a drive with a larger one.
- Deconstructing a Gas Drive lets the gas out, and a Liquid Drive drops bottles, as the game's own reservoirs do.
- Deconstructing a Disk Drive drops its contents. Do that before removing the mod from a save, or the contents are lost.

## Network machines

- They need power and a cable, but no duplicants, pipes, coolant, gas, importers or exporters. Solids come from the Disk Drives, and liquids from the Liquid Drives; the products go back the same way.
- Queue recipes on the machine as usual, or let an Autocrafter do it. The recipe list counts what is in the drives.
- Recipes that other mods add to the same machines of the game are there too.
- The Water Purifier and the Oil Well start by themselves with an endless queue. Set the queue of the recipe to a number, or switch the machine off, to keep some of the water.
- Take a recipe out of the queue, and its ingredients go back to the network.
- A machine stops when more than 500 kg of products wait for room in the drives.
- The Smelter gives off its heat itself (32 kDTU/s), since it has no coolant. Food from the Kitchen has no germs.

## Network Farm Tile

- Duplicants still bring the seed and harvest. They also bring water and fertilizer, as to an ordinary farm tile, when the network has none.
- It holds one cycle's worth of water and fertilizer. When a plant can use different liquids, one that is in the drives is chosen.
- Heat is moved, not deleted: 125 % of what is taken from the plant comes out on the other side of the tile. In a closed room below, it gets hot there; at 125 °C the tile stops cooling. With next to nothing there, as in space, the heat goes into the tile itself.
- It cools the plant and not the room, at most 4 kDTU/s. That is plenty in air, but may be too little for a plant in hot liquid.
- "Stop Climate Control" turns the cooling and heating off for that tile.

## Autocrafting

- The network machines take part by themselves. Another machine takes part when it has a Storage Importer; otherwise its products would never reach the network. A Storage Exporter brings the ingredients.
- Neither needs a filter. If the exporter has one, only recipes whose ingredients are all ticked are used: that is how to keep a rare ore out of the crusher.
- At most 5 batches of a recipe are queued at a time, and only when the ingredients are in the Disk Drives. Of several recipes, the one with the most plentiful ingredients is used.
- Recipes you queue yourself are left alone and counted. A queue that the Autocrafter needs comes back if you clear it; untick the item instead.
- When a recipe can use different materials, such as coal, wood or peat for Refined Carbon, the one there is most of is used. **Chosen Materials** on a network machine makes the Autocrafter use only the one marked in the recipe window.
- When two recipes make the same from the same ingredients, the one that gives more is used: ore goes to a smelter, and only to a crusher when no smelter has power.
- Except in the network machines, liquids and gases in a recipe are left to the machine's own pipe, such as the water for a Microbe Musher. Of two recipes with different liquids, the one whose liquid is in the machine is used.
- Food works too, but it rots in a Disk Drive as in an ordinary storage. Put a Storage Exporter on a refrigerator and choose the food in both: it is moved there and still counts as in stock. The same goes for other storages with an exporter.
- **Per Duplicant** counts the duplicants on every planetoid the network reaches, also in their rockets, and follows when some arrive or leave. Bionic ones are not counted for food. It is for all items of that Autocrafter, so give food one of its own.
- Machines that need a duplicant still do. The list shows what you have had before and everything the machines on the network can make, also for the first time.
- An item with a piece weight, such as a suit, is kept in whole pieces, and at least one.

## Development

`install.ps1` tests, builds and installs. `src/Core.cs` is the network and `src/Planner.cs` the autocrafting, both without game types; `tests/` runs them without the game.
`art/make_art.py` draws the graphics and writes them to `anim/` in the game's format (`python art/make_art.py preview.png`; needs Edge).
`src/Machines.cs` has the network machines, `src/Sweeper.cs` the Item Sweeper, the Liquid Sweeper and the Air Purifier, and `src/Farm.cs` the farm tile; `src/Generator.cs` is the generator and `src/Battery.cs` the battery; `src/Deodorizer.cs` is the Deodorizer and `src/Terrarium.cs` the Algae Terrarium; `src/Deliveries.cs` is what duplicants bring to a terminal, `src/Monitor.cs` and `src/Window.cs` are the monitor and its window, `src/Cooler.cs` the cooler and the radiator, `src/Building.cs` what building sites need, `src/Sensor.cs` is the sensor and `src/Skimmer.cs` the Carbon Skimmer. `src/World.cs` finds what a building has and needs, `src/Components.cs` has the buildings' behaviour.
