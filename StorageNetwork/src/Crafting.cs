using System.Collections.Generic;
using System.Linq;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A machine of the game as the planner sees it.</summary>
    public sealed class Workshop : ICrafter
    {
        /// <summary>What goes in and out of a recipe. The same on all machines, and it never changes while the game runs.</summary>
        private sealed class Shape
        {
            public Craft Craft;
            public Tag[] Needs, Gives;
        }

        private static readonly Dictionary<ComplexRecipe, Shape> solid = new Dictionary<ComplexRecipe, Shape>(), withPipes = new Dictionary<ComplexRecipe, Shape>();
        private static readonly Dictionary<int, Tag> names = new Dictionary<int, Tag>();

        /// <summary>When another save has been loaded.</summary>
        public static void Forget() { solid.Clear(); withPipes.Clear(); }

        /// <summary>The item of a kind that is in some recipe.</summary>
        public static bool Name(int kind, out Tag tag) => names.TryGetValue(kind, out tag);
        public static Tag Name(int kind) => names[kind];

        private static Shape ShapeOf(ComplexRecipe recipe, bool piped)
        {
            Dictionary<ComplexRecipe, Shape> known = piped ? withPipes : solid;
            if (known.TryGetValue(recipe, out Shape shape)) return shape;
            var craft = new Craft { Source = recipe };
            foreach (ComplexRecipe.RecipeElement need in recipe.ingredients) craft.Need(Kind(need), Mass(need), piped ? Machine.FormOf(need.material) : Form.Solid);
            foreach (ComplexRecipe.RecipeElement give in recipe.results) craft.Give(Kind(give), Mass(give), piped ? Machine.FormOf(give.material) : Form.Solid);
            return known[recipe] = new Shape { Craft = craft, Needs = Machine.Solids(recipe.ingredients).ToArray(), Gives = Machine.Solids(recipe.results).ToArray() };
        }

        private readonly ComplexFabricator machine;
        private readonly Dictionary<int, float> waiting;

        public List<Craft> Crafts { get; } = new List<Craft>();

        public bool Ready { get; }

        /// <param name="chosen">What the exporter on the machine may bring; empty is everything.</param>
        /// <param name="piped">Liquids and gases go through the machine's own pipes, and not through the network.</param>
        /// <param name="marked">Only the material that is marked in the recipe window.</param>
        /// <param name="reserved">True for a recipe whose ingredients are to stay in the network for now.</param>
        /// <param name="locked">The machine waits for something the player has to do first.</param>
        public Workshop(ComplexFabricator machine, int cell, HashSet<Tag> chosen, bool piped = true, bool marked = false,
            System.Func<ComplexRecipe, bool> reserved = null, bool locked = false)
        {
            Ready = machine.GetComponent<Operational>().IsOperational;
            this.machine = machine;
            var products = new HashSet<Tag>();
            foreach (ComplexRecipe recipe in machine.GetRecipes())
            {
                if (!recipe.IsRequiredTechOrPOIUnlocked()) continue;
                Shape shape = ShapeOf(recipe, piped);
                if (chosen.Count > 0 && System.Array.Exists(shape.Needs, tag => !chosen.Contains(tag))) continue;
                Crafts.Add(new Craft(shape.Craft) { Barred = marked && !IsMarked(recipe), Locked = locked, Reserved = reserved != null && reserved(recipe) });
                if (piped) products.UnionWith(shape.Gives);
            }
            waiting = piped ? Machine.Products(cell, products) : Machine.Contents(machine.outStorage);
        }

        /// <summary>The game remembers the last choice for each recipe. Without one, or when it no longer exists, all materials are fine.</summary>
        private bool IsMarked(ComplexRecipe recipe) =>
            !machine.mostRecentRecipeSelectionByCategory.TryGetValue(recipe.recipeCategoryID, out string id) || id == null || id == recipe.id
            || !machine.GetRecipes().Any(other => other.id == id);

        private static int Kind(ComplexRecipe.RecipeElement element)
        {
            int kind = element.material.GetHash();
            names[kind] = element.material;
            return kind;
        }

        private static float Mass(ComplexRecipe.RecipeElement element) => element.amount * FetchChore.GetMassPerUnit(element.material);

        public int Queued(Craft craft) => machine.GetRecipeQueueCount((ComplexRecipe)craft.Source);
        public float Holds(int kind) => machine.inStorage.GetMassAvailable(names[kind]) + machine.buildStorage.GetMassAvailable(names[kind]);
        public float Waiting(int kind) => waiting.TryGetValue(kind, out float mass) ? mass : 0f;
        /// <summary>Terminals keep their goods for duplicants, and may have all there is of an ingredient. An endless queue gets nothing from them.</summary>
        public void FromTerminals(List<StorageTerminal> terminals, System.Func<int, float> drives)
        {
            if (!Ready) return;
            foreach (Craft craft in Crafts)
            {
                if (craft.Reserved || Queued(craft) <= 0) continue;
                foreach (KeyValuePair<int, float> gap in Planner.FromTerminals(craft, Holds, drives, kind => Kept(terminals, names[kind])))
                {
                    float missing = gap.Value;
                    foreach (StorageTerminal terminal in terminals)
                        foreach (GameObject item in terminal.Storage.items.ToList())
                            if (missing > Network.Epsilon && item != null && item.PrefabID() == names[gap.Key] && item.TryGetComponent(out Pickupable piece))
                                missing -= Goods.Move(piece, machine.inStorage, missing, missing);
                }
            }
        }

        public static float Kept(List<StorageTerminal> terminals, Tag tag) => terminals.Sum(terminal => terminal.Storage.GetMassAvailable(tag));

        public void Order(Craft craft, int batches) => machine.SetRecipeQueueCount((ComplexRecipe)craft.Source, Queued(craft) + batches);
    }

    /// <summary>Keeps the chosen items in stock by filling the queues of the machines on the network.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Autocrafter : StoragePort, ISingleSliderControl, ISim4000ms
    {
        private const float MinTarget = 1f, MaxTarget = 20000f;
        private static readonly HashSet<object> Nothing = new HashSet<object>();

        [Serialize] private float target = 100f;
        /// <summary>The target is for each duplicant.</summary>
        [Serialize] private bool perDuplicant;
        private int duplicants, eaters;
        private HashSet<object> involved = Nothing;
        private string report = "";

        protected override string Idle => report;
        protected override bool NeedsBuilding => false;
        protected override string DescribeTarget() => !perDuplicant ? string.Format(ModStrings.CraftTarget, GameUtil.GetFormattedMass(target))
            : string.Format(ModStrings.CraftTargetEach, GameUtil.GetFormattedMass(target), duplicants)
                + (eaters < duplicants ? "\n    " + string.Format(ModStrings.CraftEaters, eaters) : "");

        protected override void OnSpawn()
        {
            target = Mathf.Clamp(target, MinTarget, MaxTarget);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            base.OnSpawn();
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", perDuplicant ? ModStrings.FixedAmount : ModStrings.PerDuplicant, () =>
            {
                perDuplicant = !perDuplicant;
                Count();
                SliderTitlePatch.Refresh(this);
            }, Action.NumActions, null, null, null, perDuplicant ? ModStrings.FixedAmountTooltip : ModStrings.PerDuplicantTooltip));

        /// <summary>Those on the planetoids the network reaches, also in their rockets. Bionic ones do not eat.</summary>
        private void Count()
        {
            duplicants = eaters = 0;
            if (!perDuplicant || Group == null) return;
            var worlds = new HashSet<int>(Group.Ports.Cast<object>().Concat(Group.Drives).OfType<KMonoBehaviour>().Select(part => part.GetMyWorldId()));
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                WorldContainer world = minion.GetMyWorld();
                if (world == null || !(worlds.Contains(world.id) || (world.IsModuleInterior && worlds.Contains(world.ParentWorldId)))) continue;
                duplicants++;
                if (minion.model != GameTags.Minions.Models.Bionic) eaters++;
            }
        }

        private int For(Tag tag)
        {
            if (!perDuplicant) return 1;
            GameObject prefab = Assets.TryGetPrefab(tag);
            return prefab != null && prefab.TryGetComponent(out Edible _) ? eaters : duplicants;
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<Autocrafter>();
            if (source == null) return;
            target = source.target;
            perDuplicant = source.perDuplicant;
            Count();
        }

        public void Sim4000ms(float dt)
        {
            involved = Nothing;
            report = "";
            Count();
            if (!Online || Accepted.Count == 0) return;
            Group group = Group;
            List<ICrafter> machines = Workshops(group);
            List<StorageTerminal> terminals = group.Ports.OfType<StorageTerminal>().ToList();
            Tally<Tag> drives = Ledger.Together(group.Drives.Select(d => ((Drive)d).Storage)), kept = Ledger.Together(terminals.Select(t => t.Storage)),
                all = Ledger.Together(Machine.Stores(group));
            float In(Tally<Tag> some, int kind) => Workshop.Name(kind, out Tag tag) ? Ledger.Mass(some, tag) : 0f;
            float InDrives(int kind) => In(drives, kind);
            var planner = new Planner(machines, kind => InDrives(kind) + In(kept, kind));
            var lines = new List<string>();
            foreach (Tag tag in Accepted.OrderBy(PlainName))
            {
                float wanted = Planner.Goal(target, FetchChore.GetMassPerUnit(tag), For(tag));
                CraftState state = planner.Keep(tag.GetHash(), Ledger.Mass(all, tag) + StorageExporter.OnShelves(group, tag), wanted, out int lacking);
                if (state == CraftState.Stocked) continue;
                lines.Add("    " + tag.ProperName() + ": " + (state == CraftState.Making ? ModStrings.CraftMaking
                    : state == CraftState.NoRecipe ? ModStrings.CraftNoMachine
                    : string.Format(ModStrings.CraftLacks, Workshop.Name(lacking).ProperName())));
            }
            involved = planner.Involved(Accepted.Select(t => t.GetHash()));
            if (terminals.Count > 0)
                foreach (ICrafter machine in machines) ((Workshop)machine).FromTerminals(terminals, InDrives);
            const int most = 10;
            report = string.Format(ModStrings.CraftMachines, machines.Count);
            if (machines.Count == 0) report += "\n" + ModStrings.CraftHelp;
            else if (lines.Count == 0) report += "\n" + ModStrings.CraftDone;
            foreach (string line in lines.Take(most)) report += "\n" + line;
            if (lines.Count > most) report += "\n    " + string.Format(ModStrings.More, lines.Count - most);
        }

        private static readonly Dictionary<Tag, string> plainNames = new Dictionary<Tag, string>();
        private static string PlainName(Tag tag) => plainNames.TryGetValue(tag, out string name) ? name : plainNames[tag] = tag.ProperNameStripLink();

        /// <summary>The network's own machines, and others with an importer. Without one the products would never reach the network, and it would order for ever.</summary>
        private static List<ICrafter> Workshops(Group group)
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
                        machines[own.GetComponent<BuildingComplete>()] = new Workshop(own.Fabricator, own.Cell, new HashSet<Tag>(), piped: false, marked: own.OnlyMarked, reserved: own.Reserves,
                            locked: own.Locked);
                    continue;
                }
                if (!(port is StorageImporter importer)) continue;
                BuildingComplete building = Machine.At(importer.Cell);
                if (building == null || machines.ContainsKey(building)) continue;
                var machine = building.GetComponent<ComplexFabricator>();
                var button = building.GetComponent<BuildingEnabledButton>();
                if (machine == null || (button != null && !button.IsEnabled)) continue;
                machines[building] = new Workshop(machine, importer.Cell, chosen.TryGetValue(building, out HashSet<Tag> tags) ? tags : new HashSet<Tag>());
            }
            return machines.Values.ToList();
        }

        /// <summary>What the machines can make, by the categories of the list. Recipes that the game still hides are left out.</summary>
        public Dictionary<Tag, List<Tag>> Makes()
        {
            var made = new Dictionary<Tag, List<Tag>>();
            if (Group == null) return made;
            foreach (int kind in Planner.Products(Workshops(Group), craft => IsKnown((ComplexRecipe)craft.Source)))
            {
                GameObject prefab = Assets.TryGetPrefab(Workshop.Name(kind));
                if (prefab == null || prefab.HasTag(GameTags.DeprecatedContent)) continue;
                Tag category = DiscoveredResources.GetCategoryForEntity(prefab.GetComponent<KPrefabID>());
                if (!made.TryGetValue(category, out List<Tag> tags)) made[category] = tags = new List<Tag>();
                tags.Add(Workshop.Name(kind));
            }
            return made;
        }

        private static bool IsKnown(ComplexRecipe recipe) =>
            !recipe.RequiresAllIngredientsDiscovered || recipe.ingredients.All(need => DiscoveredResources.Instance.IsDiscovered(need.material));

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

        public string SliderTitleKey => perDuplicant ? ModStrings.CraftEachTitleKey : ModStrings.CraftTitleKey;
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
