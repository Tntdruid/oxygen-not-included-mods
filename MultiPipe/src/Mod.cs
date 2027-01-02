using System.Collections.Generic;
using HarmonyLib;
using KMod;
using Newtonsoft.Json.Linq;
using TUNING;
using UnityEngine;

namespace MultiPipe
{
    public class Mod : UserMod2 { }

    public static class ModStrings
    {
        public static readonly string[] ChannelNames = { "Red channel", "Blue channel", "Green channel", "Yellow channel" };
        public static readonly Color[] ChannelColors =
        {
            new Color32(255, 105, 97, 255), new Color32(100, 170, 255, 255),
            new Color32(110, 225, 120, 255), new Color32(255, 215, 80, 255)
        };
        public const string ChannelTooltip = "Ports on the same channel are connected.";
        public const string ClosedName = "Closed";
        public const string ClosedTooltip = "Nothing flows until a channel is picked.";
        public const string SortName = "Sort";
        public const string SortTooltip = "For mixed contents: each kind gets its own channel, and keeps it. Only works into the Multi-Pipe.";
        public const string Sorts = "Sorts each kind into its own channel";
        public const string Full = "Full: build more outputs, or a larger Multi-Pipe";
        public const string TrySort = "Pick Sort to give each kind its own channel";
        public const string SortNoChannel = "No free channel for {0}";
        public const string SortWrongWay = "Sorting only works where a building delivers: pick a channel";
        public const string PickChannel = "Closed: pick a channel";
        public const string WholeLine = "In the whole line:";
        public const string Holds = "{0} of {1}";
        public const string Traffic = "In: {0}, out: {1}";
        public const string PutsIn = "Puts in here: {0}";
        public const string TakesOut = "Takes out here: {0}";
        public const string Flow = "Can move {0} per channel";
        public const string LimitedFlow = "Held back by smaller pipes: {0}";
        public const string ShowSmaller = "Find Small Pipe";
        public const string ShowSmallerTooltip = "Smaller pipes on this line hold back its flow. Moves the camera to the nearest place with one, and to the next each time.\n\nPlaces: {0}";
        public const string SmallerHere = "Place {0} of {1}, smaller pipes: {2}";
        public const string Upgrade = "Upgrade Small Pipes";
        public const string UpgradeTooltip = "Order a {1} on top of every smaller pipe on this line. Their contents stay.\n\nPipes: {0}\nNeeds {2} of {3}\n\nUndo it with the Cancel tool.";
        public const string Empty = "empty";
        public const string NoMultiPipe = "not connected, build a Multi-Pipe in this cell";
        public const string NoBuilding = "no pipe connection of a building in this cell";
        public const string DeliversTo = "Delivers to {0}";
        public const string TakesFrom = "Takes from {0}";
        public const string Blocked = "blocked, the channel holds {0}";

        public static string NameOf(int channel) => channel == Network.Sort ? SortName : channel == Network.Closed ? ClosedName : ChannelNames[channel];
        public static Color ColorOf(int channel) => channel < 0 ? Color.white : ChannelColors[channel];

        public static void AddBuilding(PipeKind kind, string id, string name, string desc, string effect)
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant() + ".";
            Strings.Add(key + "NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(key + "DESC", desc);
            Strings.Add(key + "EFFECT", effect);
            ModUtil.AddBuildingToPlanScreen(kind.Menu, id, "pipes", kind.MenuAfter);
        }
    }

    /// <summary>Everything that differs between liquid and gas.</summary>
    public sealed class PipeKind
    {
        public static readonly PipeKind Liquid = new PipeKind
        {
            Type = ConduitType.Liquid, Id = "MultiPipe", Name = "Liquid", Anim = "multipipe_", Unit = 10f,
            Layer = ObjectLayer.FillPlacer, ConduitLayer = ObjectLayer.LiquidConduit, ConduitTileLayer = ObjectLayer.LiquidConduitTile, OverlayScene = Grid.SceneLayer.LiquidConduits, Scene = Grid.SceneLayer.GasConduitBridges, PortLayer = ObjectLayer.LiquidConduitConnection,
            PortScene = Grid.SceneLayer.LiquidConduitBridges, Overlay = OverlayModes.LiquidConduits.ID,
            OverlayIds = OverlayScreen.LiquidVentIDs, Menu = "Plumbing", MenuAfter = LiquidConduitBridgeConfig.ID,
            Filter = "LiquidPipes", Techs = new[] { "ImprovedLiquidPiping", "LiquidTemperature", "HighTempForging" }
        };

        public static readonly PipeKind Gas = new PipeKind
        {
            Type = ConduitType.Gas, Id = "MultiPipeGas", Name = "Gas", Anim = "multipipe_gas_", Unit = 1f,
            Layer = ObjectLayer.TravelTubeConnection, ConduitLayer = ObjectLayer.GasConduit, ConduitTileLayer = ObjectLayer.GasConduitTile, OverlayScene = Grid.SceneLayer.GasConduits, Scene = Grid.SceneLayer.GasConduits, PortLayer = ObjectLayer.GasConduitConnection,
            PortScene = Grid.SceneLayer.GasConduitBridges, Overlay = OverlayModes.GasConduits.ID,
            OverlayIds = OverlayScreen.GasVentIDs, Menu = "HVAC", MenuAfter = GasConduitBridgeConfig.ID,
            Filter = "GasPipes", Techs = new[] { "ImprovedGasPiping", "HVAC", "HighTempForging" }
        };

        public static readonly PipeKind[] All = { Liquid, Gas };
        public static readonly string[] Sizes = { "", "Large", "Huge" };
        public static readonly float[] Factors = { 1f, 2f, 4f };
        /// <summary>In kg. The larger two are steel: 10 and 20 kg per channel.</summary>
        public static readonly float[] Costs = { 100f, 40f, 80f };

        public ConduitType Type;
        public string Id, Name, Anim, Menu, MenuAfter, Filter;
        /// <summary>What an ordinary pipe holds, in kg.</summary>
        public float Unit;
        /// <summary>A layer the game itself does not use, so the pipe can share a cell with everything else.</summary>
        public ObjectLayer Layer;
        public ObjectLayer PortLayer;
        /// <summary>Where the ordinary pipes are.</summary>
        public ObjectLayer ConduitLayer, ConduitTileLayer;
        /// <summary>Different for liquid and gas, so crossing pipes do not flicker.</summary>
        public Grid.SceneLayer Scene;
        /// <summary>Where the ordinary pipes are.</summary>
        public Grid.SceneLayer OverlayScene;
        public Grid.SceneLayer PortScene;
        public HashedString Overlay;
        public HashSet<Tag> OverlayIds;
        /// <summary>One per size.</summary>
        public string[] Techs;

        /// <summary>On all sizes, so they can be built on top of each other.</summary>
        public Tag ReplaceTag => new Tag(Id + "AnySize");
        public string InputId => Id + "Input";
        public string OutputId => Id + "Output";
        public string ConnectorId => Id + "Connector";
        public string PipeId(int size) => Id + Sizes[size];

        public static PipeKind Of(ConduitType type) => type == ConduitType.Gas ? Gas : Liquid;
    }

    public abstract class MultiPipeConfig : IBuildingConfig
    {
        private readonly PipeKind kind;
        private readonly int size;

        protected MultiPipeConfig(PipeKind kind, int size) { this.kind = kind; this.size = size; }

        public override BuildingDef CreateBuildingDef()
        {
            string[] material = size == 0 ? MATERIALS.PLUMBABLE_OR_METALS : new[] { SimHashes.Steel.ToString() };
            BuildingDef def = BuildingTemplates.CreateBuildingDef(kind.PipeId(size), 1, 1,
                kind.Anim + new[] { "pipe", "large", "huge" }[size] + "_kanim", 10, 10f,
                new[] { PipeKind.Costs[size] }, material, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = kind.Overlay;
            def.ObjectLayer = kind.Layer;
            def.SceneLayer = kind.Scene;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DragBuild = true;
            def.DefaultAnimState = "None";
            // Blueprints of a new size wait in a layer that otherwise only holds blueprints of transit tubes.
            def.ReplacementLayer = ObjectLayer.ReplacementTravelTube;
            def.ReplacementCandidateLayers = new List<ObjectLayer> { kind.Layer };
            def.ReplacementTags = new List<Tag> { kind.ReplaceTag };
            GeneratedBuildings.RegisterWithOverlay(kind.OverlayIds, kind.PipeId(size));
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            var pipe = go.AddOrGet<MultiPipe>();
            pipe.type = kind.Type;
            pipe.size = kind.Unit * PipeKind.Factors[size];
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            go.GetComponent<Building>().Def.BuildingUnderConstruction.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddOrGet<MultiPipeVisual>().type = kind.Type;
            Deconstruct.Quick(go);
            var id = go.GetComponent<KPrefabID>();
            id.AddTag(GameTags.OverlayBehindConduits);
            id.AddTag(kind.ReplaceTag);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            var visual = go.AddOrGet<MultiPipeVisual>();
            visual.isBlueprint = true;
            visual.type = kind.Type;
        }
    }

    public class LiquidPipeConfig : MultiPipeConfig { public LiquidPipeConfig() : base(PipeKind.Liquid, 0) { } }
    public class LiquidPipeLargeConfig : MultiPipeConfig { public LiquidPipeLargeConfig() : base(PipeKind.Liquid, 1) { } }
    public class LiquidPipeHugeConfig : MultiPipeConfig { public LiquidPipeHugeConfig() : base(PipeKind.Liquid, 2) { } }
    public class GasPipeConfig : MultiPipeConfig { public GasPipeConfig() : base(PipeKind.Gas, 0) { } }
    public class GasPipeLargeConfig : MultiPipeConfig { public GasPipeLargeConfig() : base(PipeKind.Gas, 1) { } }
    public class GasPipeHugeConfig : MultiPipeConfig { public GasPipeHugeConfig() : base(PipeKind.Gas, 2) { } }

    public abstract class MultiPipePortConfig : IBuildingConfig
    {
        /// <summary>Lets settings be copied between inputs and outputs, and between connectors, also as blueprints.</summary>
        internal static readonly Tag CopyGroup = new Tag("MultiPipePort");

        private readonly PipeKind kind;
        private readonly bool input;

        protected MultiPipePortConfig(PipeKind kind, bool input) { this.kind = kind; this.input = input; }

        public override BuildingDef CreateBuildingDef()
        {
            string id = input ? kind.InputId : kind.OutputId;
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, 1, kind.Anim + (input ? "input" : "output") + "_kanim",
                10, 10f, BUILDINGS.CONSTRUCTION_MASS_KG.TIER1, MATERIALS.ALL_METALS, 1600f, BuildLocationRule.Conduit,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.ObjectLayer = kind.PortLayer;
            def.SceneLayer = kind.PortScene;
            if (input) def.InputConduitType = kind.Type;
            else def.OutputConduitType = kind.Type;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.UtilityOutputOffset = new CellOffset(0, 0);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = kind.Overlay;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            GeneratedBuildings.RegisterWithOverlay(kind.OverlayIds, id);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            var port = go.AddOrGet<MultiPipePort>();
            port.isInput = port.canSort = input;
            port.type = kind.Type;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = CopyGroup;
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            go.AddOrGet<MultiPipePortPlan>().canSort = input;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = CopyGroup;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<RequireInputs>());
            Object.DestroyImmediate(go.GetComponent<ConduitConsumer>());
            Object.DestroyImmediate(go.GetComponent<ConduitDispenser>());
            // The network has just filled the pipe when the game looks, so it would always say "Pipe Blocked".
            if (!input) go.AddOrGet<RequireOutputs>().ignoreFullPipe = true;
            go.GetComponent<KPrefabID>().AddTag(GameTags.OverlayInFrontOfConduits);
            Deconstruct.Quick(go);
        }
    }

    public class LiquidInputConfig : MultiPipePortConfig { public LiquidInputConfig() : base(PipeKind.Liquid, true) { } }
    public class LiquidOutputConfig : MultiPipePortConfig { public LiquidOutputConfig() : base(PipeKind.Liquid, false) { } }
    public class GasInputConfig : MultiPipePortConfig { public GasInputConfig() : base(PipeKind.Gas, true) { } }
    public class GasOutputConfig : MultiPipePortConfig { public GasOutputConfig() : base(PipeKind.Gas, false) { } }

    /// <summary>
    /// Sits on the pipe connection of a building. It is a piece of ordinary pipe of its own, so the building needs no
    /// special treatment: it fills or empties the pipe in its cell as always.
    /// </summary>
    public abstract class MultiPipeConnectorConfig : IBuildingConfig
    {
        private readonly PipeKind kind;

        protected MultiPipeConnectorConfig(PipeKind kind) { this.kind = kind; }

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(kind.ConnectorId, 1, 1, kind.Anim + "connector_kanim",
                10, 10f, BUILDINGS.CONSTRUCTION_MASS_KG.TIER1, MATERIALS.ALL_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.ObjectLayer = kind.ConduitLayer;
            def.TileLayer = kind.ConduitTileLayer;
            def.SceneLayer = kind.PortScene;
            // Insulated, since the contents of the Multi-Pipe do not exchange heat either.
            def.ThermalConductivity = 1f / 32f;
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = kind.Overlay;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            GeneratedBuildings.RegisterWithOverlay(kind.OverlayIds, kind.ConnectorId);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            go.AddOrGet<ConnectorConduit>().type = kind.Type;
            var port = go.AddOrGet<MultiPipePort>();
            port.isConnector = port.canSort = true;
            port.type = kind.Type;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = MultiPipePortConfig.CopyGroup;
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            go.AddOrGet<MultiPipePortPlan>().canSort = true;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = MultiPipePortConfig.CopyGroup;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            go.GetComponent<Building>().Def.BuildingUnderConstruction.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddComponent<EmptyConduitWorkable>();
            var joints = go.AddComponent<KAnimGraphTileVisualizer>();
            joints.connectionSource = kind.Type == ConduitType.Gas
                ? KAnimGraphTileVisualizer.ConnectionSource.Gas : KAnimGraphTileVisualizer.ConnectionSource.Liquid;
            joints.isPhysicalBuilding = true;
        }
    }

    public class LiquidConnectorConfig : MultiPipeConnectorConfig { public LiquidConnectorConfig() : base(PipeKind.Liquid) { } }
    public class GasConnectorConfig : MultiPipeConnectorConfig { public GasConnectorConfig() : base(PipeKind.Gas) { } }

    /// <summary>The game picks the picture of a pipe from its neighbours; a connector shows its channel instead.</summary>
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer), nameof(KAnimGraphTileVisualizer.Refresh))]
    public static class ConnectorPicturePatch
    {
        public static bool Prefix(KAnimGraphTileVisualizer __instance)
        {
            if (!__instance.TryGetComponent(out MultiPipePort _)) return true;
            if (__instance.connectionManager != null && !__instance.skipRefresh)
                __instance.Connections = __instance.connectionManager.GetConnections(
                    Grid.PosToCell(__instance), __instance.isPhysicalBuilding);
            return false;
        }
    }

    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    public static class AddBuildingsPatch
    {
        // Each one lands right after the bridge, so the last one added comes first.
        public static void Prefix()
        {
            foreach (PipeKind kind in PipeKind.All)
            {
                string what = kind.Name.ToLowerInvariant(), pipe = kind.Name + " Multi-Pipe";
                ModStrings.AddBuilding(kind, kind.ConnectorId, pipe + " Connector", "Cuts out the middle pipe.",
                    $"Built on the {what} input or output of a building, on top of a {pipe}. Joins the building directly "
                    + $"to one channel, without a {kind.Name} Pipe. Finds out by itself which way to move the {what}.");
                ModStrings.AddBuilding(kind, kind.OutputId, pipe + " Output", "What went in on red comes out on red.",
                    $"Moves {what} from one channel of a {pipe} to a {kind.Name} Pipe in the same cell. "
                    + "Never moves more than the pipe has room for.");
                ModStrings.AddBuilding(kind, kind.InputId, pipe + " Input", "Pick a colour, any colour.",
                    $"Moves {what} from a {kind.Name} Pipe to one channel of a {pipe} in the same cell.");
                for (int size = PipeKind.Sizes.Length - 1; size >= 0; size--)
                    ModStrings.AddBuilding(kind, kind.PipeId(size), (PipeKind.Sizes[size] + " " + pipe).Trim(),
                        "Four pipes for the space of one.",
                        $"Carries four different kinds of {what} in separate channels, up to {kind.Unit * PipeKind.Factors[size]} kg/s each. "
                        + "Joins neighbouring Multi-Pipes of any size by itself; the smallest one decides the flow. "
                        + "Can be built on top of another size, which keeps the contents. "
                        + "The contents do not exchange heat with the surroundings.");
            }
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    public static class AddTechPatch
    {
        public static void Postfix()
        {
            foreach (PipeKind kind in PipeKind.All)
            {
                for (int size = 0; size < kind.Techs.Length; size++) Unlock(kind.Techs[size], kind.PipeId(size));
                Unlock(kind.Techs[0], kind.InputId);
                Unlock(kind.Techs[0], kind.OutputId);
                Unlock(kind.Techs[0], kind.ConnectorId);
            }
        }

        private static void Unlock(string tech, string building) => Db.Get().Techs.Get(tech).unlockedItemIDs.Add(building);
    }

    /// <summary>The game only finds the layer of finished buildings, so copying from a blueprint would find nothing.</summary>
    [HarmonyPatch(typeof(CopyBuildingSettings), nameof(CopyBuildingSettings.ResolveLayer))]
    public static class CopyFromBlueprintPatch
    {
        public static void Postfix(GameObject sourceGameObject, ref ObjectLayer __result)
        {
            if (sourceGameObject.TryGetComponent(out MultiPipePortPlan _)) __result = sourceGameObject.GetComponent<Building>().Def.ObjectLayer;
        }
    }

    /// <summary>The game's button for building a copy takes the material along, but no settings.</summary>
    [HarmonyPatch(typeof(PlanScreen), nameof(PlanScreen.CopyBuildingOrder), typeof(Building))]
    public static class CopyBuildingPatch
    {
        internal static readonly CopiedChannel Copied = new CopiedChannel();

        public static void Postfix(Building building)
        {
            if (building.TryGetComponent(out ChannelChoice source)) Copied.Remember(building.Def.PrefabID, source.Channel);
        }
    }

    /// <summary>Copying once more with nothing selected builds the last one again, so its channel stays.</summary>
    [HarmonyPatch(typeof(PlanScreen), nameof(PlanScreen.CopyBuildingOrder), typeof(BuildingDef), typeof(string))]
    public static class CopyAgainPatch
    {
        public static void Prefix(BuildingDef buildingDef, out int? __state) =>
            __state = CopyBuildingPatch.Copied.Find(buildingDef.PrefabID, out int channel) ? channel : (int?)null;

        public static void Postfix(BuildingDef buildingDef, int? __state)
        {
            if (__state != null) CopyBuildingPatch.Copied.Remember(buildingDef.PrefabID, __state.Value);
        }
    }

    /// <summary>A building picked in the menu is a new one, not a copy.</summary>
    [HarmonyPatch(typeof(PlanScreen), nameof(PlanScreen.OnSelectBuilding))]
    public static class PickBuildingPatch
    {
        public static void Prefix() => CopyBuildingPatch.Copied.Forget();
    }

    [HarmonyPatch(typeof(BuildTool), "PostProcessBuild")]
    public static class BuildCopyPatch
    {
        public static void Postfix(GameObject builtItem)
        {
            if (builtItem != null && builtItem.TryGetComponent(out ChannelChoice target)
                && CopyBuildingPatch.Copied.Find(builtItem.GetComponent<Building>().Def.PrefabID, out int channel))
                target.Channel = channel;
        }
    }

    /// <summary>The mod Blueprints Expanded finds these two methods by their names, and stores the channel in its blueprints.</summary>
    public static class BlueprintsSupport
    {
        public static JObject Blueprints_GetData(GameObject go) =>
            go.TryGetComponent(out ChannelChoice source) ? new JObject { { "Channel", source.Channel } } : null;

        public static void Blueprints_SetData(GameObject go, JObject data)
        {
            if (data?["Channel"] == null || !go.TryGetComponent(out ChannelChoice target)) return;
            // It also comes right after construction, and must not undo a channel picked on the plan in the meantime.
            if (target is MultiPipePort port && port.JustBuilt) return;
            target.TakeChannel(data["Channel"].Value<int>());
        }
    }

    /// <summary>In a pipe overlay the game only shows hover text for its own pipes, pumps, vents and valves.</summary>
    [HarmonyPatch(typeof(SelectToolHoverTextCard), "ShouldShowSelectableInCurrentOverlay")]
    public static class HoverTextPatch
    {
        public static void Postfix(KSelectable selectable, ref bool __result)
        {
            if (__result || selectable == null || OverlayScreen.Instance == null) return;
            ConduitType type;
            if (selectable.TryGetComponent(out MultiPipe pipe)) type = pipe.type;
            else if (selectable.TryGetComponent(out MultiPipePort port)) type = port.type;
            else return;
            __result = OverlayScreen.Instance.GetMode() == PipeKind.Of(type).Overlay;
        }
    }

    /// <summary>Lets the pipe filters of deconstruct, cancel and priority include the Multi-Pipes.</summary>
    [HarmonyPatch(typeof(FilteredDragTool), nameof(FilteredDragTool.GetFilterLayerFromObjectLayer))]
    public static class ToolFilterPatch
    {
        public static void Postfix(ObjectLayer gamer_layer, ref string __result)
        {
            foreach (PipeKind kind in PipeKind.All)
                if (gamer_layer == kind.Layer) __result = kind.Filter;
        }
    }
}
