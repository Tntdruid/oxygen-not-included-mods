using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>What a generator of the game, or of another mod, makes out of its fuel.</summary>
    public sealed class Fuel
    {
        /// <summary>Kilograms per second.</summary>
        public float Rate;
        public float Watts, Heat;
        public EnergyGenerator.OutputItem[] Waste;

        private static Dictionary<Tag, Fuel> all;
        /// <summary>By item. Where two generators burn the same, the one that gets the most out of it counts, see <see cref="Network.BetterGenerator"/>.</summary>
        public static Dictionary<Tag, Fuel> All => all ?? (all = Find());

        /// <summary>The categories of the filter list that have any fuel.</summary>
        private static List<Tag> categories;
        public static List<Tag> Categories => categories ?? (categories = Items.WithFluids.Where(category =>
            All.Keys.Any(tag => DiscoveredResources.GetCategoryForEntity(Assets.GetPrefab(tag).GetComponent<KPrefabID>()) == category)).ToList());

        private static Dictionary<Tag, Fuel> Find()
        {
            var fuels = new Dictionary<Tag, Fuel>();
            foreach (BuildingDef def in Assets.BuildingDefs)
            {
                if (def.BuildingComplete == null || !def.BuildingComplete.TryGetComponent(out EnergyGenerator generator)) continue;
                EnergyGenerator.InputItem[] inputs = generator.formula.inputs;
                if (inputs == null || inputs.Length != 1 || inputs[0].consumptionRate <= 0f || def.GeneratorWattageRating <= 0f) continue;
                var fuel = new Fuel
                {
                    Rate = inputs[0].consumptionRate, Watts = def.GeneratorWattageRating, Heat = def.ExhaustKilowattsWhenActive + def.SelfHeatKilowattsWhenActive,
                    Waste = generator.formula.outputs ?? new EnergyGenerator.OutputItem[0]
                };
                Tag wanted = inputs[0].tag;
                IEnumerable<Tag> items = ElementLoader.elements.Where(element => !element.disabled && (element.tag == wanted || element.HasTag(wanted))).Select(element => element.tag)
                    .Concat(Assets.GetPrefabsWithTag(wanted).Where(prefab => prefab.TryGetComponent(out Pickupable _)).Select(prefab => prefab.PrefabID()));
                foreach (Tag item in items.Distinct())
                    if (Assets.TryGetPrefab(item) != null && (!fuels.TryGetValue(item, out Fuel other) || Network.BetterGenerator(fuel.Watts, fuel.Rate, other.Watts, other.Rate))) fuels[item] = fuel;
            }
            return fuels;
        }
    }

    /// <summary>The network's end: brings the fuel, takes the waste, and decides when to run.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class GeneratorPort : StoragePort, IImporter, IExporter, ISingleSliderControl, ISim1000ms
    {
        /// <summary>Seconds of fuel it holds. Enough to get the controller running again after a power failure.</summary>
        private const float Buffer = 100f;
        /// <summary>Seconds of waste. When the drives take no more, the rest goes into the room, as from the game's own.</summary>
        private const float MostWaste = 20f;

        /// <summary>It starts when the batteries have less than this, from 0 to 1.</summary>
        [Serialize] private float start = 0.5f;

        /// <summary>The fuel that is only used while there is no other, if the player has chosen one.</summary>
        [Serialize] private Tag backup = Tag.Invalid;

        private Operational operational;
        private Tag current = Tag.Invalid;
        /// <summary>It is fetched while the other still burns.</summary>
        private Tag next = Tag.Invalid;
        private bool charging, vents;
        private string shown;
        private float charge = -1f;

        /// <summary>What it makes right now.</summary>
        public float Output { get; private set; }

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        private Fuel Burning => current.IsValid && Fuel.All.TryGetValue(current, out Fuel fuel) ? fuel : null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Storage.storageFilters = Fuel.Categories;
        }

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            base.OnSpawn();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<GeneratorPort>();
            if (source == null) return;
            start = source.start;
            backup = source.backup;
        }

        private bool HasBackup => backup.IsValid && Accepted.Count > 1 && Accepted.Contains(backup);

        /// <summary>Each click takes the next of the chosen fuels, and after the last one none.</summary>
        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", string.Format(ModStrings.Backup, HasBackup ? backup.ProperNameStripLink() : ModStrings.NoBackup), () =>
            {
                List<Tag> chosen = Accepted.Where(Fuel.All.ContainsKey).OrderBy(tag => tag.ProperNameStripLink()).ToList();
                int at = HasBackup ? chosen.IndexOf(backup) + 1 : 0;
                backup = chosen.Count > 1 && at < chosen.Count ? chosen[at] : Tag.Invalid;
            }, Action.NumActions, null, null, null, ModStrings.BackupTooltip));

        protected override void Refresh()
        {
            string anim = Output > 0f ? "working_loop" : Online ? "on" : "off";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt)
        {
            next = Network.PickFuel(Accepted.Where(Fuel.All.ContainsKey).Select(tag => (tag, InHere(tag), Seconds(tag, InDrives(tag)))).ToList(), current, HasBackup ? backup : Tag.Invalid);
            if (Burning == null || !Accepted.Contains(current) || InHere(current) < 1f || (next.IsValid && InHere(next) >= 1f)) current = next;
        }

        private float InHere(Tag tag) => Seconds(tag, Storage.GetMassAvailable(tag));

        private static float Seconds(Tag tag, float mass) => mass / Fuel.All[tag].Rate;

        private float InDrives(Tag tag)
        {
            Group group = Group;
            return group == null || !group.Online ? 0f : group.Drives.Sum(drive => ((Drive)drive).Storage.GetMassAvailable(tag));
        }

        /// <summary>Burns for a moment, also while the network is down, and returns the watts.</summary>
        public float Burn(float dt, List<Battery> batteries)
        {
            float capacity = 0f, joules = 0f;
            if (batteries != null)
                foreach (Battery battery in batteries)
                {
                    capacity += battery.Capacity;
                    joules += battery.JoulesAvailable;
                }
            charge = capacity > 0f ? joules / capacity : -1f;
            charging = charge < 0f || Network.Charging(charging, charge, start);
            Output = 0f;
            Fuel fuel = Burning;
            if (!charging || fuel == null || !operational.IsOperational) return 0f;
            float need = fuel.Rate * dt;
            if (Storage.GetMassAvailable(current) < need) return 0f;
            Storage.ConsumeIgnoringDisease(current, need);
            vents = false;
            float own = GetComponent<PrimaryElement>().Temperature;
            foreach (EnergyGenerator.OutputItem waste in fuel.Waste) Discard(waste, waste.creationRate * dt, Mathf.Max(own, waste.minTemperature));
            HandleVector<int>.Handle building = GameComps.StructureTemperatures.GetHandle(gameObject);
            if (building.IsValid()) GameComps.StructureTemperatures.ProduceEnergy(building, fuel.Heat * dt, STRINGS.BUILDING.STATUSITEMS.OPERATINGENERGY.OPERATING, dt);
            return Output = fuel.Watts;
        }

        private void Discard(EnergyGenerator.OutputItem waste, float mass, float temperature)
        {
            Element element = ElementLoader.FindElementByHash(waste.element);
            if (element == null || mass <= 0f) return;
            bool full = Storage.GetMassAvailable(element.tag) >= waste.creationRate * MostWaste;
            vents |= full;
            if (element.IsGas)
            {
                if (full) SimMessages.AddRemoveSubstance(Cell, waste.element, CellEventLogger.Instance.ElementEmitted, mass, temperature, byte.MaxValue, 0);
                else Storage.AddGasChunk(waste.element, mass, temperature, byte.MaxValue, 0, keep_zero_mass: false);
            }
            else if (element.IsLiquid)
            {
                if (full) FallingWater.instance.AddParticle(Cell, element.idx, mass, temperature, byte.MaxValue, 0, skip_sound: true);
                else Storage.AddLiquid(waste.element, mass, temperature, byte.MaxValue, 0);
            }
            else if (full) element.substance.SpawnResource(Grid.CellToPosCCC(Cell, Grid.SceneLayer.Ore), mass, temperature, byte.MaxValue, 0);
            else Storage.AddOre(waste.element, mass, temperature, byte.MaxValue, 0);
        }

        /// <summary>Waste, and fuel that is no longer used.</summary>
        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, new HashSet<Tag> { current, next }, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (next.IsValid && Accepted.Contains(next) && InHere(next) <= Buffer / 2f) Machine.CollectNeed(Storage, next, Fuel.All[next].Rate * Buffer, wishes);
            return wishes;
        }

        protected override string Describe()
        {
            string text = State == PortState.NoCable ? ModStrings.NoCable : !Online ? ModStrings.Offline : ModStrings.Online;
            text += "\n";
            if (!operational.GetFlag(LogicOperationalController.LogicOperationalFlag) || !GetComponent<BuildingEnabledButton>().IsEnabled) return text + ModStrings.SwitchedOff;
            if (Accepted.Count == 0) return text + ModStrings.NoFuelChosen;
            if (Output > 0f) return text + string.Format(ModStrings.MakesPower, GameUtil.GetFormattedWattage(Output), current.ProperName()) + (HasBackup && current == backup ? "\n" + ModStrings.OnBackup : "") + (vents ? "\n" + ModStrings.VentsWaste : "");
            if (!charging) return text + string.Format(ModStrings.BatteriesFull, GameUtil.GetFormattedPercent(charge * 100f), GameUtil.GetFormattedPercent(start * 100f));
            if (!operational.IsOperational) return text + ModStrings.NoWire;
            return text + string.Format(ModStrings.CraftLacks, string.Join(", ", Accepted.Select(tag => tag.ProperName())));
        }

        public string SliderTitleKey => ModStrings.StartTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.PERCENT;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 100f;
        public float GetSliderValue(int index) => start * 100f;
        public void SetSliderValue(float value, int index) => start = Mathf.Clamp01(value / 100f);
        public string GetSliderTooltipKey(int index) => ModStrings.StartTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.StartTooltipKey);
    }

    /// <summary>The power end, as the game's circuits know it.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkGenerator : Generator
    {
        private GeneratorPort port;
        public float Output => port == null ? 0f : port.Output;

        protected override void OnSpawn()
        {
            port = GetComponent<GeneratorPort>();
            base.OnSpawn();
        }

        public override void EnergySim200ms(float dt)
        {
            base.EnergySim200ms(dt);
            ushort circuit = CircuitID;
            bool wired = circuit != ushort.MaxValue;
            operational.SetFlag(wireConnectedFlag, wired);
            float watts = port.Burn(dt, wired ? Game.Instance.circuitManager.GetBatteriesOnCircuit(circuit) : null);
            if (watts > 0f) GenerateJoules(watts * dt);
            operational.SetActive(watts > 0f);
        }
    }

    /// <summary>The game's power panel shows the rating of the building, but ours depends on the fuel.</summary>
    [HarmonyPatch(typeof(Generator), nameof(Generator.WattageRating), MethodType.Getter)]
    public static class FuelRatingPatch
    {
        public static void Postfix(Generator __instance, ref float __result)
        {
            if (__instance is NetworkGenerator generator && generator.Output > 0f) __result = generator.Output;
        }
    }

    public class GeneratorConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkGenerator";
        /// <summary>That of the strongest fuel of the game, petroleum.</summary>
        private const float MostWatts = 2000f;

        /// <summary>Insulated, so that fuel and waste keep their temperature on the way through.</summary>
        private static readonly List<Storage.StoredItemModifier> Closed = new List<Storage.StoredItemModifier>
        {
            Storage.StoredItemModifier.Hide, Storage.StoredItemModifier.Preserve, Storage.StoredItemModifier.Seal, Storage.StoredItemModifier.Insulate
        };

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 2, 2, "storagenetwork_generator_kanim", 100, 120f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER5, new[] { "Steel" }, 2400f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER2, NOISE_POLLUTION.NOISY.TIER5);
            def.GeneratorWattageRating = MostWatts;
            def.GeneratorBaseCapacity = MostWatts;
            def.RequiresPowerOutput = true;
            def.PowerOutputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            def.ViewMode = OverlayModes.Power.ID;
            def.AudioCategory = "HollowMetal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            KPrefabID id = go.GetComponent<KPrefabID>();
            id.AddTag(RoomConstraints.ConstraintTags.IndustrialMachinery);
            id.AddTag(RoomConstraints.ConstraintTags.PowerBuilding);
            id.AddTag(RoomConstraints.ConstraintTags.GeneratorType);
            id.AddTag(RoomConstraints.ConstraintTags.HeavyDutyGeneratorType);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 2000f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            // Only the categories with fuel, once the game has loaded all its buildings.
            storage.storageFilters = Items.WithFluids;
            storage.SetDefaultStoredItemModifiers(Closed);
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            filter.preventAutoAddOnDiscovery = true;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<GeneratorPort>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            // The same place in the line as the game's pipe-fed generators.
            go.AddOrGet<NetworkGenerator>().powerDistributionOrder = 8;
        }
    }
}
