using System.Collections.Generic;
using System.Linq;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>Leaves some of each liquid in the network, since generators burn the same.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class PolymerPress : NetworkMachine, ISingleSliderControl
    {
        [Serialize] private float reserve = 500f;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopyReserve);
        }

        private void OnCopyReserve(object data)
        {
            var source = (data as GameObject)?.GetComponent<PolymerPress>();
            if (source != null) reserve = source.reserve;
        }

        protected override bool Reserved(Tag ingredient) => InNetwork(ingredient) <= reserve;

        protected override string Describe()
        {
            if (reserve <= 0f || !Online || Fabricator.CurrentWorkingOrder != null) return base.Describe();
            List<ComplexRecipe> queued = Queued().ToList();
            if (queued.Count == 0 || !queued.All(Reserves)) return base.Describe();
            return ModStrings.Online + "\n" + string.Format(ModStrings.TerrariumReserved, GameUtil.GetFormattedMass(reserve),
                string.Join(", ", queued.SelectMany(recipe => recipe.ingredients).Select(need => need.material.ProperName()).Distinct()));
        }

        public string SliderTitleKey => ModStrings.PressTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 20000f;
        public float GetSliderValue(int index) => reserve;
        public void SetSliderValue(float value, int index) => reserve = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.PressTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.PressTooltipKey);
    }

    /// <summary>The game's own press has no recipe, so this one has: the same amounts, speed, power and heat.</summary>
    public class PolymerPressConfig : MachineConfig
    {
        public const string ID = "StorageNetworkPress";
        /// <summary>One block of plastic of the game's own.</summary>
        private const float Seconds = 60f;

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_press_kanim", new[] { "Steel" }, 240f, 32.5f);

        protected override float Heated => 348.15f;

        protected override void AddPort(GameObject go) => go.AddOrGet<PolymerPress>();

        protected override void Configure(NetworkFabricator machine)
        {
            machine.gasTemperature = 473.15f;
            machine.mostGas = 5f;
            Tag[] liquids = ElementLoader.elements.Where(element => element.IsLiquid && !element.disabled && element.HasTag(GameTags.PlastifiableLiquid)).Select(element => element.tag).ToArray();
            var needs = new[] { new ComplexRecipe.RecipeElement(liquids, 5f / 6f * Seconds) };
            var gives = new[]
            {
                Product(SimHashes.Polypropylene, 0.5f), Product(SimHashes.Steam, 1f / 120f), Product(SimHashes.CarbonDioxide, 1f / 120f)
            };
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(ID, needs, gives), needs, gives)
            {
                time = Seconds,
                description = string.Format(ModStrings.PressRecipe, SimHashes.Petroleum.CreateTag().ProperName(), SimHashes.Polypropylene.CreateTag().ProperName()),
                nameDisplay = ComplexRecipe.RecipeNameDisplay.Result,
                fabricators = new List<Tag> { ID }
            };
        }

        private static ComplexRecipe.RecipeElement Product(SimHashes element, float perSecond) =>
            new ComplexRecipe.RecipeElement(element.CreateTag(), perSecond * Seconds, ComplexRecipe.RecipeElement.TemperatureOperation.Heated, storeElement: true);
    }
}
