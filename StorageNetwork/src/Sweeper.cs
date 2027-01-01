using System.Collections.Generic;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>Sucks up the chosen liquids or gases in reach, and the network takes them from there.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public abstract class Sweeper : StoragePort, IImporter, ISim1000ms, IWorkWatts
    {
        public const int Range = 4;
        /// <summary>While it sucks, paid by the controller. The same as the game's Auto-Sweeper.</summary>
        public const float SweepWatts = 120f;

        /// <summary>Kilograms per second.</summary>
        protected abstract float Rate { get; }
        /// <summary>What stays in each tile.</summary>
        protected virtual float Leave => 0f;
        /// <summary>A tile with less is not worth the power.</summary>
        protected virtual float Least => 0f;
        /// <summary>It was taken down while it sucked.</summary>
        protected abstract void Release(Element element, Sim.MassConsumedCallback taken);

        private Operational operational;
        public float Watts => operational != null && operational.IsActive ? SweepWatts : 0f;
        private string shown;

        protected override bool NeedsBuilding => false;
        protected override string Describe() => Group != null && !operational.IsOperational ? DescribeTarget() + "\n" + ModStrings.SwitchedOff : base.Describe();

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            base.OnSpawn();
        }

        protected override void Refresh()
        {
            string anim = !Online || !operational.IsOperational ? "off" : operational.IsActive ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt) => operational.SetActive(operational.IsOperational && Online && Accepted.Count > 0
            && Group.DrivesFor(form).Count > 0 && Sweep(dt));

        private bool Sweep(float dt)
        {
            List<int> cells = Surroundings.Find(Cell, Range, element => (form == Form.Liquid ? element.IsLiquid : element.IsGas) && Accepted.Contains(element.tag));
            cells.RemoveAll(cell => Grid.Mass[cell] < Least);
            List<(int kind, float mass)> puddles = cells.ConvertAll(cell => (Grid.Element[cell].tag.GetHash(), Grid.Mass[cell]));
            float[] amounts = Network.Sweep(puddles, Leave, Rate * dt, Storage.capacityKg, Waiting);
            bool any = false;
            for (int i = 0; i < amounts.Length; i++)
            {
                if (amounts[i] <= 0f) continue;
                any = true;
                int handle = Game.Instance.massConsumedCallbackManager.Add(OnSucked, null, "StorageNetworkSweeper").index;
                // Radius 1 is the tile itself, as when a duplicant mops.
                SimMessages.ConsumeMass(cells[i], Grid.Element[cells[i]].id, amounts[i], 1, handle);
            }
            return any;
        }

        private float Waiting(int kind)
        {
            float mass = 0f;
            foreach (GameObject go in Storage.items)
                if (go != null && go.PrefabID().GetHash() == kind) mass += go.GetComponent<PrimaryElement>().Mass;
            return mass;
        }

        /// <summary>The simulation answers a moment later with what it really took.</summary>
        private void OnSucked(Sim.MassConsumedCallback taken, object data)
        {
            if (taken.mass <= 0f) return;
            Element element = ElementLoader.elements[taken.elemIdx];
            if (this == null) Release(element, taken);
            else Storage.AddElement(element.id, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount, do_disease_transfer: false);
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Storage, offers);
            return offers;
        }
    }

    /// <summary>The Auto-Sweeper's cousin for liquids.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class LiquidSweeper : Sweeper, ISingleSliderControl
    {
        public const float Speed = 5f;
        private const float MostLeft = 1000f;

        [Serialize] private float leave;

        protected override float Rate => Speed;
        protected override float Leave => leave;
        protected override string Idle => ModStrings.NoPuddles;
        protected override string DescribeTarget() => leave > 0f
            ? string.Format(ModStrings.SweepsDownTo, GameUtil.GetFormattedMass(leave)) : ModStrings.Sweeps;
        /// <summary>A bottle, as from the rest of its contents.</summary>
        protected override void Release(Element element, Sim.MassConsumedCallback taken) => LiquidSourceManager.Instance.CreateChunk(element, taken.mass,
            taken.temperature, taken.diseaseIdx, taken.diseaseCount, Grid.CellToPosCCC(Cell, Grid.SceneLayer.Ore));

        protected override void OnSpawn()
        {
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            base.OnSpawn();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<LiquidSweeper>();
            if (source != null) leave = source.leave;
        }

        public string SliderTitleKey => ModStrings.LeaveTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => MostLeft;
        public float GetSliderValue(int index) => leave;
        public void SetSliderValue(float value, int index) => leave = Mathf.Clamp(value, 0f, MostLeft);
        public string GetSliderTooltipKey(int index) => ModStrings.LeaveTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.LeaveTooltipKey);
    }

    /// <summary>Takes the chosen gases out of the air, and leaves the rest.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class AirPurifier : Sweeper
    {
        /// <summary>As much as a Gas Pump.</summary>
        public const float Speed = 0.5f;

        protected override float Rate => Speed;
        // Otherwise it would run for ever after the last traces.
        protected override float Least => 0.001f;
        protected override string Idle => ModStrings.NoBadAir;
        protected override string DescribeTarget() => ModStrings.PurifiesAir;
        protected override void Release(Element element, Sim.MassConsumedCallback taken) => SimMessages.AddRemoveSubstance(Cell, element.id,
            CellEventLogger.Instance.ElementEmitted, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount);
    }

    /// <summary>The Auto-Sweeper's cousin for everything that lies loose. It needs no buffer: the items go straight to the drives.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class ItemSweeper : StoragePort, IImporter, IWorkWatts
    {
        /// <summary>So that the picture and the power do not flicker with every item.</summary>
        private const float Busy = 3f;

        private Operational operational;
        private float busyUntil;
        private string shown;

        private bool Works => Online && operational != null && operational.IsOperational;
        public float Watts => Works && GameClock.Instance.GetTime() < busyUntil ? Sweeper.SweepWatts : 0f;

        protected override bool NeedsBuilding => false;
        protected override string Idle => ModStrings.NothingLoose;
        protected override string DescribeTarget() => ModStrings.SweepsItems;
        protected override string Describe() => Group != null && !operational.IsOperational ? DescribeTarget() + "\n" + ModStrings.SwitchedOff : base.Describe();

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            base.OnSpawn();
        }

        protected override void Refresh()
        {
            if (State == PortState.Working) busyUntil = GameClock.Instance.GetTime() + Busy;
            operational.SetActive(Watts > 0f);
            string anim = !Works ? "off" : Watts > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            if (Works && Accepted.Count > 0) Machine.CollectAround(Cell, Sweeper.Range, Accepted, offers);
            return offers;
        }
    }

    public class ItemSweeperConfig : SweeperConfig
    {
        public const string ID = "StorageNetworkItemSweeper";
        protected override Form Form => Form.Solid;
        protected override float Speed => 0f;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_sweeper_item_kanim");
        protected override StoragePort AddSweeper(GameObject go)
        {
            // Bottles lie on the floor too.
            go.GetComponent<Storage>().storageFilters = Items.WithFluids;
            return go.AddOrGet<ItemSweeper>();
        }
    }

    public class LiquidSweeperConfig : SweeperConfig
    {
        public const string ID = "StorageNetworkLiquidSweeper";
        protected override Form Form => Form.Liquid;
        protected override float Speed => LiquidSweeper.Speed;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_sweeper_liquid_kanim");
        protected override StoragePort AddSweeper(GameObject go) => go.AddOrGet<LiquidSweeper>();
    }

    public class AirPurifierConfig : SweeperConfig
    {
        public const string ID = "StorageNetworkAirPurifier";
        protected override Form Form => Form.Gas;
        protected override float Speed => AirPurifier.Speed;
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_airpurifier_kanim");
        protected override StoragePort AddSweeper(GameObject go) => go.AddOrGet<AirPurifier>();
    }

    public abstract class SweeperConfig : FluidConfig
    {
        protected abstract Form Form { get; }
        protected abstract float Speed { get; }
        protected abstract StoragePort AddSweeper(GameObject go);

        protected static BuildingDef CreateDef(string id, string anim)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 1, 1, anim, 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.SelfHeatKilowattsWhenActive = 1f;
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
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
            // Two seconds of work.
            AddStorage(go, Form, 2f * Speed);
            AddFilter(go);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            AddSweeper(go).form = Form;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            ShowRange(go);
            FilterPlan.AddTo(go);
        }

        private static void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-Sweeper.Range, -Sweeper.Range);
            range.RangeMax = new Vector2I(Sweeper.Range, Sweeper.Range);
        }
    }
}
