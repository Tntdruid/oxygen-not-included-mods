# Changelog

## 0.22.2 (2027-01-02)

- Changed: a Storage Cable is deconstructed in 1.5 seconds of work, like the game's own wires. It was 30 seconds.
- Fixed: the deconstruct icon went away from a Storage Cable or a network building when the duplicant was called away before it was done.

## 0.22.1 (2027-01-02)

- Changed: much less work for the game in a large network. The contents of a drive are counted once per second for the whole network, and not again for each item that each machine, generator and terminal asks about.
- Changed: an Autocrafter no longer goes through all recipes of all machines for each ingredient, which gave a stutter every few seconds.
- Fixed: an Autocrafter ordered Fossil from a Network Fossil Miner that was still locked, and said that it was being made. It leaves a locked one alone now, and says what is missing.

## 0.22.0 (2027-01-02)

- New: Network Fossil Miner. Turns 1 kg of Diamond into 100 kg of Fossil, for Lime and steel, without duplicants and at half the speed of the game's own mine. Works only when the Ancient Specimen and the three smaller fossil sites have been excavated.
- Fixed: "Upgrade" on drives and suit docks said "Insufficient Resources" with enough steel in stock when another mod, such as Ronivans Legacy, allows an alternative to steel. Any of the materials will do now.
- Changed: the status of an upgrade tells why duplicants bring the material, and long lines no longer run out of the window.

## 0.21.0 (2027-01-02)

- New: network buildings that touch share the connection, so a row of drives needs a cable in only one of them. The status says so, and the port icon is blue. Two buildings with a cable each keep their own networks.

## 0.20.2 (2027-01-02)

- Changed: the network's machines no longer show floating text ("Delivered: 17.8 kg Oxygen") each time they finish something.

## 0.20.1 (2027-01-02)

- Fixed: the game warned "No Oxygen Generator built" when only the Network Electrolyzer or Network Algae Terrarium made oxygen. They now count, and their oxygen and that of the Network Deodorizer is in the daily report.

## 0.20.0 (2027-01-02)

- New: Network Oil Refinery. Turns 10 kg/s of Crude Oil into 5 kg/s of Petroleum and 90 g/s of Natural Gas, like the game's own, without duplicants or pipes.
- New: Network Electrolyzer. Splits 2 kg/s of Water into Oxygen and Hydrogen, straight into the Gas Drives.
- New: Freezer Drive, for 10 t of food. It freezes the food, which then does not rot, and food in the other drives moves there by itself.
- New: Network Critter Feeder, filled from the drives. "Collect Eggs" puts the eggs in its room into the Disk Drives.
- New: "Upgrade" on the game's Atmo, Jet and Lead Suit Docks turns one into the network's own where it stands, with the suit in it.
- New: the button "Only Chosen" on Disk Drives. The network then puts only the items ticked in the filter there, and moves the rest to other drives when they have room. Before, a Disk Drive took anything when the others were full.

## 0.19.0 (2027-01-02)

- New: "Liquid to Keep in Network" on the Network Water Purifier and the Network Oil Well, up to 50 t. They stop while the drives have no more Polluted Water, or Water, than that. It is 0 to begin with, as before.
- The red "Waiting For Materials" is no longer shown on a machine that only waits because of "Liquid to Keep in Network".

## 0.18.0 (2027-01-02)

- New: Storage Terminals always have oxygen ready for the Bionic Duplicants on their planetoid, two tanks in each, without choosing it. Before, when nothing was there to fetch, they looked for air everywhere, which made the game stutter badly.
- New: the button "Backup" on a Network Generator. Choose one of its fuels, such as Hydrogen, and it is only burned while the drives have none of the others. It changes back when there is enough for 100 seconds of another.
- A Network Generator changes fuel without a pause, and no longer waits for a fuel of which only a little comes in.
- Fixed: with mods that add coal or the like to smelting, the Autocrafter also gave ore to a Network Crusher, which gets less metal out of it. Now the crusher only gets ore when no smelter runs, or when there is no coal.

## 0.17.0 (2027-01-01)

- New: Network Atmo Suit Dock and Network Lead Suit Dock. They work like the one for Jet Suits, beside the checkpoint for their suit. The Storage Controller charges the battery of a Lead Suit.
- The Network Suit Dock is now called Network Jet Suit Dock. Docks already built stay as they are.
- Fixed: the Autocrafter did not use ingredients that only lay in Storage Terminals, which could keep all there was of a rare one such as Lime. What the drives lack for a batch now comes from the terminals.
- Fixed: when an ingredient can be made from several things and all of them are missing, the Autocrafter named one of them at random, such as "Steel: lacks Slogo Molt". Now it names the ingredient: "Steel: lacks Lime".

## 0.16.0 (2027-01-01)

- New: Network Suit Dock, a Jet Suit Dock without pipes or wires that works with the game's Jet Suit Checkpoint, also next to ordinary docks. Oxygen and fuel come from the network. It always has room for a suit that comes home: the one it holds goes into the Disk Drives, or waits in the dock with up to 3 others while those are full. An empty one gets a suit from there, and worn suits are repaired in a Network Workshop.
- Fixed: the Suit Return left suits on the floor that duplicants or Flydos were to fetch for a dock that had requested one. It now takes back such a request and puts the suit in a dock itself.
- The Suit Return takes back the request of a dock whose suit is out with a duplicant. A dock that waits for a suit takes none from a duplicant coming home, so the suit was dropped. Mods that request a new suit each time one is taken did that to all docks.
- Fixed: a dock could be left empty for a suit that had moved to another dock.

## 0.15.2 (2027-01-01)

- Fixed: the game stuttered every few seconds when a Storage Terminal takes deliveries. It counted everything in the drives again for each kind of item there is, which took about 0.2 s in a large colony.
- Moving goods takes less time in networks with many drives and items, and the work is spread over the second. It was all done in one frame, which was a small stutter every second in a large colony. As much is moved as before.

## 0.15.1 (2027-01-01)

- Fixed: the Liquid and Gas Exporter, and the direct ones, fill the pipe also when several kinds are chosen. The kinds shared one small buffer, so three gases gave 667 g/s and not 1 kg/s, and a gas there was little of slowed down the others.

## 0.15.0 (2027-01-01)

- New: the Suit Return picks up jet suits and other suits that duplicants drop near their docks, and puts them in a free dock. Suits too many are kept until there is room. With a Storage Cable, worn suits are repaired in a Network Workshop and put back.
- Fixed: the Wireless Charger no longer shows a port for a Storage Cable, which it does not use.

## 0.14.0 (2027-01-01)

- New: the Wireless Charger charges the power banks inside Flydos up to 12 tiles away while they work, and gets Flydos that have run out going again. Needs the Bionic Booster Pack.

## 0.13.0 (2027-01-01)

- New: the Network Polymer Press turns Petroleum from the drives into Plastic, without pipes. An Autocrafter can keep Plastic in stock with it. It leaves a chosen amount of the liquid for generators (500 kg to begin with).
- New: **Upgrade** on a Disk, Liquid or Gas Drive turns it into the next size where it stands. Contents and settings stay, and the old materials come back. The drives supply the new ones, or duplicants bring them.
- An Autocrafter can keep up to 20 t of each item, before 10 t.

## 0.12.2 (2027-01-01)

- Fixed: the Network Generator made only 667 W from Petroleum when a mod with a smaller generator for the same fuel was on, such as Ronivans Legacy. It now makes 2 kW again, and the same goes for other fuels.

## 0.12.1 (2027-01-01)

- The window of the Network Monitor and the titles of sliders now only use parts of Unity that the game uses itself. Others can be missing in the game of some players, which then gives the error "Method not found".

## 0.12.0 (2027-01-01)

- New building: Network Item Sweeper. Picks up the items you choose that lie loose up to 4 tiles away, also bottles, and puts them straight into the drives.
- New machine: Network Workshop. Makes the recipes of the Crafting Station, Textile Loom, Exosuit Forge and Apothecary without duplicants.
- New building: Network Generator. Burns fuel from the drives when the batteries are low, and puts the waste back. Coal, wood, hydrogen, natural gas, petroleum and more.
- New building: Network Monitor. A window with everything in the network, how much comes or goes per cycle and when it runs out, and a warning before the items you choose are used up.
- New buildings: Network Cooler and Network Radiator. The cooler keeps a room at the temperature you choose, and the heat comes out at the radiator, wherever you put it.
- New building: Network Battery. A Smart Battery for 40 kJ that can be upgraded to 80 and 160 kJ where it stands, and keeps its charge. The Network Monitor shows the charge and can warn when it is low.
- Disk Drives: "Gather Chosen" collects the items ticked in the filter from all other drives, so that for example all Steel lies in one place. No duplicants needed.
- Storage Terminal: brings what building sites on its planetoid lack by itself, and the building menu counts everything in the network. Before, materials in drives with "Forbid Pickup" or on other planetoids showed as missing.

## 0.11.1 (2027-01-01)

- Fixed: long status lines were cut off at the edge of the panel. They now go on the next line, in all buildings.

## 0.11.0 (2026-12-31)

- New building: Network Air Purifier. Takes the gases you choose out of the air up to 4 tiles away, 500 g/s, straight into the Gas Drives, and leaves the rest. No pump, pipes or filter.

## 0.10.0 (2026-12-31)

- Autocrafter: the list also shows what the machines on the network can make but you have never had, such as Pepper Bread. Before, the first one had to be ordered by hand.
- Autocrafter: "Per Duplicant" multiplies the amount by the number of duplicants, so there is food for all of them, also when more arrive. Bionic ones are not counted for food.

## 0.9.0 (2026-12-31)

- Storage Terminal: "Accept Deliveries" makes duplicants bring everything that lies loose, also bottles of liquid and gas, and the network puts it in the right drives. Off to begin with.

## 0.8.0 (2026-12-31)

- Network Sensor: sends an automation signal by how much the network holds of the chosen items, liquids or gases, with a low and a high limit as on a Smart Battery. Starts and stops anything with an automation port, such as a Network Oil Well.
- Network Algae Terrarium: makes 400 g/s of Oxygen from algae and water in the drives, like ten Algae Terrariums, and puts the Polluted Water back. Rests when there is enough gas around it. "Oxygen to Network" puts the oxygen in the Gas Drives instead, for suit docks. "Keep in Network" keeps some of the algae and water. No wire: 60 W on the Storage Controller while it works.
- Network Carbon Skimmer: washes Carbon Dioxide up to 3 tiles away out of the air, 600 g/s, with water from the drives, and puts the Polluted Water there. No wire: up to 240 W on the Storage Controller, less when there is little to wash out.
- Network Liquid Sweeper: no longer needs a wire. Its 120 W are drawn by the Storage Controller, only while it works.

## 0.7.0 (2026-12-31)

- Network Deodorizer: turns Polluted Oxygen up to 3 tiles away into Oxygen, 500 g/s, with sand from the drives, and puts the Clay there. "Keep in Network" keeps some of the sand. No wire: 60 W on the Storage Controller while it cleans.
- Fixed: the title of a slider was shown twice on buildings without a filter list, such as the Network Link.

## 0.6.0 (2026-12-31)

- Network Farm Tile: brings the plant its water and fertilizer from the drives, and cools or heats the plant itself so that it keeps growing. The heat comes out on the other side of the tile. 80 W on the Storage Controller while it works.

## 0.5.0 (2026-12-31)

- Network Liquid Sweeper: sucks up the chosen liquids from the floor up to 4 tiles away, 5 kg/s, straight into the Liquid Drives. No pump, no pipes, no mopping. "Leave in Each Tile" keeps some of it.
- Storage Terminal: the list also shows and searches the liquids and gases in the network. Tick one, and the terminal keeps bottles of it ready for Duplicants.

## 0.4.0 (2026-12-31)

- External Storage: built on a storage building, refrigerator or reservoir, it lets the network use the building as a drive. Old storage does not have to be emptied or torn down.

## 0.3.1 (2026-12-31)

- Network Oil Well: built on an Oil Reservoir, with the price and amounts of the game's Oil Well. Water comes from the drives, and Crude Oil and Natural Gas go there. No pressure for Duplicants to release.
- Direct Importers and Direct Exporters can be built over a pipe, and replace it. A loose piece of pipe behind the icon of the port no longer blocks them.
- A Direct Exporter also recognises the extra outputs of a building, and those of buildings from other mods, and says that it must stand on an input. Before, it filled them.

## 0.3.0 (2026-12-31)

- New machines that work straight from the network, without duplicants, pipes, importers or exporters: Network Smelter, Network Crusher, Network Kitchen and Network Water Purifier (Polluted Water to Water).
- Direct Liquid and Gas Exporter: built right on the pipe input of a building, and fill it from the drives without a pipe.
- The list of what a building stores, takes or brings can be set on its blueprint, and follows with it when it is built.
- Direct Liquid and Gas Importer: empty a reservoir five times as fast, 50 kg/s of liquid or 5 kg/s of gas.
- The Autocrafter uses the new machines by itself, also with the liquids in their recipes.
- Chosen Materials, a button on the new machines: the Autocrafter only uses the material marked in the recipe window, such as wood instead of coal for Refined Carbon.
- The Autocrafter no longer sends ore to a crusher while a smelter that gets more metal out of it is running.

## 0.2.2 (2026-12-30)

- Direct Liquid and Gas Importer: choose what to take out of a reservoir with several liquids or gases. The rest stays.

## 0.2.1 (2026-12-30)

- Fixed: the Autocrafter never ordered recipes with a liquid, such as Mush Bar and Tofu, because it looked for the water in the Disk Drives.
- Liquid and Gas Drives can be kept for the liquids or gases you choose. Without a choice they take anything, as before.
- Large and Huge Liquid Drive (100 t and 400 t), Large and Huge Gas Drive (20 t and 80 t).
- "Empty Drive" moves the contents of any drive to the others, so it can be replaced without losing gas.
- "Keep in Network" on Liquid and Gas Exporters: only the surplus goes into the pipe, for example to a vent.
- Direct Liquid and Gas Importer: built right on the output of a reservoir or another building, with no pipe between.
- "Delete Surplus" on Liquid and Gas Drives: what they accept but have no room for is deleted instead of blocking the pipe. Off by default.
- Storage Cable can also be built from metal ore.
- A search that finds nothing says so and suggests the closest name, for example "Did you mean Steel?".
- The slider of exporters, terminals and Autocrafters says what it does.
- The Autocrafter counts what exporters have put in refrigerators and other storages.

## 0.2.0 (2026-12-30)

- Network Link: joins the networks of different bases, planetoids and rockets on a channel.

## 0.1.0 (2026-12-30)

- First version: Storage Controller, Storage Cable, Disk Drive, Storage Importer and Storage Exporter for solid items.
- Autocrafter: keeps chosen items in stock by ordering them on the machines, with all steps in between.
- Fixed: duplicants no longer fetch from a drive what an exporter already brings to the machine. The errand was called off halfway, and the item ended up in an importer.
- Storage Cable glows blue in the Conveyor Overlay.
- Importers and exporters also work inside the floor or wall next to a machine.
- Importers also fetch products that a machine drops beside itself.
- Large Disk Drive (400 t) and Huge Disk Drive (1600 t).
- Liquids and gases: Liquid Drive, Gas Drive, and importers and exporters for pipes.
- Own graphics for all buildings and the cable. Lamps on the controller and Disk Drives show how full they are.
- Storage Terminal: search the network and keep chosen items ready for duplicants.
- "Forbid Pickup" on Disk Drives.
- Importers and exporters show in their list what the network has in stock.
- Priority for Disk Drives, importers and exporters.
- Duplicants can deliver chosen items to a Disk Drive, or to a Storage Importer that stands on its own.
- Port icon for the cable in the Conveyor Overlay.
