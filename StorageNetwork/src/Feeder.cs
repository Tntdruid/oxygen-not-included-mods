using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// The game's Critter Feeder filled by the network: critters find it and eat from it as from any other. On request the eggs
    /// in its room go to the drives.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class CritterFeeder : StoragePort, IImporter, IExporter
    {
        /// <summary>Kilograms of each chosen kind that lie ready.</summary>
        private const float Ready = 100f;

        [Serialize] private bool takesEggs;

        protected override bool NeedsBuilding => false;
        protected override string Idle => ModStrings.FeederFull;
        protected override string DescribeTarget() => ModStrings.FeedsCritters + (takesEggs ? "\n" + ModStrings.TakesEggs : "");

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", takesEggs ? ModStrings.LeaveEggs : ModStrings.CollectEggs, () => takesEggs = !takesEggs, Action.NumActions,
            null, null, null, takesEggs ? ModStrings.LeaveEggsTooltip : ModStrings.CollectEggsTooltip));

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<CritterFeeder>();
            if (source != null) takesEggs = source.takesEggs;
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, Accepted, offers);
            CavityInfo room = takesEggs ? Game.Instance.roomProber.GetCavityForCell(Cell) : null;
            if (room == null) return offers;
            CollectEggs(room.eggs, offers);
            CollectEggs(room.fish_eggs, offers);
            return offers;
        }

        /// <summary>Not those in an incubator, or that a duplicant is on the way to fetch.</summary>
        private static void CollectEggs(List<KPrefabID> eggs, List<IOffer> offers)
        {
            foreach (KPrefabID egg in eggs)
                if (egg != null && egg.TryGetComponent(out Pickupable item) && item.storage == null && item.ReservedAmount <= 0f && !egg.HasTag(GameTags.StoredPrivate))
                    offers.Add(Machine.Piece(item));
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            if (Accepted.Count > 0) Machine.CollectRefills(Storage, Accepted, Ready, Group.Drives, wishes);
            return wishes;
        }
    }

    public class FeederConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkFeeder";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_feeder_kanim", 100, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER2, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.AudioCategory = "Metal";
            GeneratedBuildings.RegisterWithOverlay(OverlayScreen.SolidConveyorIDs, ID);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 2000f;
            storage.showInUI = true;
            storage.showDescriptor = false;
            storage.allowItemRemoval = false;
            storage.allowSettingOnlyFetchMarkedItems = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            var filter = go.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = prefab_tag;
            // The game's feeder makes this effect, which tames the critters faster.
            go.AddOrGet<CreatureFeeder>().effectId = "AteFromFeeder";
            go.AddOrGet<CritterFeeder>().form = Form.Solid;
        }

        public override void DoPostConfigureComplete(GameObject go) => FilterPlan.AddTo(go);
    }

    /// <summary>The list shows the critters and what each of them eats, as the game's own feeder finds out when all critters are known.</summary>
    [HarmonyPatch(typeof(CreatureFeederConfig), nameof(CreatureFeederConfig.ConfigurePost))]
    public static class FeederListPatch
    {
        public static void Postfix(BuildingDef def, HashSet<Tag> ___forbiddenTags)
        {
            List<Tag> critters = def.BuildingComplete.GetComponent<Storage>().storageFilters;
            BuildingDef ours = Assets.GetBuildingDef(FeederConfig.ID);
            if (ours == null) return;
            foreach (GameObject go in new[] { ours.BuildingComplete, ours.BuildingUnderConstruction })
            {
                go.GetComponent<Storage>().storageFilters = critters;
                // Living critters are prey, not feed.
                go.GetComponent<KPrefabID>().prefabInitFn += made =>
                {
                    foreach (Tag prey in ___forbiddenTags) made.GetComponent<TreeFilterable>().ForbiddenTags.Add(prey);
                };
            }
        }
    }
}
