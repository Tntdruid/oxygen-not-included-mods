using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Puts suits that lie on the floor back in the docks around it. Duplicants drop theirs when no dock takes it, so a suit
    /// too many is kept here until one is free. The docks of suits that are out with a duplicant are left for them. On a
    /// network, worn suits go to a Network Workshop, and come back repaired.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class SuitReturn : StoragePort, IImporter, IExporter, ISim1000ms
    {
        public const int Range = 12, Room = 4;
        public const float Watts = 120f;
        /// <summary>Seconds to move one suit.</summary>
        private const float MoveTime = 2f;

        private sealed class Repair
        {
            public Tag Worn;
            public string Suit;
            public ComplexRecipe Recipe;
            public NetworkMachine Machine;
        }

        /// <summary>Dock to the suit last seen in it, both by instance ID.</summary>
        [Serialize] private Dictionary<int, int> lastSuit = new Dictionary<int, int>();

        /// <summary>Suits sent for repair that are yet to come back, by kind.</summary>
        [Serialize] private Dictionary<string, int> sent = new Dictionary<string, int>();

        private Operational operational;
        private int docks;
        private List<Repair> repairs = new List<Repair>();
        private HashSet<string> wanted = new HashSet<string>();
        /// <summary>What keeps a worn suit in the drives from being repaired, or null.</summary>
        private string lacking;
        private float work;
        private bool waiting;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            operational = GetComponent<Operational>();
        }

        protected override void OnSpawn()
        {
            if (lastSuit == null) lastSuit = new Dictionary<int, int>();
            if (sent == null) sent = new Dictionary<string, int>();
            base.OnSpawn();
        }

        private bool SwitchedOn => operational.GetFlag(LogicOperationalController.LogicOperationalFlag) && GetComponent<BuildingEnabledButton>().IsEnabled;

        public void Sim1000ms(float dt)
        {
            List<SuitLocker> lockers = Lockers();
            docks = lockers.Count;
            List<SuitDock> spots = lockers.ConvertAll(Look);
            bool busy = false;
            waiting = false;
            lacking = null;
            wanted.Clear();
            repairs = Repairs();
            if (SwitchedOn)
            {
                LetGo();
                List<Pickupable> suits = Kept();
                int kept = suits.Count;
                suits.AddRange(Loose(item => Kind(item, lockers) != null && IsFree(item)));
                List<string> kinds = suits.ConvertAll(suit => Kind(suit, lockers));
                busy = SuitPlan.Next(kinds, kept, spots, Room, out int which, out int dock);
                waiting = !busy && suits.Count > 0;
                Pickupable broken = null;
                if (!busy && repairs.Count > 0 && Group.DrivesFor(Form.Solid).Count > 0 && Worn().Count() < Room)
                {
                    broken = Loose(item => item.ReservedAmount <= 0f && RepairOf(item) is Repair repair && spots.Any(spot => spot.Kind == repair.Suit)).FirstOrDefault();
                    busy = broken != null;
                }
                if (operational.IsOperational)
                {
                    OrderRepairs();
                    foreach (SuitDock spot in spots)
                        if (!kinds.Contains(spot.Kind) && (spot.Ordered || (spot.Ready && !spot.Expected && Sent(spot.Kind) > 0))) wanted.Add(spot.Kind);
                }
                // The wire must have delivered for as long as it takes.
                work = busy && operational.IsActive && operational.IsOperational ? work + dt : 0f;
                if (work >= MoveTime)
                {
                    work = 0f;
                    if (broken != null)
                    {
                        string kind = RepairOf(broken).Suit;
                        sent[kind] = Sent(kind) + 1;
                        Move(broken, Storage);
                    }
                    else Move(suits[which], dock < 0 ? Storage : lockers[dock].GetComponent<Storage>());
                }
            }
            operational.SetActive(busy && operational.IsOperational);
            Show();
        }

        protected override void Refresh() => Show();

        private int Sent(string kind) => sent.TryGetValue(kind, out int count) ? count : 0;

        private Repair RepairOf(Pickupable item) => repairs.Find(repair => repair.Worn == item.KPrefabID.PrefabTag);

        /// <summary>Everything the Network Workshops here can mend, once for each material it can be done with.</summary>
        private List<Repair> Repairs()
        {
            var found = new List<Repair>();
            if (!Online) return found;
            foreach (NetworkMachine machine in Group.Ports.OfType<NetworkMachine>())
                foreach (ComplexRecipe recipe in machine.Fabricator.GetRecipes())
                    foreach (ComplexRecipe.RecipeElement need in recipe.ingredients)
                        if (Assets.TryGetPrefab(need.material) is GameObject prefab && prefab.TryGetComponent(out RepairableEquipment _) && recipe.IsRequiredTechOrPOIUnlocked())
                            found.Add(new Repair { Worn = need.material, Suit = recipe.results[0].material.Name, Recipe = recipe, Machine = machine });
            return found;
        }

        private float InTerminals(Tag tag) => Group.Ports.OfType<StorageTerminal>().Sum(terminal => terminal.Storage.GetAmountAvailable(tag));

        private static IEnumerable<ComplexRecipe.RecipeElement> Materials(Repair way) => way.Recipe.ingredients.Where(need => need.material != way.Worn);

        private SuitPlan.Source Find(Repair way, ComplexRecipe.RecipeElement need) =>
            SuitPlan.Find(need.amount - PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT, way.Machine.InNetwork(need.material), InTerminals(need.material));

        /// <summary>Terminals keep their goods for duplicants, and may have all there is of a material.</summary>
        private void FromTerminals(Repair way, ComplexRecipe.RecipeElement need)
        {
            float missing = need.amount * FetchChore.GetMassPerUnit(need.material);
            foreach (StorageTerminal terminal in Group.Ports.OfType<StorageTerminal>())
                foreach (GameObject item in terminal.Storage.items.ToList())
                    if (missing > Network.Epsilon && item != null && item.HasTag(need.material) && item.TryGetComponent(out Pickupable piece))
                        missing -= Goods.Move(piece, way.Machine.Fabricator.inStorage, missing, missing);
        }

        /// <summary>One order for each worn suit in the network, but only with the materials there.</summary>
        private void OrderRepairs()
        {
            foreach (IGrouping<Tag, Repair> ways in repairs.GroupBy(repair => repair.Worn))
            {
                float worn = ways.First().Machine.InNetwork(ways.Key);
                foreach (NetworkMachine machine in ways.Select(way => way.Machine).Distinct())
                    worn += machine.Fabricator.inStorage.GetAmountAvailable(ways.Key) + machine.Fabricator.buildStorage.GetAmountAvailable(ways.Key);
                if (worn < 0.5f) continue;
                int orders = SuitPlan.Orders(Mathf.RoundToInt(worn), ways.Select(way => way.Machine.Fabricator.GetRecipeQueueCount(way.Recipe)), ComplexFabricator.QUEUE_INFINITE);
                if (orders <= 0) continue;
                List<Repair> running = ways.Where(way => way.Machine.GetComponent<Operational>().IsOperational).ToList();
                Repair best = running.FirstOrDefault(way => Materials(way).All(need => Find(way, need) != SuitPlan.Source.None));
                if (best == null)
                {
                    lacking = running.Count == 0 ? ModStrings.WorkshopStands : string.Format(ModStrings.RepairLacks, string.Join(" / ",
                        running.SelectMany(way => Materials(way).Where(need => Find(way, need) == SuitPlan.Source.None)).Select(need => need.material.ProperName()).Distinct()));
                    continue;
                }
                foreach (ComplexRecipe.RecipeElement need in Materials(best))
                    if (Find(best, need) == SuitPlan.Source.Terminals) FromTerminals(best, need);
                best.Machine.Fabricator.SetRecipeQueueCount(best.Recipe, best.Machine.Fabricator.GetRecipeQueueCount(best.Recipe) + 1);
            }
        }

        private IEnumerable<Pickupable> Worn() => Storage.items.Where(item => item != null && item.TryGetComponent(out RepairableEquipment _)).Select(item => item.GetComponent<Pickupable>());

        public List<IOffer> Offers() => Worn().Select(Machine.Piece).ToList();

        public List<IWish> Wishes() => wanted.Select(kind => Machine.Want(Storage, new Tag(kind), () =>
        {
            sent[kind] = Mathf.Max(0, Sent(kind) - 1);
            wanted.Remove(kind);
        })).ToList();

        /// <summary>Duplicants cannot take from here, so a suit that is assigned to one of them is put out.</summary>
        private void LetGo()
        {
            foreach (GameObject item in Storage.items.ToList())
                if (item != null && item.TryGetComponent(out Equippable equippable) && equippable.IsAssigned()) Storage.Drop(item);
        }

        private void Move(Pickupable suit, Storage target)
        {
            if (suit.storage != null) suit.storage.Drop(suit.gameObject);
            target.Store(suit.gameObject, hide_popups: true);
        }

        private bool InReach(int other)
        {
            if (!Grid.IsValidCell(other) || Grid.WorldIdx[other] != Grid.WorldIdx[Cell]) return false;
            CellOffset away = Grid.GetOffset(Cell, other);
            return Mathf.Abs(away.x) <= Range && Mathf.Abs(away.y) <= Range;
        }

        private List<SuitLocker> Lockers()
        {
            var found = new List<SuitLocker>();
            for (int y = -Range; y <= Range; y++)
                for (int x = -Range; x <= Range; x++)
                {
                    int there = Grid.OffsetCell(Cell, x, y);
                    if (!InReach(there)) continue;
                    GameObject building = Grid.Objects[there, (int)ObjectLayer.Building];
                    if (building != null && building.TryGetComponent(out SuitLocker locker) && !found.Contains(locker)) found.Add(locker);
                }
            return found;
        }

        private SuitDock Look(SuitLocker locker)
        {
            int id = locker.GetComponent<KPrefabID>().InstanceID;
            KPrefabID inside = locker.GetStoredOutfit();
            if (inside != null) lastSuit[id] = inside.InstanceID;
            bool enabled = !locker.TryGetComponent(out BuildingEnabledButton button) || button.IsEnabled;
            return new SuitDock
            {
                Kind = locker.OutfitTags[0].Name,
                Ready = enabled && locker.CanDropOffSuit(),
                Ordered = enabled && inside == null && locker.smi.sm.isWaitingForSuit.Get(locker.smi),
                Expected = inside == null && lastSuit.TryGetValue(id, out int suit) && IsWorn(suit),
            };
        }

        private static bool IsWorn(int id)
        {
            KPrefabID suit = KPrefabIDTracker.Get().GetInstance(id);
            return suit != null && suit.TryGetComponent(out Equippable equippable) && equippable.isEquipped;
        }

        private List<Pickupable> Kept() =>
            Storage.items.Where(item => item != null).Select(item => item.GetComponent<Pickupable>()).Where(IsFree).ToList();

        private static string Kind(Pickupable suit, List<SuitLocker> lockers)
        {
            foreach (SuitLocker locker in lockers)
                if (suit.KPrefabID.IsAnyPrefabID(locker.OutfitTags)) return locker.OutfitTags[0].Name;
            return null;
        }

        /// <summary>Not meant for a certain duplicant, and nobody is on the way to it.</summary>
        private static bool IsFree(Pickupable suit) =>
            suit.ReservedAmount <= 0f && suit.TryGetComponent(out Equippable equippable) && !equippable.isEquipped && !equippable.IsAssigned()
            && !(suit.TryGetComponent(out Durability durability) && durability.IsWornOut());

        private List<Pickupable> Loose(System.Func<Pickupable, bool> wants)
        {
            var suits = new List<Pickupable>();
            if (docks == 0) return suits;
            Grid.CellToXY(Cell, out int x, out int y);
            ListPool<ScenePartitionerEntry, SuitReturn>.PooledList found = ListPool<ScenePartitionerEntry, SuitReturn>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x - Range, y - Range, 2 * Range + 1, 2 * Range + 1, GameScenePartitioner.Instance.pickupablesLayer, found);
            foreach (ScenePartitionerEntry entry in found)
            {
                var item = entry.obj as Pickupable;
                if (item != null && item.storage == null && InReach(Grid.PosToCell(item)) && wants(item)) suits.Add(item);
            }
            found.Recycle();
            return suits;
        }

        private void Show()
        {
            string anim = !SwitchedOn || !operational.IsOperational ? "off" : operational.IsActive ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            GetComponent<KBatchedAnimController>().Play(anim, KAnim.PlayMode.Loop);
        }

        protected override string Describe()
        {
            string text = string.Format(ModStrings.SuitsKept, Kept().Count, Room);
            if (!SwitchedOn) return text + "\n" + ModStrings.SwitchedOff;
            text += "\n" + (docks == 0 ? ModStrings.NoDocks : string.Format(ModStrings.DocksNear, docks));
            if (waiting) text += "\n" + ModStrings.DocksTaken;
            int away = sent.Values.Sum();
            if (away > 0) text += "\n" + string.Format(ModStrings.InRepair, away);
            if (lacking != null) text += "\n" + lacking;
            else if (repairs.Count == 0) text += "\n" + ModStrings.NoRepair;
            else if (State == PortState.NoDrive) text += "\n" + ModStrings.NoDriveFor(form);
            else if (State == PortState.Full) text += "\n" + ModStrings.Full;
            else if (State == PortState.Refused) text += "\n" + ModStrings.Refused;
            return text;
        }
    }

    public class SuitReturnConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkSuitReturn";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_suits_kanim", 30, 60f,
                new[] { 100f, 25f }, new[] { "Steel", "Plastic" }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = SuitReturn.Watts;
            def.SelfHeatKilowattsWhenActive = 0.5f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
            def.Floodable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.AudioCategory = "Metal";
            // The cable is only for repairs, but its port shows with the others.
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);

        public override void DoPostConfigureComplete(GameObject go)
        {
            var storage = go.AddOrGet<Storage>();
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            storage.capacityKg = 2000f;
            storage.showInUI = true;
            Prioritizable.AddRef(go);
            go.AddOrGet<LogicOperationalController>();
            go.AddOrGet<EnergyConsumer>();
            go.AddOrGet<SuitReturn>();
            ShowRange(go);
        }

        private static void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-SuitReturn.Range, -SuitReturn.Range);
            range.RangeMax = new Vector2I(SuitReturn.Range, SuitReturn.Range);
            range.TestLineOfSight = false;
        }
    }
}
