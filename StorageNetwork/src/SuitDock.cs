using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// A Jet Suit Dock on the network, for the game's own Jet Suit Checkpoint. Oxygen, fuel and suits come from the drives. When a
    /// duplicant comes home and it has a suit already, that one goes into the drives, or waits here when those are full, so no suit
    /// ends on the floor.
    /// </summary>
    public class NetworkSuitDock : StoragePort, IImporter, IExporter, ISim1000ms, IWorkWatts
    {
        /// <summary>While it charges, paid by the controller. As much as the game's dock.</summary>
        public const float ChargeWatts = 120f;
        /// <summary>Kilograms of oxygen, and of fuel, that wait here.</summary>
        private const float Buffer = 40f;
        /// <summary>Kilograms per second, as in the game.</summary>
        private const float FuelSpeed = 10f;
        /// <summary>Seconds to look for a suit that fell apart on coming home.</summary>
        private const float SearchTime = 10f;

        /// <summary>Suits that wait here while the drives are full.</summary>
        public const int MostSpares = 4;

        private static readonly Tag Oxygen = SimHashes.Oxygen.CreateTag();
        private static readonly Operational.Flag Connected = new Operational.Flag("storage_network_suit_dock", Operational.Flag.Type.Requirement);
        private static readonly AccessTools.FieldRef<SuitLocker, MeterController> OxygenMeter = AccessTools.FieldRefAccess<SuitLocker, MeterController>("meter");

        /// <summary>By network: when it was looked up, and whether the drives have room for a suit. Counting what is in them is slow.</summary>
        private static readonly Dictionary<int, KeyValuePair<float, bool>> Rooms = new Dictionary<int, KeyValuePair<float, bool>>();

        private SuitLocker locker;
        private MeterController fuelMeter;
        [SerializeField] public Storage spares;
        private RepairDesk desk;
        private bool charging, room;
        private int wornAt = -1;
        private Tag wornKind;
        private float searching;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        public float Watts => charging ? ChargeWatts : 0f;
        private Tag Kind => locker.OutfitTags[0];

        /// <summary>It takes a suit also when it has one.</summary>
        public bool Swaps => SuitPlan.Takes(Online, room, Spares().Count, MostSpares);
        public bool HasSuit => locker.GetStoredOutfit() != null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            locker = GetComponent<SuitLocker>();
            desk = new RepairDesk(this);
        }

        protected override void OnSpawn()
        {
            fuelMeter = new MeterController(GetComponent<KBatchedAnimController>(), "meter_target_2", "meter_fuel", Meter.Offset.Infront, Grid.SceneLayer.NoLayer, "meter_target_2");
            base.OnSpawn();
        }

        /// <summary>The dock of the game picks the animation.</summary>
        protected override void Refresh() => GetComponent<Operational>().SetFlag(Connected, Online);

        public void Sim1000ms(float dt)
        {
            room = Online && HasRoom();
            // The network brings suits, so no duplicant has to.
            if (!locker.smi.sm.isConfigured.Get(locker.smi) || locker.smi.sm.isWaitingForSuit.Get(locker.smi)) locker.ConfigNoSuit();
            List<Pickupable> waiting = Spares();
            if (!HasSuit && waiting.Count > 0) spares.Transfer(waiting[0].gameObject, Storage, block_events: false, hide_popups: true);
            PutAwayExtra();
            Charge(dt);
            FindWorn(dt);
            // One in each network is enough.
            if (!Online || Group.Ports.OfType<NetworkSuitDock>().First() != this || Group.Ports.OfType<SuitReturn>().Any(other => other.Repairs))
            {
                desk.Clear();
                return;
            }
            desk.Look();
            desk.Order();
        }

        /// <summary>The game fills the oxygen of the suit from what is in the storage here.</summary>
        private void Charge(float dt)
        {
            charging = Online && HasSuit && !locker.IsSuitFullyCharged();
            if (!charging || !locker.GetStoredOutfit().TryGetComponent(out JetSuitTank tank)) return;
            float fuel = Mathf.Min(dt * FuelSpeed, JetSuitTank.FUEL_CAPACITY - tank.amount, Storage.GetMassAvailable(GameTags.CombustibleLiquid));
            if (fuel <= 0f) return;
            Storage.ConsumeAndGetDisease(GameTags.CombustibleLiquid, fuel, out float taken, out _, out _, out SimHashes kind);
            tank.amount += taken;
            tank.lastFuelUsed = kind;
        }

        public void ShowLevels()
        {
            KPrefabID suit = locker.GetStoredOutfit();
            OxygenMeter(locker)?.SetPositionPercent(suit == null ? 0f : suit.GetComponent<SuitTank>().PercentFull());
            fuelMeter?.SetPositionPercent(suit != null && suit.TryGetComponent(out JetSuitTank tank) ? tank.PercentFull() : 0f);
        }

        private bool HasRoom()
        {
            float now = GameClock.Instance.GetTime();
            if (Rooms.TryGetValue(Group.Id, out KeyValuePair<float, bool> known) && now >= known.Key && now - known.Key < 1f) return known.Value;
            bool found = Takers().Any();
            Rooms[Group.Id] = new KeyValuePair<float, bool>(now, found);
            return found;
        }

        /// <summary>The drives with room for a suit, the one it belongs in first.</summary>
        private IEnumerable<IDrive> Takers()
        {
            int kind = Kind.GetHash();
            float mass = FetchChore.GetMassPerUnit(Kind);
            return Group.DrivesFor(Form.Solid).Where(drive => drive.Wants(kind) > 0).OrderByDescending(drive => drive.Wants(kind)).ThenByDescending(drive => drive.Priority)
                .Where(drive => drive.Free >= mass);
        }

        private bool PutAway(Pickupable suit)
        {
            if (Group == null) return false;
            float mass = suit.PrimaryElement.Mass;
            foreach (IDrive drive in Takers())
                if (Machine.Piece(suit).MoveTo(drive, mass, mass) > 0f) return true;
            return false;
        }

        private List<Pickupable> Spares() => Suits(spares);

        private List<Pickupable> Suits(Storage storage) =>
            storage.items.Where(item => item != null && item.GetComponent<KPrefabID>().IsAnyPrefabID(locker.OutfitTags)).Select(item => item.GetComponent<Pickupable>()).ToList();

        /// <summary>Into the drives, or beside the one here, or else on the floor.</summary>
        private void Remove(Pickupable suit)
        {
            if (PutAway(suit)) return;
            if (Spares().Count < MostSpares) Storage.Transfer(suit.gameObject, spares, block_events: false, hide_popups: true);
            else Storage.Drop(suit.gameObject);
        }

        /// <summary>For a duplicant that comes home.</summary>
        public void MakeRoom()
        {
            KPrefabID suit = locker.GetStoredOutfit();
            if (suit != null) Remove(suit.GetComponent<Pickupable>());
        }

        /// <summary>One may have come from the network in the same moment as a duplicant.</summary>
        private void PutAwayExtra()
        {
            List<Pickupable> suits = Suits(Storage);
            for (int i = 1; i < suits.Count; i++) Remove(suits[i]);
        }

        /// <summary>A suit that is worn out falls apart where the duplicant takes it off.</summary>
        public void Expect(Durability worn)
        {
            wornAt = Grid.PosToCell(worn.transform.GetPosition());
            wornKind = worn.wornEquipmentPrefabID;
            searching = SearchTime;
        }

        private void FindWorn(float dt)
        {
            if (searching <= 0f || !Online || !Grid.IsValidCell(wornAt)) return;
            searching -= dt;
            Grid.CellToXY(wornAt, out int x, out int y);
            ListPool<ScenePartitionerEntry, NetworkSuitDock>.PooledList found = ListPool<ScenePartitionerEntry, NetworkSuitDock>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x - 2, y - 3, 5, 5, GameScenePartitioner.Instance.pickupablesLayer, found);
            Pickupable worn = found.Select(entry => entry.obj as Pickupable).FirstOrDefault(item => item != null && item.storage == null && item.ReservedAmount <= 0f && item.KPrefabID.PrefabTag == wornKind);
            found.Recycle();
            if (worn == null) return;
            searching = 0f;
            Storage.Store(worn.gameObject, hide_popups: true);
        }

        public List<IOffer> Offers()
        {
            List<IOffer> offers = Storage.items.Where(item => item != null && item.TryGetComponent(out RepairableEquipment _)).Select(item => Machine.Piece(item.GetComponent<Pickupable>())).ToList();
            if (room && HasSuit) offers.AddRange(Spares().Select(Machine.Piece));
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (!HasSuit && Spares().Count == 0) wishes.Add(Machine.Want(Storage, Kind, null));
            if (Storage.GetMassAvailable(Oxygen) <= Buffer / 2f) Machine.CollectNeed(Storage, Oxygen, Buffer, wishes);
            float fuel = Storage.GetMassAvailable(GameTags.CombustibleLiquid);
            if (fuel <= Buffer / 2f && SuitPlan.Most(Fuels(), out Tag best)) Machine.CollectExactly(Storage, best, Buffer - fuel, wishes);
            return wishes;
        }

        /// <summary>What jet packs can burn of all that is in the drives.</summary>
        private Dictionary<Tag, float> Fuels()
        {
            var fuels = new Dictionary<Tag, float>();
            foreach (IDrive drive in Group.DrivesFor(Form.Liquid))
                foreach (GameObject go in ((Drive)drive).Storage.items)
                {
                    if (go == null || !go.HasTag(GameTags.CombustibleLiquid)) continue;
                    Tag tag = go.PrefabID();
                    fuels.TryGetValue(tag, out float mass);
                    fuels[tag] = mass + go.GetComponent<PrimaryElement>().Mass;
                }
            return fuels;
        }

        protected override string Describe()
        {
            switch (State)
            {
                case PortState.NoCable: return ModStrings.NoCable;
                case PortState.Offline: return ModStrings.Offline;
                case PortState.NoDrive: return ModStrings.NoDriveFor(form);
            }
            string text = ModStrings.Online;
            if (!HasSuit) text += "\n" + ModStrings.NoSuitInNetwork;
            else if (locker.IsSuitFullyCharged()) text += "\n" + ModStrings.SuitReady;
            else
            {
                var lacking = new List<string>();
                if (!locker.IsOxygenTankFull() && Storage.GetMassAvailable(Oxygen) <= Network.Epsilon) lacking.Add(Oxygen.ProperName());
                if (locker.GetStoredOutfit().TryGetComponent(out JetSuitTank tank) && !tank.IsFull() && Storage.GetMassAvailable(GameTags.CombustibleLiquid) <= Network.Epsilon) lacking.Add(ModStrings.JetFuel);
                text += "\n" + (lacking.Count == 0 ? ModStrings.SuitCharges : string.Format(ModStrings.CraftLacks, string.Join(", ", lacking)));
            }
            text += "\n" + (room ? ModStrings.DockSwaps : string.Format(Swaps ? ModStrings.DockKeeps : ModStrings.DockNoRoom, Spares().Count, MostSpares));
            return desk.Lacking != null ? text + "\n" + desk.Lacking : text;
        }
    }

    [HarmonyPatch(typeof(SuitLocker), nameof(SuitLocker.CanDropOffSuit))]
    public static class DockHasRoomPatch
    {
        public static void Postfix(SuitLocker __instance, ref bool __result)
        {
            if (!__result && __instance.TryGetComponent(out NetworkSuitDock dock)) __result = dock.Swaps;
        }
    }

    [HarmonyPatch(typeof(SuitLocker), nameof(SuitLocker.UnequipFrom))]
    public static class DockMakesRoomPatch
    {
        public static void Prefix(SuitLocker __instance, Equipment equipment, out Durability __state)
        {
            __state = null;
            if (!__instance.TryGetComponent(out NetworkSuitDock dock)) return;
            dock.MakeRoom();
            Assignable suit = equipment.GetAssignable(Db.Get().AssignableSlots.Suit);
            if (suit != null) suit.TryGetComponent(out __state);
        }

        public static void Postfix(SuitLocker __instance, Durability __state)
        {
            if (__state != null && __state.IsWornOut() && __instance.TryGetComponent(out NetworkSuitDock dock)) dock.Expect(__state);
        }
    }

    /// <summary>The game's own needs a gas pipe for it.</summary>
    [HarmonyPatch(typeof(SuitLocker), "RefreshMeter")]
    public static class DockMeterPatch
    {
        public static bool Prefix(SuitLocker __instance)
        {
            if (!__instance.TryGetComponent(out NetworkSuitDock dock)) return true;
            dock.ShowLevels();
            return false;
        }
    }

    /// <summary>An empty dock takes a suit before one that has to swap.</summary>
    [HarmonyPatch(typeof(SuitMarker), nameof(SuitMarker.GetAttachedLockers))]
    public static class EmptyDocksFirstPatch
    {
        public static void Postfix(List<SuitLocker> suit_lockers) => SuitPlan.ToEnd(suit_lockers, locker => locker.TryGetComponent(out NetworkSuitDock dock) && dock.HasSuit);
    }

    [HarmonyPatch(typeof(JetSuitMarkerConfig), nameof(JetSuitMarkerConfig.ConfigureBuildingTemplate))]
    public static class CheckpointKnowsDockPatch
    {
        public static void Postfix(GameObject go)
        {
            var marker = go.GetComponent<SuitMarker>();
            marker.LockerTags = marker.LockerTags.Append(new Tag(NetworkSuitDockConfig.ID)).ToArray();
        }
    }

    /// <summary>There is nothing to request: the network does that.</summary>
    [HarmonyPatch(typeof(SuitLockerSideScreen), nameof(SuitLockerSideScreen.IsValidForTarget))]
    public static class DockSideScreenPatch
    {
        public static void Postfix(GameObject target, ref bool __result) => __result &= target.GetComponent<NetworkSuitDock>() == null;
    }

    public class NetworkSuitDockConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkSuitDock";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 2, 4, "storagenetwork_suitdock_kanim", 30, 60f,
                new[] { 200f, 50f }, new[] { "Steel", "Plastic" }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.BONUS.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SuitIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            Prioritizable.AddRef(go);
            go.AddOrGet<SuitLocker>().OutfitTags = new[] { GameTags.JetSuit };
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 900f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            go.AddOrGet<CopyBuildingSettings>();
            // The dock of the game uses the first storage.
            Storage spares = go.AddComponent<Storage>();
            spares.capacityKg = 2000f;
            spares.showInUI = true;
            spares.allowItemRemoval = false;
            spares.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            var dock = go.AddOrGet<NetworkSuitDock>();
            dock.form = Form.Gas;
            dock.spares = spares;
        }

        public override void DoPostConfigureComplete(GameObject go) => SymbolOverrideControllerUtil.AddToPrefab(go);
    }
}
