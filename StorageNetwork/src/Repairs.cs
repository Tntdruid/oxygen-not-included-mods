using System.Collections.Generic;
using System.Linq;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>Has the worn suits in a network mended in its Network Workshops.</summary>
    public sealed class RepairDesk
    {
        public sealed class Repair
        {
            public Tag Worn;
            public string Suit;
            public ComplexRecipe Recipe;
            public NetworkMachine Machine;
        }

        private readonly StoragePort owner;
        private List<Repair> repairs = new List<Repair>();

        public RepairDesk(StoragePort owner) { this.owner = owner; }

        private Group Group => owner.Group;
        public int Count => repairs.Count;
        /// <summary>What keeps a worn suit in the drives from being repaired, or null.</summary>
        public string Lacking { get; private set; }

        public void Look()
        {
            Clear();
            repairs = Find();
        }

        public void Clear()
        {
            Lacking = null;
            repairs.Clear();
        }

        public Repair Of(Pickupable item) => repairs.Find(repair => repair.Worn == item.KPrefabID.PrefabTag);

        /// <summary>Everything the Network Workshops here can mend, once for each material it can be done with.</summary>
        private List<Repair> Find()
        {
            var found = new List<Repair>();
            if (Group == null || !Group.Online) return found;
            foreach (NetworkMachine machine in Group.Ports.OfType<NetworkMachine>())
                foreach (ComplexRecipe recipe in machine.Fabricator.GetRecipes())
                    foreach (ComplexRecipe.RecipeElement need in recipe.ingredients)
                        if (Assets.TryGetPrefab(need.material) is GameObject prefab && prefab.TryGetComponent(out RepairableEquipment _) && recipe.IsRequiredTechOrPOIUnlocked())
                            found.Add(new Repair { Worn = need.material, Suit = recipe.results[0].material.Name, Recipe = recipe, Machine = machine });
            return found;
        }

        private float InTerminals(Tag tag) => Group.Ports.OfType<StorageTerminal>().Sum(terminal => terminal.Storage.GetAmountAvailable(tag));

        private static IEnumerable<ComplexRecipe.RecipeElement> Materials(Repair way) => way.Recipe.ingredients.Where(need => need.material != way.Worn);

        private SuitPlan.Source Find(Repair way, ComplexRecipe.RecipeElement need) =>
            SuitPlan.Find(need.amount - PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT, way.Machine.InNetwork(need.material), InTerminals(need.material));

        /// <summary>Terminals keep their goods for duplicants, and may have all there is of a material.</summary>
        private void FromTerminals(Repair way, ComplexRecipe.RecipeElement need)
        {
            float missing = need.amount * FetchChore.GetMassPerUnit(need.material);
            foreach (StorageTerminal terminal in Group.Ports.OfType<StorageTerminal>())
                foreach (GameObject item in terminal.Storage.items.ToList())
                    if (missing > Network.Epsilon && item != null && item.HasTag(need.material) && item.TryGetComponent(out Pickupable piece))
                        missing -= Goods.Move(piece, way.Machine.Fabricator.inStorage, missing, missing);
        }

        /// <summary>One order for each worn suit in the network, but only with the materials there.</summary>
        public void Order()
        {
            foreach (IGrouping<Tag, Repair> ways in repairs.GroupBy(repair => repair.Worn))
            {
                float worn = ways.First().Machine.InNetwork(ways.Key);
                foreach (NetworkMachine machine in ways.Select(way => way.Machine).Distinct())
                    worn += machine.Fabricator.inStorage.GetAmountAvailable(ways.Key) + machine.Fabricator.buildStorage.GetAmountAvailable(ways.Key);
                if (worn < 0.5f) continue;
                int orders = SuitPlan.Orders(Mathf.RoundToInt(worn), ways.Select(way => way.Machine.Fabricator.GetRecipeQueueCount(way.Recipe)), ComplexFabricator.QUEUE_INFINITE);
                if (orders <= 0) continue;
                List<Repair> running = ways.Where(way => way.Machine.GetComponent<Operational>().IsOperational).ToList();
                Repair best = running.FirstOrDefault(way => Materials(way).All(need => Find(way, need) != SuitPlan.Source.None));
                if (best == null)
                {
                    Lacking = running.Count == 0 ? ModStrings.WorkshopStands : string.Format(ModStrings.RepairLacks, string.Join(" / ",
                        running.SelectMany(way => Materials(way).Where(need => Find(way, need) == SuitPlan.Source.None)).Select(need => need.material.ProperName()).Distinct()));
                    continue;
                }
                foreach (ComplexRecipe.RecipeElement need in Materials(best))
                    if (Find(best, need) == SuitPlan.Source.Terminals) FromTerminals(best, need);
                best.Machine.Fabricator.SetRecipeQueueCount(best.Recipe, best.Machine.Fabricator.GetRecipeQueueCount(best.Recipe) + 1);
            }
        }
    }
}
