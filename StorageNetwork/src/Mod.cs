using System.Collections.Generic;
using Database;
using HarmonyLib;
using KMod;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    public class Mod : UserMod2 { }

    public static class ModStrings
    {
        public const string NoCable = "No Storage Cable in this building";
        public const string Offline = "Offline: no powered controller";
        public const string Online = "Storage Network: online";
        public const string NoDeliveries = "No duplicant deliveries (none chosen)";
        public const string Deliveries = "Duplicants deliver chosen items";
        public const string TerminalTarget = "Pick-up point for duplicants";
        public const string Keeping = "Keeps {0} ready of each chosen item";
        public const string PickupForbidden = "Duplicants may not take items here";
        public const string ForbidPickup = "Forbid Pickup";
        public const string ForbidPickupTooltip = "Duplicants and Auto-Sweepers may no longer take items from this Disk Drive.\n\n"
            + "They can still get them from a Storage Terminal. Items that are not in a terminal do not count as available.";
        public const string AllowPickup = "Allow Pickup";
        public const string AllowPickupTooltip = "Let Duplicants and Auto-Sweepers take items from this Disk Drive.";
        public const string KeepTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKTERMINAL.TITLE";
        public const string KeepTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKTERMINAL.TOOLTIP";
        public const string FromPipe = "Empties the pipe into the network";
        public const string ToPipe = "Fills the pipe from the network";
        public const string PipeEmpty = "Nothing in the pipe";
        public const string PipeFull = "Ready";
        public static string NoDriveFor(Form form) =>
            form == Form.Liquid ? "No Liquid Drive connected" : form == Form.Gas ? "No Gas Drive connected" : "No Disk Drive connected";
        public const string Full = "No room in the drives";
        public const string Missing = "Chosen items are not in stock";
        public const string Working = "Moving items";
        public const string NoFilter = "Choose the items to move";
        public const string NoneKept = "Tick the items to keep ready here";
        public const string NoneCrafted = "Tick the items to keep in stock";
        public const string CraftTarget = "Keeps {0} in stock of each item";
        public const string CraftMachines = "Machines on the network: {0}";
        public const string CraftHelp = "Put a Storage Importer on a machine";
        public const string CraftDone = "Everything is in stock";
        public const string CraftMaking = "making";
        public const string CraftNoMachine = "no machine";
        public const string CraftLacks = "lacks {0}";
        public const string CraftServed = "Works for the Autocrafter";
        public const string CraftTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKAUTOCRAFTER.TITLE";
        public const string CraftTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKAUTOCRAFTER.TOOLTIP";
        public const string LinkChannel = "Channel {0}";
        public const string LinkOff = "Not linked: no power or switched off";
        public const string LinkAlone = "No other powered link on this channel";
        public const string LinkedTo = "Linked to:";
        public const string LinkTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKLINK.TITLE";
        public const string LinkTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKLINK.TOOLTIP";
        public const string NothingToImport = "Nothing to import right now";
        public const string NothingNeeded = "The building has what it needs";
        public const string Target = "Connected to: {0}";
        public const string NoTarget = "Drop-off for duplicants";
        public const string NeedsTarget = "Put it on a building or in its floor";
        public const string Summary = "Storage Network: {0} of {1}\nDrives: {2}, ports: {3}";
        public const string More = "and {0} more";

        public static void AddBuilding(string id, string name, string desc, string effect)
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant() + ".";
            Strings.Add(key + "NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(key + "DESC", desc);
            Strings.Add(key + "EFFECT", effect);
            ModUtil.AddBuildingToPlanScreen("Conveyance", id, "conveyancestructures");
            BUILDINGS.PLANSUBCATEGORYSORTING[id] = "conveyancestructures";
        }
    }

    public class CableConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkCable";
        /// <summary>A layer the game itself does not use (Multi-Pipe has the other one), so cable can share a cell with everything.</summary>
        public const ObjectLayer Layer = ObjectLayer.PlasticTile;
        /// <summary>The port icon of a connected building.</summary>
        public static readonly Color32 Tint = new Color32(90, 210, 255, 255);

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "storagenetwork_cable_kanim", 10, 3f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER1, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.ObjectLayer = Layer;
            def.SceneLayer = Grid.SceneLayer.SolidConduits;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DragBuild = true;
            def.DefaultAnimState = "None";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            go.AddOrGet<Cable>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            go.GetComponent<Building>().Def.BuildingUnderConstruction.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddOrGet<CableVisual>();
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => go.AddOrGet<CablePreview>();

        public override void DoPostConfigureUnderConstruction(GameObject go) => go.AddOrGet<CableVisual>().isBlueprint = true;
    }

    /// <summary>The cable graphics have no "place" state, so pick one that exists under the cursor.</summary>
    public class CablePreview : KMonoBehaviour
    {
        protected override void OnSpawn()
        {
            base.OnSpawn();
            Look.Play(this, "None_place", "None");
        }
    }

    public class ControllerConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkController";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 2, 2, "storagenetwork_controller_kanim", 30, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER1);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = StorageController.BaseWatts;
            def.SelfHeatKilowattsWhenActive = 1f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            go.AddOrGet<EnergyConsumer>();
            go.AddOrGet<StorageController>();
        }
    }

    public class LinkConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkLink";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_link_kanim", 30, 60f,
                new[] { 400f, 100f }, new[] { "Steel", "Plastic" }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = NetworkLink.Watts;
            def.SelfHeatKilowattsWhenActive = 1f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
            def.Floodable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            go.AddOrGet<EnergyConsumer>();
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
            go.AddOrGet<NetworkLink>();
        }
    }

    public class DiskDriveConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkDiskDrive";

        // The game counts what a storage holds in whole grams, which goes wrong above 2147 t.
        protected virtual float Capacity => 100000f;
        protected virtual float Watts => 20f;

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_kanim",
            BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.REFINED_METALS);

        protected static BuildingDef CreateDef(string id, string anim, float[] mass, string[] materials)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, 2, anim, 30, 60f,
                mass, materials, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, id);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = Capacity;
            storage.showInUI = true;
            storage.allowItemRemoval = true;
            storage.showDescriptor = true;
            storage.storageFilters = Items.Filters;
            storage.fetchCategory = Storage.FetchCategory.GeneralStorage;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.showCapacityStatusItem = true;
            storage.showCapacityAsMainStatus = true;
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            // The filter is only for duplicants; what the network has stored must stay, and must not be ticked by itself.
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = new Tag(ID); // the same for all sizes
            go.AddOrGet<UserNameable>();
            go.AddOrGet<DiskDrive>().watts = Watts;
        }

        public override void DoPostConfigureComplete(GameObject go) { }
    }

    public class LargeDiskDriveConfig : DiskDriveConfig
    {
        public new const string ID = "StorageNetworkLargeDiskDrive";
        protected override float Capacity => 400000f;
        protected override float Watts => 40f;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_large_kanim",
            BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, new[] { "Steel" });
    }

    public class HugeDiskDriveConfig : DiskDriveConfig
    {
        public new const string ID = "StorageNetworkHugeDiskDrive";
        protected override float Capacity => 1600000f;
        protected override float Watts => 80f;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_huge_kanim",
            new[] { 800f, 200f }, new[] { "Steel", "Plastic" });
    }

    /// <summary>The buildings for liquids, and the same for gases.</summary>
    public abstract class FluidConfig : IBuildingConfig
    {
        protected static BuildingDef CreateDef(string id, string anim, int height, float[] mass, BuildLocationRule rule, Form form)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, height, anim, 30, height * 30f,
                mass, MATERIALS.REFINED_METALS, 1600f, rule, BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = form == Form.Liquid ? OverlayModes.LiquidConduits.ID : OverlayModes.GasConduits.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(form == Form.Liquid ? OverlayScreen.LiquidVentIDs : OverlayScreen.GasVentIDs, id);
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, id);
            return def;
        }

        protected static ConduitType Pipe(Form form) => form == Form.Liquid ? ConduitType.Liquid : ConduitType.Gas;

        /// <summary>Two seconds of a full pipe.</summary>
        protected static float Buffer(Form form) => form == Form.Liquid ? 20f : 2f;

        protected static Storage AddStorage(GameObject go, Form form, float capacity)
        {
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = capacity;
            storage.showInUI = true;
            storage.showDescriptor = true;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.storageFilters = form == Form.Liquid ? STORAGEFILTERS.LIQUIDS : STORAGEFILTERS.GASES;
            // Insulated, so that hot and cold contents of the same drive do not boil or freeze each other.
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            return storage;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<BuildingEnabledButton>());
            // An empty or full pipe is normal here, so it gets no warning.
            if (go.TryGetComponent(out RequireInputs inputs)) inputs.requireConduitHasMass = false;
            if (go.TryGetComponent(out RequireOutputs outputs)) outputs.ignoreFullPipe = true;
        }
    }

    public abstract class FluidDriveConfig : FluidConfig
    {
        protected static BuildingDef CreateDef(string id, string anim, Form form) =>
            CreateDef(id, anim, 2, BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, BuildLocationRule.OnFloor, form);

        protected static void Configure(GameObject go, Form form, float capacity)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            Storage storage = AddStorage(go, form, capacity);
            storage.showCapacityStatusItem = true;
            storage.showCapacityAsMainStatus = true;
            go.AddOrGet<UserNameable>();
            go.AddOrGet<FluidDrive>().form = form;
        }
    }

    public class LiquidDriveConfig : FluidDriveConfig
    {
        public const string ID = "StorageNetworkLiquidDrive";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_liquid_kanim", Form.Liquid);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, Form.Liquid, 25000f);
    }

    public class GasDriveConfig : FluidDriveConfig
    {
        public const string ID = "StorageNetworkGasDrive";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_gas_kanim", Form.Gas);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, Form.Gas, 5000f);
    }

    public abstract class FluidImporterConfig : FluidConfig
    {
        protected static BuildingDef CreateDef(string id, string anim, Form form)
        {
            BuildingDef def = CreateDef(id, anim, 1, BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, BuildLocationRule.Anywhere, form);
            def.InputConduitType = Pipe(form);
            def.UtilityInputOffset = new CellOffset(0, 0);
            return def;
        }

        protected static void Configure(GameObject go, Tag prefab_tag, Form form)
        {
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Storage storage = AddStorage(go, form, Buffer(form));
            var input = go.AddOrGet<ConduitConsumer>();
            input.conduitType = Pipe(form);
            input.ignoreMinMassCheck = true;
            input.forceAlwaysSatisfied = true;
            input.alwaysConsume = true;
            input.keepZeroMassObject = false;
            input.capacityKG = storage.capacityKg;
            go.AddOrGet<FluidImporter>().form = form;
        }
    }

    public class LiquidImporterConfig : FluidImporterConfig
    {
        public const string ID = "StorageNetworkLiquidImporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_importer_liquid_kanim", Form.Liquid);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Liquid);
    }

    public class GasImporterConfig : FluidImporterConfig
    {
        public const string ID = "StorageNetworkGasImporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_importer_gas_kanim", Form.Gas);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Gas);
    }

    public abstract class FluidExporterConfig : FluidConfig
    {
        protected static BuildingDef CreateDef(string id, string anim, Form form)
        {
            BuildingDef def = CreateDef(id, anim, 1, BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, BuildLocationRule.Anywhere, form);
            def.OutputConduitType = Pipe(form);
            def.UtilityOutputOffset = new CellOffset(0, 0);
            return def;
        }

        protected static void Configure(GameObject go, Tag prefab_tag, Form form)
        {
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            AddStorage(go, form, Buffer(form));
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            var output = go.AddOrGet<ConduitDispenser>();
            output.conduitType = Pipe(form);
            output.alwaysDispense = true;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<FluidExporter>().form = form;
        }
    }

    public class LiquidExporterConfig : FluidExporterConfig
    {
        public const string ID = "StorageNetworkLiquidExporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_exporter_liquid_kanim", Form.Liquid);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Liquid);
    }

    public class GasExporterConfig : FluidExporterConfig
    {
        public const string ID = "StorageNetworkGasExporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_exporter_gas_kanim", Form.Gas);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Gas);
    }

    public static class Items
    {
        public static readonly List<Tag> Filters = CreateFilters();

        private static List<Tag> CreateFilters()
        {
            var list = new List<Tag>(STORAGEFILTERS.STORAGE_LOCKERS_STANDARD);
            foreach (Tag tag in STORAGEFILTERS.FOOD) if (!list.Contains(tag)) list.Add(tag);
            return list;
        }
    }

    public abstract class PortConfig : IBuildingConfig
    {
        protected static BuildingDef CreateDef(string id, string anim)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, 1, anim, 10, 10f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            // Not the building layer, so it can sit on top of the machine it serves.
            def.ObjectLayer = ObjectLayer.SolidConduitConnection;
            def.SceneLayer = Grid.SceneLayer.BuildingFront;
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, id);
            return def;
        }

        protected abstract void AddPort(GameObject go);
        protected virtual bool OnFloor => false;

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            if (!OnFloor) BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Prioritizable.AddRef(go);
            // The game's item filter needs a storage to read its categories from. The importer also uses it as a buffer.
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 0f;
            storage.showInUI = true;
            storage.showDescriptor = false;
            storage.allowItemRemoval = false;
            storage.onlyTransferFromLowerPriority = true;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.storageFilters = Items.Filters;
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = new Tag("StorageNetworkPort");
            AddPort(go);
        }

        public override void DoPostConfigureComplete(GameObject go) { }
    }

    public class TerminalConfig : PortConfig
    {
        public const string ID = "StorageNetworkTerminal";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_terminal_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.PermittedRotations = PermittedRotations.FlipH;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            var storage = go.GetComponent<Storage>();
            storage.capacityKg = 20000f;
            storage.allowItemRemoval = true;
            storage.showCapacityStatusItem = true;
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
        }

        protected override bool OnFloor => true;
        protected override void AddPort(GameObject go) => go.AddOrGet<StorageTerminal>();
    }

    public class AutocrafterConfig : PortConfig
    {
        public const string ID = "StorageNetworkAutocrafter";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_autocrafter_kanim", 30, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
        }

        protected override bool OnFloor => true;
        protected override void AddPort(GameObject go) => go.AddOrGet<Autocrafter>();
    }

    public class ImporterConfig : PortConfig
    {
        public const string ID = "StorageNetworkImporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_importer_kanim");
        protected override void AddPort(GameObject go) => go.AddOrGet<StorageImporter>();
    }

    public class ExporterConfig : PortConfig
    {
        public const string ID = "StorageNetworkExporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_exporter_kanim");
        protected override void AddPort(GameObject go) => go.AddOrGet<StorageExporter>();
    }

    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    public static class AddBuildingsPatch
    {
        public static void Prefix()
        {
            ModStrings.AddBuilding(ControllerConfig.ID, "Storage Controller",
                "It knows where everything is. It will not shut up about it.",
                "Runs a Storage Network. Uses 120 W, plus 10 W per importer, exporter or terminal, and 20 W per drive (Large Disk Drive 40 W, Huge Disk Drive 80 W).");
            ModStrings.AddBuilding(CableConfig.ID, "Storage Cable",
                "Solid rock, squeezed through a wire. Do not ask how.",
                "Joins the buildings of a Storage Network. Shares a cell with buildings, pipes and wires; "
                + "a building is connected when a cable runs through one of its cells.");
            ModStrings.AddBuilding(DiskDriveConfig.ID, "Disk Drive",
                "A hundred tonnes of dirt, neatly filed.",
                "Stores 100 t of solid items for a Storage Network. Duplicants can take items out of it, and deliver the items chosen in its filter. Higher priority is filled first and emptied last.");
            ModStrings.AddBuilding(LargeDiskDriveConfig.ID, "Large Disk Drive",
                "Someone has been saving everything.",
                "Stores 400 t of solid items for a Storage Network. Works like a Disk Drive, and uses 40 W.");
            ModStrings.AddBuilding(HugeDiskDriveConfig.ID, "Huge Disk Drive",
                "The whole asteroid, with room for a second one.",
                "Stores 1600 t of solid items for a Storage Network. Works like a Disk Drive, and uses 80 W.");
            ModStrings.AddBuilding(LiquidDriveConfig.ID, "Liquid Drive",
                "Please do not shake.",
                "Stores 25 t of liquids for a Storage Network, any mix of them. Keeps their temperature.");
            ModStrings.AddBuilding(GasDriveConfig.ID, "Gas Drive",
                "Looks empty. Is not.",
                "Stores 5 t of gases for a Storage Network, any mix of them. Keeps their temperature. The gases escape if it is deconstructed.");
            ModStrings.AddBuilding(LiquidImporterConfig.ID, "Liquid Importer",
                "Down the drain, up in the inventory.",
                "Empties a liquid pipe into the Liquid Drives of a Storage Network.");
            ModStrings.AddBuilding(LiquidExporterConfig.ID, "Liquid Exporter",
                "On tap.",
                "Fills a liquid pipe with the chosen liquids from the Liquid Drives of a Storage Network. Several liquids share the pipe.");
            ModStrings.AddBuilding(GasImporterConfig.ID, "Gas Importer",
                "Takes a deep breath.",
                "Empties a gas pipe into the Gas Drives of a Storage Network.");
            ModStrings.AddBuilding(GasExporterConfig.ID, "Gas Exporter",
                "And exhale.",
                "Fills a gas pipe with the chosen gases from the Gas Drives of a Storage Network. Several gases share the pipe.");
            Strings.Add(ModStrings.KeepTitleKey, "Keep Ready of Each Item");
            Strings.Add(ModStrings.KeepTooltipKey, "The terminal keeps this much of every chosen item ready for Duplicants.");
            ModStrings.AddBuilding(TerminalConfig.ID, "Storage Terminal",
                "Ask, and it shall be dispensed.",
                "Pick-up point for a Storage Network. Its list shows and searches everything in the network. Keeps the chosen items "
                + "ready for Duplicants and Auto-Sweepers, and sends back what is no longer chosen.");
            Strings.Add(ModStrings.LinkTitleKey, "Channel");
            Strings.Add(ModStrings.LinkTooltipKey, "All powered Network Links on the same channel make one network, also between planetoids.");
            ModStrings.AddBuilding(LinkConfig.ID, "Network Link",
                "Distance is just a cable nobody has built yet.",
                "Joins its Storage Network with those of all other Network Links on the same channel, also on other planetoids and in rockets. "
                + "Both ends need power (480 W each). Without it they are separate networks again.");
            Strings.Add(ModStrings.CraftTitleKey, "Keep in Stock of Each Item");
            Strings.Add(ModStrings.CraftTooltipKey, "When the network has less than this of a chosen item, more is ordered on the machines.");
            ModStrings.AddBuilding(AutocrafterConfig.ID, "Autocrafter",
                "It read the cookbook. All of them.",
                "Keeps the chosen items in stock in a Storage Network by filling the queues of the machines, also for ingredients that have to be made first. "
                + "A machine takes part when it has a Storage Importer for its products. A Storage Exporter without a filter brings the ingredients.");
            ModStrings.AddBuilding(ImporterConfig.ID, "Storage Importer",
                "What is yours is now the network's.",
                "Built on top of a building, or in the floor or wall next to it, with a Storage Cable through it. Moves the chosen products and stored items, and items on the floor "
                + "in front of the building, into the Disk Drives. On its own it is a drop-off where duplicants deliver the chosen items. Up to 50 kg/s.");
            ModStrings.AddBuilding(ExporterConfig.ID, "Storage Exporter",
                "Room service for machinery.",
                "Built on top of a building, or in the floor or wall next to it, with a Storage Cable through it. Keeps the building supplied with the chosen items: fuel, "
                + "ingredients for queued recipes, or the contents of a storage. Up to 50 kg/s.");
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    public static class AddTechPatch
    {
        public static void Postfix()
        {
            Techs techs = Db.Get().Techs;
            techs.Get("SolidManagement").unlockedItemIDs.AddRange(new[]
            {
                ControllerConfig.ID, CableConfig.ID, DiskDriveConfig.ID, TerminalConfig.ID, ImporterConfig.ID, ExporterConfig.ID, AutocrafterConfig.ID,
                LiquidDriveConfig.ID, LiquidImporterConfig.ID, LiquidExporterConfig.ID,
                GasDriveConfig.ID, GasImporterConfig.ID, GasExporterConfig.ID
            });
            techs.Get("SolidSpace").unlockedItemIDs.AddRange(new[] { LargeDiskDriveConfig.ID, HugeDiskDriveConfig.ID, LinkConfig.ID });
        }
    }

    /// <summary>Our buildings work without a filter, or say in their own status what is missing, so they get no "no filter" warning.</summary>
    [HarmonyPatch(typeof(TreeFilterable), "RefreshStatusItems")]
    public static class NoFilterWarningPatch
    {
        public static bool Prefix(TreeFilterable __instance) => __instance.GetComponent<NetworkDevice>() == null;
    }

    /// <summary>The filter list of ports and terminals shows what the network has, not what lies in the port itself.</summary>
    [HarmonyPatch(typeof(TreeFilterableSideScreen), nameof(TreeFilterableSideScreen.GetAmountInStorage))]
    public static class StockInListPatch
    {
        public static void Postfix(Tag tag, Storage ___storage, ref float __result)
        {
            var port = ___storage == null ? null : ___storage.GetComponent<StoragePort>();
            Group group = port == null ? null : port.Group;
            if (group != null) __result = Machine.InStock(group, tag);
        }
    }

    /// <summary>The game folds a category when its row is shown again, also during a search, which hides the items found.</summary>
    [HarmonyPatch(typeof(TreeFilterableSideScreenRow), "OnCmpEnable")]
    public static class KeepSearchOpenPatch
    {
        public static void Postfix(TreeFilterableSideScreenRow __instance)
        {
            if (__instance.Parent != null && __instance.Parent.CurrentSearchValue != "") __instance.SetArrowToggleState(true);
        }
    }

    /// <summary>The conveyor overlay only lights up the game's own rails, which leaves the cable nearly black.</summary>
    [HarmonyPatch(typeof(OverlayModes.SolidConveyor), nameof(OverlayModes.SolidConveyor.Update))]
    public static class OverlayColourPatch
    {
        // Alpha 0 is how the game makes rails, pipes and wires glow in their overlays. It resets the colour itself afterwards.
        private static readonly Color32 Glow = new Color32(CableConfig.Tint.r, CableConfig.Tint.g, CableConfig.Tint.b, 0);

        public static void Postfix(HybridListHashSet<SaveLoadRoot> ___layerTargets)
        {
            foreach (SaveLoadRoot item in ___layerTargets.AsList())
                if (item != null && item.TryGetComponent(out Cable _)) item.GetComponent<KBatchedAnimController>().TintColour = Glow;
        }
    }

    /// <summary>
    /// Duplicants and sweepers leave a drive alone when the network does the job. Otherwise the exporter gets there first, the
    /// errand is called off, and the item in the duplicant's hands goes back through an importer, again and again.
    /// </summary>
    [HarmonyPatch(typeof(FetchManager), nameof(FetchManager.IsFetchablePickup))]
    public static class NoCirclesPatch
    {
        public static void Postfix(Pickupable pickup, FetchChore chore, ref bool __result)
        {
            if (!__result || pickup.storage == null || !pickup.storage.TryGetComponent(out Drive drive)) return;
            // Not the method's own destination: that is sometimes the hands of the duplicant.
            Storage target = chore.destination;
            Group group = drive.Group;
            if (group == null || target == null) return;
            if (target.TryGetComponent(out NetworkDevice device) ? device.Group == group
                : StorageExporter.Supplies(group, target, pickup.KPrefabID.PrefabTag)) __result = false;
        }
    }

    /// <summary>Lets the "Conveyor Rails" filter of deconstruct, cancel and priority include the cable.</summary>
    [HarmonyPatch(typeof(FilteredDragTool), nameof(FilteredDragTool.GetFilterLayerFromObjectLayer))]
    public static class ToolFilterPatch
    {
        public static void Postfix(ObjectLayer gamer_layer, ref string __result)
        {
            if (gamer_layer == CableConfig.Layer) __result = "SolidConduits"; // same text as the game returns for rails
        }
    }
}
