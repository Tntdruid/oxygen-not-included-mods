using System.Collections.Generic;
using System.Linq;
using Database;
using HarmonyLib;
using KMod;
using TMPro;
using TUNING;
using UnityEngine;
using UnityEngine.UI;

namespace StorageNetwork
{
    public class Mod : UserMod2 { }

    public static class ModStrings
    {
        public const string NoCable = "No Storage Cable in this building or one it touches";
        public const string Beside = "Connected through a building it touches";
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
        public const string TakesChosen = "Takes only what is chosen";
        public const string TakesAnyLiquid = "Takes any liquid (none chosen)";
        public const string TakesAnyGas = "Takes any gas (none chosen)";
        public const string NoneOfChosen = "None of the chosen in the building";
        public const string NoOutput = "Must stand on the pipe output of a building";
        public const string NoInput = "Must stand on the pipe input of a building";
        public const string BringsAsked = "Brings {0} (none chosen)";
        public const string Unfit = "The building cannot use: {0}";
        public const string Cleans = "Cleaning {0} of Polluted Oxygen";
        public const string AirIsClean = "No Polluted Oxygen nearby";
        public const string NoSand = "No sand or other filter material in the drives";
        public const string SandReserved = "Stopped: not more than {0} of any filter material in the drives";
        public const string ClayWaits = "Stopped: no room in the drives for the clay";
        public const string SandTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKSAND.TOOLTIP";
        public const string MakesOxygen = "Making {0} of Oxygen";
        public const string MakesOxygenHere = "Making {0} of Oxygen for the Gas Drives";
        public const string OxygenWaits = "Stopped: no room in the Gas Drives for the Oxygen";
        public const string SwitchedOff = "Stopped: switched off";
        public const string OxygenToNetwork = "Oxygen to Network";
        public const string OxygenToNetworkTooltip = "Put the Oxygen in the Gas Drives, for example for suit docks, instead of letting it out into the room.";
        public const string OxygenToRoom = "Oxygen to Room";
        public const string OxygenToRoomTooltip = "Let the Oxygen out into the room for Duplicants to breathe.";
        public const string DirtyWaits = "Stopped: no room in the drives for the Polluted Water";
        public const string Drowned = "Stopped: its upper half is under liquid";
        public const string AirEnough = "Resting: enough gas here ({0} in the tile)";
        public const string Fetching = "Waiting for algae and water from the drives";
        public const string TerrariumReserved = "Stopped: not more than {0} in the drives of: {1}";
        public const string TerrariumTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKTERRARIUM.TOOLTIP";
        public const string Skims = "Washing out {0} of Carbon Dioxide";
        public const string NoCarbon = "No Carbon Dioxide nearby";
        public const string SkimmerTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKSKIMMER.TOOLTIP";
        public const string AcceptDeliveries = "Accept Deliveries";
        public const string AcceptDeliveriesTooltip = "Duplicants bring everything that lies loose, also bottles, and the network puts it in the right drives.\n\nThey leave eggs, suits and clothes, and what is in other storages.";
        public const string StopDeliveries = "Stop Deliveries";
        public const string StopDeliveriesTooltip = "Duplicants no longer bring loose items here. They can still pick up what is kept ready.";
        public const string TakesDeliveries = "Duplicants bring loose items here";
        public const string NoRoomForDeliveries = "No room in the drives for deliveries";
        public const string NothingCounted = "Choose what to count";
        public const string Counted = "In the network: {0}";
        public const string GreenUntil = "Green Signal until {0}";
        public const string RedUntil = "Red Signal until {0}";
        public const string AtLeast = "there is {0} or more";
        public const string AtMost = "there is {0} or less";
        public const string SensorTitle = "Limits (kg)";
        public const string SensorHigh = "High:";
        public const string SensorLow = "Low:";
        public const string SensorHighRed = "Sends a <b>Red Signal</b> when the network has <b>{0} kg</b> or more of the chosen items together, until it is down to <b>{1} kg</b>";
        public const string SensorHighGreen = "Sends a <b>Green Signal</b> when the network has <b>{0} kg</b> or more of the chosen items together, until it is down to <b>{1} kg</b>";
        public const string SensorLowGreen = "Sends a <b>Green Signal</b> when the network has <b>{0} kg</b> or less of the chosen items together, until it is up to <b>{1} kg</b>";
        public const string SensorLowRed = "Sends a <b>Red Signal</b> when the network has <b>{0} kg</b> or less of the chosen items together, until it is up to <b>{1} kg</b>";
        public const string GreenWhenHigh = "Green When High";
        public const string GreenWhenHighTooltip = "Turn the signal around: green when there is much, for example to run a generator on what is left over.";
        public const string GreenWhenLow = "Green When Low";
        public const string GreenWhenLowTooltip = "Turn the signal around: green when there is little, for example to run a pump or a machine that makes more.";
        public const string SensorPort = "Stock of the chosen items";
        public const string SensorPortGreen = "Sends a <b>Green Signal</b> while more is needed, or while there is plenty when it is turned around";
        public const string SensorPortRed = "Otherwise, sends a <b>Red Signal</b>. Also when the network is offline or nothing is chosen";
        public const string NoPlant = "Nothing planted";
        public const string Feeds = "Brings {0}";
        public const string NotInDrives = "Not in the drives: {0}";
        public const string Cooling = "Cooling the plant";
        public const string Heating = "Heating the plant";
        public const string ClimateFine = "The plant has the right temperature";
        public const string TooHotBehind = "Cannot cool: too hot on the other side of the tile";
        public const string ClimateIsOff = "Climate control is off";
        public const string ClimateOff = "Stop Climate Control";
        public const string ClimateOffTooltip = "Leave the temperature of the plant alone. Saves up to 80 W on the Storage Controller.";
        public const string ClimateOn = "Climate Control";
        public const string ClimateOnTooltip = "Heat or cool the plant when it gets too cold or too hot to grow. The heat goes to the other side of the tile.";
        public const string Sweeps = "Sucks up the chosen liquids in reach";
        public const string SweepsDownTo = "Sucks up the chosen liquids in reach, but leaves {0} in each tile";
        public const string MovesHeat = "Moves {0} kDTU/s to the radiators";
        public const string NoRadiator = "No Network Radiator on the network to send the heat to";
        public const string RadiatorsHot = "The radiators cannot take more heat where they are";
        public const string ColdEnough = "Nothing in reach is above {0}";
        public const string GivesHeat = "Gives off {0} kDTU/s";
        public const string NoAirForHeat = "No gas or liquid in reach to give the heat to";
        public const string TooHotHere = "Everything in reach is as hot as it may get";
        public const string NoHeat = "Waits for heat from a Network Cooler";
        public const string CoolTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKCOOLER.TITLE";
        public const string CoolTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKCOOLER.TOOLTIP";
        public const string Gather = "Gather Chosen";
        public const string GatherTooltip = "The network moves the items chosen in the filter here from all other drives, without duplicants";
        public const string StopGathering = "Stop Gathering";
        public const string StopGatheringTooltip = "Leave items in the drives they are in";
        public const string OnlyChosenItems = "Only Chosen";
        public const string OnlyChosenItemsTooltip = "Let the network put only the items ticked in the filter here, and move everything else to the other drives when they have room.";
        public const string TakeAnything = "Take Anything";
        public const string TakeAnythingTooltip = "Let the network put any item here. The filter is then only for what duplicants deliver.";
        public const string OnlyChosenKept = "Only for the chosen items";
        public const string OnlyChosenStuck = "Only for the chosen items, but the other drives have no room for the rest";
        public const string ChoosesNothing = "Takes anything: tick items in the filter";
        public const string Gathers = "Gathers the chosen items from the other drives";
        public const string GathersNothing = "Gathers nothing: tick items in the filter";
        public const string ShowMonitor = "Show Window";
        public const string ShowMonitorTooltip = "Shows what the network has, how fast it comes and goes, and when it runs out";
        public const string MonitorTitle = "Network Monitor: {0} items, per cycle over the last 3";
        public const string MonitorOffline = "Network Monitor: the network is offline";
        public const string ColumnWarn = "Warn";
        public const string ColumnItem = "Item";
        public const string ColumnStock = "In stock";
        public const string ColumnChange = "Per cycle";
        public const string ColumnLeft = "Empty in";
        public const string Cycles = "{0} cycles";
        public const string UsedUp = "empty";
        public const string EmptyIn = "empty in {0}";
        public const string Seconds = "{0} s";
        public const string BatteryPower = "Battery power";
        public const string BatterySize = "Size {0} of {1}: holds {2}";
        public const string BatteryAlone = "Works without a Storage Cable. With one, a Network Monitor can watch it and the drives supply upgrades";
        public const string Upgrading = "Upgrade: {0} of {1} {2}";
        public const string PartsFromNetwork = "The drives supply it";
        public const string PartsFromDuplicants = "Not enough in the drives: duplicants bring it";
        public const string PartsWithoutNetwork = "Not on a network: duplicants bring it";
        public const string UpgradeBattery = "Upgrade";
        public const string UpgradeBatteryTooltip = "Makes the battery larger, so that it holds {0}. Costs {1}, from the drives of its Storage Network or else brought by duplicants. It keeps its charge and runs meanwhile.";
        public const string UpgradeDriveTooltip = "Turns it into a {0} where it stands, with room for {1}. Costs {2}, from the drives of its Storage Network or else brought by duplicants. Contents and settings stay, and it gives back what it was made of.";
        public const string UpgradeNotResearched = "Research {0} first";
        public const string StopUpgrade = "Cancel Upgrade";
        public const string StopUpgradeTooltip = "Keep the size it has. What was already brought falls out.";
        public const string RunningLow = "Running low: {0}";
        public const string RunningLowTooltip = "A Network Monitor warns about the Storage Network:";
        public const string NothingWatched = "No warnings: tick items in the list or click them in the window";
        public const string NothingLow = "The chosen items last more than {0} cycles";
        public const string WarnTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKMONITOR.TITLE";
        public const string WarnTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKMONITOR.TOOLTIP";
        public const string InRepair = "Sent for repair: {0}";
        public const string RepairLacks = "A worn suit cannot be repaired without {0}";
        public const string WorkshopStands = "A worn suit waits for the Network Workshop, which is not running";
        public const string NoRepair = "Repairs need a Storage Cable to a Network Workshop";
        public const string SuitReady = "A charged suit is ready";
        public const string SuitCharges = "Charges the suit";
        public const string JetFuel = "Jet pack fuel";
        public const string NoSuitInNetwork = "Empty. Takes the next suit that comes into the network";
        public const string DockSwaps = "Always has room for a suit that comes home";
        public const string DockKeeps = "The Disk Drives have no room for a suit. Spare suits kept here: {0} of {1}";
        public const string DockNoRoom = "Takes no more suits: the Disk Drives are full, and so is the dock with {0} spare ones";
        public const string SuitsKept = "Suits kept: {0} of {1}";
        public const string DocksNear = "Suit docks in reach: {0}";
        public const string NoDocks = "No suit docks in reach";
        public const string DocksTaken = "Waits for a free dock. Those of suits in use are left for them";
        public const string ChargerHolds = "Charge: {0} of {1}";
        public const string ChargerNoPower = "No power from the wire";
        public const string Charges = "Flydos in reach: {0}, charging with {1}";
        public const string FlydosNear = "Flydos in reach: {0}";
        public const string NoFlydos = "No Flydos in reach";
        public const string ReviveWaits = "Without a power bank: {0}. Getting charge for it";
        public const string NoEmptyBank = "Without a power bank: {0}. No empty one in reach";
        public const string PressRecipe = "Presses {0} into {1}.";
        public const string PressTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKPRESS.TITLE";
        public const string KeepLiquidTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKKEEP.TOOLTIP";
        public const string PressTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKPRESS.TOOLTIP";
        public const string Backup = "Backup: {0}";
        public const string NoBackup = "None";
        public const string BackupTooltip = "Choose which of the chosen fuels is the backup. It is only burned while the drives have none of the others. Each click takes the next one.";
        public const string OnBackup = "Runs on the backup fuel";
        public const string NoFuelChosen = "No fuel chosen: pick one in the list";
        public const string MakesPower = "Makes {0} from {1}";
        public const string VentsWaste = "No room in the drives: waste goes into the room";
        public const string BatteriesFull = "Waits: batteries at {0}, starts below {1}";
        public const string NoWire = "Not connected to a power wire";
        public const string StartTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKGENERATOR.TITLE";
        public const string StartTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKGENERATOR.TOOLTIP";
        public const string SweepsItems = "Picks up the chosen items that lie loose in reach";
        public const string NothingLoose = "None of the chosen items in reach";
        public const string PurifiesAir = "Takes the chosen gases out of the air in reach";
        public const string NoBadAir = "None of the chosen gases in reach";
        public const string NoPuddles = "None of the chosen liquids in reach";
        public const string LeaveTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKSWEEPER.TITLE";
        public const string LeaveTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKSWEEPER.TOOLTIP";
        public const string PipeEmpty = "Nothing in the pipe";
        public const string PipeFull = "Ready";
        public static string NoDriveFor(Form form) =>
            form == Form.Liquid ? "No Liquid Drive connected" : form == Form.Gas ? "No Gas Drive connected" : "No Disk Drive connected";
        public const string Full = "No room in the drives";
        public const string Refused = "No drive accepts this";
        public const string EmptyDrive = "Empty Drive";
        public const string EmptyDriveTooltip = "Move everything in this drive to the other drives of the network, for example before it is deconstructed.";
        public const string StopEmptying = "Stop Emptying";
        public const string StopEmptyingTooltip = "Let the network fill this drive again.";
        public const string Emptying = "Emptying into the other drives";
        public const string Emptied = "Empty: can be deconstructed";
        public const string EmptyExternal = "Empty Storage";
        public const string EmptyExternalTooltip = "Move everything in this building to the drives of the network, for example before it is deconstructed.";
        public const string ExternalNeeds = "Put it on a storage building or reservoir, or in its floor";
        public const string ExternalTaken = "This building already has an External Storage";
        public const string ExternalFilter = "Gets what is chosen in the building's own list";
        public const string ExternalAny = "Gets anything (has held nothing yet)";
        public const string ExternalHeld = "Gets only what it has held: {0}";
        public const string TakesOnly = "The network only takes out";
        public const string TakeOnly = "Only Take Out";
        public const string TakeOnlyTooltip = "The network uses what is in this building, but puts nothing in.";
        public const string AlsoPutIn = "Also Put In";
        public const string AlsoPutInTooltip = "Let the network put items in this building too.";
        public const string OnlyChosen = "Stores only what is chosen";
        public const string AnyLiquid = "Stores any liquid (none chosen)";
        public const string AnyGas = "Stores any gas (none chosen)";
        public const string NoSurplus = "Nothing above the limit";
        public const string SurplusToPipe = "Lets out what is above {0}";
        public const string DeleteSurplus = "Delete Surplus";
        public const string DeleteSurplusTooltip = "When this drive and all others that accept the same are full, delete what comes in. It is gone for good. Choose what the drive accepts first: without a choice it deletes any kind.";
        public const string KeepSurplus = "Keep Surplus";
        public const string KeepSurplusTooltip = "Stop deleting. Pipes into the network back up when the drives are full.";
        public const string DeletesSurplus = "Deletes what there is no room for";
        public const string Deleting = "Drives are full: deleting surplus";
        public const string NothingFound = "Nothing here is called \"{0}\"";
        public const string DidYouMean = "Did you mean {0}?";
        public const string ReserveTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKRESERVE.TITLE";
        public const string ReserveTooltipKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKRESERVE.TOOLTIP";
        public const string Missing = "Chosen items are not in stock";
        public const string Working = "Moving items";
        public const string NoFilter = "Choose the items to move";
        public const string ForBionics = "Has Oxygen ready for Bionic Duplicants";
        public const string ForBuilders = "For building sites: {0}";
        public const string NoneKept = "Tick the items to keep ready here";
        public const string NoneCrafted = "Tick the items to keep in stock";
        public const string CraftTarget = "Keeps {0} in stock of each item";
        public const string CraftTargetEach = "Keeps {0} in stock of each item per Duplicant, for {1}";
        public const string CraftEaters = "Food for {0}, as Bionic Duplicants do not eat";
        public const string PerDuplicant = "Per Duplicant";
        public const string PerDuplicantTooltip = "Multiply the amount by the number of Duplicants on the planetoids of the network, so it follows when some arrive or leave.\n\nOf food, Bionic Duplicants are not counted. Use an Autocrafter of its own for food.";
        public const string FixedAmount = "Fixed Amount";
        public const string FixedAmountTooltip = "Keep the same amount in stock, however many Duplicants there are.";
        public const string CraftEachTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKAUTOCRAFTER.EACHTITLE";
        public const string CraftMachines = "Machines on the network: {0}";
        public const string CraftHelp = "Build a network machine, or put a Storage Importer on another";
        public const string ProductsWait = "Stopped: no room in the drives for the products";
        public const string RefineRecipe = "Refines Crude Oil into Petroleum and some Natural Gas.";
        public const string FossilRecipe = "Digs up Fossil with a diamond drill.";
        public const string FossilLocked = "Locked: excavate the Ancient Specimen and the three fossil sites on the map first ({0} of {1} done)";
        public const string KeepSolidTitleKey = "STRINGS.UI.UISIDESCREENS.STORAGENETWORKKEEPSOLID.TITLE";
        public const string SplitRecipe = "Splits Water into Oxygen and Hydrogen.";
        public const string FreezerOff = "Does not cool: the network is offline";
        public const string FreezerCools = "Freezes the food";
        public const string FreezerCold = "The food is frozen and does not rot";
        public const string FeedsCritters = "Feeds critters with the chosen food";
        public const string FeederFull = "Food is ready";
        public const string TakesEggs = "Collects the eggs in this room";
        public const string CollectEggs = "Collect Eggs";
        public const string CollectEggsTooltip = "Put the eggs that lie in this room into the Disk Drives. They do not hatch there, and after some 10 cycles an egg becomes Raw Egg and Egg Shell. Eggs in incubators are left alone.";
        public const string LeaveEggs = "Leave Eggs";
        public const string LeaveEggsTooltip = "Leave the eggs in this room to hatch.";
        public const string UpgradeDockTooltip = "Turns it into a {0} where it stands, without pipes and wires. Costs {1}, from the drives when it has a Storage Cable or touches a connected building, or else brought by duplicants. The suit in it stays, and it gives back what it was made of.";
        public const string StopUpgradeDockTooltip = "Keep the dock it is. What was already brought falls out.";
        public const string PurifyRecipe = "Filters Polluted Water into Water. Leaves some Polluted Dirt.";
        public const string OilRecipe = "Pumps Water into the reservoir, which gives Crude Oil and some Natural Gas.";
        public const string CraftDone = "Everything is in stock";
        public const string CraftMaking = "making";
        public const string CraftNoMachine = "no machine";
        public const string CraftLacks = "lacks {0}";
        public const string MarkedMaterial = "Chosen Materials";
        public const string MarkedMaterialTooltip = "Let the Autocrafter use only the material that is marked in the window of each recipe. A recipe you have never opened may use any.";
        public const string AnyMaterial = "Any Material";
        public const string AnyMaterialTooltip = "Let the Autocrafter use the material there is most of.";
        public const string UsesMarked = "Autocrafter uses only the marked materials";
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
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER1, new[] { MATERIALS.METAL + "&" + MATERIALS.REFINED_METAL }, 1600f, BuildLocationRule.Anywhere,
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
            // As fast as the game's own pipes and wires. Without this it is 30 seconds, as for a machine.
            go.GetComponent<Deconstructable>().customWorkTime = go.GetComponent<Building>().Def.ConstructionTime * 0.5f;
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
        /// <summary>What it can be upgraded to, or null.</summary>
        protected virtual string Next => LargeDiskDriveConfig.ID;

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
            AddDrive(go);
            DriveUpgrade.AddTo(go, Next);
        }

        protected virtual void AddDrive(GameObject go) => go.AddOrGet<DiskDrive>().watts = Watts;

        public override void DoPostConfigureComplete(GameObject go) => FilterPlan.AddTo(go);
    }

    public class LargeDiskDriveConfig : DiskDriveConfig
    {
        public new const string ID = "StorageNetworkLargeDiskDrive";
        protected override float Capacity => 400000f;
        protected override float Watts => 40f;
        protected override string Next => HugeDiskDriveConfig.ID;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_drive_large_kanim",
            BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, new[] { "Steel" });
    }

    public class HugeDiskDriveConfig : DiskDriveConfig
    {
        public new const string ID = "StorageNetworkHugeDiskDrive";
        protected override float Capacity => 1600000f;
        protected override float Watts => 80f;
        protected override string Next => null;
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

        protected static void AddFilter(GameObject go)
        {
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
        }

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
            FilterPlan.AddTo(go);
        }
    }

    public abstract class FluidDriveConfig : FluidConfig
    {
        protected abstract Form Form { get; }
        protected abstract string Id { get; }
        /// <summary>1 is the ordinary one; 2 and 3 hold four times as much as the one before.</summary>
        protected virtual int Size => 1;
        /// <summary>What it can be upgraded to, or null.</summary>
        protected abstract string Next { get; }

        public override BuildingDef CreateBuildingDef()
        {
            string anim = "storagenetwork_drive_" + (Size == 3 ? "huge_" : Size == 2 ? "large_" : "") + (Form == Form.Liquid ? "liquid" : "gas") + "_kanim";
            BuildingDef def = CreateDef(Id, anim, 2, Size == 3 ? new[] { 800f, 200f } : BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, BuildLocationRule.OnFloor, Form);
            if (Size > 1) def.MaterialCategory = Size == 3 ? new[] { "Steel", "Plastic" } : new[] { "Steel" };
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            Form form = Form;
            float capacity = (form == Form.Liquid ? 25000f : 5000f) * (Size == 3 ? 16 : Size == 2 ? 4 : 1);
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            Storage storage = AddStorage(go, form, capacity);
            storage.showCapacityStatusItem = true;
            storage.showCapacityAsMainStatus = true;
            go.AddOrGet<UserNameable>();
            AddFilter(go);
            // The same for all sizes.
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = new Tag(form == Form.Liquid ? LiquidDriveConfig.ID : GasDriveConfig.ID);
            var drive = go.AddOrGet<FluidDrive>();
            drive.form = form;
            drive.watts = Size == 3 ? 80f : Size == 2 ? 40f : 20f;
            DriveUpgrade.AddTo(go, Next);
        }
    }

    public class LiquidDriveConfig : FluidDriveConfig
    {
        public const string ID = "StorageNetworkLiquidDrive";
        protected override Form Form => Form.Liquid;
        protected override string Id => ID;
        protected override string Next => LargeLiquidDriveConfig.ID;
    }

    public class LargeLiquidDriveConfig : LiquidDriveConfig
    {
        public new const string ID = "StorageNetworkLargeLiquidDrive";
        protected override string Id => ID;
        protected override string Next => HugeLiquidDriveConfig.ID;
        protected override int Size => 2;
    }

    public class HugeLiquidDriveConfig : LiquidDriveConfig
    {
        public new const string ID = "StorageNetworkHugeLiquidDrive";
        protected override string Id => ID;
        protected override string Next => null;
        protected override int Size => 3;
    }

    public class GasDriveConfig : FluidDriveConfig
    {
        public const string ID = "StorageNetworkGasDrive";
        protected override Form Form => Form.Gas;
        protected override string Id => ID;
        protected override string Next => LargeGasDriveConfig.ID;
    }

    public class LargeGasDriveConfig : GasDriveConfig
    {
        public new const string ID = "StorageNetworkLargeGasDrive";
        protected override string Id => ID;
        protected override string Next => HugeGasDriveConfig.ID;
        protected override int Size => 2;
    }

    public class HugeGasDriveConfig : GasDriveConfig
    {
        public new const string ID = "StorageNetworkHugeGasDrive";
        protected override string Id => ID;
        protected override string Next => null;
        protected override int Size => 3;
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

    public abstract class DirectImporterConfig : FluidConfig
    {
        protected static BuildingDef CreateDef(string id, string anim, Form form)
        {
            BuildingDef def = CreateDef(id, anim, 1, BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, BuildLocationRule.Anywhere, form);
            // In the place of a pipe, so it can share a cell with the building and its port.
            def.ObjectLayer = form == Form.Liquid ? ObjectLayer.LiquidConduit : ObjectLayer.GasConduit;
            def.TileLayer = form == Form.Liquid ? ObjectLayer.LiquidConduitTile : ObjectLayer.GasConduitTile;
            // Built over a pipe it takes its place, also over a loose piece that is hidden behind the icon of the port.
            def.ReplacementLayer = form == Form.Liquid ? ObjectLayer.ReplacementLiquidConduit : ObjectLayer.ReplacementGasConduit;
            def.ReplacementTags = new List<Tag> { GameTags.Pipes };
            def.SceneLayer = Grid.SceneLayer.BuildingFront;
            // As an insulated pipe.
            def.ThermalConductivity = 1f / 32f;
            def.Entombable = false;
            def.BaseTimeUntilRepair = -1f;
            return def;
        }

        protected void Configure(GameObject go, Tag prefab_tag, Form form)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            AddStorage(go, form, Capacity(form));
            AddFilter(go);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<ImporterConduit>().type = Pipe(form);
            Add(go, form);
        }

        /// <summary>It empties a tank five times as fast as a pipe: 50 kg/s of liquid, which is all the network takes, or 5 kg/s of gas.</summary>
        protected virtual float Capacity(Form form) => 5f * Buffer(form);

        protected virtual void Add(GameObject go, Form form) => go.AddOrGet<DirectImporter>().form = form;

        public override void DoPostConfigureComplete(GameObject go)
        {
            base.DoPostConfigureComplete(go);
            GeneratedBuildings.RemoveLoopingSounds(go);
            go.GetComponent<Building>().Def.BuildingUnderConstruction.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddComponent<EmptyConduitWorkable>();
            var joints = go.AddComponent<KAnimGraphTileVisualizer>();
            joints.connectionSource = go.GetComponent<ImporterConduit>().type == ConduitType.Gas
                ? KAnimGraphTileVisualizer.ConnectionSource.Gas : KAnimGraphTileVisualizer.ConnectionSource.Liquid;
            joints.isPhysicalBuilding = true;
        }
    }

    public class DirectLiquidImporterConfig : DirectImporterConfig
    {
        public const string ID = "StorageNetworkDirectLiquidImporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_importer_direct_liquid_kanim", Form.Liquid);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Liquid);
    }

    public class DirectGasImporterConfig : DirectImporterConfig
    {
        public const string ID = "StorageNetworkDirectGasImporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_importer_direct_gas_kanim", Form.Gas);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Gas);
    }

    public abstract class DirectExporterConfig : DirectImporterConfig
    {
        // The pipe cell it fills holds no more than an ordinary pipe.
        protected override float Capacity(Form form) => Buffer(form);
        protected override void Add(GameObject go, Form form) => go.AddOrGet<DirectExporter>().form = form;
    }

    public class DirectLiquidExporterConfig : DirectExporterConfig
    {
        public const string ID = "StorageNetworkDirectLiquidExporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_exporter_direct_liquid_kanim", Form.Liquid);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Liquid);
    }

    public class DirectGasExporterConfig : DirectExporterConfig
    {
        public const string ID = "StorageNetworkDirectGasExporter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_exporter_direct_gas_kanim", Form.Gas);
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) => Configure(go, prefab_tag, Form.Gas);
    }

    /// <summary>
    /// The text at the mouse only asks whether the cell is free. Over a pipe a direct importer or exporter takes its place,
    /// so there it must not say that the space is occupied.
    /// </summary>
    [HarmonyPatch(typeof(BuildToolHoverTextCard), nameof(BuildToolHoverTextCard.UpdateHoverElements))]
    public static class ReplaceTextPatch
    {
        internal static bool Writing;

        public static void Prefix() => Writing = true;
        public static void Finalizer() => Writing = false;
    }

    [HarmonyPatch(typeof(BuildingDef), nameof(BuildingDef.IsValidPlaceLocation),
        new[] { typeof(GameObject), typeof(int), typeof(Orientation), typeof(bool), typeof(string), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    public static class ReplacePlacePatch
    {
        public static void Postfix(BuildingDef __instance, GameObject source_go, int cell, Orientation orientation, bool replace_tile, ref bool __result)
        {
            if (__result || replace_tile || !ReplaceTextPatch.Writing || !Grid.IsValidBuildingCell(cell)) return;
            if (!__instance.BuildingComplete.TryGetComponent(out ImporterConduit _) || __instance.IsReplacementLayerOccupied(cell)) return;
            // The same conditions as when the player clicks.
            GameObject pipe = __instance.GetReplacementCandidate(cell);
            __result = pipe != null && pipe.TryGetComponent(out BuildingComplete building) && building.Def.Replaceable
                && __instance.CanReplace(pipe) && __instance.IsValidPlaceLocation(source_go, cell, orientation, true, out string _);
        }
    }

    /// <summary>The game picks the picture of a pipe from its neighbours; a direct importer or exporter keeps its own.</summary>
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer), nameof(KAnimGraphTileVisualizer.Refresh))]
    public static class DirectImporterPicturePatch
    {
        public static bool Prefix(KAnimGraphTileVisualizer __instance)
        {
            if (!__instance.TryGetComponent(out ImporterConduit _)) return true;
            if (__instance.connectionManager != null && !__instance.skipRefresh)
                __instance.Connections = __instance.connectionManager.GetConnections(Grid.PosToCell(__instance), __instance.isPhysicalBuilding);
            return false;
        }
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
            AddFilter(go);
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

        /// <summary>A terminal also hands out bottles of the liquids and gases in the network.</summary>
        public static readonly List<Tag> WithFluids = new List<Tag>(Filters.Concat(STORAGEFILTERS.LIQUIDS).Concat(STORAGEFILTERS.GASES));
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
        /// <summary>With an automation port, <c>def.AlwaysOperational</c> does the same without removing it.</summary>
        protected virtual bool HasSignal => false;

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            if (!HasSignal) GeneratedBuildings.MakeBuildingAlwaysOperational(go);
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

        public override void DoPostConfigureComplete(GameObject go) => FilterPlan.AddTo(go);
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
            storage.storageFilters = Items.WithFluids;
            // Otherwise bottles of Polluted Water and the like give off gas in here.
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            storage.allowItemRemoval = true;
            storage.showCapacityStatusItem = true;
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
            // After the first, which the filter list and older saves belong to.
            var inbox = go.AddComponent<Storage>();
            inbox.capacityKg = Deliveries.Capacity;
            inbox.showInUI = true;
            inbox.showDescriptor = false;
            inbox.allowItemRemoval = false;
            inbox.allowSettingOnlyFetchMarkedItems = false;
            inbox.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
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
            // Otherwise an item that has never been made is unticked when the game is loaded.
            go.GetComponent<TreeFilterable>().filterByStorageCategoriesOnSpawn = false;
        }

        protected override bool OnFloor => true;
        protected override void AddPort(GameObject go) => go.AddOrGet<Autocrafter>();
    }

    public class ExternalStorageConfig : PortConfig
    {
        public const string ID = "StorageNetworkExternalStorage";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_external_kanim");

        /// <summary>No list of its own: the building it stands on has one, or is a tank.</summary>
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 0f;
            storage.showInUI = false;
            storage.showDescriptor = false;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
            AddPort(go);
        }

        protected override void AddPort(GameObject go) => go.AddOrGet<ExternalStorage>().watts = StorageController.PortWatts;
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
                "Runs a Storage Network. Uses 120 W, plus 10 W per importer, exporter, terminal, sensor or machine, 80 W per Network Farm Tile that cools or heats, 60 W per Network Deodorizer or Network Algae Terrarium that works, 120 W per Network Item Sweeper, Network Liquid Sweeper or Network Air Purifier that works, 120 W per network suit dock that charges a suit, up to 240 W per Network Cooler, up to 240 W per Network Carbon Skimmer, and 20 W per drive (Large ones 40 W, Huge ones 80 W, External Storage 10 W).");
            ModStrings.AddBuilding(CableConfig.ID, "Storage Cable",
                "Solid rock, squeezed through a wire. Do not ask how.",
                "Joins the buildings of a Storage Network. Shares a cell with buildings, pipes and wires; "
                + "a building is connected when a cable runs through one of its cells. Network buildings that touch share the connection, so a row of them needs only one cable.");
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
                "Stores 25 t of liquids for a Storage Network, any mix of them or only the ones you choose. Keeps their temperature.");
            ModStrings.AddBuilding(GasDriveConfig.ID, "Gas Drive",
                "Looks empty. Is not.",
                "Stores 5 t of gases for a Storage Network, any mix of them or only the ones you choose. Keeps their temperature. The gases escape if it is deconstructed: use Empty Drive first.");
            ModStrings.AddBuilding(LargeLiquidDriveConfig.ID, "Large Liquid Drive", "A lake with a door.",
                "Stores 100 t of liquids for a Storage Network. Works like a Liquid Drive, and uses 40 W.");
            ModStrings.AddBuilding(HugeLiquidDriveConfig.ID, "Huge Liquid Drive", "Swimming is not permitted.",
                "Stores 400 t of liquids for a Storage Network. Works like a Liquid Drive, and uses 80 W.");
            ModStrings.AddBuilding(LargeGasDriveConfig.ID, "Large Gas Drive", "Under some pressure at work.",
                "Stores 20 t of gases for a Storage Network. Works like a Gas Drive, and uses 40 W.");
            ModStrings.AddBuilding(HugeGasDriveConfig.ID, "Huge Gas Drive", "Do not sneeze near the valve.",
                "Stores 80 t of gases for a Storage Network. Works like a Gas Drive, and uses 80 W.");
            Strings.Add(ModStrings.ReserveTitleKey, "Keep in Network");
            Strings.Add(ModStrings.ReserveTooltipKey, "Only what the network has above this amount goes into the pipe, for each chosen item. 0 lets out everything.");
            ModStrings.AddBuilding(LiquidImporterConfig.ID, "Liquid Importer",
                "Down the drain, up in the inventory.",
                "Empties a liquid pipe into the Liquid Drives of a Storage Network.");
            Strings.Add(ModStrings.LeaveTitleKey, "Leave in Each Tile");
            Strings.Add(ModStrings.LeaveTooltipKey, "The sweeper takes only what is above this amount in a tile. 0 sucks the floor dry.");
            ModStrings.AddBuilding(LiquidSweeperConfig.ID, "Network Liquid Sweeper",
                "It has never met a puddle it did not like.",
                "Sucks up the chosen liquids from the floor up to 4 tiles away, 5 kg/s, straight into the Liquid Drives of a Storage Network. No pump, no pipes, no mopping. "
                + "Does not reach through walls and floors.");
            ModStrings.AddBuilding(ItemSweeperConfig.ID, "Network Item Sweeper",
                "Nothing stays on the floor for long. Keep an eye on your lunch.",
                "Picks up the chosen items that lie loose up to 4 tiles away, also bottles, and puts them straight into the drives of a Storage Network. No Duplicants, no rails. "
                + "Does not reach through walls and floors, and leaves what is stored in buildings.");
            ModStrings.AddBuilding(AirPurifierConfig.ID, "Network Air Purifier",
                "Picky about its air, and proud of it.",
                "Takes the chosen gases out of the air up to 4 tiles away, 500 g/s, straight into the Gas Drives of a Storage Network, and leaves the rest. No pump, no pipes, no filter. "
                + "Does not reach through walls and floors. Heavy gases gather at the floor and light ones at the ceiling, so place it there.");
            ModStrings.AddBuilding(DirectLiquidImporterConfig.ID, "Direct Liquid Importer",
                "Cuts out the middle pipe.",
                "Built right on the liquid output of a building, such as a Liquid Reservoir. Empties it into the Liquid Drives of a Storage Network without a pipe. Can take only the chosen liquids out of a reservoir with several.");
            ModStrings.AddBuilding(LiquidExporterConfig.ID, "Liquid Exporter",
                "On tap.",
                "Fills a liquid pipe with the chosen liquids from the Liquid Drives of a Storage Network. Several liquids share the pipe.");
            ModStrings.AddBuilding(DirectLiquidExporterConfig.ID, "Direct Liquid Exporter",
                "Straight from the tap.",
                "Built right on the liquid input of a building. Fills it from the Liquid Drives of a Storage Network without a pipe. Brings the chosen liquids, or what the building asks for.");
            ModStrings.AddBuilding(GasImporterConfig.ID, "Gas Importer",
                "Takes a deep breath.",
                "Empties a gas pipe into the Gas Drives of a Storage Network.");
            ModStrings.AddBuilding(DirectGasImporterConfig.ID, "Direct Gas Importer",
                "Mouth to mouth.",
                "Built right on the gas output of a building, such as a Gas Reservoir. Empties it into the Gas Drives of a Storage Network without a pipe. Can take only the chosen gases out of a reservoir with several.");
            ModStrings.AddBuilding(GasExporterConfig.ID, "Gas Exporter",
                "And exhale.",
                "Fills a gas pipe with the chosen gases from the Gas Drives of a Storage Network. Several gases share the pipe.");
            ModStrings.AddBuilding(DirectGasExporterConfig.ID, "Direct Gas Exporter",
                "Breathe in. No, further.",
                "Built right on the gas input of a building. Fills it from the Gas Drives of a Storage Network without a pipe. Brings the chosen gases, or what the building asks for.");
            Strings.Add(ModStrings.KeepTitleKey, "Keep Ready of Each Item");
            Strings.Add(ModStrings.KeepTooltipKey, "The terminal keeps this much of every chosen item ready for Duplicants.");
            ModStrings.AddBuilding(TerminalConfig.ID, "Storage Terminal",
                "Ask, and it shall be dispensed.",
                "Pick-up point for a Storage Network. Its list shows and searches everything in the network, also liquids and gases, which come in bottles. Keeps the chosen items "
                + "ready for Duplicants and Auto-Sweepers, and sends back what is no longer chosen. Brings what building sites lack, and Oxygen for Bionic Duplicants, by itself. Can also take in everything that lies loose, bottles too.");
            Strings.Add(ModStrings.LinkTitleKey, "Channel");
            Strings.Add(ModStrings.LinkTooltipKey, "All powered Network Links on the same channel make one network, also between planetoids.");
            ModStrings.AddBuilding(LinkConfig.ID, "Network Link",
                "Distance is just a cable nobody has built yet.",
                "Joins its Storage Network with those of all other Network Links on the same channel, also on other planetoids and in rockets. "
                + "Both ends need power (480 W each). Without it they are separate networks again.");
            Strings.Add(ModStrings.CraftTitleKey, "Keep in Stock of Each Item");
            Strings.Add(ModStrings.CraftEachTitleKey, "Keep of Each Item per Duplicant");
            Strings.Add(ModStrings.CraftTooltipKey, "When the network has less than this of a chosen item, more is ordered on the machines.");
            ModStrings.AddBuilding(AutocrafterConfig.ID, "Autocrafter",
                "It read the cookbook. All of them.",
                "Keeps the chosen items in stock in a Storage Network by filling the queues of the machines, also for ingredients that have to be made first. "
                + "The network's own machines take part by themselves, others when they have a Storage Importer for their products. A Storage Exporter without a filter brings the ingredients.");
            Strings.Add(ModStrings.SandTooltipKey, "It only uses a filter material, such as sand, while the network has more of it than this.");
            ModStrings.AddBuilding(DeodorizerConfig.ID, "Network Deodorizer",
                "Breathes in so you do not have to.",
                "Turns Polluted Oxygen up to 3 tiles away into Oxygen, up to 500 g/s, five times as fast as a Deodorizer. Uses sand or another filter material from the drives of a Storage Network, "
                + "and puts the Clay there. Uses 60 W of the Storage Controller while it cleans.");
            Strings.Add(ModStrings.WarnTitleKey, "Warn This Many Cycles Before");
            Strings.Add(ModStrings.WarnTooltipKey, "Gives a warning when a chosen item runs out within this many cycles, at the pace of the last 3 cycles.");
            ModStrings.AddBuilding(MonitorConfig.ID, "Network Monitor",
                "It saw the algae shortage coming. It always does.",
                "Opens a window with everything a Storage Network holds, how much comes or goes per cycle, and when it runs out. Warns before the chosen items are used up.");
            Strings.Add(ModStrings.CoolTitleKey, "Cool Down To");
            Strings.Add(ModStrings.CoolTooltipKey, "It cools gases and liquids in reach that are warmer than this.");
            ModStrings.AddBuilding(CoolerConfig.ID, "Network Cooler",
                "The heat is not gone. It is just somebody else's problem now.",
                "Cools the gases and liquids up to 4 tiles away to the chosen temperature, and sends the heat through a Storage Network to a Network Radiator. Up to 30 kDTU/s, "
                + "for up to 240 W of the Storage Controller. Does not work without a radiator.");
            ModStrings.AddBuilding(RadiatorConfig.ID, "Network Radiator",
                "Please do not dry your socks on it.",
                "Gives off the heat of the Network Coolers on a Storage Network to the gases and liquids up to 3 tiles away, up to 120 kDTU/s. Works best in a pool or a large, cold room, "
                + "and not in a vacuum. Heats nothing above 120 °C, and no liquid to a boil.");
            ModStrings.AddBuilding(SensorConfig.ID, "Network Sensor",
                "Counts everything. Twice, if you look away.",
                "Sends an automation signal by how much a Storage Network holds of the chosen items, liquids and gases together. Green from the low limit until the high one is reached, or the other way around. "
                + "Starts and stops pumps, generators and machines, such as a Network Oil Well.");
            Strings.Add(ModStrings.SkimmerTooltipKey, "It only uses water while the network has more of it than this.");
            ModStrings.AddBuilding(SkimmerConfig.ID, "Network Carbon Skimmer",
                "Takes the fizz out of the basement.",
                "Washes Carbon Dioxide up to 3 tiles away out of the air, up to 600 g/s, twice as fast as a Carbon Skimmer. Uses up to 2 kg/s of Water from the drives of a Storage Network, "
                + "and puts the Polluted Water there. Uses up to 240 W of the Storage Controller, less when there is little to wash out.");
            Strings.Add(ModStrings.TerrariumTooltipKey, "It only uses algae and water while the network has more than this of each.");
            ModStrings.AddBuilding(TerrariumConfig.ID, "Network Algae Terrarium",
                "Ten ponds, one lid.",
                "Makes 400 g/s of Oxygen from 300 g/s of Algae and 3 kg/s of Water, like ten Algae Terrariums. Takes both from the drives of a Storage Network, and puts the Polluted Water there. "
                + "Rests when there is enough gas around it. The Oxygen can go into Gas Drives instead, for suit docks. Uses 60 W of the Storage Controller while it works.");
            ModStrings.AddBuilding(FarmTileNetworkConfig.ID, "Network Farm Tile",
                "It asks the plant how it feels. The plant is flattered.",
                "Grows one plant. Brings the water and fertilizer it needs from the drives of a Storage Network, and cools or heats the plant itself, up to 4 kDTU/s. "
                + "The heat comes out on the other side of the tile, so that side needs room to get rid of it. Uses 80 W of the Storage Controller while it cools or heats.");
            ModStrings.AddBuilding(SmelterConfig.ID, "Network Smelter",
                "Nobody has to stand next to it. Nobody wants to.",
                "Makes the recipes of the Metal Refinery and the Kiln, without Duplicants and without coolant. Takes the ingredients from a Storage Network and puts the products back.");
            ModStrings.AddBuilding(CrusherConfig.ID, "Network Crusher",
                "It makes big problems into small ones.",
                "Makes the recipes of the Rock Crusher without Duplicants. Takes the ingredients from a Storage Network and puts the products back.");
            ModStrings.AddBuilding(KitchenConfig.ID, "Network Kitchen",
                "The secret ingredient is cable.",
                "Makes the recipes of the Microbe Musher, Electric Grill, Gas Range and Deep Fryer, without Duplicants, pipes or gas. Takes the ingredients, also water, "
                + "from a Storage Network and puts the food back without germs.");
            Strings.Add(ModStrings.StartTitleKey, "Start When Batteries Are Below");
            Strings.Add(ModStrings.StartTooltipKey, "It starts when the batteries on its wire have less charge than this together, and runs until they are nearly full. Without batteries it always runs.");
            ModStrings.AddBuilding(NetworkBatteryConfig.ID, "Network Battery",
                "It started small, like everybody else.",
                "A Smart Battery for 40 kJ that can be upgraded twice where it stands, to 80 kJ and 160 kJ. Needs a power wire like any battery. "
                + "With a Storage Cable a Network Monitor shows its charge, and the drives supply the upgrades.");
            ModStrings.AddBuilding(GeneratorConfig.ID, "Network Generator",
                "It will eat anything that burns. Please do not stand still.",
                "Burns the chosen fuel from the drives of a Storage Network, one kind at a time, and makes as much power as the generator made for that fuel: 600 W from Coal, 800 W from Hydrogen or Natural Gas, "
                + "2 kW from Petroleum. Carbon Dioxide and Polluted Water go back to the drives. Starts only when the batteries are low.");
            ModStrings.AddBuilding(WorkshopConfig.ID, "Network Workshop",
                "One size fits most. The rest get a bigger helmet.",
                "Makes the recipes of the Crafting Station, Textile Loom, Exosuit Forge and Apothecary, without Duplicants: suits, clothes, medicine and more. Takes the ingredients "
                + "from a Storage Network and puts the products back.");
            Strings.Add(ModStrings.PressTitleKey, "Liquid to Keep in Network");
            Strings.Add(ModStrings.KeepSolidTitleKey, "Diamond to Keep in Network");
            Strings.Add(ModStrings.KeepLiquidTooltipKey, "It only uses {0} while the network has more of it than this.");
            Strings.Add(ModStrings.PressTooltipKey, "It only uses a liquid while the network has more of it than this, so that there is some left for generators.");
            ModStrings.AddBuilding(PolymerPressConfig.ID, "Network Polymer Press",
                "Squeezes oil until it gives up and becomes furniture.",
                "Turns Petroleum, or another liquid that the Polymer Press can use, into Plastic, as fast as a Polymer Press but without pipes. Takes the liquid from a Storage Network, and puts the Plastic, "
                + "Steam and Carbon Dioxide there. Queue it yourself, or let an Autocrafter keep Plastic in stock.");
            const string dock = " Always takes a suit from a duplicant that comes home: if it has one already, that goes into the Disk Drives, and up to 4 wait in the dock while those are full. "
                + "Gets a suit from the drives when it is empty, and has worn ones repaired in a Network Workshop.";
            ModStrings.AddBuilding(NetworkSuitDockConfig.ID, "Network Jet Suit Dock",
                "There is always room at the dock.",
                "A Jet Suit Dock without pipes or wires, for the Jet Suit Checkpoint. Oxygen and fuel come from a Storage Network." + dock);
            ModStrings.AddBuilding(NetworkAtmoSuitDockConfig.ID, "Network Atmo Suit Dock",
                "Takes your suit, and gives it back full of air.",
                "An Atmo Suit Dock without pipes or wires, for the Atmo Suit Checkpoint. Oxygen comes from a Storage Network." + dock);
            if (NetworkLeadSuitDockConfig.Available) ModStrings.AddBuilding(NetworkLeadSuitDockConfig.ID, "Network Lead Suit Dock",
                "Heavy suits, light work.",
                "A Lead Suit Dock without pipes or wires, for the Lead Suit Checkpoint. Oxygen comes from a Storage Network, and the Storage Controller charges the battery." + dock);
            ModStrings.AddBuilding(SuitReturnConfig.ID, "Suit Return",
                "It has opinions about duplicants who leave their things on the floor.",
                "Picks up suits from the floor up to 12 tiles away, also through walls, and puts them in suit docks there. Keeps up to 4 while the docks are taken, and leaves room for the suits that "
                + "duplicants are out with. Leaves assigned suits alone. Uses power only while it moves a suit. With a Storage Cable, worn suits are repaired in a Network Workshop "
                + "and come back, and docks that have requested a suit get one from the drives.");
            if (WirelessChargerConfig.Available) ModStrings.AddBuilding(WirelessChargerConfig.ID, "Wireless Charger",
                "Flydos feel a tingle. They have asked us not to stop.",
                "Charges the rechargeable Power Banks inside Flydos up to 12 tiles away, also through walls, while they work. Gets a Flydo that has run out going again with an empty Power Bank "
                + "that lies in reach. Fills its own battery from a power wire, and needs no Storage Cable.");
            ModStrings.AddBuilding(PurifierConfig.ID, "Network Water Purifier",
                "Do not ask where it has been.",
                "Turns Polluted Water from the Liquid Drives of a Storage Network into Water, up to 10 kg/s, without pipes. Uses sand or another filter material from the Disk Drives, "
                + "and leaves some Polluted Dirt there. Starts by itself.");
            ModStrings.AddBuilding(OilRefineryNetworkConfig.ID, "Network Oil Refinery",
                "The missing link between a hole in the ground and a jet pack.",
                "Turns Crude Oil from the Liquid Drives of a Storage Network into Petroleum, 10 kg/s into 5 kg/s, without Duplicants or pipes. The Natural Gas goes to the Gas Drives, "
                + "or into the room when there is no space for it. Starts by itself.");
            ModStrings.AddBuilding(ElectrolyzerNetworkConfig.ID, "Network Electrolyzer",
                "Water goes in, and everybody breathes out.",
                "Splits 2 kg/s of Water from the Liquid Drives of a Storage Network into Oxygen and Hydrogen, straight into the Gas Drives. Twice as fast as an Electrolyzer, without pipes, "
                + "and never stopped by the pressure of the room. Starts by itself.");
            ModStrings.AddBuilding(FossilMinerConfig.ID, "Network Fossil Miner",
                "It has a bone to pick with everyone.",
                "Turns 1 kg of Diamond from the Disk Drives of a Storage Network into 100 kg of Fossil, without Duplicants, at half the speed of the mine at the Ancient Specimen. "
                + "Works only when that one and the three smaller fossil sites have been excavated. Queue it yourself, or let an Autocrafter keep Fossil or Lime in stock.");
            ModStrings.AddBuilding(FreezerConfig.ID, "Freezer Drive",
                "Yesterday's dinner, and the day before yesterday's, and last year's.",
                "A Disk Drive for 10 t of food and ingredients, which freezes them so that they do not rot while the Storage Network is online. Food in the other drives moves here by itself. "
                + "Duplicants can eat from it. The heat goes into the room.");
            ModStrings.AddBuilding(FeederConfig.ID, "Network Critter Feeder",
                "All you can eat, and they can eat a lot.",
                "A Critter Feeder that is filled from the Disk Drives of a Storage Network. Choose the food in its list. Can also collect the eggs in its room.");
            ModStrings.AddBuilding(OilWellNetworkConfig.ID, "Network Oil Well",
                "Under pressure? Not any more.",
                "Built on an Oil Reservoir. Takes Water from the Liquid Drives of a Storage Network, and puts Crude Oil there and Natural Gas in its Gas Drives. "
                + "No pipes, and no pressure for Duplicants to release. Starts by itself.");
            ModStrings.AddBuilding(ExternalStorageConfig.ID, "External Storage",
                "Nobody has to move out.",
                "Built on top of a storage building, refrigerator or reservoir, or in the floor or wall next to it, with a Storage Cable through it. A Storage Network then uses the building "
                + "as one of its drives, and everything stays where it is. Higher priority is filled first and emptied last.");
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
                ControllerConfig.ID, CableConfig.ID, DiskDriveConfig.ID, ExternalStorageConfig.ID, TerminalConfig.ID, ImporterConfig.ID, ExporterConfig.ID, AutocrafterConfig.ID, SensorConfig.ID, MonitorConfig.ID,
                SmelterConfig.ID, CrusherConfig.ID, KitchenConfig.ID, WorkshopConfig.ID, PolymerPressConfig.ID, GeneratorConfig.ID, NetworkBatteryConfig.ID, PurifierConfig.ID, OilWellNetworkConfig.ID, OilRefineryNetworkConfig.ID, ElectrolyzerNetworkConfig.ID, FossilMinerConfig.ID, FreezerConfig.ID, FeederConfig.ID, FarmTileNetworkConfig.ID, DeodorizerConfig.ID, SkimmerConfig.ID, TerrariumConfig.ID, CoolerConfig.ID, RadiatorConfig.ID,
                ItemSweeperConfig.ID, LiquidDriveConfig.ID, LiquidSweeperConfig.ID, LiquidImporterConfig.ID, DirectLiquidImporterConfig.ID, LiquidExporterConfig.ID, DirectLiquidExporterConfig.ID,
                GasDriveConfig.ID, AirPurifierConfig.ID, GasImporterConfig.ID, DirectGasImporterConfig.ID, GasExporterConfig.ID, DirectGasExporterConfig.ID
            });
            techs.Get("SolidManagement").unlockedItemIDs.Add(SuitReturnConfig.ID);
            techs.Get("Jetpacks").unlockedItemIDs.Add(NetworkSuitDockConfig.ID);
            techs.Get("Suits").unlockedItemIDs.Add(NetworkAtmoSuitDockConfig.ID);
            if (NetworkLeadSuitDockConfig.Available) techs.Get("RadiationProtection").unlockedItemIDs.Add(NetworkLeadSuitDockConfig.ID);
            if (WirelessChargerConfig.Available) techs.Get("SolidManagement").unlockedItemIDs.Add(WirelessChargerConfig.ID);
            techs.Get("SolidSpace").unlockedItemIDs.AddRange(new[] { LargeDiskDriveConfig.ID, HugeDiskDriveConfig.ID, LinkConfig.ID,
                LargeLiquidDriveConfig.ID, HugeLiquidDriveConfig.ID, LargeGasDriveConfig.ID, HugeGasDriveConfig.ID });
        }
    }

    /// <summary>The game only finds the layer of finished buildings, so copying from a blueprint would find nothing.</summary>
    [HarmonyPatch(typeof(CopyBuildingSettings), nameof(CopyBuildingSettings.ResolveLayer))]
    public static class CopyFromBlueprintPatch
    {
        public static void Postfix(GameObject sourceGameObject, ref ObjectLayer __result)
        {
            if (sourceGameObject.TryGetComponent(out FilterPlan _)) __result = sourceGameObject.GetComponent<Building>().Def.ObjectLayer;
        }
    }

    /// <summary>Our buildings work without a filter, or say in their own status what is missing, so they get no "no filter" warning.</summary>
    [HarmonyPatch(typeof(TreeFilterable), "RefreshStatusItems")]
    public static class NoFilterWarningPatch
    {
        public static bool Prefix(TreeFilterable __instance) => __instance.GetComponent<NetworkDevice>() == null && __instance.GetComponent<FilterPlan>() == null;
    }

    /// <summary>The filter list of ports and terminals shows what the network has, not what lies in the port itself.</summary>
    [HarmonyPatch(typeof(TreeFilterableSideScreen), nameof(TreeFilterableSideScreen.GetAmountInStorage))]
    public static class StockInListPatch
    {
        public static void Postfix(Tag tag, Storage ___storage, ref float __result)
        {
            if (___storage != null && ___storage.TryGetComponent(out FilterPlan _))
            {
                __result = 0f; // the building materials
                return;
            }
            var port = ___storage == null ? null : ___storage.GetComponent<StoragePort>();
            Storage tank = port is DirectImporter direct ? direct.Tank : null;
            if (tank != null)
            {
                __result = tank.GetMassAvailable(tag);
                return;
            }
            Group group = port == null ? null : port.Group;
            if (group != null) __result = Machine.InStock(group, tag);
        }
    }

    /// <summary>The game lists what has been discovered. An Autocrafter also lists what its machines can make for the first time.</summary>
    [HarmonyPatch(typeof(TreeFilterableSideScreen), "CreateCategories")]
    public static class CraftableListPatch
    {
        private static readonly System.Reflection.MethodInfo AddRow = AccessTools.Method(typeof(TreeFilterableSideScreen), "AddRow");
        /// <summary>Only while the list of an Autocrafter is being filled.</summary>
        internal static Dictionary<Tag, List<Tag>> Extra;
        /// <summary>Only while the list of a generator is being filled.</summary>
        internal static bool FuelOnly;

        public static void Prefix(GameObject ___target)
        {
            Extra = ___target != null && ___target.TryGetComponent(out Autocrafter crafter) ? crafter.Makes() : null;
            FuelOnly = ___target != null && ___target.TryGetComponent(out GeneratorPort _);
        }

        public static void Postfix(TreeFilterableSideScreen __instance, Storage ___storage, Dictionary<Tag, TreeFilterableSideScreenRow> ___tagRowMap)
        {
            if (Extra == null || ___storage.storageFilters == null) return;
            // Categories with nothing discovered yet.
            foreach (Tag category in ___storage.storageFilters)
                if (Extra.ContainsKey(category) && !___tagRowMap.ContainsKey(category)) AddRow.Invoke(__instance, new object[] { category });
        }

        public static void Finalizer()
        {
            Extra = null;
            FuelOnly = false;
        }
    }

    [HarmonyPatch(typeof(TreeFilterableSideScreenRow), nameof(TreeFilterableSideScreenRow.SetElement))]
    public static class CraftableRowPatch
    {
        public static void Prefix(Tag mainElementTag, ref Dictionary<Tag, bool> filterMap)
        {
            if (CraftableListPatch.FuelOnly) filterMap = filterMap.Where(item => Fuel.All.ContainsKey(item.Key)).ToDictionary(item => item.Key, item => item.Value);
            if (CraftableListPatch.Extra == null || !CraftableListPatch.Extra.TryGetValue(mainElementTag, out List<Tag> made)) return;
            var all = new Dictionary<Tag, bool>(filterMap);
            // The row reads from the building which ones are ticked.
            foreach (Tag tag in made)
                if (!all.ContainsKey(tag)) all[tag] = false;
            filterMap = all.OrderBy(item => item.Key.ProperNameStripLink()).ToDictionary(item => item.Key, item => item.Value);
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

    /// <summary>An empty list looks as if the network has nothing, so a search without a match says so and suggests a name.</summary>
    [HarmonyPatch]
    public static class NothingFoundPatch
    {
        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TreeFilterableSideScreen), "UpdateSearchFilter");
            yield return AccessTools.Method(typeof(TreeFilterableSideScreen), "ToggleSearchConfiguration");
        }

        // Opening a building runs them in one order, and typing in the other.
        public static void Postfix(TreeFilterableSideScreen __instance, GameObject ___target, Dictionary<Tag, TreeFilterableSideScreenRow> ___tagRowMap,
            GameObject ___noDiscoveredTagsContainer, LocText ___noDiscoveredTagsLabel)
        {
            string search = __instance.CurrentSearchValue;
            if (search == "" || ___tagRowMap.Count == 0 || ___target == null || !___target.TryGetComponent(out NetworkDevice _)) return;
            foreach (TreeFilterableSideScreenRow row in ___tagRowMap.Values)
                if (row.gameObject.activeSelf)
                {
                    ___noDiscoveredTagsContainer.SetActive(false);
                    return;
                }
            var names = new List<string>();
            if (___target.TryGetComponent(out Autocrafter crafter)) names.AddRange(crafter.Makes().Values.SelectMany(tags => tags).Select(tag => tag.ProperNameStripLink()));
            foreach (Tag category in ___tagRowMap.Keys)
                foreach (Tag tag in DiscoveredResources.Instance.GetDiscoveredResourcesFromTag(category)) names.Add(tag.ProperNameStripLink());
            string text = string.Format(ModStrings.NothingFound, search);
            List<string> closest = Network.Closest(search, names.Distinct().ToList());
            if (closest.Count > 0) text += "\n" + string.Format(ModStrings.DidYouMean, string.Join(", ", closest));
            ___noDiscoveredTagsLabel.SetText(text);
            ___noDiscoveredTagsContainer.SetActive(true);
        }
    }

    /// <summary>
    /// The game shows the title of a slider only when it is alone in the panel, and the filter or recipe list is there too.
    /// So the title stands below the slider, between the smallest and the largest value.
    /// </summary>
    [HarmonyPatch(typeof(SingleSliderSideScreen), nameof(SingleSliderSideScreen.SetTarget))]
    public static class SliderTitlePatch
    {
        private const string LabelName = "StorageNetworkSliderTitle";
        private static LocText shown;
        private static NetworkDevice owner;

        /// <summary>A building got another title while its panel is open.</summary>
        public static void Refresh(NetworkDevice device)
        {
            if (shown != null && owner == device) shown.text = Strings.Get(device.GetComponent<ISingleSliderControl>().SliderTitleKey);
        }

        public static void Postfix(SingleSliderSideScreen __instance, GameObject new_target)
        {
            if (new_target == null || __instance.sliderSets == null || __instance.sliderSets.Count == 0) return;
            SliderSet set = __instance.sliderSets[0];
            Transform found = set.valueSlider.transform.Find(LabelName);
            bool ours = new_target.TryGetComponent(out NetworkDevice device) && new_target.GetComponent<ISingleSliderControl>() != null
                && (new_target.TryGetComponent(out TreeFilterable _) || new_target.TryGetComponent(out NetworkFabricator _));
            if (!ours)
            {
                if (found != null) found.gameObject.SetActive(false);
                return;
            }
            LocText label = found != null ? found.GetComponent<LocText>() : Create(set);
            label.gameObject.SetActive(true);
            shown = label;
            owner = device;
            Refresh(device);
        }

        private static LocText Create(SliderSet set)
        {
            LocText label = Object.Instantiate(set.minLabel, set.valueSlider.transform, false);
            label.name = LabelName;
            if (label.TryGetComponent(out ContentSizeFitter fitter)) Object.DestroyImmediate(fitter);
            label.gameObject.AddOrGet<LayoutElement>().ignoreLayout = true;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(-84f, 20f);
            rect.anchoredPosition = new Vector2(-6f, 0f);
            rect.localScale = Vector3.one;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.gameObject.AddComponent<TitleFit>().Label = label;
            return label;
        }
    }

    /// <summary>
    /// Makes the letters smaller until the title fits. The text can do that itself, but the game does not use it, and then it can
    /// be missing in the game of some players.
    /// </summary>
    public sealed class TitleFit : MonoBehaviour
    {
        /// <summary>The largest is the size of the label that the title is a copy of.</summary>
        private const float Largest = 12f, Smallest = 8f;
        public LocText Label;
        private string text;
        private float width;

        private void LateUpdate()
        {
            float room = Label.rectTransform.rect.width;
            if (room == width && Label.text == text) return;
            width = room;
            text = Label.text;
            Label.fontSize = Largest;
            float needed = Label.GetPreferredValues().x;
            if (needed > room) Label.fontSize = Mathf.Max(Smallest, Largest * room / needed);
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
            if (!__result || pickup.storage == null) return;
            if (chore.destination != null && Deliveries.IsInbox(chore.destination))
            {
                __result = Deliveries.MayFetch(pickup);
                return;
            }
            Drive drive = Drive.Of(pickup.storage);
            if (drive == null) return;
            // Not the method's own destination: that is sometimes the hands of the duplicant.
            Storage target = chore.destination;
            Group group = drive.Group;
            if (group == null || target == null) return;
            // Duplicants still bring the seed, and everything else when the network is down.
            if (target.TryGetComponent(out FarmPort farm)) __result = !(farm.Group == group && group.Online && farm.Brings(pickup.KPrefabID));
            else if (target.TryGetComponent(out NetworkDevice device) ? device.Group == group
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
