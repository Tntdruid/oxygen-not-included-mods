using System.Collections.Generic;
using HarmonyLib;
using KMod;
using Newtonsoft.Json.Linq;
using TUNING;
using UnityEngine;

namespace MultiWire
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
        public const string ChannelTooltip = "Ports on the same channel are one circuit.";
        public const string ClosedName = "Closed";
        public const string ClosedTooltip = "Not connected until a channel is picked.";
        public const string PickChannel = "Closed: pick a channel";
        public const string WholeLine = "In the whole line:";
        public const string Unused = "not in use";
        public const string OnePort = "{0} port";
        public const string Ports = "{0} ports";
        public const string Load = "{0} of {1}";
        public const string Needs = "With everything running: {0}";
        public const string Limited = "Held back by a weaker wire or bridge on the circuit";
        public const string NoCable = "not connected, build a Multi-Wire in this cell";
        public const string NoWire = "not connected, build an ordinary wire in this cell";
        public const string IsBroken = "broken, needs repair";
        public const string Taken = "another power plug already uses this cell, move the port";
        public const string Alone = "no other port on this channel yet";
        public const string JoinsOne = "joined with {0} other port";
        public const string LimitTitle = "STRINGS.MULTIWIRE.LIMIT";
        public const string LimitTooltip = "STRINGS.MULTIWIRE.LIMIT_TOOLTIP";
        public const string LimitTooltipText = "The most each channel can carry, for all Multi-Wires. An ordinary wire or bridge on the circuit keeps its own limit.";
        public const string PluggedInto = "Plugged into {0}";
        public const string NoMachine = "No power plug of a building in this cell";
        public const string Joins = "joined with {0} other ports";

        public static string NameOf(int channel) => channel < 0 ? ClosedName : ChannelNames[channel];

        public static void AddBuilding(string id, string name, string desc, string effect)
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant() + ".";
            Strings.Add(key + "NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(key + "DESC", desc);
            Strings.Add(key + "EFFECT", effect);
            ModUtil.AddBuildingToPlanScreen("Power", id, "wires", WireRefinedBridgeConfig.ID);
        }
    }

    public class CableConfig : IBuildingConfig
    {
        public const string ID = "MultiWire";
        /// <summary>Not used by the game itself, so the cable can share a cell with everything else.</summary>
        public const ObjectLayer Layer = ObjectLayer.Canvases;
        /// <summary>Behind the ordinary wires.</summary>
        public const Grid.SceneLayer Scene = Grid.SceneLayer.SolidConduitBridges;
        /// <summary>For each channel until the player picks another limit. The same as Conductive Wire.</summary>
        public const Wire.WattageRating Rating = Wire.WattageRating.Max2000;

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "multiwire_cable_kanim", 10, 10f,
                new[] { 100f }, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.ObjectLayer = Layer;
            def.SceneLayer = Scene;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DragBuild = true;
            def.DefaultAnimState = "None";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.WireIDs, ID);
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
            Deconstruct.Quick(go);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go) => go.AddOrGet<CableVisual>().isBlueprint = true;
    }

    public class PortConfig : IBuildingConfig
    {
        public const string ID = "MultiWirePort";
        /// <summary>Not used by the game itself. The layer of the wire bridges would not allow a port on the plug of a machine.</summary>
        public const ObjectLayer Layer = ObjectLayer.Critter;
        public const Grid.SceneLayer Scene = Grid.SceneLayer.WireBridgesFront;
        /// <summary>Shared with the plug.</summary>
        internal static readonly Tag CopyGroup = new Tag(ID);

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "multiwire_port_kanim", 10, 10f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER0, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.ObjectLayer = Layer;
            def.SceneLayer = Scene;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.WireIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            go.AddOrGet<WirePort>();
            var limit = go.AddOrGet<PortLimit>();
            limit.visualizeOnly = true;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = CopyGroup;
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            go.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddOrGet<PortPlan>();
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = CopyGroup;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            Deconstruct.Quick(go);
        }
    }

    /// <summary>
    /// Sits on the power plug of a building. It is a piece of ordinary wire of its own, so the building needs no special
    /// treatment: it takes or gives power through the wire in its cell as always.
    /// </summary>
    public class PlugConfig : IBuildingConfig
    {
        public const string ID = "MultiWirePlug";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "multiwire_plug_kanim", 10, 10f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER0, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.ObjectLayer = ObjectLayer.Wire;
            def.TileLayer = ObjectLayer.WireTile;
            def.SceneLayer = PortConfig.Scene;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.WireIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            go.AddOrGet<PortLimit>().visualizeOnly = true;
            go.AddOrGet<Wire>().MaxWattageRating = CableConfig.Rating;
            go.AddOrGet<WirePort>().isPlug = true;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = PortConfig.CopyGroup;
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            go.GetComponent<Constructable>().isDiggingRequired = false;
            go.AddOrGet<PortPlan>();
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = PortConfig.CopyGroup;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            var joints = go.AddComponent<KAnimGraphTileVisualizer>();
            joints.connectionSource = KAnimGraphTileVisualizer.ConnectionSource.Electrical;
            joints.isPhysicalBuilding = true;
        }
    }

    /// <summary>The game picks the picture of a wire from its neighbours; a plug shows its channel instead.</summary>
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer), nameof(KAnimGraphTileVisualizer.Refresh))]
    public static class PlugPicturePatch
    {
        public static bool Prefix(KAnimGraphTileVisualizer __instance)
        {
            if (!__instance.TryGetComponent(out WirePort _)) return true;
            if (__instance.connectionManager != null && !__instance.skipRefresh)
                __instance.Connections = __instance.connectionManager.GetConnections(Grid.PosToCell(__instance), __instance.isPhysicalBuilding);
            return false;
        }
    }

    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    public static class AddBuildingsPatch
    {
        // Each one lands right after the bridge, so the last one added comes first.
        public static void Prefix()
        {
            Strings.Add(ModStrings.LimitTitle, "Max Load per Channel");
            Strings.Add(ModStrings.LimitTooltip, ModStrings.LimitTooltipText);
            ModStrings.AddBuilding(PlugConfig.ID, "Multi-Wire Plug", "Cuts out the middle wire.",
                "Built on the power plug of a building, on top of a Multi-Wire. Joins the building directly to one channel, without an "
                + "ordinary wire. Works for machines, generators, batteries and transformers. Stays closed until a channel is picked.");
            ModStrings.AddBuilding(PortConfig.ID, "Multi-Wire Port", "Pick a colour, any colour.",
                "Joins an ordinary wire to one channel of a Multi-Wire in the same cell. All ports on the same channel are one circuit. "
                + "Stays closed until a channel is picked.");
            ModStrings.AddBuilding(CableConfig.ID, "Multi-Wire", "Four circuits for the space of one.",
                "Carries four separate circuits. Select a piece to choose how much each of them can carry. Joins neighbouring Multi-Wires by itself, and can share a cell with ordinary wires, pipes and buildings. "
                + "Needs a Multi-Wire Port or Plug at each end.");
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    public static class AddTechPatch
    {
        public static void Postfix()
        {
            Tech tech = Db.Get().Techs.Get("PrettyGoodConductors");
            tech.unlockedItemIDs.Add(CableConfig.ID);
            tech.unlockedItemIDs.Add(PortConfig.ID);
            tech.unlockedItemIDs.Add(PlugConfig.ID);
        }
    }

    [HarmonyPatch(typeof(CircuitManager), "Refresh")]
    public static class LinkPortsPatch
    {
        public static void Prefix(out bool __state) => __state = WireWorld.Existing?.BeforeCircuits() ?? false;

        public static void Postfix(bool __state)
        {
            if (__state) WireWorld.Existing?.ForgetLimits();
        }
    }

    /// <summary>The game only knows six fixed limits for wires, so the one of the cable is added to what it finds.</summary>
    [HarmonyPatch(typeof(ElectricalUtilityNetwork), nameof(ElectricalUtilityNetwork.GetMaxSafeWattage))]
    public static class SafeWattagePatch
    {
        public static void Prefix(ElectricalUtilityNetwork __instance, out CableCircuit __state)
        {
            __state = WireWorld.Existing?.CircuitOf(__instance);
            __state?.HidePlugs();
        }

        public static void Finalizer(CableCircuit __state, ref float __result)
        {
            if (__state == null) return;
            __state.ShowPlugs();
            if (__state.Ports.Count > 0) __result = Mathf.Min(__result, Limit.Watts);
        }
    }

    /// <summary>When the cable is overloaded, the game gets to see only the ports, with too much load. It does the rest itself.</summary>
    [HarmonyPatch(typeof(ElectricalUtilityNetwork), nameof(ElectricalUtilityNetwork.UpdateOverloadTime))]
    public static class OverloadPatch
    {
        public static void Prefix(ElectricalUtilityNetwork __instance, ref float watts_used, ref List<WireUtilityNetworkLink>[] bridgeGroups, out CableCircuit __state)
        {
            __state = WireWorld.Existing?.CircuitOf(__instance);
            if (__state == null) return;
            __state.HidePlugs();
            if (__state.Ports.Count == 0 || !Overload.HitsCable(watts_used, Limit.Watts + POWER.FLOAT_FUDGE_FACTOR, __state.WeakestOther(bridgeGroups) + POWER.FLOAT_FUDGE_FACTOR)) return;
            watts_used = float.MaxValue;
            bridgeGroups = __state.OnlyPorts;
        }

        public static void Finalizer(CableCircuit __state) => __state?.ShowPlugs();
    }

    /// <summary>The power overlay only lights up what has a circuit of its own, which leaves the cable nearly black.</summary>
    [HarmonyPatch(typeof(OverlayModes.Power), nameof(OverlayModes.Power.Update))]
    public static class OverlayColourPatch
    {
        // Alpha 0 is how the game makes wires glow in their overlay. It resets the colour itself afterwards.
        private static readonly Color32 Glow = new Color32(255, 255, 255, 0);

        public static void Postfix(HybridListHashSet<SaveLoadRoot> ___layerTargets)
        {
            foreach (SaveLoadRoot item in ___layerTargets.AsList())
                if (item != null && item.TryGetComponent(out Cable _)) item.GetComponent<KBatchedAnimController>().TintColour = Glow;
        }
    }

    /// <summary>The game only finds the layer of finished buildings, so copying from a blueprint would find nothing.</summary>
    [HarmonyPatch(typeof(CopyBuildingSettings), nameof(CopyBuildingSettings.ResolveLayer))]
    public static class CopyFromBlueprintPatch
    {
        public static void Postfix(GameObject sourceGameObject, ref ObjectLayer __result)
        {
            if (sourceGameObject.TryGetComponent(out PortPlan _)) __result = sourceGameObject.GetComponent<Building>().Def.ObjectLayer;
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
            if (target is WirePort port && port.JustBuilt) return;
            target.TakeChannel(data["Channel"].Value<int>());
        }
    }

    /// <summary>Lets the wire filter of deconstruct, cancel and priority include the cable and the ports.</summary>
    [HarmonyPatch(typeof(FilteredDragTool), nameof(FilteredDragTool.GetFilterLayerFromObjectLayer))]
    public static class ToolFilterPatch
    {
        public static void Postfix(ObjectLayer gamer_layer, ref string __result)
        {
            if (gamer_layer == CableConfig.Layer || gamer_layer == PortConfig.Layer) __result = "Wires";
        }
    }
}
