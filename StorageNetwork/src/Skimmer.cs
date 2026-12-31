using System.Collections.Generic;
using System.Linq;
using Klei;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Washes carbon dioxide out of the air like the game's own Carbon Skimmer, twice as fast. The water comes from the drives,
    /// and the polluted water goes there.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class CarbonSkimmer : StoragePort, IImporter, IExporter, ISingleSliderControl, ISim1000ms, IWorkWatts
    {
        /// <summary>At full speed, paid by the controller. The same per kilogram as the game's own, so less when there is little to wash out.</summary>
        public const float SkimWatts = 240f;
        /// <summary>kDTU per second at full speed.</summary>
        private const float Heat = 2f;
        /// <summary>Half a minute of water.</summary>
        private const float Buffer = CarbonWash.Speed * CarbonWash.Water * 30f;
        /// <summary>With more polluted water than this waiting, it stops until the drives have room.</summary>
        private const float MostDirty = 40f;
        public const int Range = 3;

        private static readonly Tag Water = SimHashes.Water.CreateTag(), Dirty = SimHashes.DirtyWater.CreateTag();
        private static readonly HashSet<Tag> Needs = new HashSet<Tag> { Water };

        /// <summary>What stays in the network of the water.</summary>
        [Serialize] private float reserve = 500f;

        private Operational operational;
        /// <summary>Kilograms washed out in the last second, and so far in this one.</summary>
        private float skimmed, counting;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        public float Watts => SkimWatts * Mathf.Clamp01(skimmed / CarbonWash.Speed);

        private float Stored => Storage.GetMassAvailable(Water);
        private bool Clogged => Storage.GetMassAvailable(Dirty) >= MostDirty;

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<CarbonSkimmer>();
            if (source != null) reserve = source.reserve;
        }

        protected override void Refresh()
        {
            string anim = !Online || !operational.IsOperational ? "off" : skimmed > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt)
        {
            skimmed = counting;
            counting = 0f;
            float gas = Online && operational.IsOperational && !Clogged ? CarbonWash.Request(Stored, dt) : 0f;
            if (gas <= 0f) return;
            List<int> cells = Surroundings.Find(Cell, Range, element => element.id == SimHashes.CarbonDioxide);
            float[] amounts = Network.Sweep(cells.ConvertAll(cell => (0, Grid.Mass[cell])), 0f, gas, gas, kind => 0f);
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] <= 0f) continue;
                int handle = Game.Instance.massConsumedCallbackManager.Add(OnSucked, null, "StorageNetworkSkimmer").index;
                SimMessages.ConsumeMass(cells[i], SimHashes.CarbonDioxide, amounts[i], 1, handle);
            }
        }

        private void OnSucked(Sim.MassConsumedCallback taken, object data)
        {
            float mass = taken.mass;
            if (mass <= 0f) return;
            if (this == null)
            {
                // Taken down in the meantime.
                SimMessages.AddRemoveSubstance(Cell, SimHashes.CarbonDioxide, CellEventLogger.Instance.ElementEmitted, mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount);
                return;
            }
            counting += mass;
            Storage.ConsumeAndGetDisease(Water, mass * CarbonWash.Water, out float used, out SimUtil.DiseaseInfo inWater, out float heat);
            if (used <= 0f) return;
            SimUtil.DiseaseInfo germs = SimUtil.CalculateFinalDiseaseInfo(inWater.idx, inWater.count, taken.diseaseIdx, taken.diseaseCount);
            Storage.AddLiquid(SimHashes.DirtyWater, used, (used * heat + mass * taken.temperature) / (used + mass), germs.idx, germs.count, do_disease_transfer: false);
            HandleVector<int>.Handle building = GameComps.StructureTemperatures.GetHandle(gameObject);
            if (building.IsValid()) GameComps.StructureTemperatures.ProduceEnergy(building, Heat * mass / CarbonWash.Speed,
                STRINGS.BUILDING.STATUSITEMS.OPERATINGENERGY.OPERATING, 1f);
        }

        private bool Spare => Group != null && Group.Drives.Sum(drive => ((Drive)drive).Storage.GetMassAvailable(Water)) > Mathf.Max(reserve, Network.Epsilon);

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, Needs, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (Stored <= Buffer / 2f && Spare) Machine.CollectNeed(Storage, Water, Buffer, wishes);
            return wishes;
        }

        protected override string Describe()
        {
            switch (State)
            {
                case PortState.NoCable: return ModStrings.NoCable;
                case PortState.Offline: return ModStrings.Offline;
                case PortState.NoDrive: return ModStrings.NoDriveFor(form);
            }
            string text = ModStrings.Online + "\n";
            if (!operational.IsOperational) return text + ModStrings.SwitchedOff;
            if (Clogged) return text + ModStrings.DirtyWaits;
            if (skimmed > 0f) return text + string.Format(ModStrings.Skims, GameUtil.GetFormattedMass(skimmed, GameUtil.TimeSlice.PerSecond));
            if (CarbonWash.Request(Stored, 1f) <= 0f && !Spare) return text + (reserve > 0f
                ? string.Format(ModStrings.TerrariumReserved, GameUtil.GetFormattedMass(reserve), Water.ProperName()) : string.Format(ModStrings.CraftLacks, Water.ProperName()));
            return text + ModStrings.NoCarbon;
        }

        public string SliderTitleKey => ModStrings.ReserveTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 20000f;
        public float GetSliderValue(int index) => reserve;
        public void SetSliderValue(float value, int index) => reserve = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.SkimmerTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.SkimmerTooltipKey);
    }

    public class SkimmerConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkSkimmer";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "storagenetwork_skimmer_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER1);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 150f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<CarbonSkimmer>().form = Form.Liquid;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            ShowRange(go);
        }

        private static void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-CarbonSkimmer.Range, -CarbonSkimmer.Range);
            range.RangeMax = new Vector2I(CarbonSkimmer.Range, CarbonSkimmer.Range);
        }
    }
}
