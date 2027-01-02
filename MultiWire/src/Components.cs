using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace MultiWire
{
    /// <summary>The cables and ports of the loaded game.</summary>
    public sealed class WireWorld : IGameLinks
    {
        private static readonly AccessTools.FieldRef<UtilityNetworkManager<ElectricalUtilityNetwork, Wire>, Dictionary<int, object>> LinksOf =
            AccessTools.FieldRefAccess<UtilityNetworkManager<ElectricalUtilityNetwork, Wire>, Dictionary<int, object>>("semiVirtualLinks");

        private static WireWorld current;

        private readonly UtilityNetworkManager<ElectricalUtilityNetwork, Wire> system;
        private bool dirty;

        public Network Net { get; } = new Network(Neighbours);
        public Links Links { get; }
        public WireView View { get; } = new WireView();

        private WireWorld(UtilityNetworkManager<ElectricalUtilityNetwork, Wire> system)
        {
            this.system = system;
            Links = new Links(Net, this);
        }

        /// <summary>Starts over when another save has been loaded.</summary>
        public static WireWorld Get()
        {
            if (Existing == null)
            {
                current?.View.Dispose();
                current = new WireWorld(Game.Instance.electricalConduitSystem);
            }
            return current;
        }

        /// <summary>Null until something of the mod has been built.</summary>
        public static WireWorld Existing =>
            current != null && Game.Instance != null && current.system == Game.Instance.electricalConduitSystem ? current : null;

        /// <summary>In pairs, so the frames of the graphics have the same order: left, right, up, down.</summary>
        public static int[] Neighbours(int cell) =>
            new[] { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) };

        /// <summary>A cable or port is new, gone or changed.</summary>
        public void MarkDirty() => dirty = true;

        /// <summary>Called right before the game finds its circuits, which it only does when something has changed.</summary>
        public bool BeforeCircuits()
        {
            if (!dirty && !system.IsDirty) return false;
            dirty = false;
            Links.Update();
            ForgetLimits();
            return true;
        }

        private Dictionary<UtilityNetwork, CableCircuit> circuits;

        /// <summary>The circuits are new, or a port has been joined or cut off.</summary>
        public void ForgetLimits() => circuits = null;

        /// <summary>Null for a circuit without any ports of the mod.</summary>
        public CableCircuit CircuitOf(ElectricalUtilityNetwork network)
        {
            if (circuits == null)
            {
                circuits = new Dictionary<UtilityNetwork, CableCircuit>();
                foreach (IPort port in Links.Ports)
                {
                    if (!(system.GetNetworkForCell(port.Cell) is ElectricalUtilityNetwork found) || !(port is WirePort building)) continue;
                    if (!circuits.TryGetValue(found, out CableCircuit circuit)) circuits[found] = circuit = new CableCircuit(found);
                    if (Links.IsLinked(port) && building.TryGetComponent(out PortLimit limit)) circuit.Ports.Add(limit);
                }
            }
            return circuits.TryGetValue(network, out CableCircuit known) ? known : null;
        }

        object IGameLinks.Get(int cell) => LinksOf(system).TryGetValue(cell, out object key) ? key : null;
        void IGameLinks.Add(int cell, object key) => system.AddSemiVirtualLink(cell, key);
        void IGameLinks.Remove(int cell, object key) => system.RemoveSemiVirtualLink(cell, key);

        bool IGameLinks.HasWire(int cell)
        {
            GameObject go = Grid.Objects[cell, (int)ObjectLayer.Wire];
            return go != null && go.TryGetComponent(out Wire _) && go.TryGetComponent(out BuildingComplete _);
        }

        public static string ChannelName(int channel) =>
            "<color=#" + ColorUtility.ToHtmlStringRGB(ModStrings.ChannelColors[channel]) + ">" + ModStrings.ChannelNames[channel] + "</color>";

        /// <summary>The load of the circuit in a cell, in the same colours as the game uses for wires.</summary>
        public static string Load(int cell)
        {
            CircuitManager circuits = Game.Instance.circuitManager;
            ushort id = circuits.GetCircuitID(cell);
            if (id == CircuitManager.INVALID_ID) return ModStrings.Unused;
            float used = Mathf.Max(0f, circuits.GetWattsUsedByCircuit(id)), most = circuits.GetMaxSafeWattageForCircuit(id);
            float needed = circuits.GetWattsNeededWhenActive(id);
            string load = string.Format(ModStrings.Load, GameUtil.GetFormattedWattage(used), GameUtil.GetFormattedWattage(most));
            // White means nothing is wrong, and cannot be read in the light panels.
            Color colour = GameUtil.GetWireLoadColorValue(used, most, needed);
            if (colour != Color.white) load = "<color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">" + load + "</color>";
            return load
                + "\n    " + string.Format(ModStrings.Needs, GameUtil.GetFormattedWattage(needed))
                + (most < Limit.Watts ? "\n    " + ModStrings.Limited : "");
        }
    }

    /// <summary>Draws the cable joined to its neighbours. On the finished cable and on its blueprint.</summary>
    public class CableVisual : KMonoBehaviour
    {
        [SerializeField] public bool isBlueprint;
        private int cell;

        /// <summary>Which neighbours it is joined to, one bit each: left, right, up, down. Also the frame in the graphics.</summary>
        public int Arms { get; private set; }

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
            if (!isBlueprint) WireWorld.Existing?.View.Redraw(cell);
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
            foreach (int other in WireWorld.Neighbours(cell)) At(other, removed)?.Refresh(removed);
        }

        private void Refresh(CableVisual removed)
        {
            var anim = GetComponent<KBatchedAnimController>();
            int[] cells = WireWorld.Neighbours(cell);
            string name = "";
            Arms = 0;
            for (int i = 0; i < cells.Length; i++)
                if (At(cells[i], removed) != null) { name += "LRUD"[i]; Arms |= 1 << i; }
            if (!isBlueprint) WireWorld.Existing?.View.Redraw(cell);
            if (name == "") name = "None";
            anim.Play(isBlueprint ? name + "_place" : name);
        }
    }

    /// <summary>Deconstructing takes half the building time, as with the game's own pipes and wires, and the icon stays until it is done.</summary>
    public static class Deconstruct
    {
        /// <summary>For the finished building in its config. Without this it is 30 seconds, as for a machine.</summary>
        public static void Quick(GameObject go) => go.GetComponent<Deconstructable>().customWorkTime = go.GetComponent<Building>().Def.ConstructionTime * 0.5f;

        /// <summary>The game takes the icon away when a duplicant begins, and does not put it back when that one is called away.</summary>
        public static void KeepSign(Component building)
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

    /// <summary>One piece of cable.</summary>
    public class Cable : KMonoBehaviour, ISingleSliderControl
    {
        public string SliderTitleKey => ModStrings.LimitTitle;
        public string SliderUnits => " kW";
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => Limit.Least;
        public float GetSliderMax(int index) => Limit.Most;
        public float GetSliderValue(int index) => Limit.Watts / 1000f;
        public void SetSliderValue(float value, int index) => Limit.Pick(value);
        public string GetSliderTooltipKey(int index) => ModStrings.LimitTooltip;
        public string GetSliderTooltip(int index) => ModStrings.LimitTooltipText;

        private static StatusItem status;
        private WireWorld world;
        private int cell;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Deconstruct.KeepSign(this);
            cell = Grid.PosToCell(this);
            world = WireWorld.Get();
            world.Net.Add(cell);
            world.MarkDirty();
            world.View.Redraw(cell);
            if (status == null)
                status = new StatusItem("MultiWireCable", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((Cable)data).Describe());
            GetComponent<KSelectable>().AddStatusItem(status, this);
        }

        protected override void OnCleanUp()
        {
            if (world != null)
            {
                world.Net.Remove(cell);
                world.MarkDirty();
            }
            base.OnCleanUp();
        }

        private string Describe()
        {
            string text = ModStrings.WholeLine;
            for (int c = 0; c < Network.Channels; c++)
            {
                List<IPort> ports = world.Links.On(world.Net.Find(cell, c));
                text += "\n" + WireWorld.ChannelName(c) + ": " + (ports.Count == 0 ? ModStrings.Unused
                    : string.Format(ports.Count == 1 ? ModStrings.OnePort : ModStrings.Ports, ports.Count) + ", " + WireWorld.Load(ports[0].Cell));
            }
            return text;
        }
    }

    /// <summary>The channel buttons in the side screen, for finished ports and for their blueprints.</summary>
    public abstract class ChannelChoice : KMonoBehaviour, FewOptionSideScreen.IFewOptionSideScreen
    {
        public abstract int Channel { get; set; }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<ChannelChoice>();
            if (source != null) TakeChannel(source.Channel);
        }

        internal void TakeChannel(int channel)
        {
            if (channel >= Network.Closed && channel < Network.Channels) Channel = channel;
        }

        private static Tag TagOf(int channel) => new Tag("MultiWireChannel" + channel);

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            var options = new FewOptionSideScreen.IFewOptionSideScreen.Option[Network.Channels + 1];
            for (int c = Network.Closed; c < Network.Channels; c++)
                options[c + 1] = new FewOptionSideScreen.IFewOptionSideScreen.Option(TagOf(c), ModStrings.NameOf(c),
                    new Tuple<Sprite, Color>(IconOf(c), Color.white),
                    c == Network.Closed ? ModStrings.ClosedTooltip : ModStrings.ChannelTooltip);
            return options;
        }

        /// <summary>The port itself in each colour. The game's own power icon is red, so it turns muddy when it is coloured.</summary>
        private static Sprite IconOf(int channel) =>
            Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim("multiwire_port_kanim"), channel < 0 ? "iconoff" : "icon" + channel, true);

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            for (int c = Network.Closed; c < Network.Channels; c++)
                if (option.tag == TagOf(c)) Channel = c;
        }

        public Tag GetSelectedOption() => TagOf(Channel);
    }

    /// <summary>The channel picked on a blueprint; the finished port takes it over.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class PortPlan : ChannelChoice
    {
        [Serialize] private int channel = Network.Closed;

        public override int Channel { get => channel; set => channel = value; }
    }

    /// <summary>
    /// What the game damages when the cable is overloaded, and colours in the overlay. It is the bridge of the game, but joins
    /// nothing, and the game's own list of bridges does not know it.
    /// </summary>
    [SkipSaveFileSerialization]
    public class PortLimit : WireUtilityNetworkLink
    {
        protected override void OnConnect(int cell1, int cell2) { }
        protected override void OnDisconnect(int cell1, int cell2) { }
    }

    /// <summary>What each channel can carry. The same for all cables in all saves.</summary>
    public static class Limit
    {
        public const float Least = 1f, Most = 200f;
        private const string Key = "MultiWireMaxKilowatts";
        private static float? picked;

        /// <summary>Follows Conductive Wire until the player picks something, also when another mod changes that.</summary>
        public static float Watts
        {
            get
            {
                if (picked == null) picked = KPlayerPrefs.GetFloat(Key, 0f);
                return picked > 0f ? picked.Value * 1000f : Wire.GetMaxWattageAsFloat(CableConfig.Rating);
            }
        }

        public static void Pick(float kilowatts)
        {
            kilowatts = Mathf.Clamp(Mathf.Round(kilowatts), Least, Most);
            // The slider also reports its value when it is only shown.
            if (Mathf.Approximately(kilowatts * 1000f, Watts)) return;
            picked = kilowatts;
            KPlayerPrefs.SetFloat(Key, kilowatts);
        }
    }

    /// <summary>A circuit that uses the cable or has a plug in it.</summary>
    public sealed class CableCircuit
    {
        private static readonly AccessTools.FieldRef<ElectricalUtilityNetwork, List<Wire>[]> GroupsOf =
            AccessTools.FieldRefAccess<ElectricalUtilityNetwork, List<Wire>[]>("wireGroups");

        private readonly List<Wire>[] groups;
        private readonly List<Wire> all, withoutPlugs;
        /// <summary>The joined ports and plugs.</summary>
        public readonly List<WireUtilityNetworkLink> Ports = new List<WireUtilityNetworkLink>();
        /// <summary>The same in the group with the lowest limit, which the game looks at first.</summary>
        public readonly List<WireUtilityNetworkLink>[] OnlyPorts;

        public CableCircuit(ElectricalUtilityNetwork network)
        {
            groups = GroupsOf(network);
            OnlyPorts = new List<WireUtilityNetworkLink>[groups.Length];
            OnlyPorts[0] = Ports;
            all = groups[(int)CableConfig.Rating];
            withoutPlugs = all?.FindAll(wire => wire != null && !wire.TryGetComponent(out WirePort _));
        }

        /// <summary>A plug is a wire to the game, but has the limit of the cable and not one of the six the game knows.</summary>
        public void HidePlugs() => groups[(int)CableConfig.Rating] = withoutPlugs;
        public void ShowPlugs() => groups[(int)CableConfig.Rating] = all;

        /// <summary>The limit of the ordinary wires and bridges, while the plugs are hidden.</summary>
        public float WeakestOther(List<WireUtilityNetworkLink>[] bridges)
        {
            float weakest = float.PositiveInfinity;
            for (int i = 0; i < groups.Length; i++)
                if (groups[i]?.Count > 0 || bridges[i]?.Count > 0) weakest = Mathf.Min(weakest, Wire.GetMaxWattageAsFloat((Wire.WattageRating)i));
            return weakest;
        }
    }

    /// <summary>Joins the ordinary wire in the same cell to one channel of the cable.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class WirePort : ChannelChoice, IPort
    {
        /// <summary>Is the wire in the cell itself, for the plug of a building.</summary>
        [SerializeField] public bool isPlug;
        // Closed until a channel is picked, so a new port never joins two circuits by mistake.
        [Serialize] private int channel = Network.Closed;

        private static StatusItem status;
        private WireWorld world;
        private int cell;
        private float built = float.NegativeInfinity;

        public int Cell => cell;
        public bool Broken => TryGetComponent(out BuildingHP health) && health.IsBroken;

        public override int Channel
        {
            get => channel;
            set
            {
                channel = value;
                if (isSpawned) ShowChannel();
            }
        }

        /// <summary>Built from a plan within the last second, so the channel comes from there.</summary>
        internal bool JustBuilt => GameClock.Instance.GetTime() - built < 1f;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.NewConstruction, OnBuilt);
            Subscribe((int)GameHashes.BuildingBroken, OnHealthChanged);
            Subscribe((int)GameHashes.BuildingFullyRepaired, OnHealthChanged);
        }

        private void OnBuilt(object data)
        {
            var plan = (data as Component)?.GetComponent<PortPlan>();
            if (plan == null) return;
            Channel = plan.Channel;
            built = GameClock.Instance.GetTime();
        }

        private void OnHealthChanged(object data) => world?.MarkDirty();

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Deconstruct.KeepSign(this);
            cell = Grid.PosToCell(this);
            if (channel < 0 || channel >= Network.Channels) channel = Network.Closed;
            world = WireWorld.Get();
            world.Links.Add(this);
            if (status == null)
                status = new StatusItem("MultiWirePort", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((WirePort)data).Describe());
            GetComponent<KSelectable>().AddStatusItem(status, this);
            if (isPlug) HideWireTexts();
            ShowChannel();
        }

        protected override void OnCleanUp()
        {
            if (world != null)
            {
                world.Links.Remove(this);
                world.View.Redraw(cell);
            }
            base.OnCleanUp();
        }

        void IPort.OnLinked(bool linked) => world?.ForgetLimits();

        private void ShowChannel()
        {
            GetComponent<KBatchedAnimController>().Play(channel == Network.Closed ? "off" : "channel" + channel);
            world.MarkDirty();
            world.View.Redraw(cell);
        }

        private string Describe()
        {
            if (channel == Network.Closed) return ModStrings.PickChannel;
            string name = WireWorld.ChannelName(channel) + ": ";
            Channel line = world.Net.Find(cell, channel);
            if (line == null) return name + ModStrings.NoCable;
            if (!((IGameLinks)world).HasWire(cell)) return name + ModStrings.NoWire;
            if (Broken) return name + ModStrings.IsBroken;
            if (world.Links.IsTaken(this)) return name + ModStrings.Taken;
            int others = world.Links.On(line).Count - 1;
            return name + (others <= 0 ? ModStrings.Alone : string.Format(others == 1 ? ModStrings.JoinsOne : ModStrings.Joins, others))
                + "\n    " + WireWorld.Load(cell) + (isPlug ? "\n" + DescribeMachine() : "");
        }

        /// <summary>The game tells about the plug as a wire, with a limit it does not have.</summary>
        private void HideWireTexts()
        {
            foreach (string name in new[] { "WireCircuitStatus", "WireMaxWattageStatus" })
                if (AccessTools.Field(typeof(Wire), name)?.GetValue(null) is StatusItem text) GetComponent<KSelectable>().RemoveStatusItem(text);
        }

        private string DescribeMachine()
        {
            GameObject machine = Grid.Objects[cell, (int)ObjectLayer.WireConnectors];
            return machine != null && machine.TryGetComponent(out BuildingComplete _)
                ? string.Format(ModStrings.PluggedInto, machine.GetProperName()) : ModStrings.NoMachine;
        }
    }
}
