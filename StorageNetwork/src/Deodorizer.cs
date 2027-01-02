using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Turns polluted oxygen into oxygen like the game's own Deodorizer, five times as fast. The sand comes from the drives,
    /// and the clay goes there.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Deodorizer : StoragePort, IImporter, IExporter, ISingleSliderControl, ISim1000ms, IWorkWatts
    {
        /// <summary>While it cleans, paid by the controller.</summary>
        public const float CleanWatts = 60f;
        /// <summary>kDTU per second at full speed, five times that of the game's own.</summary>
        private const float Heat = 3.125f;
        /// <summary>Half a minute of sand.</summary>
        public const float Buffer = 20f;
        /// <summary>With more clay than this waiting, it stops until the drives have room.</summary>
        private const float MostClay = 20f;
        public const int Range = 3;

        private static HashSet<Tag> filters;
        private static HashSet<Tag> Filters => filters ?? (filters = new HashSet<Tag>(
            ElementLoader.elements.Where(element => element.IsSolid && element.HasTag(GameTags.Filter)).Select(element => element.tag)));

        /// <summary>What stays in the network of each filter material.</summary>
        [Serialize] private float reserve = 500f;

        /// <summary>Kilograms of air cleaned in the last second, and so far in this one.</summary>
        private float cleaned, counting;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        public float Watts => cleaned > 0f ? CleanWatts : 0f;

        private float Sand => Storage.GetMassAvailable(GameTags.Filter);
        private float Clay => Storage.GetMassAvailable(SimHashes.Clay.CreateTag());

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<Deodorizer>();
            if (source != null) reserve = source.reserve;
        }

        protected override void Refresh()
        {
            string anim = !Online ? "off" : Watts > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt)
        {
            cleaned = counting;
            counting = 0f;
            float air = Online && Clay < MostClay ? CleanAir.Request(Sand, dt) : 0f;
            if (air <= 0f) return;
            List<int> cells = Surroundings.Find(Cell, Range, element => element.id == SimHashes.ContaminatedOxygen);
            float[] amounts = Network.Sweep(cells.ConvertAll(cell => (0, Grid.Mass[cell])), 0f, air, air, kind => 0f);
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] <= 0f) continue;
                int handle = Game.Instance.massConsumedCallbackManager.Add(OnSucked, null, "StorageNetworkDeodorizer").index;
                SimMessages.ConsumeMass(cells[i], SimHashes.ContaminatedOxygen, amounts[i], 1, handle);
            }
        }

        private void OnSucked(Sim.MassConsumedCallback taken, object data)
        {
            float mass = taken.mass;
            if (this == null)
            {
                // Taken down in the meantime.
                if (mass > 0f) SimMessages.AddRemoveSubstance(Cell, SimHashes.ContaminatedOxygen, CellEventLogger.Instance.ElementEmitted, mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount);
                return;
            }
            if (mass <= 0f) return;
            counting += mass;
            Storage.ConsumeIgnoringDisease(GameTags.Filter, mass * CleanAir.Sand);
            // The game's own shares: a quarter of the germs stay in the clay.
            int inClay = taken.diseaseCount / 4;
            Storage.AddOre(SimHashes.Clay, mass * CleanAir.Clay, taken.temperature, taken.diseaseIdx, inClay, do_disease_transfer: false);
            SimMessages.AddRemoveSubstance(Cell, SimHashes.Oxygen, CellEventLogger.Instance.ElementEmitted, mass * CleanAir.Oxygen,
                taken.temperature, taken.diseaseIdx, taken.diseaseCount - inClay);
            OxygenSource.Report(this, mass * CleanAir.Oxygen);
            HandleVector<int>.Handle building = GameComps.StructureTemperatures.GetHandle(gameObject);
            if (building.IsValid()) GameComps.StructureTemperatures.ProduceEnergy(building, Heat * mass / CleanAir.Speed,
                STRINGS.BUILDING.STATUSITEMS.OPERATINGENERGY.OPERATING, 1f);
        }

        /// <summary>The filter material there is most of above the limit, or an invalid tag.</summary>
        private Tag Best()
        {
            Group group = Group;
            Tag best = Tag.Invalid;
            float most = Mathf.Max(reserve, Network.Epsilon);
            if (group == null) return best;
            foreach (Tag tag in Machine.Stocked(group.DrivesFor(Form.Solid), Filters))
            {
                float mass = group.Drives.Sum(drive => ((Drive)drive).Storage.GetMassAvailable(tag));
                if (mass <= most) continue;
                most = mass;
                best = tag;
            }
            return best;
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, Filters, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (Sand > Buffer / 2f) return wishes;
            Tag best = Best();
            if (best.IsValid) Machine.CollectNeed(Storage, best, Buffer, wishes);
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
            if (Clay >= MostClay) return text + ModStrings.ClayWaits;
            if (cleaned > 0f) return text + string.Format(ModStrings.Cleans, GameUtil.GetFormattedMass(cleaned, GameUtil.TimeSlice.PerSecond));
            if (CleanAir.Request(Sand, 1f) <= 0f) return text + (reserve > 0f
                ? string.Format(ModStrings.SandReserved, GameUtil.GetFormattedMass(reserve)) : ModStrings.NoSand);
            return text + ModStrings.AirIsClean;
        }

        public string SliderTitleKey => ModStrings.ReserveTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 20000f;
        public float GetSliderValue(int index) => reserve;
        public void SetSliderValue(float value, int index) => reserve = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.SandTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.SandTooltipKey);
    }

    public class DeodorizerConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkDeodorizer";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "storagenetwork_deodorizer_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER0);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 100f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<Deodorizer>();
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);
        public override void DoPostConfigureComplete(GameObject go) => ShowRange(go);

        private static void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-Deodorizer.Range, -Deodorizer.Range);
            range.RangeMax = new Vector2I(Deodorizer.Range, Deodorizer.Range);
        }
    }
}
