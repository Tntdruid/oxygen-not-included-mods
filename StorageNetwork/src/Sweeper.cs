using System.Collections.Generic;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>The Auto-Sweeper's cousin for liquids: sucks up the chosen ones in reach, and the network takes them from there.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class LiquidSweeper : StoragePort, IImporter, ISingleSliderControl, ISim1000ms
    {
        public const int Range = 4;
        /// <summary>Kilograms per second.</summary>
        public const float Speed = 5f;
        private const float MostLeft = 1000f;

        /// <summary>What stays in each tile.</summary>
        [Serialize] private float leave;

        private Operational operational;
        private string shown;

        protected override bool NeedsBuilding => false;
        protected override string Idle => ModStrings.NoPuddles;
        protected override string DescribeTarget() => leave > 0f
            ? string.Format(ModStrings.SweepsDownTo, GameUtil.GetFormattedMass(leave)) : ModStrings.Sweeps;
        protected override string Describe() => Group != null && !operational.IsOperational ? DescribeTarget() + "\n" + ModStrings.SweeperOff : base.Describe();

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            base.OnSpawn();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<LiquidSweeper>();
            if (source != null) leave = source.leave;
        }

        protected override void Refresh()
        {
            string anim = !Online || !operational.IsOperational ? "off" : operational.IsActive ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        public void Sim1000ms(float dt) => operational.SetActive(operational.IsOperational && Online && Accepted.Count > 0
            && Group.DrivesFor(Form.Liquid).Count > 0 && Sweep(dt));

        private bool Sweep(float dt)
        {
            var cells = new List<int>();
            var puddles = new List<(int kind, float mass)>();
            Grid.CellToXY(Cell, out int x, out int y);
            byte world = Grid.WorldIdx[Cell];
            for (int cy = y - Range; cy <= y + Range; cy++)
                for (int cx = x - Range; cx <= x + Range; cx++)
                {
                    if (cx < 0 || cy < 0 || cx >= Grid.WidthInCells || cy >= Grid.HeightInCells) continue;
                    int cell = Grid.XYToCell(cx, cy);
                    if (Grid.WorldIdx[cell] != world) continue;
                    Element element = Grid.Element[cell];
                    // The same line of sight as the picture of the range.
                    if (!element.IsLiquid || !Accepted.Contains(element.tag) || !Grid.TestLineOfSight(x, y, cx, cy, Grid.IsSolidCell)) continue;
                    cells.Add(cell);
                    puddles.Add((element.tag.GetHash(), Grid.Mass[cell]));
                }
            float[] amounts = Network.Sweep(puddles, leave, Speed * dt, Storage.capacityKg, Waiting);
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
            // Taken down in the meantime: a bottle, as from the rest of its contents.
            if (this == null) LiquidSourceManager.Instance.CreateChunk(element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount,
                Grid.CellToPosCCC(Cell, Grid.SceneLayer.Ore));
            else Storage.AddElement(element.id, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount, do_disease_transfer: false);
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Storage, offers);
            return offers;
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

    public class LiquidSweeperConfig : FluidConfig
    {
        public const string ID = "StorageNetworkLiquidSweeper";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "storagenetwork_sweeper_liquid_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.Anywhere,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 120f;
            def.SelfHeatKilowattsWhenActive = 1f;
            def.PowerInputOffset = new CellOffset(0, 0);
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
            // Two seconds of work.
            AddStorage(go, Form.Liquid, 2f * LiquidSweeper.Speed);
            AddFilter(go);
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            go.AddOrGet<LiquidSweeper>().form = Form.Liquid;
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
            range.RangeMin = new Vector2I(-LiquidSweeper.Range, -LiquidSweeper.Range);
            range.RangeMax = new Vector2I(LiquidSweeper.Range, LiquidSweeper.Range);
        }
    }
}
