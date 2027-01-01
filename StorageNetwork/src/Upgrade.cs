using System.Collections.Generic;
using System.Linq;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Turns a drive into the next size where it stands. The sizes are different buildings, so the new one is put in the place
    /// of the old, which hands over its contents and settings and leaves what it was made of.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class DriveUpgrade : KMonoBehaviour, ISim1000ms
    {
        /// <summary>The building of the next size.</summary>
        [SerializeField] public string next;
        /// <summary>What duplicants have brought. The game knows the first storage of a building as its own, which is the drive's.</summary>
        [SerializeField] public Storage parts;
        [Serialize] private bool upgrading;

        private Drive drive;
        private FetchList2 errand;

        private BuildingDef Next => Assets.GetBuildingDef(next);

        public static void AddTo(GameObject go, string next)
        {
            if (next == null) return;
            Storage parts = go.AddComponent<Storage>();
            parts.capacityKg = 2000f;
            parts.showInUI = false;
            parts.showDescriptor = false;
            parts.allowItemRemoval = false;
            parts.allowSettingOnlyFetchMarkedItems = false;
            parts.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            var upgrade = go.AddOrGet<DriveUpgrade>();
            upgrade.next = next;
            upgrade.parts = parts;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            drive = GetComponent<Drive>();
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
                ? new KIconButtonMenu.ButtonInfo("action_cancel", ModStrings.StopUpgrade, () => Order(false), Action.NumActions, null, null, null, ModStrings.StopUpgradeTooltip)
                : new KIconButtonMenu.ButtonInfo("action_repair", ModStrings.UpgradeBattery, () => Order(true), Action.NumActions, null, null, null,
                    may ? string.Format(ModStrings.UpgradeDriveTooltip, def.Name, GameUtil.GetFormattedMass(def.BuildingComplete.GetComponent<Storage>().capacityKg), cost)
                        : string.Format(ModStrings.UpgradeNotResearched, def.Name), may));
        }

        private void Order(bool on)
        {
            upgrading = on;
            if (!on)
            {
                CallOff();
                parts.DropAll();
            }
            Game.Instance.userMenu.Refresh(gameObject);
        }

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
            Group group = drive.Group;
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

        private static double Holds(Storage storage) => storage.items.Where(go => go != null).Sum(go => (double)go.GetComponent<PrimaryElement>().Mass);

        private void Replace()
        {
            upgrading = false;
            bool selected = SelectTool.Instance != null && SelectTool.Instance.selected == GetComponent<KSelectable>();
            List<Tag> materials = Pay();
            parts.DropAll();
            double before = Holds(drive.Storage);
            var building = GetComponent<Building>();
            GameObject larger = Next.Build(Grid.PosToCell(building), building.Orientation, null, materials, GetComponent<PrimaryElement>().Temperature, true, GameClock.Instance.GetTime());
            // Otherwise it would first be ready in the next frame, and a save in between would have two drives in one place.
            foreach (KMonoBehaviour part in larger.GetComponents<KMonoBehaviour>()) part.Spawn();
            // The network must not put anything more in the old one.
            drive.Disconnect();
            larger.Trigger((int)GameHashes.CopySettings, gameObject);
            var successor = larger.GetComponent<Drive>();
            successor.TakeOver(drive);
            string name = GetComponent<UserNameable>().savedName;
            if (STRINGS.UI.StripLinkFormatting(name) != STRINGS.UI.StripLinkFormatting(building.Def.Name)) larger.GetComponent<UserNameable>().SetName(name);
            drive.Storage.Transfer(successor.Storage, hide_popups: true);
            Debug.Log($"[StorageNetwork] {building.Def.PrefabID} became {next}: {before:0.###} kg before, {Holds(successor.Storage):0.###} kg after, {Holds(drive.Storage):0.###} kg left behind");
            PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building, larger.GetProperName(), larger.transform);
            if (selected) SelectTool.Instance.Select(larger.GetComponent<KSelectable>());
            GetComponent<Deconstructable>().ForceDestroyAndGetMaterials();
        }

        public string Describe() => !upgrading ? "" : "\n" + string.Join("\n", Costs().Select(part => string.Format(ModStrings.Upgrading,
            GameUtil.GetFormattedMass(Mathf.Min(part.mass, parts.GetMassAvailable(part.tag))), GameUtil.GetFormattedMass(part.mass), NetworkMonitor.NameOf(part.tag))))
            + "\n" + (errand == null ? ModStrings.PartsFromNetwork : ModStrings.PartsFromDuplicants);
    }
}
