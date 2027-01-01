using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Keeps an eye on what the network holds: a window shows how fast each item comes or goes, and the chosen items give a
    /// warning before they run out.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkMonitor : StoragePort, ISingleSliderControl, ISim4000ms
    {
        private const float MinCycles = 1f, MaxCycles = 50f;

        /// <summary>Warns when a chosen item lasts less than this many cycles.</summary>
        [Serialize] private float limit = 5f;
        // The history as the game can save it.
        [Serialize] private List<float> times;
        [Serialize] private List<Tag> kinds;
        [Serialize] private List<float> amounts;

        private History<Tag> history = new History<Tag>();

        /// <summary>Stands for the joules in the batteries of the network, in the same list as the items.</summary>
        public static readonly Tag Power = new Tag("StorageNetworkPower");
        [Serialize] private bool warnPower;
        /// <summary>Over the last minute only: a battery does not last for cycles.</summary>
        private readonly History<Tag> powerHistory = new History<Tag>(0.1f, 0.01f, 0.02f);
        private float joules, capacity;
        private bool HasPower => capacity > 0f;
        private float Charge => HasPower ? joules / capacity : 0f;
        private Dictionary<Tag, float> stock = new Dictionary<Tag, float>();
        private readonly HashSet<Tag> low = new HashSet<Tag>();
        private Notifier notifier;
        private Notification warning;
        private TreeFilterable chosen;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;

        private static float Now => GameClock.Instance.GetTimeInCycles();
        public static string NameOf(Tag tag) => tag == Power ? ModStrings.BatteryPower : STRINGS.UI.StripLinkFormatting(tag.ProperName());

        protected override void OnSpawn()
        {
            notifier = gameObject.AddOrGet<Notifier>();
            chosen = GetComponent<TreeFilterable>();
            history = History<Tag>.Unpack(times, kinds, amounts);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            base.OnSpawn();
        }

        protected override void OnCleanUp()
        {
            warning?.Clear();
            warning = null;
            base.OnCleanUp();
        }

        [OnSerializing]
        private void OnSaving() => history.Pack(out times, out kinds, out amounts);

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<NetworkMonitor>();
            if (source == null) return;
            limit = source.limit;
            warnPower = source.warnPower;
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", ModStrings.ShowMonitor, () => MonitorScreen.Show(this, toggle: true), Action.NumActions, null, null, null, ModStrings.ShowMonitorTooltip));

        public void Sim4000ms(float dt) => Measure();

        /// <summary>Counts, and looks for what runs low. While the network is down nothing is known, so nothing is noted.</summary>
        public void Measure()
        {
            if (Online)
            {
                stock = Machine.Stock(Group);
                if (history.Due(Now)) history.Add(Now, stock);
                joules = capacity = 0f;
                foreach (BatteryPort battery in Group.Ports.OfType<BatteryPort>())
                {
                    joules += battery.Joules;
                    capacity += battery.Capacity;
                }
                if (HasPower && powerHistory.Due(Now)) powerHistory.Add(Now, new Dictionary<Tag, float> { [Power] = joules });
            }
            bool more = false, fewer = low.RemoveWhere(tag => !Online || !Warns(tag) || !IsLow(tag, true)) > 0;
            if (Online) foreach (Tag tag in Watched) if (!low.Contains(tag) && IsLow(tag, false)) more |= low.Add(tag);
            if (more || fewer) Warn(more);
        }

        private bool IsLow(Tag tag, bool before) => tag == Power ? HasPower && Network.PowerLow(before, Charge) : Network.RunsLow(before, Amount(tag), Change(tag), limit);

        private void Warn(bool sound)
        {
            warning?.Clear();
            warning = null;
            if (low.Count == 0) return;
            warning = new Notification(string.Format(ModStrings.RunningLow, string.Join(", ", low.Select(NameOf).OrderBy(name => name))), NotificationType.BadMinor,
                (list, data) => ModStrings.RunningLowTooltip + "\n" + string.Join("\n", low.Select(Explain)), expires: false,
                custom_click_callback: data => MonitorScreen.Show(this, toggle: false)) { playSound = sound };
            notifier.Add(warning);
        }

        private string Explain(Tag tag)
        {
            float amount = Amount(tag);
            float? left = Left(tag);
            return "    " + NameOf(tag) + ": " + (amount <= Network.Epsilon ? ModStrings.UsedUp
                : Format(tag, amount) + (left.HasValue ? ", " + string.Format(ModStrings.EmptyIn, Lasts(tag, left.Value)) : ""));
        }

        /// <summary>Everything there is, what there was lately, and what is chosen.</summary>
        public IEnumerable<Tag> Kinds => stock.Keys.Concat(history.Keys).Concat(Watched).Concat(HasPower ? new[] { Power } : new Tag[0]).Distinct();
        private IEnumerable<Tag> Watched => warnPower ? Accepted.Concat(new[] { Power }) : Accepted;
        /// <summary>Joules, or units, which are kilograms for everything that does not come in pieces.</summary>
        public float Amount(Tag tag) => tag == Power ? joules : stock.TryGetValue(tag, out float amount) ? amount : 0f;
        /// <summary>Per cycle, or null when it has not watched for long enough.</summary>
        public float? Change(Tag tag) => (tag == Power ? powerHistory : history).Change(tag, Amount(tag), Now);
        /// <summary>Cycles until it is used up, or null when it is not on its way to that.</summary>
        public float? Left(Tag tag) => Network.CyclesLeft(Amount(tag), Change(tag));
        public bool Warns(Tag tag) => tag == Power ? warnPower : Accepted.Contains(tag);

        public static string Format(Tag tag, float amount) => tag == Power ? GameUtil.GetFormattedJoules(amount) : GameUtil.GetFormattedByTag(tag, amount);
        /// <summary>The name in the window.</summary>
        public string Title(Tag tag) => tag == Power ? NameOf(tag) + " " + GameUtil.GetFormattedPercent(Charge * 100f) : NameOf(tag);
        public static string Lasts(Tag tag, float cycles) => tag == Power && cycles < 1f ? string.Format(ModStrings.Seconds, Mathf.RoundToInt(cycles * 600f))
            : cycles > 99f ? "99+" : string.Format(ModStrings.Cycles, cycles.ToString("0.0"));
        public bool Low(Tag tag) => low.Contains(tag);
        public bool Counts => Online;

        public void ToggleWarning(Tag tag)
        {
            if (tag == Power) warnPower = !warnPower;
            else if (Warns(tag)) chosen.RemoveTagFromFilter(tag);
            else chosen.AddTagToFilter(tag);
            Measure();
        }

        protected override void Refresh()
        {
            string anim = !Online ? "off" : low.Count > 0 ? "alarm" : "on";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        protected override string Describe()
        {
            if (Group == null || State == PortState.NoCable) return ModStrings.NoCable;
            if (!Online) return ModStrings.Offline;
            string text = ModStrings.Online + "\n";
            if (low.Count > 0) return text + string.Format(ModStrings.RunningLow, "") + "\n" + string.Join("\n", low.Select(Explain));
            return text + (Accepted.Count == 0 && !warnPower ? ModStrings.NothingWatched : string.Format(ModStrings.NothingLow, limit));
        }

        public string SliderTitleKey => ModStrings.WarnTitleKey;
        public string SliderUnits => "";
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => MinCycles;
        public float GetSliderMax(int index) => MaxCycles;
        public float GetSliderValue(int index) => limit;
        public void SetSliderValue(float value, int index)
        {
            limit = Mathf.Clamp(Mathf.Round(value), MinCycles, MaxCycles);
            Measure();
        }
        public string GetSliderTooltipKey(int index) => ModStrings.WarnTooltipKey;
        public string GetSliderTooltip(int index) => Strings.Get(ModStrings.WarnTooltipKey);
    }

    public class MonitorConfig : PortConfig
    {
        public const string ID = "StorageNetworkMonitor";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = CreateDef(ID, "storagenetwork_monitor_kanim");
            def.ObjectLayer = ObjectLayer.Building;
            def.SceneLayer = Grid.SceneLayer.Building;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.GetComponent<Storage>().storageFilters = Items.WithFluids;
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
        }

        protected override void AddPort(GameObject go) => go.AddOrGet<NetworkMonitor>();
    }
}
