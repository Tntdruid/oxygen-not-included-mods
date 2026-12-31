using System.Collections.Generic;
using System.Linq;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A machine of the game as the planner sees it.</summary>
    public sealed class Workshop : ICrafter
    {
        private readonly ComplexFabricator machine;
        private readonly Dictionary<int, Tag> names;
        private readonly Dictionary<int, float> waiting;

        public List<Craft> Crafts { get; } = new List<Craft>();

        public bool Ready { get; }

        /// <param name="chosen">What the exporter on the machine may bring; empty is everything.</param>
        /// <param name="piped">Liquids and gases go through the machine's own pipes, and not through the network.</param>
        /// <param name="marked">Only the material that is marked in the recipe window.</param>
        public Workshop(ComplexFabricator machine, int cell, HashSet<Tag> chosen, Dictionary<int, Tag> names, bool piped = true, bool marked = false)
        {
            Ready = machine.GetComponent<Operational>().IsOperational;
            this.machine = machine;
            this.names = names;
            var products = new HashSet<Tag>();
            foreach (ComplexRecipe recipe in machine.GetRecipes())
            {
                if (!recipe.IsRequiredTechOrPOIUnlocked()) continue;
                if (chosen.Count > 0 && Machine.Solids(recipe.ingredients).Any(tag => !chosen.Contains(tag))) continue;
                var craft = new Craft { Source = recipe, Barred = marked && !IsMarked(recipe) };
                foreach (ComplexRecipe.RecipeElement need in recipe.ingredients) craft.Need(Kind(need), Mass(need), piped ? Machine.FormOf(need.material) : Form.Solid);
                foreach (ComplexRecipe.RecipeElement give in recipe.results) craft.Give(Kind(give), Mass(give), piped ? Machine.FormOf(give.material) : Form.Solid);
                Crafts.Add(craft);
                products.UnionWith(Machine.Solids(recipe.results));
            }
            waiting = piped ? Machine.Products(cell, products) : Machine.Contents(machine.outStorage);
        }

        /// <summary>The game remembers the last choice for each recipe. Without one, or when it no longer exists, all materials are fine.</summary>
        private bool IsMarked(ComplexRecipe recipe) =>
            !machine.mostRecentRecipeSelectionByCategory.TryGetValue(recipe.recipeCategoryID, out string id) || id == null || id == recipe.id
            || !machine.GetRecipes().Any(other => other.id == id);

        private int Kind(ComplexRecipe.RecipeElement element)
        {
            int kind = element.material.GetHash();
            names[kind] = element.material;
            return kind;
        }

        private static float Mass(ComplexRecipe.RecipeElement element) => element.amount * FetchChore.GetMassPerUnit(element.material);

        public int Queued(Craft craft) => machine.GetRecipeQueueCount((ComplexRecipe)craft.Source);
        public float Holds(int kind) => machine.inStorage.GetMassAvailable(names[kind]) + machine.buildStorage.GetMassAvailable(names[kind]);
        public float Waiting(int kind) => waiting.TryGetValue(kind, out float mass) ? mass : 0f;
        public void Order(Craft craft, int batches) => machine.SetRecipeQueueCount((ComplexRecipe)craft.Source, Queued(craft) + batches);
    }

    /// <summary>Keeps the chosen items in stock by filling the queues of the machines on the network.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Autocrafter : StoragePort, ISingleSliderControl, ISim4000ms
    {
        private const float MinTarget = 1f, MaxTarget = 10000f;
        private static readonly HashSet<object> Nothing = new HashSet<object>();

        [Serialize] private float target = 100f;
        private HashSet<object> involved = Nothing;
        private string report = "";

        protected override string Idle => report;
        protected override bool NeedsBuilding => false;
        protected override string DescribeTarget() => string.Format(ModStrings.CraftTarget, GameUtil.GetFormattedMass(target));

        protected override void OnSpawn()
        {
            target = Mathf.Clamp(target, MinTarget, MaxTarget);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            base.OnSpawn();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<Autocrafter>();
            if (source != null) target = source.target;
        }

        public void Sim4000ms(float dt)
        {
            involved = Nothing;
            report = "";
            if (!Online || Accepted.Count == 0) return;
            Group group = Group;
            var names = new Dictionary<int, Tag>();
            List<ICrafter> machines = Workshops(group, names);
            var planner = new Planner(machines, kind => names.TryGetValue(kind, out Tag tag) ? group.Drives.Sum(d => ((Drive)d).Storage.GetMassAvailable(tag)) : 0f);
            var lines = new List<string>();
            foreach (Tag tag in Accepted.OrderBy(t => t.ProperNameStripLink()))
            {
                float unit = FetchChore.GetMassPerUnit(tag);
                // Whole pieces, and at least one.
                float wanted = unit > 0f && unit != 1f ? Mathf.Max(1f, Mathf.Floor(target / unit + Network.Epsilon)) * unit : target;
                CraftState state = planner.Keep(tag.GetHash(), Machine.InStock(group, tag) + StorageExporter.OnShelves(group, tag), wanted, out int lacking);
                if (state == CraftState.Stocked) continue;
                lines.Add("    " + tag.ProperName() + ": " + (state == CraftState.Making ? ModStrings.CraftMaking
                    : state == CraftState.NoRecipe ? ModStrings.CraftNoMachine
                    : string.Format(ModStrings.CraftLacks, names[lacking].ProperName())));
            }
            involved = planner.Involved(Accepted.Select(t => t.GetHash()));
            const int most = 10;
            report = string.Format(ModStrings.CraftMachines, machines.Count);
            if (machines.Count == 0) report += "\n" + ModStrings.CraftHelp;
            else if (lines.Count == 0) report += "\n" + ModStrings.CraftDone;
            foreach (string line in lines.Take(most)) report += "\n" + line;
            if (lines.Count > most) report += "\n    " + string.Format(ModStrings.More, lines.Count - most);
        }

        /// <summary>The network's own machines, and others with an importer. Without one the products would never reach the network, and it would order for ever.</summary>
        private static List<ICrafter> Workshops(Group group, Dictionary<int, Tag> names)
        {
            var chosen = new Dictionary<BuildingComplete, HashSet<Tag>>();
            foreach (IPort port in group.Ports)
            {
                if (!(port is StorageExporter exporter)) continue;
                BuildingComplete building = Machine.At(exporter.Cell);
                if (building == null) continue;
                if (!chosen.TryGetValue(building, out HashSet<Tag> tags)) chosen[building] = tags = new HashSet<Tag>();
                tags.UnionWith(exporter.Accepted);
            }
            var machines = new Dictionary<BuildingComplete, ICrafter>();
            foreach (IPort port in group.Ports)
            {
                if (port is NetworkMachine own)
                {
                    if (own.GetComponent<BuildingEnabledButton>().IsEnabled)
                        machines[own.GetComponent<BuildingComplete>()] = new Workshop(own.Fabricator, own.Cell, new HashSet<Tag>(), names, piped: false, marked: own.OnlyMarked);
                    continue;
                }
                if (!(port is StorageImporter importer)) continue;
                BuildingComplete building = Machine.At(importer.Cell);
                if (building == null || machines.ContainsKey(building)) continue;
                var machine = building.GetComponent<ComplexFabricator>();
                var button = building.GetComponent<BuildingEnabledButton>();
                if (machine == null || (button != null && !button.IsEnabled)) continue;
                machines[building] = new Workshop(machine, importer.Cell, chosen.TryGetValue(building, out HashSet<Tag> tags) ? tags : new HashSet<Tag>(), names);
            }
            return machines.Values.ToList();
        }

        /// <summary>The recipes that the Autocrafters of a network use on this machine.</summary>
        private static IEnumerable<ComplexRecipe> Recipes(Group group, int cell)
        {
            ComplexFabricator machine = group == null ? null : Machine.At(cell)?.GetComponent<ComplexFabricator>();
            if (machine == null) yield break;
            foreach (IPort port in group.Ports)
                if (port is Autocrafter crafter && crafter.involved.Count > 0)
                    foreach (ComplexRecipe recipe in machine.GetRecipes())
                        if (crafter.involved.Contains(recipe)) yield return recipe;
        }

        public static HashSet<Tag> Ingredients(Group group, int cell) =>
            new HashSet<Tag>(Recipes(group, cell).SelectMany(r => Machine.Solids(r.ingredients)));

        public static HashSet<Tag> Products(Group group, int cell) =>
            new HashSet<Tag>(Recipes(group, cell).SelectMany(r => Machine.Solids(r.results)));

        public string SliderTitleKey => ModStrings.CraftTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => MinTarget;
        public float GetSliderMax(int index) => MaxTarget;
        public float GetSliderValue(int index) => target;
        public void SetSliderValue(float value, int index) => target = value;
        public string GetSliderTooltipKey(int index) => ModStrings.CraftTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.CraftTooltipKey);
    }
}
