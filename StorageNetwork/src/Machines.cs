using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// The network's end of a machine that needs neither duplicants nor pipes. The machine itself is the game's own, so its
    /// queue, recipe list and progress work as on any other.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkMachine : StoragePort, IImporter, IExporter
    {
        private static readonly Operational.Flag Connected = new Operational.Flag("storage_network_machine", Operational.Flag.Type.Requirement);
        /// <summary>With more than this waiting to get out, it stops until the drives have room.</summary>
        private const float MostWaiting = 500f;

        public NetworkFabricator Fabricator { get; private set; }

        /// <summary>An Autocrafter only uses the materials that are marked in the recipe window.</summary>
        [Serialize] private bool onlyMarked;
        public bool OnlyMarked => onlyMarked;
        /// <summary>It cannot work until the player has done something else first.</summary>
        public virtual bool Locked => false;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Fabricator = GetComponent<NetworkFabricator>();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // Only of use where a recipe can be made from different materials.
            if (Fabricator.GetRecipes().GroupBy(recipe => recipe.recipeCategoryID).Any(same => same.Count() > 1))
                Subscribe((int)GameHashes.RefreshUserMenu, OnMarkedMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnMarkedMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", onlyMarked ? ModStrings.AnyMaterial : ModStrings.MarkedMaterial, () => onlyMarked = !onlyMarked, Action.NumActions,
            null, null, null, onlyMarked ? ModStrings.AnyMaterialTooltip : ModStrings.MarkedMaterialTooltip));

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<NetworkMachine>();
            if (source == null) return;
            onlyMarked = source.onlyMarked;
            foreach (KeyValuePair<string, string> mark in source.Fabricator.mostRecentRecipeSelectionByCategory)
                Fabricator.mostRecentRecipeSelectionByCategory[mark.Key] = mark.Value;
        }

        // The machine plays its own animations.
        protected override void Refresh()
        {
            GetComponent<Operational>().SetFlag(Connected, Online && Fabricator.outStorage.MassStored() <= MostWaiting);
            ShowWaiting(!HoldsBack());
        }

        /// <summary>The red "Waiting For Materials" of the game is no use while the machine waits because the player wants it to.</summary>
        private void ShowWaiting(bool show)
        {
            if (!TryGetComponent(out ComplexFabricatorSM states) || states.waitingForMaterial_StatusItem != null == show) return;
            // The game shows nothing in this state without one, and only looks at it on the way in.
            states.waitingForMaterial_StatusItem = show ? Db.Get().BuildingStatusItems.FabricatorEmpty : null;
            if (states.smi.GetCurrentState() != states.smi.sm.idle.waitingForMaterial) return;
            states.smi.GoTo(states.smi.sm.idle.idleQueue);
            states.smi.GoTo(states.smi.sm.idle.waitingForMaterial);
        }

        /// <summary>It stands still only to leave something in the network.</summary>
        private bool HoldsBack()
        {
            if (!Online || Fabricator.CurrentWorkingOrder != null) return false;
            List<ComplexRecipe> queued = Queued().ToList();
            return queued.Count > 0 && queued.All(Reserves);
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Fabricator.outStorage, offers);
            // Ingredients of what is no longer queued. An ordinary machine drops them on the floor.
            var needed = new HashSet<Tag>(Queued().SelectMany(recipe => recipe.ingredients).Select(ingredient => ingredient.material));
            Machine.CollectReturns(Fabricator.inStorage, needed, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (GetComponent<Operational>().IsOperational) Machine.CollectIngredients(Fabricator, null, wishes, Reserved);
            return wishes;
        }

        /// <summary>How much of an ingredient is to stay in the network for other uses.</summary>
        protected virtual float Keeps(Tag ingredient) => TryGetComponent(out KeepInNetwork keep) ? keep.Of(ingredient) : 0f;

        /// <summary>True when what there is of an ingredient is to stay in the network for now.</summary>
        private bool Reserved(Tag ingredient)
        {
            float keeps = Keeps(ingredient);
            return keeps > 0f && InNetwork(ingredient) <= keeps;
        }

        public bool Reserves(ComplexRecipe recipe) => recipe.ingredients.Any(need => Reserved(need.material));

        protected IEnumerable<ComplexRecipe> Queued() => Fabricator.GetRecipes().Where(Fabricator.IsRecipeQueued);

        protected override string Describe()
        {
            switch (State)
            {
                case PortState.NoCable: return ModStrings.NoCable;
                case PortState.Offline: return ModStrings.Offline;
                case PortState.NoDrive: return ModStrings.NoDriveFor(form);
            }
            if (Fabricator.outStorage.MassStored() > MostWaiting) return ModStrings.ProductsWait;
            if (HoldsBack())
            {
                List<Tag> kept = Queued().SelectMany(recipe => recipe.ingredients).Select(need => need.material).Distinct().Where(Reserved).ToList();
                return ModStrings.Online + "\n" + string.Format(ModStrings.TerrariumReserved, GameUtil.GetFormattedMass(Keeps(kept[0])), string.Join(", ", kept.Select(tag => tag.ProperName())));
            }
            List<Tag> lacking = Fabricator.CurrentWorkingOrder == null ? Lacking() : null;
            return ModStrings.Online + (onlyMarked ? "\n" + ModStrings.UsesMarked : "") + (lacking == null || lacking.Count == 0 ? "" : "\n" + string.Format(ModStrings.CraftLacks,
                string.Join(", ", lacking.Select(tag => tag.ProperName()))));
        }

        /// <summary>What stands in the way of the queued recipe that is closest to being possible.</summary>
        private List<Tag> Lacking()
        {
            List<Tag> fewest = null;
            foreach (ComplexRecipe recipe in Queued())
            {
                List<Tag> lacking = recipe.ingredients.Where(need => Fabricator.inStorage.GetAmountAvailable(need.material) + InNetwork(need.material)
                    < need.amount - PICKUPABLETUNING.MINIMUM_PICKABLE_AMOUNT).Select(need => need.material).ToList();
                if (fewest == null || lacking.Count < fewest.Count) fewest = lacking;
            }
            return fewest;
        }

        /// <summary>In the units of a recipe: pieces, or kilograms.</summary>
        public float InNetwork(Tag tag)
        {
            Group group = Group;
            if (group == null) return 0f;
            float unit = FetchChore.GetMassPerUnit(tag);
            return Ledger.InDrives(group.Drives, tag) / (unit > 0f ? unit : 1f);
        }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkFabricator : ComplexFabricator, IGameObjectEffectDescriptor
    {
        [SerializeField] public bool killsGerms;
        /// <summary>A new one starts at once with every recipe in an endless queue.</summary>
        [SerializeField] public bool startsByItself;
        /// <summary>Kelvin. Steam would condense at the temperature of the other products. 0 leaves it alone.</summary>
        [SerializeField] public float gasTemperature;
        /// <summary>Kilograms of each gas that wait for room in the drives. The rest goes into the room. 0 keeps all of it.</summary>
        [SerializeField] public float mostGas;
        [Serialize] private bool started;

        /// <summary>True the first time only, so a queue that the player has emptied stays empty.</summary>
        public bool TakeStart()
        {
            bool start = startsByItself && !started;
            started = true;
            return start;
        }

        protected override List<GameObject> SpawnOrderProduct(ComplexRecipe recipe)
        {
            List<GameObject> products;
            QuietPatch.Quiet = true;
            try { products = base.SpawnOrderProduct(recipe); }
            finally { QuietPatch.Quiet = false; }
            foreach (ComplexRecipe.RecipeElement result in recipe.results)
                if (result.material == SimHashes.Oxygen.CreateTag()) OxygenSource.Report(this, result.amount);
            // Not the products themselves: they may already be part of a pile.
            if (killsGerms)
                foreach (GameObject go in outStorage.items)
                    if (go != null && go.TryGetComponent(out PrimaryElement element)) element.ModifyDiseaseCount(-element.DiseaseCount, "StorageNetwork");
            if (gasTemperature > 0f) TendGases(recipe);
            return products;
        }

        private void TendGases(ComplexRecipe recipe)
        {
            foreach (GameObject go in outStorage.items)
                if (go != null && go.TryGetComponent(out PrimaryElement gas) && gas.Element.IsGas) gas.Temperature = gasTemperature;
            foreach (ComplexRecipe.RecipeElement result in recipe.results)
            {
                Element element = ElementLoader.GetElement(result.material);
                if (element == null || !element.IsGas) continue;
                float spill = outStorage.GetMassAvailable(element.tag) - mostGas;
                if (mostGas <= 0f || spill <= 0f) continue;
                outStorage.ConsumeIgnoringDisease(element.tag, spill);
                SimMessages.AddRemoveSubstance(Grid.PosToCell(this), element.id, CellEventLogger.Instance.ElementEmitted, spill, gasTemperature, byte.MaxValue, 0);
            }
        }
    }

    /// <summary>The network brings the ingredients, so there is nothing for duplicants to fetch, and nothing is dropped.</summary>
    [HarmonyPatch]
    public static class NoDeliveriesPatch
    {
        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ComplexFabricator), "UpdateFetches");
            yield return AccessTools.Method(typeof(ComplexFabricator), "UpdateMaterialNeeds");
            yield return AccessTools.Method(typeof(ComplexFabricator), "DropExcessIngredients");
        }

        public static bool Prefix(ComplexFabricator __instance) => !(__instance is NetworkFabricator);
    }

    /// <summary>No floating text when the network's machines finish something: they never stop, so it would hang there all the time.</summary>
    [HarmonyPatch(typeof(PopFXManager), nameof(PopFXManager.SpawnFX), typeof(Sprite), typeof(Sprite), typeof(string), typeof(Transform), typeof(Vector3),
        typeof(float), typeof(bool), typeof(bool), typeof(bool))]
    public static class QuietPatch
    {
        public static bool Quiet;

        public static bool Prefix() => !Quiet;
    }

    [HarmonyPatch(typeof(ComplexFabricator), "InitRecipeQueueCount")]
    public static class StartQueuePatch
    {
        public static void Postfix(ComplexFabricator __instance, Dictionary<string, int> ___recipeQueueCounts)
        {
            if (!(__instance is NetworkFabricator machine) || !machine.TakeStart()) return;
            foreach (ComplexRecipe recipe in machine.GetRecipes()) ___recipeQueueCounts[recipe.id] = ComplexFabricator.QUEUE_INFINITE;
        }
    }

    /// <summary>The recipes of the game's machines, with those that other mods have added, can be made in ours too.</summary>
    [HarmonyPatch(typeof(ComplexRecipeManager), nameof(ComplexRecipeManager.PostProcess))]
    public static class BorrowRecipesPatch
    {
        public static void Prefix(ComplexRecipeManager __instance)
        {
            foreach (ComplexRecipe recipe in __instance.preProcessRecipes)
            {
                if (recipe.fabricators == null) continue;
                foreach (KeyValuePair<string, string[]> machine in MachineConfig.Borrowed)
                    if (!recipe.fabricators.Contains(machine.Key) && recipe.fabricators.Any(tag => System.Array.IndexOf(machine.Value, tag.Name) >= 0))
                        recipe.fabricators.Add(machine.Key);
            }
        }
    }

    /// <summary>
    /// The recipe screens count what duplicants can fetch, which leaves out all liquids. For our machines they count what is
    /// in the drives too.
    /// </summary>
    [HarmonyPatch]
    public static class RecipeStockScopePatch
    {
        public static NetworkMachine Shown { get; private set; }

        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SelectedRecipeQueueScreen), "AutoSelectBestRecipeInCategory");
            yield return AccessTools.Method(typeof(SelectedRecipeQueueScreen), "GetIngredientDescription");
            yield return AccessTools.Method(typeof(ComplexFabricatorSideScreen), "HasAnyRecipeRequirements");
            yield return AccessTools.Method(typeof(ComplexFabricatorSideScreen), "HasAllRecipeRequirements");
        }

        private static readonly AccessTools.FieldRef<SelectedRecipeQueueScreen, ComplexFabricator> QueueTarget =
            AccessTools.FieldRefAccess<SelectedRecipeQueueScreen, ComplexFabricator>("target");
        private static readonly AccessTools.FieldRef<ComplexFabricatorSideScreen, ComplexFabricator> ListTarget =
            AccessTools.FieldRefAccess<ComplexFabricatorSideScreen, ComplexFabricator>("targetFab");

        public static void Prefix(object __instance)
        {
            ComplexFabricator target = __instance is SelectedRecipeQueueScreen queue ? QueueTarget(queue) : ListTarget((ComplexFabricatorSideScreen)__instance);
            Shown = target == null ? null : target.GetComponent<NetworkMachine>();
        }

        public static void Finalizer() => Shown = null;
    }

    [HarmonyPatch]
    public static class RecipeStockPatch
    {
        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(WorldInventory), nameof(WorldInventory.GetAmount));
            yield return AccessTools.Method(typeof(WorldInventory), nameof(WorldInventory.GetAmountWithoutTag));
        }

        public static void Postfix(Tag tag, ref float __result)
        {
            NetworkMachine machine = RecipeStockScopePatch.Shown;
            if (machine != null) __result = Mathf.Max(__result, machine.InNetwork(tag));
        }
    }

    public abstract class MachineConfig : IBuildingConfig
    {
        /// <summary>Our machines, and the game's machines whose recipes they make.</summary>
        public static readonly Dictionary<string, string[]> Borrowed = new Dictionary<string, string[]>
        {
            [SmelterConfig.ID] = new[] { "MetalRefinery", "Kiln" },
            [CrusherConfig.ID] = new[] { "RockCrusher" },
            [KitchenConfig.ID] = new[] { "MicrobeMusher", "CookingStation", "GourmetCookingStation", "Deepfryer" },
            [WorkshopConfig.ID] = new[] { "ClothingFabricator", "SuitFabricator", "Apothecary", "CraftingTable" }
        };

        /// <summary>Insulated, so that nothing leaks heat, melts or evaporates on the way through.</summary>
        private static readonly List<Storage.StoredItemModifier> Closed = new List<Storage.StoredItemModifier>
        {
            Storage.StoredItemModifier.Hide, Storage.StoredItemModifier.Preserve, Storage.StoredItemModifier.Seal, Storage.StoredItemModifier.Insulate
        };

        protected static BuildingDef CreateDef(string id, string anim, string[] materials, float watts, float heat)
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(id, 2, 2, anim, 30, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, materials, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER3);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = watts;
            def.SelfHeatKilowattsWhenActive = heat;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            def.Floodable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "HollowMetal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, id);
            return def;
        }

        /// <summary>The temperature of cooked food, or of what comes out of a kiln.</summary>
        protected virtual float Heated => 353.15f;

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.IndustrialMachinery);
            Prioritizable.AddRef(go);
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            var machine = go.AddOrGet<NetworkFabricator>();
            machine.heatedTemperature = Heated;
            machine.duplicantOperated = false;
            machine.showProgressBar = true;
            machine.storeProduced = true;
            machine.sideScreenStyle = ComplexFabricatorSideScreen.StyleSetting.ListQueueHybrid;
            BuildingTemplates.CreateComplexFabricatorStorage(go, machine);
            foreach (Storage storage in new[] { machine.inStorage, machine.buildStorage, machine.outStorage }) storage.SetDefaultStoredItemModifiers(Closed);
            go.AddOrGet<CopyBuildingSettings>();
            AddPort(go);
            Configure(machine);
        }

        protected virtual void AddPort(GameObject go) => go.AddOrGet<NetworkMachine>();

        protected virtual void Configure(NetworkFabricator machine) { }

        public override void DoPostConfigureComplete(GameObject go) => go.AddOrGet<LogicOperationalController>();
    }

    public class SmelterConfig : MachineConfig
    {
        public const string ID = "StorageNetworkSmelter";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_smelter_kanim", new[] { "Steel" }, 1600f, 32f);
    }

    public class CrusherConfig : MachineConfig
    {
        public const string ID = "StorageNetworkCrusher";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_crusher_kanim", MATERIALS.REFINED_METALS, 480f, 16f);
    }

    public class KitchenConfig : MachineConfig
    {
        public const string ID = "StorageNetworkKitchen";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_kitchen_kanim", new[] { "Steel" }, 480f, 4f);
        protected override float Heated => 368.15f;
        protected override void Configure(NetworkFabricator machine) => machine.killsGerms = true;
    }

    public class WorkshopConfig : MachineConfig
    {
        public const string ID = "StorageNetworkWorkshop";
        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_workshop_kanim", new[] { "Steel" }, 480f, 4f);
    }

    /// <summary>The game's own sieve has no recipe, so this one has: the same amounts, twice as fast.</summary>
    public class PurifierConfig : MachineConfig
    {
        public const string ID = "StorageNetworkPurifier";
        private const float Water = 100f;

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_purifier_kanim", MATERIALS.REFINED_METALS, 240f, 8f);

        protected override void Configure(NetworkFabricator machine)
        {
            machine.startsByItself = true;
            machine.gameObject.AddOrGet<KeepInNetwork>().liquid = SimHashes.DirtyWater.CreateTag();
            Tag[] filters = ElementLoader.elements.Where(element => element.IsSolid && element.HasTag(GameTags.Filter)).Select(element => element.tag).ToArray();
            var needs = new[]
            {
                new ComplexRecipe.RecipeElement(SimHashes.DirtyWater.CreateTag(), Water),
                new ComplexRecipe.RecipeElement(filters, Water / 5f)
            };
            var gives = new[]
            {
                new ComplexRecipe.RecipeElement(SimHashes.Water.CreateTag(), Water, ComplexRecipe.RecipeElement.TemperatureOperation.AverageTemperature, storeElement: true),
                new ComplexRecipe.RecipeElement(SimHashes.ToxicSand.CreateTag(), Water / 25f, ComplexRecipe.RecipeElement.TemperatureOperation.AverageTemperature, storeElement: true)
            };
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(ID, needs, gives), needs, gives)
            {
                time = Water / 10f,
                description = ModStrings.PurifyRecipe,
                nameDisplay = ComplexRecipe.RecipeNameDisplay.IngredientToResult,
                fabricators = new List<Tag> { ID }
            };
        }
    }

    /// <summary>
    /// Stands on an oil reservoir like the game's own oil well, with its price, size, picture and amounts. The gas goes to
    /// the network too, so no pressure builds up for duplicants to release.
    /// </summary>
    public class OilWellNetworkConfig : MachineConfig
    {
        public const string ID = "StorageNetworkOilWell";
        private const float Seconds = 10f;

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 4, 4, "geyser_oil_cap_kanim", 100, 120f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.BuildingAttachPoint,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER2);
            BuildingTemplates.CreateElectricalBuildingDef(def);
            def.AttachmentSlotTag = GameTags.OilWell;
            def.ObjectLayer = ObjectLayer.AttachableBuilding;
            def.SceneLayer = Grid.SceneLayer.BuildingFront;
            def.EnergyConsumptionWhenActive = 240f;
            def.SelfHeatKilowattsWhenActive = 2f;
            def.PowerInputOffset = new CellOffset(1, 1);
            def.OverheatTemperature = 2273.15f;
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            def.Floodable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        protected override float Heated => 363.15f;

        protected override void Configure(NetworkFabricator machine)
        {
            machine.startsByItself = true;
            machine.GetComponent<NetworkMachine>().form = Form.Liquid;
            machine.gameObject.AddOrGet<KeepInNetwork>().liquid = SimHashes.Water.CreateTag();
            var needs = new[] { new ComplexRecipe.RecipeElement(SimHashes.Water.CreateTag(), 1f * Seconds) };
            var gives = new[]
            {
                new ComplexRecipe.RecipeElement(SimHashes.CrudeOil.CreateTag(), 10f / 3f * Seconds, ComplexRecipe.RecipeElement.TemperatureOperation.Heated, storeElement: true),
                new ComplexRecipe.RecipeElement(SimHashes.Methane.CreateTag(), 1f / 30f * Seconds, ComplexRecipe.RecipeElement.TemperatureOperation.Heated, storeElement: true)
            };
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(ID, needs, gives), needs, gives)
            {
                time = Seconds,
                description = ModStrings.OilRecipe,
                nameDisplay = ComplexRecipe.RecipeNameDisplay.IngredientToResult,
                fabricators = new List<Tag> { ID }
            };
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            base.DoPostConfigureComplete(go);
            // The place of the pressure gauge, which this one does not have.
            go.GetComponent<KPrefabID>().prefabSpawnFn += well => well.GetComponent<KBatchedAnimController>().SetSymbolVisiblity("meter_target", false);
        }
    }
}
