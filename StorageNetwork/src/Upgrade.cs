using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Turns a building into another one where it stands. The new one is put in the place of the old, which hands over its
    /// contents and settings and leaves what it was made of.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public abstract class InPlaceUpgrade : KMonoBehaviour, ISim1000ms
    {
        /// <summary>The building it becomes.</summary>
        [SerializeField] public string next;
        /// <summary>What duplicants have brought. The game knows the first storage of a building as its own, so this is a later one.</summary>
        [SerializeField] public Storage parts;
        [Serialize] private bool upgrading;

        private FetchList2 errand;

        protected bool Upgrading => upgrading;
        /// <summary>The network it is on, or null.</summary>
        protected abstract Group Around { get; }
        protected abstract string Tooltip(BuildingDef def, string cost);
        protected virtual string StopTooltip => ModStrings.StopUpgradeTooltip;
        /// <summary>Gives the new building what this one has.</summary>
        protected abstract void HandOver(GameObject successor);

        private BuildingDef Next => Assets.GetBuildingDef(next);

        protected static void AddTo<T>(GameObject go, string next) where T : InPlaceUpgrade
        {
            if (next == null) return;
            Storage parts = go.AddComponent<Storage>();
            parts.capacityKg = 2000f;
            parts.showInUI = false;
            parts.showDescriptor = false;
            parts.allowItemRemoval = false;
            parts.allowSettingOnlyFetchMarkedItems = false;
            parts.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            var upgrade = go.AddOrGet<T>();
            upgrade.next = next;
            upgrade.parts = parts;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
        }

        protected override void OnCleanUp()
        {
            CallOff();
            base.OnCleanUp();
        }

        /// <summary>Material and kilograms.</summary>
        private IEnumerable<(Tag tag, float mass)> Costs()
        {
            BuildingDef def = Next;
            for (int i = 0; i < def.MaterialCategory.Length; i++) yield return (new Tag(def.MaterialCategory[i]), def.Mass[i]);
        }

        private static bool Researched(string id)
        {
            TechItem item = Db.Get().TechItems.TryGet(id);
            return item == null || item.IsComplete() || DebugHandler.InstantBuildMode;
        }

        private void OnMenu(object data)
        {
            BuildingDef def = Next;
            bool may = Researched(next);
            string cost = string.Join(" + ", Costs().Select(part => GameUtil.GetFormattedMass(part.mass) + " " + NetworkMonitor.NameOf(part.tag)));
            Game.Instance.userMenu.AddButton(gameObject, upgrading
                ? new KIconButtonMenu.ButtonInfo("action_cancel", ModStrings.StopUpgrade, () => Order(false), Action.NumActions, null, null, null, StopTooltip)
                : new KIconButtonMenu.ButtonInfo("action_repair", ModStrings.UpgradeBattery, () => Order(true), Action.NumActions, null, null, null,
                    may ? Tooltip(def, cost)
                        : string.Format(ModStrings.UpgradeNotResearched, def.Name), may));
        }

        private void Order(bool on)
        {
            upgrading = on;
            ShowStatus();
            if (!on)
            {
                CallOff();
                parts.DropAll();
            }
            Game.Instance.userMenu.Refresh(gameObject);
        }

        protected virtual void ShowStatus() { }

        private void CallOff()
        {
            errand?.Cancel("Storage Network");
            errand = null;
        }

        public void Sim1000ms(float dt)
        {
            if (!upgrading || GetComponent<Deconstructable>().IsMarkedForDeconstruction()) return;
            List<(Tag tag, float mass)> lacking = Costs().Select(part => (part.tag, Network.ToBring(part.mass, parts.GetMassAvailable(part.tag), InNetwork(part.tag))))
                .Where(part => part.Item2 > Network.Epsilon).ToList();
            if (lacking.Count == 0)
            {
                CallOff();
                Replace();
                return;
            }
            if (errand != null) return;
            errand = new FetchList2(parts, Db.Get().ChoreTypes.BuildFetch);
            foreach ((Tag tag, float mass) in lacking) errand.Add(tag, null, mass);
            errand.Submit(() => errand = null, check_storage_contents: false);
        }

        private IEnumerable<Storage> Supply()
        {
            Group group = Around;
            return group == null || !group.Online ? Enumerable.Empty<Storage>() : group.Drives.Select(other => ((Drive)other).Storage);
        }

        private float InNetwork(Tag tag) => Supply().Sum(storage => storage.GetMassAvailable(tag));

        /// <summary>Uses up what the next size is made of, and returns which materials it was.</summary>
        private List<Tag> Pay()
        {
            var used = new List<Tag>();
            foreach ((Tag tag, float mass) in Costs())
            {
                float left = mass;
                Tag material = Tag.Invalid;
                foreach (Storage storage in new[] { parts }.Concat(Supply()).ToList())
                {
                    float take = Mathf.Min(left, storage.GetMassAvailable(tag));
                    if (take <= 0f) continue;
                    if (!material.IsValid) material = storage.FindFirst(tag).PrefabID();
                    storage.ConsumeIgnoringDisease(tag, take);
                    left -= take;
                    if (left <= Network.Epsilon) break;
                }
                used.Add(material.IsValid ? material : tag);
            }
            return used;
        }

        private void Replace()
        {
            upgrading = false;
            bool selected = SelectTool.Instance != null && SelectTool.Instance.selected == GetComponent<KSelectable>();
            List<Tag> materials = Pay();
            parts.DropAll();
            var building = GetComponent<Building>();
            GameObject successor = Next.Build(Grid.PosToCell(building), building.Orientation, null, materials, GetComponent<PrimaryElement>().Temperature, true, GameClock.Instance.GetTime());
            // Otherwise it would first be ready in the next frame, and a save in between would have two buildings in one place.
            foreach (KMonoBehaviour part in successor.GetComponents<KMonoBehaviour>()) part.Spawn();
            HandOver(successor);
            PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building, successor.GetProperName(), successor.transform);
            if (selected) SelectTool.Instance.Select(successor.GetComponent<KSelectable>());
            GetComponent<Deconstructable>().ForceDestroyAndGetMaterials();
        }

        public string Describe() => !upgrading ? "" : "\n" + string.Join("\n", Costs().Select(part => string.Format(ModStrings.Upgrading,
            GameUtil.GetFormattedMass(Mathf.Min(part.mass, parts.GetMassAvailable(part.tag))), GameUtil.GetFormattedMass(part.mass), NetworkMonitor.NameOf(part.tag))))
            + "\n" + (errand == null ? ModStrings.PartsFromNetwork : ModStrings.PartsFromDuplicants);
    }

    /// <summary>A drive of the next size.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class DriveUpgrade : InPlaceUpgrade
    {
        private Drive drive;

        public static void AddTo(GameObject go, string next) => AddTo<DriveUpgrade>(go, next);

        protected override Group Around => drive.Group;
        protected override string Tooltip(BuildingDef def, string cost) =>
            string.Format(ModStrings.UpgradeDriveTooltip, def.Name, GameUtil.GetFormattedMass(def.BuildingComplete.GetComponent<Storage>().capacityKg), cost);

        protected override void OnSpawn()
        {
            drive = GetComponent<Drive>();
            base.OnSpawn();
        }

        private static double Holds(Storage storage) => storage.items.Where(go => go != null).Sum(go => (double)go.GetComponent<PrimaryElement>().Mass);

        protected override void HandOver(GameObject larger)
        {
            double before = Holds(drive.Storage);
            // The network must not put anything more in the old one.
            drive.Disconnect();
            larger.Trigger((int)GameHashes.CopySettings, gameObject);
            var successor = larger.GetComponent<Drive>();
            successor.TakeOver(drive);
            BuildingDef def = GetComponent<Building>().Def;
            string name = GetComponent<UserNameable>().savedName;
            if (STRINGS.UI.StripLinkFormatting(name) != STRINGS.UI.StripLinkFormatting(def.Name)) larger.GetComponent<UserNameable>().SetName(name);
            drive.Storage.Transfer(successor.Storage, hide_popups: true);
            Debug.Log($"[StorageNetwork] {def.PrefabID} became {next}: {before:0.###} kg before, {Holds(successor.Storage):0.###} kg after, {Holds(drive.Storage):0.###} kg left behind");
        }
    }

    /// <summary>One of the game's suit docks becomes ours, with its suit and what it holds for it.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class DockUpgrade : InPlaceUpgrade
    {
        private static StatusItem status;

        public static void AddTo(GameObject go, string next) => AddTo<DockUpgrade>(go, next);

        /// <summary>It is not a part of the network yet, but a cable may run through it.</summary>
        protected override Group Around
        {
            get
            {
                Network net = StorageWorld.Attach();
                return GetComponent<Building>().PlacementCells.Select(net.FindAt).FirstOrDefault(group => group != null);
            }
        }

        protected override string Tooltip(BuildingDef def, string cost) => string.Format(ModStrings.UpgradeDockTooltip, def.Name, cost);
        protected override string StopTooltip => ModStrings.StopUpgradeDockTooltip;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (status == null)
                status = new StatusItem("StorageNetworkDockUpgrade", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((DockUpgrade)data).Describe().Trim());
            ShowStatus();
        }

        protected override void ShowStatus()
        {
            var info = GetComponent<KSelectable>();
            if (Upgrading) info.AddStatusItem(status, this);
            else info.RemoveStatusItem(status);
        }

        protected override void HandOver(GameObject successor)
        {
            // Before the suit comes, or the game would not know that it may stay.
            successor.GetComponent<SuitLocker>().ConfigNoSuit();
            successor.Trigger((int)GameHashes.CopySettings, gameObject);
            GetComponent<Storage>().Transfer(successor.GetComponent<Storage>(), hide_popups: true);
        }
    }

    [HarmonyPatch(typeof(JetSuitLockerConfig), nameof(JetSuitLockerConfig.ConfigureBuildingTemplate))]
    public static class JetDockUpgradePatch
    {
        public static void Postfix(GameObject go) => DockUpgrade.AddTo(go, NetworkSuitDockConfig.ID);
    }

    [HarmonyPatch(typeof(SuitLockerConfig), nameof(SuitLockerConfig.ConfigureBuildingTemplate))]
    public static class AtmoDockUpgradePatch
    {
        public static void Postfix(GameObject go) => DockUpgrade.AddTo(go, NetworkAtmoSuitDockConfig.ID);
    }

    [HarmonyPatch(typeof(LeadSuitLockerConfig), nameof(LeadSuitLockerConfig.ConfigureBuildingTemplate))]
    public static class LeadDockUpgradePatch
    {
        public static void Postfix(GameObject go)
        {
            if (NetworkLeadSuitDockConfig.Available) DockUpgrade.AddTo(go, NetworkLeadSuitDockConfig.ID);
        }
    }
}
