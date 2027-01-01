using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Takes heat out of the air and the liquids around it and sends it through the network to the radiators. The heat never
    /// disappears: a little more comes out than went in, and without a radiator nothing is cooled.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkCooler : StoragePort, ISingleSliderControl, ISim1000ms, IWorkWatts
    {
        /// <summary>kDTU per second at most, and what it costs the controller then. The game's Thermo Regulator moves 34 with hydrogen for the same power.</summary>
        public const float Power = 30f, MostWatts = 240f;
        /// <summary>Heat that comes out per heat that goes in.</summary>
        private const float Exhaust = 1.1f;
        public const int Range = 4;
        private const float Coldest = 243.15f, Warmest = 323.15f;

        private enum Situation { Cold, Cooling, NoRadiator, RadiatorsHot }

        /// <summary>Kelvin.</summary>
        [Serialize] private float target = 295.15f;

        private Operational operational;
        private Situation situation;
        /// <summary>kDTU moved in the last second.</summary>
        private float moved;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        public float Watts => MostWatts * Mathf.Clamp01(moved / Power);

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<NetworkCooler>();
            if (source != null) target = source.target;
        }

        protected override void Refresh()
        {
            string anim = !Online || !operational.IsOperational ? "off" : moved > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt)
        {
            moved = 0f;
            if (!Online || !operational.IsOperational) return;
            List<int> cells = Surroundings.Find(Cell, Range, Radiator.Carries);
            List<float> heat = cells.ConvertAll(Excess);
            float want = Network.HeatToMove(heat, Power * dt);
            if (want <= 0f) { situation = Situation.Cold; return; }
            List<Radiator> radiators = Group.Ports.OfType<Radiator>().ToList();
            if (radiators.Count == 0) { situation = Situation.NoRadiator; return; }
            float placed = 0f;
            foreach (Radiator radiator in radiators) placed += radiator.Release(want * Exhaust - placed);
            float taken = placed / Exhaust;
            if (taken <= Network.Epsilon) { situation = Situation.RadiatorsHot; return; }
            float[] shares = Network.Spread(heat, taken);
            for (int i = 0; i < shares.Length; i++)
                if (shares[i] > 0f) SimMessages.ModifyEnergy(cells[i], -shares[i], Radiator.NoLimit, SimMessages.EnergySourceID.StructureTemperature);
            situation = Situation.Cooling;
            moved = taken / dt;
        }

        /// <summary>kDTU above the target. Nothing is cooled so far that it freezes or condenses.</summary>
        private float Excess(int cell)
        {
            float above = Grid.Temperature[cell] - Mathf.Max(target, Grid.Element[cell].lowTemp + 5f);
            return above < 0.5f ? 0f : above * Radiator.Capacity(cell);
        }

        protected override string Describe()
        {
            if (Group == null) return ModStrings.NoCable;
            if (!Online) return ModStrings.Offline;
            string text = ModStrings.Online + "\n";
            if (!operational.IsOperational) return text + ModStrings.SwitchedOff;
            switch (situation)
            {
                case Situation.Cooling: return text + string.Format(ModStrings.MovesHeat, moved.ToString("0.0"));
                case Situation.NoRadiator: return text + ModStrings.NoRadiator;
                case Situation.RadiatorsHot: return text + ModStrings.RadiatorsHot;
                default: return text + string.Format(ModStrings.ColdEnough, GameUtil.GetFormattedTemperature(target));
            }
        }

        public string SliderTitleKey => ModStrings.CoolTitleKey;
        public string SliderUnits => GameUtil.GetTemperatureUnitSuffix();
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => GameUtil.GetConvertedTemperature(Coldest);
        public float GetSliderMax(int index) => GameUtil.GetConvertedTemperature(Warmest);
        public float GetSliderValue(int index) => GameUtil.GetConvertedTemperature(target);
        public void SetSliderValue(float value, int index) => target = Mathf.Clamp(GameUtil.GetTemperatureConvertedToKelvin(value), Coldest, Warmest);
        public string GetSliderTooltipKey(int index) => ModStrings.CoolTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.CoolTooltipKey);
    }

    /// <summary>Gives off the heat of the coolers.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Radiator : StoragePort, ISim1000ms
    {
        public const float NoLimit = 10000f;
        /// <summary>kDTU per second, enough for three coolers and a half.</summary>
        private const float Power = 120f;
        public const int Range = 3;
        /// <summary>Just too cold for the game's Steam Turbine, so that no power can be won from it.</summary>
        private const float Hottest = 393.15f;

        private List<int> cells = new List<int>();
        private List<float> rooms = new List<float>();
        /// <summary>kDTU it can still take in this second, and has taken.</summary>
        private float left, given, shownHeat;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        public static bool Carries(Element element) => element.IsGas || element.IsLiquid;
        /// <summary>kDTU for one degree.</summary>
        public static float Capacity(int cell) => Grid.Mass[cell] * Grid.Element[cell].specificHeatCapacity;

        /// <summary>Liquids are not brought to a boil.</summary>
        private static float Room(int cell)
        {
            Element element = Grid.Element[cell];
            return Mathf.Max(0f, (element.IsLiquid ? Mathf.Min(Hottest, element.highTemp - 5f) : Hottest) - Grid.Temperature[cell]) * Capacity(cell);
        }

        public void Sim1000ms(float dt)
        {
            shownHeat = given / dt;
            given = 0f;
            cells = Surroundings.Find(Cell, Range, Carries);
            rooms = cells.ConvertAll(Room);
            left = Online ? Network.HeatToMove(rooms, Power * dt) : 0f;
        }

        /// <summary>Returns how much of it, in kDTU, it could give off.</summary>
        public float Release(float heat)
        {
            heat = Mathf.Min(heat, left);
            if (heat <= 0f) return 0f;
            float[] shares = Network.Spread(rooms, heat);
            for (int i = 0; i < shares.Length; i++)
                if (shares[i] > 0f) SimMessages.ModifyEnergy(cells[i], shares[i], NoLimit, SimMessages.EnergySourceID.StructureTemperature);
            left -= heat;
            given += heat;
            return heat;
        }

        protected override void Refresh()
        {
            string anim = !Online ? "off" : shownHeat > 0f || given > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        protected override string Describe()
        {
            if (Group == null) return ModStrings.NoCable;
            if (!Online) return ModStrings.Offline;
            string text = ModStrings.Online + "\n";
            if (shownHeat > 0f) return text + string.Format(ModStrings.GivesHeat, shownHeat.ToString("0.0"));
            if (!rooms.Exists(room => room > 0f)) return text + (cells.Count == 0 ? ModStrings.NoAirForHeat : ModStrings.TooHotHere);
            return text + ModStrings.NoHeat;
        }
    }

    public abstract class HeatConfig : IBuildingConfig
    {
        protected abstract int Range { get; }

        protected static BuildingDef CreateDef(string id, string anim, string[] materials)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, 1, anim, 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, materials, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, id);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Prioritizable.AddRef(go);
            // Always empty: every port has one.
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 0f;
            storage.showInUI = false;
            storage.showDescriptor = false;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);
        public override void DoPostConfigureComplete(GameObject go) => ShowRange(go);

        private void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-Range, -Range);
            range.RangeMax = new Vector2I(Range, Range);
        }
    }

    public class CoolerConfig : HeatConfig
    {
        public const string ID = "StorageNetworkCooler";
        protected override int Range => NetworkCooler.Range;

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = CreateDef(ID, "storagenetwork_cooler_kanim", new[] { "Steel" });
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.AddOrGet<NetworkCooler>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            base.DoPostConfigureComplete(go);
            go.AddOrGet<LogicOperationalController>();
        }
    }

    public class RadiatorConfig : HeatConfig
    {
        public const string ID = "StorageNetworkRadiator";
        protected override int Range => Radiator.Range;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_radiator_kanim", MATERIALS.REFINED_METALS);

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.AddOrGet<Radiator>();
        }
    }
}
