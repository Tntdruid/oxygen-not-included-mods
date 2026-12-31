using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// The network's end of a farm tile: brings the water and fertilizer the plant asks for, and keeps the plant itself
    /// at a temperature it can grow in. Only its own temperature counts, and it takes heat both from the air and from the tile
    /// below, so cooling the air alone is not enough. The heat is only moved to the other side of the tile, never deleted.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class FarmPort : StoragePort, IExporter, ISim1000ms, IWorkWatts
    {
        /// <summary>While it heats or cools, paid by the controller. A little less per kDTU than the game's Thermo Regulator.</summary>
        public const float ClimateWatts = 80f;
        /// <summary>kDTU per second.</summary>
        private const float Power = 4f;
        /// <summary>For each kDTU taken from the plant, this much comes out on the other side.</summary>
        private const float Exhaust = 1.25f;
        /// <summary>The other side cannot get warmer than this (125 °C).</summary>
        private const float Hottest = 398.15f;
        /// <summary>The amounts are already limited. A low limit here could cool a hot cell for nothing.</summary>
        private const float NoLimit = 10000f;
        /// <summary>One cycle's worth. Duplicants only step in below half of that, so when the network has none.</summary>
        private const float CycleSeconds = 600f;

        private enum Climate { Fine, Cooling, Heating, TooHotBehind }

        [Serialize] private bool climateOff;

        private PlantablePlot plot;
        private Climate climate;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        public float Watts => climate == Climate.Cooling || climate == Climate.Heating ? ClimateWatts : 0f;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            plot = GetComponent<PlantablePlot>();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", climateOff ? ModStrings.ClimateOn : ModStrings.ClimateOff, () => climateOff = !climateOff, Action.NumActions,
            null, null, null, climateOff ? ModStrings.ClimateOnTooltip : ModStrings.ClimateOffTooltip));

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<FarmPort>();
            if (source != null) climateOff = source.climateOff;
        }

        protected override void Refresh()
        {
            // Which drives it cannot do without.
            form = Liquids().Length > 0 ? Form.Liquid : Form.Solid;
            string anim = !Online ? "off" : Watts > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        private static readonly PlantElementAbsorber.ConsumeInfo[] Nothing = new PlantElementAbsorber.ConsumeInfo[0];

        /// <summary>Any one of these will do.</summary>
        private PlantElementAbsorber.ConsumeInfo[] Liquids() =>
            plot.Occupant == null ? Nothing : plot.Occupant.GetDef<IrrigationMonitor.Def>()?.consumedElements ?? Nothing;

        /// <summary>All of these are needed.</summary>
        private PlantElementAbsorber.ConsumeInfo[] Fertilizers() =>
            plot.Occupant == null ? Nothing : plot.Occupant.GetDef<FertilizationMonitor.Def>()?.consumedElements ?? Nothing;

        /// <summary>What to bring: every fertilizer, and the liquid it already has, or else one that is in stock.</summary>
        private List<PlantElementAbsorber.ConsumeInfo> Needs()
        {
            var needs = new List<PlantElementAbsorber.ConsumeInfo>(Fertilizers());
            PlantElementAbsorber.ConsumeInfo[] liquids = Liquids();
            if (liquids.Length > 0)
                needs.Add(liquids.OrderByDescending(l => InDrives(l.tag) > Network.Epsilon).ThenByDescending(l => Storage.GetMassAvailable(l.tag)).First());
            return needs;
        }

        public bool Brings(KPrefabID item) => Needs().Exists(need => item.HasTag(need.tag));

        private float InDrives(Tag tag)
        {
            Group group = Group;
            return group == null ? 0f : group.Drives.Sum(drive => ((Drive)drive).Storage.GetMassAvailable(tag));
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            foreach (PlantElementAbsorber.ConsumeInfo need in Needs())
                Machine.CollectNeed(Storage, need.tag, need.massConsumptionRate * CycleSeconds, wishes);
            return wishes;
        }

        public void Sim1000ms(float dt)
        {
            RegulateDeliveries();
            RegulateClimate(dt);
        }

        private void RegulateDeliveries()
        {
            if (plot.Occupant == null) return;
            PlantElementAbsorber.ConsumeInfo[] liquids = Liquids();
            List<PlantElementAbsorber.ConsumeInfo> needs = Needs();
            foreach (ManualDeliveryKG delivery in plot.Occupant.GetComponents<ManualDeliveryKG>())
            {
                if (Machine.UserPaused(delivery)) continue;
                // One liquid is enough, so the others are not needed either.
                bool liquid = liquids.Any(l => l.tag == delivery.RequestedItemTag);
                int index = needs.FindIndex(n => liquid ? liquids.Any(l => l.tag == n.tag) : n.tag == delivery.RequestedItemTag);
                if (index < 0) continue;
                PlantElementAbsorber.ConsumeInfo need = needs[index];
                delivery.Pause(Network.Provides(Online, InDrives(need.tag), Storage.GetMassAvailable(need.tag), need.massConsumptionRate * CycleSeconds),
                    "Storage Network");
            }
        }

        private void RegulateClimate(float dt)
        {
            GameObject plant = plot.Occupant;
            if (climateOff || !Online || plant == null || !plant.TryGetComponent(out TemperatureVulnerable limits)
                || !plant.TryGetComponent(out SimTemperatureTransfer body) || !Sim.IsValidHandle(body.SimHandle)) { climate = Climate.Fine; return; }
            int here = Grid.PosToCell(plant);
            float energy = Network.Climate(body.pe.Temperature, limits.TemperatureWarningLow, limits.TemperatureWarningHigh,
                body.pe.Mass * body.pe.Element.specificHeatCapacity, Power * dt, climate == Climate.Cooling || climate == Climate.Heating);
            if (energy == 0f) { climate = Climate.Fine; return; }
            if (energy < 0f)
            {
                int behind = Behind(here);
                if (Grid.Temperature[behind] >= Hottest) { climate = Climate.TooHotBehind; return; }
                SimMessages.ModifyEnergy(behind, -energy * Exhaust, NoLimit, SimMessages.EnergySourceID.StructureTemperature);
            }
            SimMessages.ModifyElementChunkEnergy(body.SimHandle, energy);
            climate = energy < 0f ? Climate.Cooling : Climate.Heating;
        }

        /// <summary>kDTU for one degree.</summary>
        private static float Capacity(int cell) => Grid.Mass[cell] * Grid.Element[cell].specificHeatCapacity;

        /// <summary>The cell on the other side of the tile, or the tile itself when there is next to nothing to take the heat.</summary>
        private int Behind(int plant)
        {
            int cell = Cell + (Cell - plant);
            return Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == Grid.WorldIdx[Cell] && Capacity(cell) >= 0.5f ? cell : Cell;
        }

        protected override string Describe()
        {
            switch (State)
            {
                case PortState.NoCable: return ModStrings.NoCable;
                case PortState.Offline: return ModStrings.Offline;
            }
            GameObject plant = plot.Occupant;
            if (plant == null) return ModStrings.Online + "\n" + ModStrings.NoPlant;
            var lines = new List<string> { ModStrings.Online };
            List<PlantElementAbsorber.ConsumeInfo> needs = Needs();
            if (needs.Count > 0) lines.Add(string.Format(ModStrings.Feeds, string.Join(", ", needs.Select(need => need.tag.ProperName()))));
            List<string> lacking = needs.Where(need => InDrives(need.tag) <= Network.Epsilon).Select(need => need.tag.ProperName()).ToList();
            if (lacking.Count > 0) lines.Add(string.Format(ModStrings.NotInDrives, string.Join(", ", lacking)));
            if (climateOff) lines.Add(ModStrings.ClimateIsOff);
            else if (plant.TryGetComponent(out TemperatureVulnerable _))
                lines.Add(climate == Climate.Cooling ? ModStrings.Cooling : climate == Climate.Heating ? ModStrings.Heating
                    : climate == Climate.TooHotBehind ? ModStrings.TooHotBehind : ModStrings.ClimateFine);
            return string.Join("\n", lines);
        }
    }

    /// <summary>The game's farm tile, with a cable instead of a pipe.</summary>
    public class FarmTileNetworkConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkFarmTile";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "storagenetwork_farmtile_kanim", 100, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Tile,
                BUILDINGS.DECOR.PENALTY.TIER0, NOISE_POLLUTION.NONE);
            BuildingTemplates.CreateFoundationTileDef(def);
            def.Floodable = false;
            def.Entombable = false;
            def.Overheatable = false;
            def.UseStructureTemperature = false;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.SceneLayer = Grid.SceneLayer.TileMain;
            def.ConstructionOffsetFilter = BuildingDef.ConstructionOffsetFilter_OneDown;
            def.PermittedRotations = PermittedRotations.FlipV;
            def.DragBuild = true;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            KPrefabID prefab = go.GetComponent<KPrefabID>();
            prefab.AddTag(GameTags.CodexCategories.FarmBuilding);
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            var solid = go.AddOrGet<SimCellOccupier>();
            solid.doReplaceElement = true;
            solid.notifyOnMelt = true;
            go.AddOrGet<TileTemperature>();
            BuildingTemplates.CreateDefaultStorage(go).SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            var plot = go.AddOrGet<PlantablePlot>();
            plot.occupyingObjectRelativePosition = new Vector3(0f, 1f, 0f);
            plot.AddDepositTag(GameTags.CropSeed);
            plot.AddDepositTag(GameTags.WaterSeed);
            plot.SetFertilizationFlags(fertilizer: true, liquid_piping: false);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = GameTags.Farm;
            Prioritizable.AddRef(go);
            go.AddOrGet<FarmPort>();
            // The test is not copied from the prefab.
            prefab.prefabInitFn += tile => tile.GetComponent<PlantablePlot>().AddAdditionalCriteria(FarmTileConfig.ForbiddenTags);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            GeneratedBuildings.RemoveLoopingSounds(go);
            go.GetComponent<KPrefabID>().AddTag(GameTags.FarmTiles);
            FarmTileConfig.SetUpFarmPlotTags(go);
        }
    }
}
