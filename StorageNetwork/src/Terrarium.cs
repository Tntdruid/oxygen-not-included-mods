using System.Collections.Generic;
using System.Linq;
using Klei;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Ten of the game's own Algae Terrariums in one. Algae and water come from the drives, the polluted water goes there, and
    /// the oxygen goes into the room or, when chosen, into the drives too.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Terrarium : StoragePort, IImporter, IExporter, ISingleSliderControl, ISim1000ms, IWorkWatts
    {
        /// <summary>While it works, paid by the controller.</summary>
        public const float GrowWatts = 60f;
        /// <summary>Half a minute's worth.</summary>
        private const float AlgaeBuffer = AlgaeFarm.Speed * 30f, WaterBuffer = AlgaeBuffer * AlgaeFarm.Water;
        /// <summary>With more polluted water than this waiting, it stops until the drives have room.</summary>
        private const float MostDirty = 60f;
        /// <summary>The same for oxygen on its way to the drives.</summary>
        private const float MostOxygen = 10f;
        /// <summary>Kilograms of gas in the cell, the limit of the game's Oxygen Diffuser.</summary>
        private const float MostGas = 1.8f;
        /// <summary>The oxygen and the polluted water are never colder than this, as in the game.</summary>
        private const float Coldest = 303.15f;

        private static readonly Tag Algae = SimHashes.Algae.CreateTag(), Water = SimHashes.Water.CreateTag(), Dirty = SimHashes.DirtyWater.CreateTag(),
            Oxygen = SimHashes.Oxygen.CreateTag();
        private static readonly HashSet<Tag> Needs = new HashSet<Tag> { Algae, Water };

        /// <summary>What stays in the network of the algae, and of the water.</summary>
        [Serialize] private float reserve = 500f;

        /// <summary>For suit docks and the like, instead of for breathing.</summary>
        [Serialize] private bool intoNetwork;

        private Operational operational;
        private bool working;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        public float Watts => working ? GrowWatts : 0f;

        /// <summary>The upper half, where the oxygen comes out.</summary>
        private int Mouth => Grid.CellAbove(Cell);
        private bool Drowned => Grid.Element[Mouth].IsLiquid;
        private bool Stuffy => Grid.Element[Mouth].IsGas && Grid.Mass[Mouth] >= MostGas;
        private bool Clogged => Storage.GetMassAvailable(Dirty) >= MostDirty;
        private bool OxygenWaits => intoNetwork && Storage.GetMassAvailable(Oxygen) >= MostOxygen;
        private bool RoomIsFine => intoNetwork || (Grid.IsValidCell(Mouth) && !Drowned && !Stuffy);

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<Terrarium>();
            if (source == null) return;
            reserve = source.reserve;
            intoNetwork = source.intoNetwork;
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", intoNetwork ? ModStrings.OxygenToRoom : ModStrings.OxygenToNetwork, () => intoNetwork = !intoNetwork, Action.NumActions,
            null, null, null, intoNetwork ? ModStrings.OxygenToRoomTooltip : ModStrings.OxygenToNetworkTooltip));

        protected override void Refresh()
        {
            string anim = !Online ? "off" : working ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt)
        {
            float algae = Online && operational.IsOperational && RoomIsFine && !Clogged && !OxygenWaits
                ? AlgaeFarm.Request(Storage.GetMassAvailable(Algae), Storage.GetMassAvailable(Water), dt) : 0f;
            working = algae > 0f;
            if (!working) return;
            Storage.ConsumeAndGetDisease(Algae, algae, out float eaten, out SimUtil.DiseaseInfo onAlgae, out float algaeHeat);
            Storage.ConsumeAndGetDisease(Water, algae * AlgaeFarm.Water, out float drunk, out SimUtil.DiseaseInfo inWater, out float waterHeat);
            float mass = eaten + drunk;
            if (mass <= 0f) return;
            float temperature = Mathf.Max(Coldest, (eaten * algaeHeat + drunk * waterHeat) / mass);
            // All germs stay in the water.
            SimUtil.DiseaseInfo germs = SimUtil.CalculateFinalDiseaseInfo(onAlgae, inWater);
            Storage.AddLiquid(SimHashes.DirtyWater, mass * AlgaeFarm.DirtyShare, temperature, germs.idx, germs.count, do_disease_transfer: false);
            OxygenSource.Report(this, mass * AlgaeFarm.OxygenShare);
            if (intoNetwork) Storage.AddGasChunk(SimHashes.Oxygen, mass * AlgaeFarm.OxygenShare, temperature, byte.MaxValue, 0, keep_zero_mass: false, do_disease_transfer: false);
            else SimMessages.AddRemoveSubstance(Mouth, SimHashes.Oxygen, CellEventLogger.Instance.ElementEmitted, mass * AlgaeFarm.OxygenShare, temperature, byte.MaxValue, 0);
        }

        private bool Spare(Tag tag)
        {
            Group group = Group;
            return group != null && group.Drives.Sum(drive => ((Drive)drive).Storage.GetMassAvailable(tag)) > Mathf.Max(reserve, Network.Epsilon);
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, Needs, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (Storage.GetMassAvailable(Algae) <= AlgaeBuffer / 2f && Spare(Algae)) Machine.CollectNeed(Storage, Algae, AlgaeBuffer, wishes);
            if (Storage.GetMassAvailable(Water) <= WaterBuffer / 2f && Spare(Water)) Machine.CollectNeed(Storage, Water, WaterBuffer, wishes);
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
            if (working) return text + string.Format(intoNetwork ? ModStrings.MakesOxygenHere : ModStrings.MakesOxygen, GameUtil.GetFormattedMass(AlgaeFarm.Speed * AlgaeFarm.Oxygen, GameUtil.TimeSlice.PerSecond));
            if (Clogged) return text + ModStrings.DirtyWaits;
            if (OxygenWaits) return text + (Group.DrivesFor(Form.Gas).Count == 0 ? ModStrings.NoDriveFor(Form.Gas) : ModStrings.OxygenWaits);
            if (!intoNetwork && Drowned) return text + ModStrings.Drowned;
            if (!intoNetwork && Stuffy) return text + string.Format(ModStrings.AirEnough, GameUtil.GetFormattedMass(MostGas));
            string lacking = string.Join(", ", Needs.Where(tag => Storage.GetMassAvailable(tag) <= Network.Epsilon && !Spare(tag)).Select(tag => tag.ProperName()));
            if (lacking == "") return text + ModStrings.Fetching;
            return text + (reserve > 0f ? string.Format(ModStrings.TerrariumReserved, GameUtil.GetFormattedMass(reserve), lacking) : string.Format(ModStrings.CraftLacks, lacking));
        }

        public string SliderTitleKey => ModStrings.ReserveTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 20000f;
        public float GetSliderValue(int index) => reserve;
        public void SetSliderValue(float value, int index) => reserve = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.TerrariumTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.TerrariumTooltipKey);
    }

    public class TerrariumConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkTerrarium";

        /// <summary>Insulated, so that the water neither freezes nor boils on the way through.</summary>
        private static readonly List<Storage.StoredItemModifier> Closed = new List<Storage.StoredItemModifier>
        {
            Storage.StoredItemModifier.Hide, Storage.StoredItemModifier.Preserve, Storage.StoredItemModifier.Seal, Storage.StoredItemModifier.Insulate
        };

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 2, 2, "storagenetwork_terrarium_kanim", 30, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER0);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "HollowMetal";
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 250f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.SetDefaultStoredItemModifiers(Closed);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<Terrarium>().form = Form.Liquid;
            go.AddOrGet<OxygenSource>();
        }

        public override void DoPostConfigureComplete(GameObject go) => go.AddOrGet<LogicOperationalController>();
    }
}
