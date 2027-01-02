using System.Collections.Generic;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Makes the game's Smart Battery larger step by step. It stays the same building, so charge, limits and wires stay too:
    /// the game cannot build a battery on top of another, because their power and automation ports are in each other's way.
    /// What an upgrade is made of stays in the storage, so it falls out again when the battery is taken down.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class BatteryPort : StoragePort, IExporter, ISim1000ms
    {
        private sealed class Size
        {
            /// <summary>In joules. The game's Smart Battery has 20000 and 0.67.</summary>
            public float Capacity, LossPerSecond;
            /// <summary>kDTU/s on top of what the building gives off in its first size.</summary>
            public float MoreHeat;
            public Tag Material;
            public float Mass;
        }

        private static readonly Size[] Sizes =
        {
            new Size { Capacity = 40000f, LossPerSecond = 400f / 600f },
            new Size { Capacity = 80000f, LossPerSecond = 800f / 600f, MoreHeat = 0.5f, Material = new Tag("Steel"), Mass = 200f },
            new Size { Capacity = 160000f, LossPerSecond = 1600f / 600f, MoreHeat = 1.5f, Material = GameTags.Plastic, Mass = 100f }
        };
        /// <summary>Room for all parts.</summary>
        public const float MostParts = 300f;
        private static readonly string[] CellSymbols = { "cell1", "cell2", "cell3" };

        /// <summary>0 to 2.</summary>
        [Serialize] private int size;
        [Serialize] private bool upgrading;

        private BatterySmart battery;
        private Operational operational;
        private FetchList2 errand;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        public float Joules => battery.JoulesAvailable;
        public float Capacity => Sizes[size].Capacity;
        private Size Next => size + 1 < Sizes.Length ? Sizes[size + 1] : null;
        private float Lacks => Mathf.Max(0f, Next.Mass - Storage.GetMassAvailable(Next.Material));

        protected override void OnSpawn()
        {
            battery = GetComponent<BatterySmart>();
            operational = GetComponent<Operational>();
            size = Mathf.Clamp(size, 0, Sizes.Length - 1);
            Apply();
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
        }

        protected override void OnCleanUp()
        {
            CallOff();
            base.OnCleanUp();
        }

        private void Apply()
        {
            battery.capacity = Capacity;
            battery.joulesLostPerSecond = Sizes[size].LossPerSecond;
            var anim = GetComponent<KBatchedAnimController>();
            for (int i = 0; i < CellSymbols.Length; i++) anim.SetSymbolVisiblity(CellSymbols[i], i <= size);
        }

        private void OnMenu(object data)
        {
            if (Next == null) return;
            string cost = GameUtil.GetFormattedMass(Next.Mass) + " " + NetworkMonitor.NameOf(Next.Material);
            Game.Instance.userMenu.AddButton(gameObject, upgrading
                ? new KIconButtonMenu.ButtonInfo("action_cancel", ModStrings.StopUpgrade, () => Order(false), Action.NumActions, null, null, null, ModStrings.StopUpgradeTooltip)
                : new KIconButtonMenu.ButtonInfo("action_repair", ModStrings.UpgradeBattery, () => Order(true), Action.NumActions, null, null, null,
                    string.Format(ModStrings.UpgradeBatteryTooltip, GameUtil.GetFormattedJoules(Next.Capacity), cost)));
        }

        private void Order(bool on)
        {
            upgrading = on;
            if (!on)
            {
                CallOff();
                Storage.Drop(Next.Material);
            }
            Game.Instance.userMenu.Refresh(gameObject);
        }

        private void CallOff()
        {
            errand?.Cancel("Storage Network");
            errand = null;
        }

        public void Sim1000ms(float dt)
        {
            if (operational.IsActive && Sizes[size].MoreHeat > 0f)
                GameComps.StructureTemperatures.ProduceEnergy(GameComps.StructureTemperatures.GetHandle(gameObject), Sizes[size].MoreHeat * dt,
                    STRINGS.BUILDING.STATUSITEMS.OPERATINGENERGY.OPERATING, dt);
            if (!upgrading || Next == null) return;
            float lacks = Lacks;
            if (lacks <= Network.Epsilon)
            {
                CallOff();
                upgrading = false;
                size++;
                Apply();
                PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building, this.GetProperName(), transform);
                Game.Instance.userMenu.Refresh(gameObject);
                return;
            }
            // Either the network or the duplicants, never both, or too much would come.
            if (FromNetwork(lacks)) CallOff();
            else if (errand == null)
            {
                errand = new FetchList2(Storage, Db.Get().ChoreTypes.BuildFetch);
                errand.Add(Next.Material, null, lacks);
                errand.Submit(() => errand = null, check_storage_contents: false);
            }
        }

        private bool FromNetwork(float mass)
        {
            Group group = Group;
            if (group == null || !group.Online) return false;
            float stock = 0f;
            foreach (IDrive drive in group.Drives) stock += ((Drive)drive).Storage.GetMassAvailable(Next.Material);
            return stock >= mass;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (upgrading && Next != null && errand == null && FromNetwork(Lacks)) Machine.CollectExactly(Storage, Next.Material, Lacks, wishes);
            return wishes;
        }

        /// <summary>The game plays the animations of a battery.</summary>
        protected override void Refresh() { }

        protected override string Describe()
        {
            string text = string.Format(ModStrings.BatterySize, size + 1, Sizes.Length, GameUtil.GetFormattedJoules(Capacity));
            if (upgrading && Next != null)
                text += "\n" + string.Format(ModStrings.Upgrading, GameUtil.GetFormattedMass(Next.Mass - Lacks), GameUtil.GetFormattedMass(Next.Mass), NetworkMonitor.NameOf(Next.Material))
                    + "\n" + (errand == null ? ModStrings.PartsFromNetwork : Group == null ? ModStrings.PartsWithoutNetwork : ModStrings.PartsFromDuplicants);
            return text + "\n" + (Group == null ? ModStrings.BatteryAlone : Online ? ModStrings.Online : ModStrings.Offline);
        }
    }

    public class NetworkBatteryConfig : BaseBatteryConfig
    {
        public const string ID = "StorageNetworkBattery";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = CreateBuildingDef(ID, 2, 2, 30, "storagenetwork_battery_kanim", 60f, BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, new[] { "Steel" },
                800f, 0f, 0.5f, BUILDINGS.DECOR.PENALTY.TIER2, NOISE_POLLUTION.NOISY.TIER1);
            def.LogicOutputPorts = new List<LogicPorts.Port>
            {
                LogicPorts.Port.OutputPort(BatterySmart.PORT_ID, new CellOffset(0, 0), STRINGS.BUILDINGS.PREFABS.BATTERYSMART.LOGIC_PORT,
                    STRINGS.BUILDINGS.PREFABS.BATTERYSMART.LOGIC_PORT_ACTIVE, STRINGS.BUILDINGS.PREFABS.BATTERYSMART.LOGIC_PORT_INACTIVE, show_wire_missing_icon: true)
            };
            def.AddSearchTerms(STRINGS.SEARCH_TERMS.POWER);
            def.AddSearchTerms(STRINGS.SEARCH_TERMS.BATTERY);
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.PowerBuilding);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = BatteryPort.MostParts;
            storage.showInUI = false;
            storage.showDescriptor = false;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BatterySmart>().capacity = 40000f;
            go.AddOrGet<BatteryPort>();
            base.DoPostConfigureComplete(go);
        }
    }
}
