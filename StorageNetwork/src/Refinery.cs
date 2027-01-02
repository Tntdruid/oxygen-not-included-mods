using System.Collections.Generic;
using System.Linq;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A machine that turns one liquid into others by itself, with a recipe for what the game's own does without one.</summary>
    public abstract class ConverterConfig : MachineConfig
    {
        private const float Seconds = 10f;

        protected abstract string Id { get; }
        /// <summary>It goes in, and out come the others, in kilograms per second.</summary>
        protected abstract (SimHashes element, float rate) Needs { get; }
        protected abstract (SimHashes element, float rate)[] Gives { get; }
        protected abstract string Recipe { get; }

        protected override void Configure(NetworkFabricator machine)
        {
            machine.startsByItself = true;
            machine.GetComponent<NetworkMachine>().form = Form.Liquid;
            Tag liquid = Needs.element.CreateTag();
            machine.gameObject.AddOrGet<KeepInNetwork>().liquid = liquid;
            var needs = new[] { new ComplexRecipe.RecipeElement(liquid, Needs.rate * Seconds) };
            ComplexRecipe.RecipeElement[] gives = Gives.Select(product => new ComplexRecipe.RecipeElement(product.element.CreateTag(), product.rate * Seconds,
                ComplexRecipe.RecipeElement.TemperatureOperation.Heated, storeElement: true)).ToArray();
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(Id, needs, gives), needs, gives)
            {
                time = Seconds,
                description = Recipe,
                nameDisplay = ComplexRecipe.RecipeNameDisplay.IngredientToResult,
                fabricators = new List<Tag> { Id }
            };
        }
    }

    /// <summary>The amounts, speed, power and heat of the game's own, which needs a duplicant.</summary>
    public class OilRefineryNetworkConfig : ConverterConfig
    {
        public const string ID = "StorageNetworkOilRefinery";

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_refinery_kanim", new[] { "Steel" }, 480f, 10f);

        protected override string Id => ID;
        protected override float Heated => 348.15f;
        protected override (SimHashes element, float rate) Needs => (SimHashes.CrudeOil, 10f);
        protected override (SimHashes element, float rate)[] Gives => new[] { (SimHashes.Petroleum, 5f), (SimHashes.Methane, 0.09f) };
        protected override string Recipe => ModStrings.RefineRecipe;

        protected override void Configure(NetworkFabricator machine)
        {
            base.Configure(machine);
            // The game's own lets all of its gas out, so a network without a Gas Drive can use this one too.
            machine.gasTemperature = Heated;
            machine.mostGas = 5f;
        }
    }

    /// <summary>Two of the game's own in one. No gas gets into the room, so it never stops for the pressure there.</summary>
    public class ElectrolyzerNetworkConfig : ConverterConfig
    {
        public const string ID = "StorageNetworkElectrolyzer";

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_electrolyzer_kanim", MATERIALS.REFINED_METALS, 240f, 2.5f);

        protected override string Id => ID;
        protected override float Heated => ElectrolyzerConfig.OXYGEN_TEMPERATURE;
        protected override (SimHashes element, float rate) Needs => (SimHashes.Water, 2f);
        protected override (SimHashes element, float rate)[] Gives => new[] { (SimHashes.Oxygen, 1.776f), (SimHashes.Hydrogen, 0.224f) };
        protected override string Recipe => ModStrings.SplitRecipe;

        protected override void Configure(NetworkFabricator machine)
        {
            base.Configure(machine);
            machine.gameObject.AddOrGet<OxygenSource>();
        }
    }
}
