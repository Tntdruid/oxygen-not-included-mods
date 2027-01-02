using System.Collections.Generic;
using System.Linq;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>Draws the cable joined to its neighbours. On the finished cable and on its blueprint.</summary>
    public class CableVisual : KMonoBehaviour
    {
        [SerializeField] public bool isBlueprint;
        private int cell;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            cell = Grid.PosToCell(this);
            Refresh(null);
            RefreshNeighbours(null);
        }

        protected override void OnCleanUp()
        {
            RefreshNeighbours(this);
            base.OnCleanUp();
        }

        private static CableVisual At(int cell, CableVisual removed)
        {
            if (!Grid.IsValidCell(cell)) return null;
            GameObject go = Grid.Objects[cell, (int)CableConfig.Layer];
            if (go == null) return null;
            var visual = go.GetComponent<CableVisual>();
            return visual == removed ? null : visual;
        }

        private void RefreshNeighbours(CableVisual removed)
        {
            foreach (int other in new[] { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) })
                At(other, removed)?.Refresh(removed);
        }

        private void Refresh(CableVisual removed)
        {
            string name = "";
            if (At(Grid.CellLeft(cell), removed) != null) name += "L";
            if (At(Grid.CellRight(cell), removed) != null) name += "R";
            if (At(Grid.CellAbove(cell), removed) != null) name += "U";
            if (At(Grid.CellBelow(cell), removed) != null) name += "D";
            if (name == "") name = "None";
            if (isBlueprint) Look.Play(this, name + "_place", name);
            else Look.Play(this, name);
        }
    }

    public static class Look
    {
        /// <summary>Plays the first of the animations that the graphics have.</summary>
        public static void Play(Component target, params string[] names)
        {
            var anim = target.GetComponent<KBatchedAnimController>();
            foreach (string name in names)
                if (anim.HasAnimation(name)) { anim.Play(name, KAnim.PlayMode.Loop); return; }
        }
    }

    /// <summary>The game takes the deconstruct icon away when a duplicant begins, and does not put it back when that one is called away.</summary>
    public static class DeconstructSign
    {
        public static void Keep(Component building)
        {
            if (!building.TryGetComponent(out Deconstructable work)) return;
            // The time left is in the save, also from when it took longer.
            work.WorkTimeRemaining = Mathf.Min(work.WorkTimeRemaining, work.GetWorkTime());
            work.OnWorkableEventCB += Changed;
        }

        private static void Changed(Workable workable, Workable.WorkableEvent change)
        {
            if (change != Workable.WorkableEvent.WorkStopped || !(workable is Deconstructable work) || work.HasBeenDestroyed || !work.IsMarkedForDeconstruction()) return;
            work.GetComponent<KSelectable>().AddStatusItem(Db.Get().BuildingStatusItems.PendingDeconstruction, work);
        }
    }

    public class Cable : KMonoBehaviour
    {
        private Network net;
        private int cell;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            cell = Grid.PosToCell(this);
            net = StorageWorld.Attach();
            net.AddCable(cell);
            DeconstructSign.Keep(this);
        }

        protected override void OnCleanUp()
        {
            net?.RemoveCable(cell);
            base.OnCleanUp();
        }
    }

    /// <summary>A building on the network, with a status line and an on/off look.</summary>
    /// <summary>Has no wire of its own: the controller pays while it works.</summary>
    public interface IWorkWatts { float Watts { get; } }

    public abstract class NetworkDevice : KMonoBehaviour, IDevice, IRender1000ms
    {
        private static StatusItem status;
        private Network net;
        private Prioritizable prioritizable;

        public int[] Cells { get; private set; }
        /// <summary>The game's own priority; emergency (!!) is above 9.</summary>
        public int Priority
        {
            get
            {
                PrioritySetting setting = (prioritizable != null ? prioritizable : prioritizable = GetComponent<Prioritizable>()).GetMasterPriority();
                return (int)setting.priority_class * 10 + setting.priority_value;
            }
        }
        public Group Group => net?.Find(this);
        protected bool Online { get { Group group = Group; return group != null && group.Online; } }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            // The buildings of one kind take turns over the second, and do not all work in the same frame.
            simRenderLoadBalance = true;
            Subscribe((int)GameHashes.NewConstruction, OnBuilt);
        }

        /// <summary>Takes over what was chosen on the blueprint.</summary>
        private void OnBuilt(object data)
        {
            var plan = (data as Component)?.GetComponent<FilterPlan>();
            if (plan != null && plan.TryGetComponent(out TreeFilterable chosen) && chosen.AcceptedTags.Count > 0 && TryGetComponent(out TreeFilterable filter))
                filter.UpdateFilters(new HashSet<Tag>(chosen.AcceptedTags));
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Cells = GetComponent<Building>().PlacementCells;
            net = StorageWorld.Attach();
            net.Add(this);
            DeconstructSign.Keep(this);
            if (status == null)
                status = new StatusItem("StorageNetworkDevice", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => Network.Wrap(((NetworkDevice)data).DescribeAll(), StatusWidth));
            GetComponent<KSelectable>().AddStatusItem(status, this);
            Render1000ms(0f);
        }

        protected void NetworkChanged() => net?.Changed();

        /// <summary>For a building that is about to be replaced.</summary>
        public void Disconnect()
        {
            net?.Remove(this);
            net = null;
        }

        /// <summary>The game never lets duplicants or sweepers carry between storages with the same id, so nothing goes in circles.</summary>
        protected void ShareId(Storage storage)
        {
            Group group = Group;
            storage.storageNetworkID = group == null ? -1 : group.Id;
        }

        protected override void OnCleanUp()
        {
            Disconnect();
            base.OnCleanUp();
        }

        public void Render1000ms(float dt)
        {
            Refresh();
            PortIcon.Refresh(this);
        }

        protected abstract void Refresh();
        /// <summary>Characters that fit on a status line.</summary>
        internal const int StatusWidth = 38;
        protected abstract string Describe();
        private string DescribeAll() => Describe() + (net != null && net.IsBeside(this) ? "\n" + ModStrings.Beside : "");
    }

    public class StorageController : NetworkDevice, IController
    {
        public const float BaseWatts = 120f, PortWatts = 10f;

        private Operational operational;
        private EnergyConsumer consumer;
        private MeterController meter;
        private bool? shown;

        public bool Powered => operational != null && operational.IsOperational;

        protected override void OnSpawn()
        {
            operational = GetComponent<Operational>();
            consumer = GetComponent<EnergyConsumer>();
            meter = new MeterController(GetComponent<KBatchedAnimController>(), "meter_target", "meter", Meter.Offset.Infront,
                Grid.SceneLayer.NoLayer);
            base.OnSpawn();
        }

        protected override void Refresh()
        {
            Group group = Group;
            float watts = BaseWatts;
            if (group != null) watts += group.Drives.Sum(drive => ((Drive)drive).watts) + group.Ports.Count * PortWatts + group.Ports.OfType<IWorkWatts>().Sum(port => port.Watts);
            consumer.BaseWattageRating = watts;
            operational.SetActive(Powered);
            if (shown != Powered)
            {
                shown = Powered;
                Look.Play(this, Powered ? "on" : "off");
            }
            Fill(group, out float stored, out float capacity);
            meter.SetPositionPercent(capacity > 0f ? stored / capacity : 0f);
        }

        private static void Fill(Group group, out float stored, out float capacity)
        {
            stored = capacity = 0f;
            if (group == null) return;
            foreach (IDrive drive in group.Drives)
            {
                stored += ((Drive)drive).Storage.MassStored();
                capacity += ((Drive)drive).Storage.capacityKg;
            }
        }

        protected override string Describe()
        {
            Group group = Group;
            if (group == null) return ModStrings.NoCable;
            Fill(group, out float stored, out float capacity);
            string text = string.Format(ModStrings.Summary, GameUtil.GetFormattedMass(stored), GameUtil.GetFormattedMass(capacity),
                group.Drives.Count, group.Ports.Count);
            var totals = new Dictionary<Tag, float>();
            foreach (IDrive drive in group.Drives)
                foreach (GameObject go in ((Drive)drive).Storage.items)
                {
                    if (go == null) continue;
                    Tag tag = go.PrefabID();
                    totals.TryGetValue(tag, out float mass);
                    totals[tag] = mass + go.GetComponent<PrimaryElement>().Mass;
                }
            const int most = 10;
            foreach (KeyValuePair<Tag, float> item in totals.OrderByDescending(t => t.Value).Take(most))
                text += "\n    " + item.Key.ProperName() + ": " + GameUtil.GetFormattedMass(item.Value);
            if (totals.Count > most) text += "\n    " + string.Format(ModStrings.More, totals.Count - most);
            return text;
        }
    }

    /// <summary>Joins networks without a cable, also on different planetoids.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkLink : NetworkDevice, ILink, ISingleSliderControl
    {
        public const float Watts = 480f;
        private const int Channels = 10;

        [Serialize] private int channel = 1;
        private Operational operational;
        private bool? shown;

        public int Channel => channel;
        public bool Powered => operational != null && operational.IsOperational;

        protected override void OnSpawn()
        {
            channel = Mathf.Clamp(channel, 1, Channels);
            operational = GetComponent<Operational>();
            Subscribe((int)GameHashes.OperationalChanged, data => NetworkChanged());
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            base.OnSpawn();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<NetworkLink>();
            if (source != null) SetSliderValue(source.channel, 0);
        }

        private List<NetworkLink> Others()
        {
            Group group = Group;
            if (group == null || !Powered) return new List<NetworkLink>();
            return group.Links.Cast<NetworkLink>().Where(link => link != this && link.Powered && link.channel == channel).ToList();
        }

        protected override void Refresh()
        {
            operational.SetActive(Powered);
            bool linked = Others().Count > 0;
            if (shown == linked) return;
            shown = linked;
            Look.Play(this, linked ? "on" : "off");
        }

        protected override string Describe()
        {
            string text = string.Format(ModStrings.LinkChannel, channel);
            if (Group == null) return text + "\n" + ModStrings.NoCable;
            if (!Powered) return text + "\n" + ModStrings.LinkOff;
            List<NetworkLink> others = Others();
            if (others.Count == 0) return text + "\n" + ModStrings.LinkAlone;
            text += "\n" + ModStrings.LinkedTo;
            foreach (IGrouping<string, NetworkLink> place in others.GroupBy(PlaceName))
                text += "\n    " + place.Key + (place.Count() > 1 ? " x" + place.Count() : "");
            return text;
        }

        private static string PlaceName(NetworkLink link)
        {
            WorldContainer world = link.GetMyWorld();
            var place = world == null ? null : world.GetComponent<ClusterGridEntity>();
            return place == null ? link.GetProperName() : place.Name;
        }

        public string SliderTitleKey => ModStrings.LinkTitleKey;
        public string SliderUnits => "";
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 1f;
        public float GetSliderMax(int index) => Channels;
        public float GetSliderValue(int index) => channel;
        public void SetSliderValue(float value, int index)
        {
            channel = Mathf.Clamp(Mathf.RoundToInt(value), 1, Channels);
            NetworkChanged();
        }
        public string GetSliderTooltipKey(int index) => ModStrings.LinkTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.LinkTooltipKey);
    }

    /// <summary>Holds the chosen items ready for duplicants. Its filter list shows what the whole network has.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class StorageTerminal : StoragePort, IImporter, IExporter, ISingleSliderControl, ISim4000ms
    {
        private const float MinKeep = 1f, MaxKeep = 1000f;

        [Serialize] private float keep = 100f;
        /// <summary>Duplicants bring what lies loose.</summary>
        [Serialize] private bool takesDeliveries;

        private Deliveries deliveries;
        /// <summary>What it brings for building sites.</summary>
        private HashSet<Tag> forSites = new HashSet<Tag>();
        /// <summary>Where they put it, apart from what is kept ready.</summary>
        public Storage Inbox { get; private set; }

        protected override string Idle => string.Format(ModStrings.Keeping, GameUtil.GetFormattedMass(keep));
        protected override bool NeedsBuilding => false;

        protected override void OnSpawn()
        {
            keep = Mathf.Clamp(keep, MinKeep, MaxKeep);
            Inbox = GetComponents<Storage>().FirstOrDefault(storage => storage != Storage);
            deliveries = new Deliveries(Inbox);
            BuildSites.Terminals.Add(this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            base.OnSpawn();
        }

        protected override void OnCleanUp()
        {
            BuildSites.Terminals.Remove(this);
            deliveries?.Stop();
            base.OnCleanUp();
        }

        public void Sim4000ms(float dt) => deliveries.Update(Group, takesDeliveries);

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", takesDeliveries ? ModStrings.StopDeliveries : ModStrings.AcceptDeliveries, () =>
            {
                takesDeliveries = !takesDeliveries;
                deliveries.Update(Group, takesDeliveries);
            }, Action.NumActions, null, null, null, takesDeliveries ? ModStrings.StopDeliveriesTooltip : ModStrings.AcceptDeliveriesTooltip));

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<StorageTerminal>();
            if (source == null) return;
            keep = source.keep;
            takesDeliveries = source.takesDeliveries;
            deliveries.Update(Group, takesDeliveries);
        }

        protected override void Refresh()
        {
            base.Refresh();
            ShareId(Storage);
            ShareId(Inbox);
        }

        private static readonly Tag Oxygen = SimHashes.Oxygen.CreateTag();

        /// <summary>
        /// Without canisters in reach, bionic duplicants look for air everywhere they can go, which takes the game a long time.
        /// So there is always some here, without choosing it.
        /// </summary>
        private float OxygenForBionics
        {
            get
            {
                int home = BuildSites.Home(this.GetMyWorld()), bionics = 0;
                foreach (MinionIdentity dupe in global::Components.LiveMinionIdentities.Items)
                    if (dupe != null && dupe.model == GameTags.Minions.Models.Bionic && BuildSites.Home(dupe.GetMyWorld()) == home) bionics++;
                return Network.OxygenFor(bionics, BionicOxygenTankMonitor.OXYGEN_TANK_CAPACITY_KG);
            }
        }

        private Dictionary<Tag, float> SiteNeeds => BuildSites.Needs(BuildSites.Home(this.GetMyWorld()));

        protected override string DescribeTarget() => ModStrings.TerminalTarget
            + (forSites.Count == 0 || !Online ? "" : "\n" + string.Format(ModStrings.ForBuilders, string.Join(", ", forSites.Take(4).Select(tag => tag.ProperName())) + (forSites.Count > 4 ? " ..." : "")))
            + (!Online || Accepted.Contains(Oxygen) || Storage.GetMassAvailable(Oxygen) <= Network.Epsilon || OxygenForBionics <= 0f ? "" : "\n" + ModStrings.ForBionics)
            + (!takesDeliveries || !Online ? "" : "\n" + (deliveries.Open ? ModStrings.TakesDeliveries : ModStrings.NoRoomForDeliveries));

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Inbox, offers);
            var staying = new HashSet<Tag>(Accepted);
            staying.UnionWith(SiteNeeds.Keys);
            if (OxygenForBionics > 0f) staying.Add(Oxygen);
            Machine.CollectReturns(Storage, staying, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            forSites = Machine.CollectForSites(Storage, SiteNeeds, Accepted, keep, Group.Drives, wishes);
            float oxygen = OxygenForBionics;
            var ready = new HashSet<Tag>(Accepted);
            if (oxygen > 0f) ready.Add(Oxygen);
            if (ready.Count > 0)
                Machine.CollectRefills(Storage, ready, tag => Mathf.Max(Accepted.Contains(tag) ? keep : 0f, tag == Oxygen ? oxygen : 0f), Group.Drives, wishes);
            return wishes;
        }

        public string SliderTitleKey => ModStrings.KeepTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => MinKeep;
        public float GetSliderMax(int index) => MaxKeep;
        public float GetSliderValue(int index) => keep;
        public void SetSliderValue(float value, int index) => keep = value;
        public string GetSliderTooltipKey(int index) => ModStrings.KeepTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.KeepTooltipKey);
    }

    /// <summary>Holds goods of one form for the network.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public abstract class Drive : NetworkDevice, IDrive
    {
        [SerializeField] public Form form;
        [SerializeField] public float watts = 20f;

        /// <summary>Set by the player: everything moves to the other drives, for example before the building is taken down.</summary>
        [Serialize] private bool emptying;

        private MeterController meter;
        private bool? shown;

        /// <summary>The items it is kept for, or null for anything.</summary>
        protected virtual HashSet<Tag> Chosen => null;

        public virtual bool DeletesSurplus => false;

        protected bool Emptying => emptying;

        /// <summary>What the game does not copy with the settings.</summary>
        public void TakeOver(Drive old) => emptying = old.emptying;

        public virtual int Wants(int kind)
        {
            if (emptying) return 0;
            HashSet<Tag> chosen = Chosen;
            if (chosen == null || chosen.Count == 0) return 1;
            // Tags are equal when their hashes are.
            return chosen.Contains(new Tag(kind)) ? 2 : 0;
        }

        public virtual bool Collects => false;

        public virtual List<IOffer> Stored(System.Func<int, bool> wanted)
        {
            var offers = new List<IOffer>();
            var kinds = new HashSet<Tag>(Ledger.Of(Storage).Kinds.Where(kind => wanted(kind.GetHash())));
            if (kinds.Count > 0) Machine.CollectOnly(Storage, kinds, offers);
            return offers;
        }

        public List<IOffer> Misplaced()
        {
            var offers = new List<IOffer>();
            HashSet<Tag> chosen = Chosen;
            if (emptying) Machine.CollectStored(Storage, offers);
            else if (chosen != null && chosen.Count > 0 && Ledger.Of(Storage).Kinds.Any(kind => !chosen.Contains(kind))) Machine.CollectReturns(Storage, chosen, offers);
            return offers;
        }

        private void OnEmptyMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_empty_contents", emptying ? ModStrings.StopEmptying : EmptyText, () => emptying = !emptying, Action.NumActions,
            null, null, null, emptying ? ModStrings.StopEmptyingTooltip : EmptyTooltip));

        protected virtual string EmptyText => ModStrings.EmptyDrive;
        protected virtual string EmptyTooltip => ModStrings.EmptyDriveTooltip;

        public virtual Form Form => form;
        public virtual Storage Storage => own;
        public virtual float Free => Storage.capacityKg - Ledger.Of(Storage).Total;
        private Storage own;

        /// <summary>The drive that a storage belongs to, or null.</summary>
        public static Drive Of(Storage storage) => storage.TryGetComponent(out Drive drive) ? drive : ExternalStorage.On(storage);

        public bool Has(int kind) => Ledger.Of(Storage).Has(new Tag(kind));

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            own = GetComponent<Storage>();
        }

        protected virtual bool HasMeter => true;

        protected override void OnCleanUp()
        {
            Ledger.Forget(own);
            base.OnCleanUp();
        }

        protected override void OnSpawn()
        {
            if (HasMeter) meter = new MeterController(GetComponent<KBatchedAnimController>(), "meter_target", "meter", Meter.Offset.Infront,
                Grid.SceneLayer.NoLayer);
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnEmptyMenu);
        }

        protected override void Refresh()
        {
            bool online = Online;
            if (shown != online)
            {
                shown = online;
                Look.Play(this, online ? "on" : "off");
            }
            meter?.SetPositionPercent(Mathf.Clamp01(Ledger.Of(Storage).Total / Storage.capacityKg));
        }

        protected override string Describe() => (Group == null ? ModStrings.NoCable : Online ? ModStrings.Online : ModStrings.Offline)
            + (emptying ? "\n" + (Storage.MassStored() <= Network.Epsilon ? ModStrings.Emptied : ModStrings.Emptying) : "")
            + (TryGetComponent(out DriveUpgrade upgrade) ? upgrade.Describe() : "");
    }

    /// <summary>Holds liquids or gases. Only importers and exporters use it.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class FluidDrive : Drive
    {
        private TreeFilterable filter;

        [Serialize] private bool deletesSurplus;
        public override bool DeletesSurplus => deletesSurplus;

        protected override HashSet<Tag> Chosen => filter == null ? null : filter.AcceptedTags;

        protected override void OnSpawn()
        {
            filter = GetComponent<TreeFilterable>();
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnDeleteMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<FluidDrive>();
            if (source != null) deletesSurplus = source.deletesSurplus;
        }

        private void OnDeleteMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_empty_contents", deletesSurplus ? ModStrings.KeepSurplus : ModStrings.DeleteSurplus, () => deletesSurplus = !deletesSurplus, Action.NumActions,
            null, null, null, deletesSurplus ? ModStrings.KeepSurplusTooltip : ModStrings.DeleteSurplusTooltip));

        protected override string Describe() => base.Describe() + "\n" + (Chosen.Count > 0 ? ModStrings.OnlyChosen
            : form == Form.Liquid ? ModStrings.AnyLiquid : ModStrings.AnyGas)
            + (deletesSurplus ? "\n" + ModStrings.DeletesSurplus : "");
    }

    /// <summary>An ordinary storage as far as the game is concerned, so duplicants and auto-sweepers can use it.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class DiskDrive : Drive
    {
        /// <summary>Set by the player: duplicants must use a terminal instead of walking to the drive.</summary>
        [Serialize] private bool networkOnly;
        /// <summary>Set by the player: the network gathers here what is chosen in the filter.</summary>
        [Serialize] private bool collects;

        /// <summary>Set by the player: the network keeps to the filter too, as in a Liquid Drive.</summary>
        [Serialize] private bool onlyChosen;

        private TreeFilterable filter;
        private HashSet<Tag> Filter => (filter != null ? filter : filter = GetComponent<TreeFilterable>()).AcceptedTags;
        protected override HashSet<Tag> Chosen => onlyChosen ? Filter : null;
        public override bool Collects => collects && !Emptying;
        protected virtual bool MayChooseGathering => true;

        /// <summary>It still takes other items too, unless it is only for the chosen ones.</summary>
        public override int Wants(int kind)
        {
            int wants = base.Wants(kind);
            if (wants == 0 || !collects) return wants;
            return Filter.Contains(new Tag(kind)) ? 2 : wants;
        }

        private FilteredStorage deliveries;
        private bool wasFull;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            // Lets duplicants deliver what is chosen in the filter, like an ordinary storage. The network ignores the filter.
            deliveries = new FilteredStorage(this, null, null, false, Db.Get().ChoreTypes.StorageFetch);
            deliveries.SetHasMeter(false);
        }

        protected override void OnCleanUp()
        {
            deliveries.CleanUp();
            base.OnCleanUp();
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            deliveries.FilterChanged();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            if (networkOnly) SetNetworkOnly(true);
        }

        private void SetNetworkOnly(bool value)
        {
            networkOnly = value;
            Storage.allowItemRemoval = !value;
            Storage.RenotifyAll(); // the items carry the permission as a tag
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<DiskDrive>();
            if (source == null) return;
            collects = source.collects;
            onlyChosen = source.onlyChosen;
            if (source.networkOnly != networkOnly) SetNetworkOnly(source.networkOnly);
        }

        private void OnRefreshUserMenu(object data)
        {
            if (MayChooseGathering) Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
                "action_switch_toggle", onlyChosen ? ModStrings.TakeAnything : ModStrings.OnlyChosenItems, () => onlyChosen = !onlyChosen, Action.NumActions, null, null, null,
                onlyChosen ? ModStrings.TakeAnythingTooltip : ModStrings.OnlyChosenItemsTooltip));
            if (MayChooseGathering) Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
                "action_switch_toggle", collects ? ModStrings.StopGathering : ModStrings.Gather, () => collects = !collects, Action.NumActions, null, null, null,
                collects ? ModStrings.StopGatheringTooltip : ModStrings.GatherTooltip));
            AddPickupButton();
        }

        /// <summary>It holds something that no other drive has room for.</summary>
        private bool Stuck()
        {
            Group group = Group;
            if (group == null || !group.Online) return false;
            List<IOffer> others = Misplaced();
            return others.Count > 0 && !group.DrivesFor(Form.Solid).Exists(drive => !ReferenceEquals(drive, this) && others.Exists(offer => drive.Wants(offer.Kind) > 0) && drive.Free > Network.Epsilon);
        }

        private void AddPickupButton() => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_move_to_storage", networkOnly ? ModStrings.AllowPickup : ModStrings.ForbidPickup,
            () => SetNetworkOnly(!networkOnly), Action.NumActions, null, null, null,
            networkOnly ? ModStrings.AllowPickupTooltip : ModStrings.ForbidPickupTooltip));

        protected override void Refresh()
        {
            base.Refresh();
            ShareId(Storage);
            // The network can fill the drive while a delivery is ordered: call it off.
            bool full = Free <= Network.Epsilon;
            if (full && !wasFull) deliveries.FilterChanged();
            wasFull = full;
        }

        protected override string Describe() =>
            base.Describe()
            + "\n" + (GetComponent<TreeFilterable>().AcceptedTags.Count == 0 ? ModStrings.NoDeliveries : ModStrings.Deliveries)
            + (!onlyChosen ? "" : "\n" + (Chosen.Count == 0 ? ModStrings.ChoosesNothing : Stuck() ? ModStrings.OnlyChosenStuck : ModStrings.OnlyChosenKept))
            + (!collects ? "" : "\n" + (GetComponent<TreeFilterable>().AcceptedTags.Count == 0 ? ModStrings.GathersNothing : ModStrings.Gathers))
            + (networkOnly ? "\n" + ModStrings.PickupForbidden : "");
    }

    /// <summary>On a building whose storage is used by an External Storage. Only one can use it, or its contents would count twice.</summary>
    public class ExternalMark : MonoBehaviour
    {
        public ExternalStorage Owner;
    }

    /// <summary>Lets the network use the storage of an ordinary building as a drive. The goods stay where they are.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class ExternalStorage : Drive
    {
        /// <summary>Set by the player: the network takes from the storage, but puts nothing in.</summary>
        [Serialize] private bool takeOnly;
        /// <summary>What a tank has held since this was built.</summary>
        [Serialize] private List<Tag> held = new List<Tag>();

        private readonly HashSet<int> heldKinds = new HashSet<int>();
        private Storage target;
        private TreeFilterable filter;
        private bool hadTarget, taken;

        /// <summary>Its own is always empty, for when there is no building, or it has just been removed.</summary>
        public override Storage Storage => target != null ? target : base.Storage;
        public override Form Form => form;
        public override float Free => target != null ? Machine.Room(target) : 0f;
        protected override bool HasMeter => false;
        protected override string EmptyText => ModStrings.EmptyExternal;
        protected override string EmptyTooltip => ModStrings.EmptyExternalTooltip;

        public static ExternalStorage On(Storage storage) =>
            storage.TryGetComponent(out ExternalMark mark) && mark.Owner != null && mark.Owner.target == storage ? mark.Owner : null;

        public override int Wants(int kind)
        {
            if (target == null || Emptying || takeOnly) return 0;
            if (filter == null) return Network.Suits(heldKinds, kind) ? 1 : 0;
            return filter.AcceptedTags.Contains(new Tag(kind)) ? 1 : 0;
        }

        /// <summary>A refrigerator or locker keeps what is chosen in its own filter, or food would end up where it rots.</summary>
        public override List<IOffer> Stored(System.Func<int, bool> wanted) => base.Stored(filter == null ? wanted : kind => Wants(kind) == 0 && wanted(kind));

        protected override void OnSpawn()
        {
            foreach (Tag tag in held) heldKinds.Add(tag.GetHash());
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnTakeOnlyMenu);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnCleanUp()
        {
            Release();
            base.OnCleanUp();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<ExternalStorage>();
            if (source != null) takeOnly = source.takeOnly;
        }

        private void OnTakeOnlyMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_move_to_storage", takeOnly ? ModStrings.AlsoPutIn : ModStrings.TakeOnly, () => takeOnly = !takeOnly, Action.NumActions,
            null, null, null, takeOnly ? ModStrings.AlsoPutInTooltip : ModStrings.TakeOnlyTooltip));

        private void Release()
        {
            if (target != null)
            {
                if (target.TryGetComponent(out ExternalMark mark) && mark.Owner == this) mark.Owner = null;
                if (target.storageNetworkID < -1) target.storageNetworkID = -1;
            }
            target = null;
            filter = null;
        }

        private void FindTarget()
        {
            Storage found = Machine.Outside(Grid.PosToCell(this));
            ExternalStorage other = found == null ? null : On(found);
            taken = other != null && other != this;
            if (taken) found = null;
            if (found == target && found != null) return;
            Release();
            if (hadTarget)
            {
                // Another building stands here now.
                hadTarget = false;
                held.Clear();
                heldKinds.Clear();
            }
            if (found == null) return;
            hadTarget = true;
            target = found;
            form = Machine.FormOf(found);
            filter = found.GetComponent<TreeFilterable>();
            found.gameObject.AddOrGet<ExternalMark>().Owner = this;
        }

        protected override void Refresh()
        {
            FindTarget();
            base.Refresh();
            if (target == null) return;
            // 0 and up is a conveyor rail on the building.
            if (target.storageNetworkID < 0) ShareId(target);
            if (filter != null) return;
            foreach (GameObject go in target.items)
                if (go != null && go.GetComponent<PrimaryElement>().Mass > Network.Epsilon && heldKinds.Add(go.PrefabID().GetHash())) held.Add(go.PrefabID());
        }

        protected override string Describe()
        {
            if (target == null) return taken ? ModStrings.ExternalTaken : ModStrings.ExternalNeeds;
            string text = string.Format(ModStrings.Target, target.GetProperName()) + "\n" + base.Describe();
            if (Emptying) return text;
            return text + "\n" + (takeOnly ? ModStrings.TakesOnly : filter != null ? ModStrings.ExternalFilter
                : held.Count == 0 ? ModStrings.ExternalAny : string.Format(ModStrings.ExternalHeld, string.Join(", ", held.Select(tag => tag.ProperName()))));
        }
    }

    public abstract class StoragePort : NetworkDevice, IPort
    {
        private int cell;
        private TreeFilterable filter;
        private bool? shown;

        [SerializeField] public Form form;
        public Form Form => form;
        public PortState State { get; set; }
        public Storage Storage { get; private set; }
        public int Cell => cell;
        private static readonly HashSet<Tag> None = new HashSet<Tag>();
        /// <summary>The importers on a pipe have no filter: they take what comes.</summary>
        public HashSet<Tag> Accepted => filter == null ? None : filter.AcceptedTags;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Storage = GetComponent<Storage>();
        }

        protected override void OnSpawn()
        {
            cell = Grid.PosToCell(this);
            filter = GetComponent<TreeFilterable>();
            base.OnSpawn();
        }

        protected override void Refresh()
        {
            if (shown == Online) return;
            shown = Online;
            Look.Play(this, Online ? "on" : "off");
        }

        protected abstract string Idle { get; }
        /// <summary>Without a choice of its own it does what an Autocrafter needs.</summary>
        protected virtual bool Automatic => false;
        /// <summary>Without a choice it takes everything.</summary>
        protected virtual bool ChoiceIsOptional => false;
        protected abstract bool NeedsBuilding { get; }

        protected virtual string DescribeTarget()
        {
            BuildingComplete building = Machine.At(cell);
            return building != null ? string.Format(ModStrings.Target, building.GetProperName())
                : NeedsBuilding ? ModStrings.NeedsTarget : ModStrings.NoTarget;
        }

        protected override string Describe()
        {
            BuildingComplete building = Machine.At(cell);
            string text = DescribeTarget();
            switch (State)
            {
                case PortState.NoCable: return text + "\n" + ModStrings.NoCable;
                case PortState.Offline: return text + "\n" + ModStrings.Offline;
                case PortState.NoDrive: return text + "\n" + ModStrings.NoDriveFor(form);
                case PortState.Full: return text + "\n" + ModStrings.Full;
                case PortState.Refused: return text + "\n" + ModStrings.Refused;
                case PortState.Deleting: return text + "\n" + ModStrings.Deleting;
                case PortState.Missing: return text + "\n" + ModStrings.Missing;
                case PortState.Working: return text + "\n" + ModStrings.Working;
            }
            if (Automatic) return text + "\n" + ModStrings.CraftServed;
            if (filter != null && Accepted.Count == 0 && !ChoiceIsOptional) return text + "\n" + (this is StorageTerminal ? ModStrings.NoneKept : this is Autocrafter ? ModStrings.NoneCrafted : ModStrings.NoFilter);
            return NeedsBuilding && building == null ? ModStrings.NeedsTarget : text + "\n" + Idle;
        }
    }

    public class StorageImporter : StoragePort, IImporter
    {
        protected override string Idle => ModStrings.NothingToImport;
        protected override bool Automatic => Accepted.Count == 0 && Autocrafter.Products(Group, Cell).Count > 0;
        protected override bool NeedsBuilding => false;

        /// <summary>On its own an importer is a drop-off for duplicants, with a small buffer on the way to the drives.</summary>
        private const float Buffer = 1000f;
        private FilteredStorage deliveries;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            deliveries = new FilteredStorage(this, null, null, false, Db.Get().ChoreTypes.StorageFetch);
            deliveries.SetHasMeter(false);
        }

        protected override void OnCleanUp()
        {
            deliveries.CleanUp();
            base.OnCleanUp();
        }

        protected override void Refresh()
        {
            base.Refresh();
            ShareId(Storage);
            float capacity = Online && Group.DrivesFor(Form).Count > 0 && Machine.At(Cell) == null ? Buffer : 0f;
            if (Storage.capacityKg == capacity) return;
            Storage.capacityKg = capacity;
            deliveries.FilterChanged();
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Storage, offers);
            HashSet<Tag> wanted = Autocrafter.Products(Group, Cell);
            wanted.UnionWith(Accepted);
            if (wanted.Count > 0) Machine.CollectOffers(Cell, wanted, offers);
            return offers;
        }
    }

    public class StorageExporter : StoragePort, IExporter
    {
        protected override string Idle => ModStrings.NothingNeeded;
        protected override bool Automatic => Accepted.Count == 0 && Autocrafter.Ingredients(Group, Cell).Count > 0;
        protected override bool NeedsBuilding => true;

        private HashSet<Tag> Wanted => Accepted.Count > 0 ? Accepted : Autocrafter.Ingredients(Group, Cell);
        private HashSet<Storage> supplied = new HashSet<Storage>();
        private HashSet<Tag> goods = new HashSet<Tag>();
        private Storage shelf;

        protected override void Refresh()
        {
            base.Refresh();
            supplied = Machine.Supplied(Cell);
            goods = Wanted;
            shelf = Machine.Shelf(Cell);
        }

        /// <summary>
        /// What lies in the refrigerators and other storages that exporters of this network fill with the item. One with an
        /// External Storage is counted among the drives.
        /// </summary>
        public static float OnShelves(Group group, Tag item)
        {
            var shelves = new HashSet<Storage>();
            foreach (IPort port in group.Ports)
                if (port is StorageExporter exporter && exporter.shelf != null && exporter.goods.Contains(item)
                    && Drive.Of(exporter.shelf)?.Group != group) shelves.Add(exporter.shelf);
            return shelves.Sum(storage => Ledger.Mass(storage, item));
        }

        /// <summary>Whether an exporter of this network brings the item to that storage.</summary>
        public static bool Supplies(Group group, Storage target, Tag item)
        {
            foreach (IPort port in group.Ports)
                if (port is StorageExporter exporter && exporter.supplied.Contains(target) && exporter.goods.Contains(item)) return group.Online;
            return false;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            HashSet<Tag> wanted = Wanted;
            if (wanted.Count > 0) Machine.CollectWishes(Cell, wanted, wishes);
            return wishes;
        }
    }

    /// <summary>Empties a pipe into the network. The game's own pipe input fills the buffer.</summary>
    public class FluidImporter : StoragePort, IImporter
    {
        protected override string Idle => ModStrings.PipeEmpty;
        protected override bool NeedsBuilding => false;
        protected override string DescribeTarget() => ModStrings.FromPipe;

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectStored(Storage, offers);
            return offers;
        }
    }

    /// <summary>The piece of ordinary pipe in a direct importer or exporter.</summary>
    [SkipSaveFileSerialization]
    public class ImporterConduit : Conduit
    {
        /// <summary>An ordinary pipe warns here when it leads nowhere, but this one leads to the network.</summary>
        protected override void OnConduitFlowRebuilt(object data) { }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            // The pipe it may have replaced is only gone a moment later.
            Subscribe((int)GameHashes.NewConstruction, data => GameScheduler.Instance.ScheduleNextGameTick("StorageNetworkCutPipe", unused => CutPipes()));
        }

        /// <summary>The neighbours of a replaced pipe still lead here, and what belongs to the building would flow into them.</summary>
        private void CutPipes()
        {
            if (this == null || !TryGetComponent(out KAnimGraphTileVisualizer own)) return;
            own.UpdateConnections(0);
            Cut(own.GetNeighbour(Direction.Up), UtilityConnections.Down);
            Cut(own.GetNeighbour(Direction.Down), UtilityConnections.Up);
            Cut(own.GetNeighbour(Direction.Left), UtilityConnections.Right);
            Cut(own.GetNeighbour(Direction.Right), UtilityConnections.Left);
        }

        private static void Cut(KAnimGraphTileVisualizer pipe, UtilityConnections here)
        {
            if (pipe == null || (pipe.Connections & here) == 0) return;
            pipe.UpdateConnections(pipe.Connections & ~here);
            pipe.Refresh();
        }
    }

    /// <summary>
    /// Stands on the pipe output of a building and is itself the pipe there. Two pipe ports cannot share a cell, but a
    /// port and a pipe can, and that works for the ports of other mods too.
    /// </summary>
    public class DirectImporter : FluidImporter
    {
        private ConduitFlow flow;

        private GameObject Building => Grid.Objects[Cell, (int)(form == Form.Liquid ? ObjectLayer.LiquidConduitConnection : ObjectLayer.GasConduitConnection)];

        /// <summary>The contents of a tank. Other machines keep their ingredients in the same place, so they get none.</summary>
        public Storage Tank
        {
            get
            {
                GameObject building = Building;
                return building != null && building.TryGetComponent(out Reservoir _) && building.GetComponent<BuildingComplete>() != null
                    ? building.GetComponent<Storage>() : null;
            }
        }

        protected override bool ChoiceIsOptional => true;
        protected override string Idle => Accepted.Count == 0 ? ModStrings.PipeEmpty : ModStrings.NoneOfChosen;

        protected override string DescribeTarget()
        {
            GameObject building = Building;
            return building == null ? ModStrings.NoOutput : string.Format(ModStrings.Target, building.GetProperName())
                + "\n" + (Accepted.Count > 0 ? ModStrings.TakesChosen : form == Form.Liquid ? ModStrings.TakesAnyLiquid : ModStrings.TakesAnyGas);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            flow = Conduit.GetFlowManager(form == Form.Liquid ? ConduitType.Liquid : ConduitType.Gas);
            // Before everything else: a building stops if its output pipe is not empty when it looks, which it does first.
            flow.AddConduitUpdater(EmptyPipe, ConduitFlowPriority.First - 1);
        }

        protected override void OnCleanUp()
        {
            flow?.RemoveConduitUpdater(EmptyPipe);
            base.OnCleanUp();
        }

        private bool Takes(Tag tag) => Accepted.Count == 0 || Accepted.Contains(tag);

        private void EmptyPipe(float dt)
        {
            float room = Storage.RemainingCapacity();
            if (room <= Network.Epsilon || !flow.HasConduit(Cell)) return;
            Storage tank = Tank;
            if (Accepted.Count > 0 || tank != null)
            {
                TakeFromTank(tank, room);
                return;
            }
            ConduitFlow.ConduitContents taken = flow.RemoveElement(Cell, room);
            if (taken.mass > 0f) Storage.AddElement(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount, do_disease_transfer: false);
        }

        /// <summary>
        /// The tank decides itself what it sends into the pipe, and the wrong thing would block it. So what is chosen, or
        /// everything, comes straight from the tank, faster than a pipe can carry it, and the rest stays.
        /// </summary>
        private void TakeFromTank(Storage tank, float room)
        {
            float speed = Mathf.Min(room, Storage.capacityKg / 2f);
            ConduitFlow.ConduitContents waiting = flow.GetContents(Cell);
            if (waiting.mass > 0f)
            {
                Tag tag = ElementLoader.FindElementByHash(waiting.element).tag;
                float wanted = Takes(tag) ? Mathf.Min(speed, Network.Share(Storage.capacityKg / 2f, 1, Storage.GetMassAvailable(tag))) : 0f;
                if (wanted > 0f)
                {
                    ConduitFlow.ConduitContents taken = flow.RemoveElement(Cell, wanted);
                    if (taken.mass > 0f) Storage.AddElement(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount, do_disease_transfer: false);
                    speed -= taken.mass;
                }
            }
            if (tank == null || speed <= Network.Epsilon) return;
            var chosen = new List<Pickupable>();
            foreach (GameObject go in tank.items)
            {
                var item = go == null ? null : go.GetComponent<Pickupable>();
                if (item != null && item.PrimaryElement.Mass > Network.Epsilon && Takes(item.KPrefabID.PrefabTag)) chosen.Add(item);
            }
            foreach (Pickupable item in chosen)
            {
                float share = Mathf.Min(speed, Network.Share(Storage.capacityKg / 2f, chosen.Count, Storage.GetMassAvailable(item.KPrefabID.PrefabTag)));
                if (share > 0f) speed -= Goods.Move(item, Storage, share, share);
            }
        }
    }

    /// <summary>Fills a pipe from the network. The game's own pipe output empties the buffer.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class FluidExporter : StoragePort, IImporter, IExporter, ISingleSliderControl
    {
        /// <summary>What stays in the network of each kind, so that only the surplus goes into the pipe.</summary>
        [Serialize] private float reserve;

        private static readonly SimHashes[] Nothing = { SimHashes.Vacuum };
        private ConduitDispenser output;

        /// <summary>What it brings.</summary>
        protected virtual HashSet<Tag> Goods => Accepted;

        /// <summary>What a pipe carries at a time. The buffer has room for two of each kind.</summary>
        protected float Load { get; private set; }

        /// <summary>Small remains wait until there is enough for a full pipe, since only one kind goes out at a time.</summary>
        protected List<Tag> Ready(IEnumerable<Tag> goods)
        {
            List<Tag> tags = goods.ToList();
            return Network.FullLoads(tags.ConvertAll(tag => Storage.GetMassAvailable(tag)), Load).ConvertAll(i => tags[i]);
        }

        protected override string Idle => reserve > 0f && Group != null && Surplus(Group.DrivesFor(Form)).Count == 0 ? ModStrings.NoSurplus : ModStrings.PipeFull;
        protected override bool NeedsBuilding => false;
        protected override string DescribeTarget() => reserve > 0f
            ? string.Format(ModStrings.SurplusToPipe, GameUtil.GetFormattedMass(reserve)) : ModStrings.ToPipe;

        protected override void OnSpawn()
        {
            output = GetComponent<ConduitDispenser>();
            Load = GetComponent<Building>().Def.BuildingComplete.GetComponent<Storage>().capacityKg / 2f;
            base.OnSpawn();
            GetComponent<TreeFilterable>().OnFilterChanged += tags => LimitOutput();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            LimitOutput();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<FluidExporter>();
            if (source != null) reserve = source.reserve;
        }

        private HashSet<Tag> Surplus(List<IDrive> drives) => reserve <= 0f ? Goods
            : new HashSet<Tag>(Goods.Where(tag => Ledger.InDrives(drives, tag) > reserve));

        public string SliderTitleKey => ModStrings.ReserveTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => form == Form.Liquid ? 100000f : 20000f;
        public float GetSliderValue(int index) => reserve;
        public void SetSliderValue(float value, int index) => reserve = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.ReserveTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.ReserveTooltipKey);

        /// <summary>What is no longer chosen goes back to the drives and not into the pipe. An empty list would mean everything.</summary>
        private void LimitOutput()
        {
            if (output == null) return;
            var elements = new List<SimHashes>();
            foreach (Tag tag in Ready(Accepted))
            {
                Element element = ElementLoader.GetElement(tag);
                if (element != null) elements.Add(element.id);
            }
            output.elementFilter = elements.Count > 0 ? elements.ToArray() : Nothing;
        }

        public List<IOffer> Offers()
        {
            var offers = new List<IOffer>();
            Machine.CollectReturns(Storage, Goods, offers);
            return offers;
        }

        public List<IWish> Wishes()
        {
            var wishes = new List<IWish>();
            List<IDrive> drives = Group.DrivesFor(Form);
            HashSet<Tag> surplus = Surplus(drives);
            int kinds = Machine.Stocked(drives, surplus).Count;
            // The kinds take turns in the pipe, so there must be a full load of each.
            Storage.capacityKg = 2f * Load * Mathf.Max(1, kinds);
            LimitOutput();
            if (kinds > 0) Machine.CollectRefills(Storage, surplus, 2f * Load, drives, wishes);
            return wishes;
        }
    }

    /// <summary>
    /// Stands on the pipe input of a building and is itself the pipe there, see <see cref="DirectImporter"/>. Brings only what
    /// the building can use, since the wrong liquid or gas damages it.
    /// </summary>
    public class DirectExporter : FluidExporter
    {
        private ConduitFlow flow;
        private int last;

        private ConduitType Pipe => form == Form.Liquid ? ConduitType.Liquid : ConduitType.Gas;

        /// <summary>The finished building with an input here. An output would be blocked by what is put into it.</summary>
        private BuildingComplete Target
        {
            get
            {
                GameObject go = Grid.Objects[Cell, (int)(form == Form.Liquid ? ObjectLayer.LiquidConduitConnection : ObjectLayer.GasConduitConnection)];
                if (go == null || !go.TryGetComponent(out BuildingComplete building)) return null;
                return IsOutput(building) ? null : building;
            }
        }

        private bool IsOutput(BuildingComplete building)
        {
            if (building.Def.OutputConduitType == Pipe && building.GetUtilityOutputCell() == Cell) return true;
            int origin = building.NaturalBuildingCell();
            foreach (ISecondaryOutput extra in building.GetComponents<ISecondaryOutput>())
                if (extra.HasSecondaryConduitType(Pipe) && Grid.OffsetCell(origin, extra.GetSecondaryConduitOffset(Pipe)) == Cell) return true;
            // Other mods can give a building ports of their own kind, which only the pipe network knows.
            return Conduit.GetNetworkManager(Pipe).GetNetworkForCell(Cell) is FlowUtilityNetwork network
                && network.sources.Any(item => item.Cell == Cell && item.GameObject == building.gameObject);
        }

        /// <summary>What the building asks for at this input, or "any".</summary>
        private Tag Asked(BuildingComplete building)
        {
            if (building.Def.InputConduitType == Pipe && building.GetUtilityInputCell() == Cell)
                foreach (ConduitConsumer consumer in building.GetComponents<ConduitConsumer>())
                    if (consumer.conduitType == Pipe && !consumer.useSecondaryInput) return consumer.capacityTag;
            return GameTags.Any;
        }

        protected override HashSet<Tag> Goods
        {
            get
            {
                var goods = new HashSet<Tag>();
                BuildingComplete building = Target;
                if (building == null) return goods;
                Tag asked = Asked(building);
                if (Accepted.Count > 0) goods.UnionWith(Accepted.Where(tag => asked == GameTags.Any || Suits(tag, asked)));
                // "Any kind of water" is no choice: a sieve would get clean water too.
                else if (ElementLoader.GetElement(asked) != null) goods.Add(asked);
                return goods;
            }
        }

        private static bool Suits(Tag tag, Tag asked)
        {
            Element element = ElementLoader.GetElement(tag);
            return element != null && element.HasTag(asked);
        }

        protected override bool ChoiceIsOptional => Goods.Count > 0;

        protected override string DescribeTarget()
        {
            BuildingComplete building = Target;
            if (building == null) return ModStrings.NoInput;
            HashSet<Tag> goods = Goods;
            string text = string.Format(ModStrings.Target, building.GetProperName());
            if (goods.Count > 0 && Accepted.Count == 0) text += "\n" + string.Format(ModStrings.BringsAsked, goods.First().ProperName());
            List<string> unfit = Accepted.Where(tag => !goods.Contains(tag)).Select(tag => tag.ProperName()).ToList();
            if (unfit.Count > 0) text += "\n" + string.Format(ModStrings.Unfit, string.Join(", ", unfit));
            return text + (goods.Count > 0 ? "\n" + base.DescribeTarget() : "");
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            flow = Conduit.GetFlowManager(Pipe);
            // Before the building looks into its input.
            flow.AddConduitUpdater(FillPipe, ConduitFlowPriority.First - 1);
        }

        protected override void OnCleanUp()
        {
            flow?.RemoveConduitUpdater(FillPipe);
            base.OnCleanUp();
        }

        private void FillPipe(float dt)
        {
            if (!flow.HasConduit(Cell)) return;
            HashSet<Tag> goods = Goods;
            ConduitFlow.ConduitContents left = flow.GetContents(Cell);
            // What the building did not take goes back, so that it cannot block another kind, or is one it should not have.
            if (left.mass > 0f && (goods.Count != 1 || !goods.Contains(ElementLoader.FindElementByHash(left.element).tag)))
            {
                ConduitFlow.ConduitContents taken = flow.RemoveElement(Cell, left.mass);
                Storage.AddElement(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount, do_disease_transfer: false);
                left = flow.GetContents(Cell);
            }
            float room = Load - left.mass;
            if (room <= Network.Epsilon || !Online) return;
            List<Tag> ready = Ready(goods).OrderBy(tag => tag.GetHash()).ToList();
            last = Network.Next(ready.Select(tag => tag.GetHash()).ToList(), last);
            foreach (Tag tag in ready)
            {
                if (tag.GetHash() != last) continue;
                Storage.ConsumeAndGetDisease(tag, Mathf.Min(room, Storage.GetMassAvailable(tag)), out float mass, out Klei.SimUtil.DiseaseInfo germs, out float temperature);
                if (mass > 0f) flow.AddElement(Cell, ElementLoader.GetElement(tag).id, mass, temperature, germs.idx, germs.count);
                return;
            }
        }
    }

    /// <summary>Marks a blueprint that has the filter list of the finished building.</summary>
    public class FilterPlan : KMonoBehaviour
    {
        public static void AddTo(GameObject complete)
        {
            if (!complete.TryGetComponent(out TreeFilterable _)) return;
            GameObject blueprint = complete.GetComponent<Building>().Def.BuildingUnderConstruction;
            // The list reads its categories here. The storage itself still only holds the building materials.
            blueprint.AddOrGet<Storage>().storageFilters = complete.GetComponent<Storage>().storageFilters;
            var filter = blueprint.AddOrGet<TreeFilterable>();
            filter.tintOnNoFiltersSet = false;
            // Otherwise the materials that are brought would be thrown out, or ticked.
            filter.dropIncorrectOnFilterChange = false;
            filter.autoSelectStoredOnLoad = false;
            blueprint.AddOrGet<CopyBuildingSettings>().copyGroupTag = complete.GetComponent<CopyBuildingSettings>().copyGroupTag;
            blueprint.AddOrGet<FilterPlan>();
        }
    }
}
