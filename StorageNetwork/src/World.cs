using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>The network of the loaded game. Each second begins together with the game's conveyor rails.</summary>
    public static class StorageWorld
    {
        private static SolidConduitFlow flow;

        public static Network Net { get; private set; }

        /// <summary>Starts over when another save has been loaded.</summary>
        public static Network Attach()
        {
            if (Net != null && flow == Game.Instance.solidConduitFlow) return Net;
            flow = Game.Instance.solidConduitFlow;
            Ledger.Clear();
            Workshop.Forget();
            var net = new Network(cell => new[]
            {
                Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell)
            });
            var clock = new Clock(net);
            flow.AddConduitUpdater(dt => clock.Begin());
            SimAndRenderScheduler.instance.simEveryTick.Add(clock);
            return Net = net;
        }

        /// <summary>Spreads the work of a second over its ticks. Done before the next second begins, whatever the speed of the game.</summary>
        private sealed class Clock : ISimEveryTick
        {
            private const float Done = 0.9f;
            private readonly Network net;
            private float passed;
            private bool started;

            public Clock(Network net) { this.net = net; }

            public void Begin()
            {
                // What was counted while the save was still loading may be wrong.
                if (!started) Ledger.Clear();
                started = true;
                passed = 0f;
                net.Begin();
            }

            public void SimEveryTick(float dt)
            {
                passed += dt;
                net.Advance(passed / Done);
            }
        }
    }

    /// <summary>Moves items between the game's own storages, so temperature, germs and freshness follow along.</summary>
    public static class Goods
    {
        /// <summary>What nobody is on the way to fetch.</summary>
        public static float Available(Pickupable item)
        {
            if (item == null || item.wasAbsorbed || item.IsEntombed || item.KPrefabID.HasTag(GameTags.MarkedForMove)) return 0f;
            return item.UnreservedFetchAmount;
        }

        /// <summary>Moves part of an item, stored or lying loose, and returns the moved mass.</summary>
        public static float Move(Pickupable item, Storage target, float limit, float budget)
        {
            // Afterwards it may be part of another pile.
            Storage source = item.storage;
            Tag kind = item.KPrefabID.PrefabTag;
            float moved = MovePart(item, target, limit, budget);
            if (moved > 0f) Ledger.Moved(source, target, kind, moved);
            return moved;
        }

        private static float MovePart(Pickupable item, Storage target, float limit, float budget)
        {
            PrimaryElement element = item.PrimaryElement;
            float mass = Network.Portion(Available(item), element.MassPerUnit, limit, budget);
            if (mass <= 0f) return 0f;
            Storage source = item.storage;
            int world = item.GetMyWorldId();
            if (!element.Element.IsSolid)
            {
                // Mixed by the game's own rules, so a drive has one pile of each liquid or gas.
                SimHashes id = element.ElementID;
                if (source == null) return MoveLoose(item, element, target, mass);
                source.ConsumeAndGetDisease(element.Element.tag, mass, out float taken, out Klei.SimUtil.DiseaseInfo germs, out float temperature);
                if (taken > 0f) AddFluid(target, id, taken, temperature, germs);
                return taken;
            }
            if (mass >= element.Mass - Network.Epsilon)
            {
                mass = element.Mass;
                if (source == null) target.Store(item.gameObject, hide_popups: true);
                else if (!source.Transfer(item.gameObject, target, block_events: false, hide_popups: true)) return 0f;
                Recount(item, world);
                return mass;
            }
            Pickupable part = item.Take(mass);
            if (part == null) return 0f;
            mass = part.PrimaryElement.Mass;
            target.Store(part.gameObject, hide_popups: true);
            Recount(part, world);
            if (source != null && part != item)
            {
                source.Trigger((int)GameHashes.OnStorageChange, item.gameObject);
                source.OnStorageChange?.Invoke(item.gameObject);
            }
            return mass;
        }

        /// <summary>A bottle on the floor.</summary>
        private static float MoveLoose(Pickupable item, PrimaryElement element, Storage target, float mass)
        {
            bool all = mass >= element.Mass - Network.Epsilon;
            if (all) mass = element.Mass;
            int germs = Network.Germs(element.DiseaseCount, mass, element.Mass);
            AddFluid(target, element.ElementID, mass, element.Temperature, new Klei.SimUtil.DiseaseInfo { idx = element.DiseaseIdx, count = germs });
            if (all) item.gameObject.DeleteObject();
            else
            {
                element.ModifyDiseaseCount(-germs, "StorageNetwork");
                element.Mass -= mass;
            }
            return mass;
        }

        private static void AddFluid(Storage target, SimHashes id, float mass, float temperature, Klei.SimUtil.DiseaseInfo germs)
        {
            List<PrimaryElement> piles = target.items.Where(go => go != null).Select(go => go.GetComponent<PrimaryElement>()).Where(e => e.ElementID == id).ToList();
            int free = Network.PileFor(piles.Select(e => e.Mass).ToList(), mass, PrimaryElement.MAX_MASS);
            if (piles.Count > 0 && free < 0)
            {
                Element element = ElementLoader.FindElementByHash(id);
                Vector3 position = target.transform.GetPosition();
                SubstanceChunk chunk = element.IsLiquid
                    ? LiquidSourceManager.Instance.CreateChunk(element, mass, temperature, germs.idx, germs.count, position)
                    : GasSourceManager.Instance.CreateChunk(element, mass, temperature, germs.idx, germs.count, position);
                target.Store(chunk.gameObject, hide_popups: true, do_disease_transfer: false);
                return;
            }
            if (free > 0)
            {
                // The game adds to the first pile it finds.
                target.items.Remove(piles[free].gameObject);
                target.items.Insert(0, piles[free].gameObject);
            }
            target.AddElement(id, mass, temperature, germs.idx, germs.count, do_disease_transfer: false);
        }

        /// <summary>
        /// Each world lists its own items, and the game only updates the lists when an item can or can no longer be fetched.
        /// One that went straight to another world must be reported again, or nobody there knows about it.
        /// </summary>
        private static void Recount(Pickupable item, int from)
        {
            if (item == null || item.wasAbsorbed || item.GetMyWorldId() == from) return;
            var monitor = item.GetSMI<FetchableMonitor.Instance>();
            if (monitor == null || !monitor.IsInsideState(monitor.sm.fetchable)) return;
            Game.Instance.Trigger((int)GameHashes.RemovedFetchable, item.gameObject);
            Game.Instance.Trigger((int)GameHashes.AddedFetchable, item.gameObject);
        }
    }

    /// <summary>What lies open around a building.</summary>
    public static class Surroundings
    {
        /// <summary>The cells in reach whose contents are wanted, with a clear line to them, as the game shows the range.</summary>
        public static List<int> Find(int centre, int range, System.Func<Element, bool> wanted)
        {
            var cells = new List<int>();
            Grid.CellToXY(centre, out int x, out int y);
            for (int cy = Mathf.Max(0, y - range); cy <= Mathf.Min(Grid.HeightInCells - 1, y + range); cy++)
                for (int cx = Mathf.Max(0, x - range); cx <= Mathf.Min(Grid.WidthInCells - 1, x + range); cx++)
                {
                    int cell = Grid.XYToCell(cx, cy);
                    if (Grid.WorldIdx[cell] == Grid.WorldIdx[centre] && wanted(Grid.Element[cell]) && Grid.TestLineOfSight(x, y, cx, cy, Grid.IsSolidCell)) cells.Add(cell);
                }
            return cells;
        }
    }

    /// <summary>Finds what a building has to give and what it needs.</summary>
    public static class Machine
    {
        private static readonly AccessTools.FieldRef<ManualDeliveryKG, Storage> DeliveryStorage =
            AccessTools.FieldRefAccess<ManualDeliveryKG, Storage>("storage");
        public static readonly AccessTools.FieldRef<ManualDeliveryKG, bool> UserPaused =
            AccessTools.FieldRefAccess<ManualDeliveryKG, bool>("userPaused");
        private static readonly System.Action<ComplexFabricator> CancelFetches =
            AccessTools.MethodDelegate<System.Action<ComplexFabricator>>(AccessTools.Method(typeof(ComplexFabricator), "CancelFetches"));

        private static readonly ObjectLayer[] Layers = { ObjectLayer.Building, ObjectLayer.FoundationTile };

        /// <summary>
        /// The building that an importer or exporter in this cell serves: the one it stands on, or, when it sits inside a
        /// floor, ceiling or wall, the one next to it.
        /// </summary>
        public static BuildingComplete At(int cell)
        {
            BuildingComplete here = In(cell);
            if (here != null || !Grid.Foundation[cell]) return here;
            // The machine on the floor comes first.
            foreach (int next in new[] { Grid.CellAbove(cell), Grid.CellBelow(cell), Grid.CellLeft(cell), Grid.CellRight(cell) })
            {
                if (!Grid.IsValidCell(next)) continue;
                BuildingComplete beside = In(next);
                if (beside != null) return beside;
            }
            return null;
        }

        /// <summary>The finished building in this cell that is not part of the network itself.</summary>
        private static BuildingComplete In(int cell)
        {
            foreach (ObjectLayer layer in Layers)
            {
                GameObject go = Grid.Objects[cell, (int)layer];
                if (go == null) continue;
                var building = go.GetComponent<BuildingComplete>();
                if (building != null && go.GetComponent<NetworkDevice>() == null && go.GetComponent<Storage>() != null) return building;
            }
            return null;
        }

        /// <summary>
        /// Finished products, and what duplicants may take out of the building, but never its own ingredients or fuel.
        /// Also what lies loose in front of it, since most machines drop their products on the floor.
        /// </summary>
        public static void CollectOffers(int cell, HashSet<Tag> accepted, List<IOffer> offers)
        {
            BuildingComplete building = At(cell);
            if (building == null) { CollectLoose(cell, accepted, offers); return; }
            var fabricator = building.GetComponent<ComplexFabricator>();
            var deliveries = building.GetComponents<ManualDeliveryKG>();
            foreach (Storage storage in building.GetComponents<Storage>())
            {
                bool products = fabricator != null && storage == fabricator.outStorage
                    && storage != fabricator.inStorage && storage != fabricator.buildStorage;
                if (!products && (fabricator != null || !storage.allowItemRemoval)) continue;
                foreach (GameObject go in storage.items)
                {
                    var item = go == null ? null : go.GetComponent<Pickupable>();
                    if (item == null || !accepted.Contains(item.KPrefabID.PrefabTag)) continue;
                    bool needed = false;
                    foreach (ManualDeliveryKG delivery in deliveries)
                        needed |= DeliveryStorage(delivery) == storage && item.KPrefabID.HasTag(delivery.RequestedItemTag);
                    if (!needed) offers.Add(new Offer(item));
                }
            }
            foreach (int covered in building.PlacementCells) CollectLoose(covered, accepted, offers);
            if (fabricator == null || fabricator.storeProduced) return;
            // Some machines throw their products out beside themselves, from where they fall to the floor.
            int drop = Grid.PosToCell(Grid.CellToPosCCC(Grid.PosToCell(building), Grid.SceneLayer.Ore) + fabricator.outputOffset);
            for (int i = 0; i < 4 && Grid.IsValidCell(drop) && !Grid.Solid[drop]; i++, drop = Grid.CellBelow(drop))
                if (System.Array.IndexOf(building.PlacementCells, drop) < 0) CollectLoose(drop, accepted, offers);
        }

        /// <summary>The mass of finished products that an importer in this cell has yet to fetch.</summary>
        public static Dictionary<int, float> Products(int cell, HashSet<Tag> products)
        {
            var offers = new List<IOffer>();
            CollectOffers(cell, products, offers);
            return Sum(offers);
        }

        public static Dictionary<int, float> Contents(Storage storage)
        {
            var offers = new List<IOffer>();
            CollectStored(storage, offers);
            return Sum(offers);
        }

        private static Dictionary<int, float> Sum(List<IOffer> offers)
        {
            var sums = new Dictionary<int, float>();
            foreach (IOffer offer in offers)
            {
                sums.TryGetValue(offer.Kind, out float mass);
                sums[offer.Kind] = mass + ((Offer)offer).Mass;
            }
            return sums;
        }

        /// <summary>Everything in the importer's own buffer, also what is no longer chosen. An emptied pipe buffer leaves a pile of nothing.</summary>
        public static void CollectStored(Storage storage, List<IOffer> offers)
        {
            foreach (GameObject go in storage.items)
            {
                var item = go == null ? null : go.GetComponent<Pickupable>();
                if (item != null && item.PrimaryElement.Mass > Network.Epsilon) offers.Add(new Offer(item));
            }
        }

        /// <summary>Only these items.</summary>
        public static void CollectOnly(Storage storage, HashSet<Tag> wanted, List<IOffer> offers)
        {
            foreach (GameObject go in storage.items)
            {
                var item = go == null ? null : go.GetComponent<Pickupable>();
                if (item != null && wanted.Contains(item.KPrefabID.PrefabTag) && item.PrimaryElement.Mass > Network.Epsilon) offers.Add(new Offer(item));
            }
        }

        /// <summary>What lies in a terminal but is no longer chosen.</summary>
        public static void CollectReturns(Storage storage, HashSet<Tag> accepted, List<IOffer> offers)
        {
            foreach (GameObject go in storage.items)
            {
                var item = go == null ? null : go.GetComponent<Pickupable>();
                if (item != null && item.PrimaryElement.Mass > Network.Epsilon && !accepted.Contains(item.KPrefabID.PrefabTag)) offers.Add(new Offer(item));
            }
        }

        /// <summary>The chosen items a terminal is short of and the network has in stock.</summary>
        public static void CollectRefills(Storage storage, HashSet<Tag> accepted, float keep, List<IDrive> drives, List<IWish> wishes) =>
            CollectRefills(storage, accepted, tag => keep, drives, wishes);

        public static void CollectRefills(Storage storage, HashSet<Tag> accepted, System.Func<Tag, float> keep, List<IDrive> drives, List<IWish> wishes)
        {
            HashSet<Tag> stock = Stocked(drives, accepted);
            float room = storage.RemainingCapacity();
            foreach (Tag tag in stock)
            {
                float mass = Mathf.Min(room, Network.Refill(storage.GetMassAvailable(tag), keep(tag), FetchChore.GetMassPerUnit(tag)));
                if (mass <= Network.Epsilon) continue;
                room -= mass;
                wishes.Add(new Wish(storage, tag, mass, accepted, null, null));
            }
        }

        /// <summary>What building sites lack, as far as the drives have it. Returns what is brought for them.</summary>
        /// <param name="kept">What the terminal keeps of the chosen items anyway.</param>
        public static HashSet<Tag> CollectForSites(Storage storage, Dictionary<Tag, float> needs, HashSet<Tag> accepted, float kept, List<IDrive> drives, List<IWish> wishes)
        {
            var brought = new HashSet<Tag>();
            if (needs.Count == 0) return brought;
            HashSet<Tag> stock = Stocked(drives, new HashSet<Tag>(needs.Keys));
            float left = storage.capacityKg / 2f, room = storage.RemainingCapacity();
            foreach (KeyValuePair<Tag, float> need in needs)
            {
                float held = storage.GetMassAvailable(need.Key);
                if (held > Network.Epsilon || stock.Contains(need.Key)) brought.Add(need.Key);
                float want = Network.ForSites(need.Value, FetchChore.GetMassPerUnit(need.Key), left);
                left -= want;
                float mass = Mathf.Min(room, want - (accepted.Contains(need.Key) ? Mathf.Max(held, kept) : held));
                if (mass <= Network.Epsilon || !stock.Contains(need.Key)) continue;
                room -= mass;
                wishes.Add(new Wish(storage, need.Key, mass, null, null, null));
            }
            return brought;
        }

        /// <summary>Fills up one kind in a building's own storage.</summary>
        public static void CollectNeed(Storage storage, Tag tag, float keep, List<IWish> wishes)
        {
            float mass = Mathf.Min(storage.RemainingCapacity(), Network.Refill(storage.GetMassAvailable(tag), keep, FetchChore.GetMassPerUnit(tag)));
            if (mass > Network.Epsilon) wishes.Add(new Wish(storage, tag, mass, null, null, null));
        }

        /// <summary>This much and no less, also when it is only the last little bit.</summary>
        public static void CollectExactly(Storage storage, Tag tag, float mass, List<IWish> wishes)
        {
            if (mass > Network.Epsilon) wishes.Add(new Wish(storage, tag, mass, null, null, null));
        }

        /// <summary>Which of the chosen items the drives hold.</summary>
        public static HashSet<Tag> Stocked(List<IDrive> drives, HashSet<Tag> accepted)
        {
            var stock = new HashSet<Tag>();
            foreach (IDrive drive in drives)
                foreach (Tag kind in Ledger.Of(((Drive)drive).Storage).Kinds)
                    if (accepted.Contains(kind)) stock.Add(kind);
            return stock;
        }

        /// <summary>Everything the network holds of an item, also in terminals and importers.</summary>
        public static float InStock(Group group, Tag tag)
        {
            float mass = 0f;
            foreach (Storage storage in Stores(group)) mass += Ledger.Mass(storage, tag);
            return mass;
        }

        /// <summary>The storages that count as stock. What a machine holds is on its way to become something else.</summary>
        public static IEnumerable<Storage> Stores(Group group)
        {
            foreach (IDrive drive in group.Drives) yield return ((Drive)drive).Storage;
            foreach (IPort port in group.Ports) if (!(port is NetworkMachine || port is IWorkWatts || port is GeneratorPort || port is BatteryPort)) yield return ((StoragePort)port).Storage;
        }

        /// <summary>All of it, item by item, counted as above but in units.</summary>
        public static Dictionary<Tag, float> Stock(Group group)
        {
            var stock = new Dictionary<Tag, float>();
            foreach (Storage storage in Stores(group)) Count(storage);
            return stock;

            void Count(Storage storage)
            {
                foreach (GameObject go in storage.items)
                {
                    if (go == null) continue;
                    Tag tag = go.PrefabID();
                    stock.TryGetValue(tag, out float units);
                    stock[tag] = units + go.GetComponent<PrimaryElement>().Units;
                }
            }
        }

        private static void CollectLoose(int cell, HashSet<Tag> accepted, List<IOffer> offers)
        {
            GameObject first = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
            if (first == null) return;
            for (ObjectLayerListItem entry = first.GetComponent<Pickupable>()?.objectLayerListItem; entry != null; entry = entry.nextItem)
            {
                Pickupable item = entry.pickupable;
                if (item != null && item.storage == null && accepted.Contains(item.KPrefabID.PrefabTag)) offers.Add(new Offer(item));
            }
        }

        /// <summary>What lies loose in reach, with a clear line to it.</summary>
        public static void CollectAround(int centre, int range, HashSet<Tag> accepted, List<IOffer> offers)
        {
            foreach (int cell in Surroundings.Find(centre, range, element => !element.IsSolid)) CollectLoose(cell, accepted, offers);
        }

        public static Form FormOf(Tag tag)
        {
            Element element = ElementLoader.GetElement(tag);
            return element == null || element.IsSolid ? Form.Solid : element.IsLiquid ? Form.Liquid : Form.Gas;
        }

        public static IEnumerable<Tag> Solids(ComplexRecipe.RecipeElement[] elements) =>
            elements.Select(element => element.material).Where(tag => FormOf(tag) == Form.Solid);

        /// <summary>The refrigerator, locker or other storage at this cell, or null for a machine.</summary>
        public static Storage Shelf(int cell)
        {
            BuildingComplete building = At(cell);
            if (building == null || building.GetComponent<ComplexFabricator>() != null || building.GetComponent<ManualDeliveryKG>() != null) return null;
            var filter = building.GetComponent<TreeFilterable>();
            return filter == null ? null : filter.GetFilterStorage();
        }

        /// <summary>The storage that an External Storage in this cell can use: a shelf, or the tank of a reservoir.</summary>
        public static Storage Outside(int cell)
        {
            BuildingComplete building = At(cell);
            // A conveyor loader sends off what it is given.
            if (building == null || building.TryGetComponent(out SolidConduitInbox _)) return null;
            Storage shelf = Shelf(cell);
            return shelf != null ? shelf : building.TryGetComponent(out Reservoir _) ? building.GetComponent<Storage>() : null;
        }

        /// <summary>What a storage of the game or another mod holds, going by its categories, or else its pipe.</summary>
        public static Form FormOf(Storage storage)
        {
            List<Tag> filters = storage.storageFilters;
            if (filters != null && filters.Count > 0)
                return filters.All(TUNING.STORAGEFILTERS.LIQUIDS.Contains) ? Form.Liquid : filters.All(TUNING.STORAGEFILTERS.GASES.Contains) ? Form.Gas : Form.Solid;
            ConduitType pipe = storage.TryGetComponent(out Building building) ? building.Def.InputConduitType : ConduitType.None;
            return pipe == ConduitType.Liquid ? Form.Liquid : pipe == ConduitType.Gas ? Form.Gas : Form.Solid;
        }

        /// <summary>How much more a storage may hold, also by the limit the player has set.</summary>
        public static float Room(Storage storage)
        {
            float capacity = storage.capacityKg, held = storage.MassStored();
            var control = storage.GetComponent<IUserControlledCapacity>();
            if (control != null)
            {
                capacity = Mathf.Min(capacity, control.UserMaxCapacity);
                held = control.AmountStored;
            }
            return capacity - storage.storageFullMargin - held <= Network.Epsilon ? 0f : capacity - held;
        }

        /// <summary>The storages that <see cref="CollectWishes"/> fills in the building at this cell.</summary>
        public static HashSet<Storage> Supplied(int cell)
        {
            var storages = new HashSet<Storage>();
            BuildingComplete building = At(cell);
            if (building == null) return storages;
            var fabricator = building.GetComponent<ComplexFabricator>();
            if (fabricator != null) storages.Add(fabricator.inStorage);
            foreach (ManualDeliveryKG delivery in building.GetComponents<ManualDeliveryKG>()) storages.Add(DeliveryStorage(delivery));
            storages.Add(Shelf(cell));
            storages.Remove(null);
            return storages;
        }

        /// <summary>What a machine lacks for its queue.</summary>
        /// <param name="accepted">What may be brought, or null for anything.</param>
        public static void CollectIngredients(ComplexFabricator fabricator, HashSet<Tag> accepted, List<IWish> wishes, System.Func<Tag, bool> reserved = null)
        {
            var missing = new Dictionary<Tag, float>();
            foreach (ComplexRecipe recipe in fabricator.GetRecipes())
            {
                int count = fabricator.GetRecipePrefetchCount(recipe);
                if (count <= 0) continue;
                foreach (ComplexRecipe.RecipeElement ingredient in recipe.ingredients)
                {
                    missing.TryGetValue(ingredient.material, out float units);
                    missing[ingredient.material] = units + ingredient.amount * count;
                }
            }
            foreach (KeyValuePair<Tag, float> need in missing)
            {
                if (reserved != null && reserved(need.Key)) continue;
                float units = need.Value - fabricator.inStorage.GetAmountAvailable(need.Key);
                if (units < PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT) continue;
                wishes.Add(new Wish(fabricator.inStorage, need.Key, units * FetchChore.GetMassPerUnit(need.Key), accepted,
                    fabricator.ForbiddenTags, () =>
                    {
                        // Duplicants already on their way would bring the same again. What is still missing is ordered anew.
                        CancelFetches(fabricator);
                        fabricator.SetQueueDirty();
                    }));
            }
        }

        public static void CollectWishes(int cell, HashSet<Tag> accepted, List<IWish> wishes)
        {
            BuildingComplete building = At(cell);
            if (building == null) return;
            bool machine = false;

            var fabricator = building.GetComponent<ComplexFabricator>();
            if (fabricator != null)
            {
                machine = true;
                CollectIngredients(fabricator, accepted, wishes);
            }

            foreach (ManualDeliveryKG delivery in building.GetComponents<ManualDeliveryKG>())
            {
                machine = true;
                Storage storage = DeliveryStorage(delivery);
                // Paused by the player means "no duplicants"; paused by the machine means it does not want the item.
                if (storage == null || !delivery.RequestedItemTag.IsValid || (delivery.IsPaused && !UserPaused(delivery))) continue;
                var operational = building.GetComponent<Operational>();
                if (operational != null && !operational.MeetsRequirements(delivery.operationalRequirement)) continue;
                float stored = storage.GetMassAvailable(delivery.RequestedItemTag);
                // Refill in portions rather than a crumb every second, but always before duplicants are asked.
                if (stored >= Mathf.Max(delivery.refillMass, delivery.capacity * 0.9f)) continue;
                wishes.Add(new Wish(storage, delivery.RequestedItemTag, delivery.capacity - stored, accepted, delivery.ForbiddenTags,
                    () => delivery.AbortDelivery("Storage Network")));
            }
            if (machine) return;

            // Lockers, refrigerators, conveyor loaders and the like: whatever they are set to accept.
            var filter = building.GetComponent<TreeFilterable>();
            if (filter == null) return;
            Storage locker = filter.GetFilterStorage();
            float room = Room(locker);
            if (room <= 0f) return;
            var both = new HashSet<Tag>(filter.AcceptedTags);
            both.IntersectWith(accepted);
            if (both.Count > 0) wishes.Add(new Wish(locker, Tag.Invalid, room, both, null, null));
        }

        public static IOffer Piece(Pickupable item) => new Offer(item);

        /// <summary>One piece that is not meant for a certain duplicant.</summary>
        public static IWish Want(Storage target, Tag tag, System.Action delivered) =>
            new Wish(target, tag, FetchChore.GetMassPerUnit(tag), null, new[] { GameTags.Assigned }, delivered);

        private sealed class Offer : IOffer
        {
            private readonly Pickupable item;
            public int Kind { get; }
            public Form Form { get; }

            public Offer(Pickupable item)
            {
                this.item = item;
                Kind = item.KPrefabID.PrefabTag.GetHash();
                Element element = item.PrimaryElement.Element;
                Form = element.IsLiquid ? Form.Liquid : element.IsGas ? Form.Gas : Form.Solid;
            }

            public float Mass => item.PrimaryElement.Mass;

            public float MoveTo(IDrive drive, float limit, float budget) =>
                // An importer can stand on the same storage as an External Storage.
                item == null || item.storage == ((Drive)drive).Storage ? 0f : Goods.Move(item, ((Drive)drive).Storage, limit, budget);

            public float Delete(float budget)
            {
                if (item == null || item.storage == null) return 0f;
                item.storage.ConsumeAndGetDisease(item.KPrefabID.PrefabTag, Mathf.Min(Mass, budget), out float gone, out _, out _);
                return gone;
            }
        }

        private sealed class Wish : IWish
        {
            private readonly Storage target;
            private readonly Tag tag;
            private readonly HashSet<Tag> accepted;
            private readonly Tag[] forbidden;
            private readonly System.Action delivered;
            public float Mass { get; }
            public Form Form { get; }

            public Wish(Storage target, Tag tag, float mass, HashSet<Tag> accepted, Tag[] forbidden, System.Action delivered)
            {
                this.target = target;
                this.tag = tag;
                Mass = mass;
                Form = tag.IsValid ? FormOf(tag) : Form.Solid;
                this.accepted = accepted;
                this.forbidden = forbidden;
                this.delivered = delivered;
            }

            public float TakeFrom(IDrive drive, float limit, float budget)
            {
                if (((Drive)drive).Storage == target) return 0f;
                // Most drives have nothing of it, and need not be searched pile by pile.
                Tally<Tag> held = Ledger.Of(((Drive)drive).Storage);
                if (tag.IsValid ? Ledger.Mass(held, tag) <= 0f : accepted != null && !held.Kinds.Any(accepted.Contains)) return 0f;
                List<GameObject> items = ((Drive)drive).Storage.items;
                float moved = 0f;
                for (int i = items.Count - 1; i >= 0 && limit - moved > Network.Epsilon; i--)
                {
                    if (i >= items.Count || items[i] == null) continue;
                    var item = items[i].GetComponent<Pickupable>();
                    if (item == null || (accepted != null && !accepted.Contains(item.KPrefabID.PrefabTag))) continue;
                    if (tag.IsValid && !item.KPrefabID.HasTag(tag)) continue;
                    if (forbidden != null && item.KPrefabID.HasAnyTags(forbidden)) continue;
                    moved += Goods.Move(item, target, limit - moved, budget - moved);
                }
                if (moved > 0f) delivered?.Invoke();
                return moved;
            }
        }
    }
}
