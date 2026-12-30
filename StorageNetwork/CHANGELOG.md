# Changelog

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
