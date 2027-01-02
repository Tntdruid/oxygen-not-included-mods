using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>Works only when the story of the Ancient Specimen is done, which is what opens the game's own fossil mine.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class FossilMiner : NetworkMachine
    {
        private static readonly Operational.Flag Found = new Operational.Flag("storage_network_fossil", Operational.Flag.Type.Requirement);
        /// <summary>The large one and three small ones.</summary>
        private const int Sites = 4;

        private static QuestInstance Story => QuestManager.GetInstance(FossilDigSiteConfig.hashID, Db.Get().Quests.FossilHuntQuest);

        /// <summary>Also when the mine itself has been demolished since.</summary>
        public override bool Locked => !QuestManager.CheckState(FossilDigSiteConfig.hashID, Db.Get().Quests.FossilHuntQuest, Quest.State.Completed);

        protected override void Refresh()
        {
            GetComponent<Operational>().SetFlag(Found, !Locked);
            base.Refresh();
        }

        protected override string Describe()
        {
            if (!Locked) return base.Describe();
            QuestInstance story = Story;
            return string.Format(ModStrings.FossilLocked, story == null ? 0 : Mathf.RoundToInt(story.CurrentProgress * Sites), Sites);
        }
    }

    /// <summary>The price of the game's own mine at half its speed, since no duplicant has to work there.</summary>
    public class FossilMinerConfig : MachineConfig
    {
        public const string ID = "StorageNetworkFossilMiner";
        private const float Seconds = 160f, Diamond = 1f, Fossil = 100f;
        /// <summary>Kilograms of Diamond that stay in the network, until the player chooses something else.</summary>
        private const float Kept = 500f;

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_fossilminer_kanim", new[] { "Steel" }, 480f, 16f);

        protected override void AddPort(GameObject go) => go.AddOrGet<FossilMiner>();

        protected override void Configure(NetworkFabricator machine)
        {
            Tag diamond = SimHashes.Diamond.CreateTag();
            machine.gameObject.AddOrGet<KeepInNetwork>().SetUp(diamond, Kept, ModStrings.KeepSolidTitleKey);
            var needs = new[] { new ComplexRecipe.RecipeElement(diamond, Diamond) };
            var gives = new[]
            {
                new ComplexRecipe.RecipeElement(SimHashes.Fossil.CreateTag(), Fossil, ComplexRecipe.RecipeElement.TemperatureOperation.AverageTemperature, storeElement: true)
            };
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(ID, needs, gives), needs, gives)
            {
                time = Seconds,
                description = ModStrings.FossilRecipe,
                nameDisplay = ComplexRecipe.RecipeNameDisplay.Result,
                fabricators = new List<Tag> { ID }
            };
        }
    }
}
