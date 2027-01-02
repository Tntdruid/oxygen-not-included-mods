using System.Collections.Generic;
using System.Runtime.Serialization;
using KSerialization;
using UnityEngine;

namespace MultiPipe
{
    /// <summary>The network of the loaded game, one for liquid and one for gas. Runs with the game's own pipes, once per second.</summary>
    public sealed class PipeWorld
    {
        private static readonly Dictionary<ConduitType, PipeWorld> worlds = new Dictionary<ConduitType, PipeWorld>();

        private readonly ConduitFlow flow;
        private readonly List<IPort> ports = new List<IPort>();
        /// <summary>Content of pipes that are being replaced, waiting for the new pipe in the cell.</summary>
        private readonly Dictionary<int, Fluid[]> moving = new Dictionary<int, Fluid[]>();

        public Network Net { get; } = new Network(cell => new[]
        {
            Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell)
        });

        private readonly FlowView view;

        private PipeWorld(ConduitFlow flow, ConduitType type)
        {
            this.flow = flow;
            view = new FlowView(Net, PipeKind.Of(type));
            // Before everything else: a building stops if its output pipe is not empty when it looks, which it does first.
            flow.AddConduitUpdater(dt => Net.Step(ports), ConduitFlowPriority.First - 1);
            flow.AddConduitUpdater(dt => { foreach (IPort port in ports) (port as MultiPipePort)?.TakeBack(); }, ConduitFlowPriority.LastPostUpdate);
        }

        /// <summary>Starts over when another save has been loaded.</summary>
        public static PipeWorld Of(ConduitType type)
        {
            ConduitFlow current = Conduit.GetFlowManager(type);
            if (!worlds.TryGetValue(type, out PipeWorld world) || world.flow != current)
            {
                world?.view.Dispose();
                worlds[type] = world = new PipeWorld(current, type);
            }
            return world;
        }

        public static void Draw(ConduitFlow flow)
        {
            if (worlds.TryGetValue(flow.conduitType, out PipeWorld world) && world.flow == flow) world.view.Draw();
        }

        public void AddPort(IPort port) => ports.Add(port);
        public void RemovePort(IPort port) => ports.Remove(port);

        public void Move(int cell, Fluid[] content) => moving[cell] = content;

        public Fluid[] TakeMoved(int cell)
        {
            if (moving.TryGetValue(cell, out Fluid[] content)) moving.Remove(cell);
            return content;
        }

        /// <summary>Does nothing before the world is made, since a new one starts by drawing everything.</summary>
        public static void Redraw(ConduitType type, int cell)
        {
            if (worlds.TryGetValue(type, out PipeWorld world)) world.view.Redraw(cell);
        }

        public static string Describe(Fluid fluid)
        {
            if (fluid.IsEmpty) return ModStrings.Empty;
            string text = ElementLoader.FindElementByHash((SimHashes)fluid.Element).name + " "
                + GameUtil.GetFormattedMass(fluid.Mass) + ", " + GameUtil.GetFormattedTemperature(fluid.Temperature);
            if (fluid.Germs > 0) text += ", " + GameUtil.GetFormattedDisease(fluid.Disease, fluid.Germs);
            return text;
        }

        /// <summary>What a whole channel holds and what runs through it, on short lines.</summary>
        public static string Describe(Pool pool, int channel)
        {
            if (pool == null) return ModStrings.Empty;
            pool.Traffic(channel, out float into, out float from);
            Fluid fluid = pool.Content;
            if (fluid.IsEmpty && into <= 0f && from <= 0f) return ModStrings.Empty;
            string text = (fluid.IsEmpty ? ModStrings.Empty : ElementLoader.FindElementByHash((SimHashes)fluid.Element).name + " "
                    + string.Format(ModStrings.Holds, GameUtil.GetFormattedMass(fluid.Mass), GameUtil.GetFormattedMass(pool.Capacity)))
                + "\n    " + string.Format(ModStrings.Traffic, PerSecond(into), PerSecond(from));
            if (fluid.IsEmpty) return text;
            text += "\n    " + GameUtil.GetFormattedTemperature(fluid.Temperature);
            if (fluid.Germs > 0) text += ", " + GameUtil.GetFormattedDisease(fluid.Disease, fluid.Germs);
            return text;
        }

        public static string PerSecond(float mass) => GameUtil.GetFormattedMass(mass, GameUtil.TimeSlice.PerSecond);

        public static string ChannelName(int channel) =>
            "<color=#" + ColorUtility.ToHtmlStringRGB(ModStrings.ChannelColors[channel]) + ">"
            + ModStrings.ChannelNames[channel] + "</color>";
    }

    /// <summary>Draws the pipe joined to its neighbours. On the finished pipe and on its blueprint.</summary>
    public class MultiPipeVisual : KMonoBehaviour
    {
        [SerializeField] public bool isBlueprint;
        [SerializeField] public ConduitType type = ConduitType.Liquid;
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
            if (!isBlueprint) PipeWorld.Redraw(type, cell);
            base.OnCleanUp();
        }

        private MultiPipeVisual At(int cell, MultiPipeVisual removed)
        {
            if (!Grid.IsValidCell(cell)) return null;
            GameObject go = Grid.Objects[cell, (int)PipeKind.Of(type).Layer];
            if (go == null) return null;
            var visual = go.GetComponent<MultiPipeVisual>();
            return visual == removed ? null : visual;
        }

        private void RefreshNeighbours(MultiPipeVisual removed)
        {
            foreach (int other in new[] { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) })
                At(other, removed)?.Refresh(removed);
        }

        private void Refresh(MultiPipeVisual removed)
        {
            var anim = GetComponent<KBatchedAnimController>();
            int[] cells = { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) };
            string name = "";
            Arms = 0;
            for (int i = 0; i < cells.Length; i++)
                if (At(cells[i], removed) != null) { name += "LRUD"[i]; Arms |= 1 << i; }
            if (!isBlueprint) PipeWorld.Redraw(type, cell);
            if (name == "") name = "None";
            if (isBlueprint && anim.HasAnimation(name + "_place")) name += "_place";
            anim.Play(name);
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

    /// <summary>One pipe. Its part of the content is saved with it.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiPipe : KMonoBehaviour
    {
        [SerializeField] public ConduitType type = ConduitType.Liquid;
        [SerializeField] public float size = 10f;

        [Serialize] private int[] elements;
        [Serialize] private float[] masses;
        [Serialize] private float[] temperatures;
        [Serialize] private int[] diseases;
        [Serialize] private int[] germs;

        private static StatusItem status;
        private PipeWorld world;
        private Node node;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Deconstruct.KeepSign(this);
            world = PipeWorld.Of(type);
            int cell = Grid.PosToCell(this);
            node = new Node(cell, size, world.TakeMoved(cell) ?? Load());
            world.Net.Add(node);
            PipeWorld.Redraw(type, cell);
            Subscribe((int)GameHashes.ObjectReplaced, OnReplaced);
            if (status == null)
                status = new StatusItem("MultiPipeContents", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((MultiPipe)data).Describe());
            GetComponent<KSelectable>().AddStatusItem(status, this);
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenu);
        }

        private List<List<Node>> smaller = new List<List<Node>>();
        private float searched = -1f;
        private int shown;

        /// <summary>Looked up at most once a second, since the status is drawn all the time and a network can be long.</summary>
        private List<List<Node>> Smaller()
        {
            if (searched >= 0f && Time.unscaledTime - searched < 1f) return smaller;
            searched = Time.unscaledTime;
            return smaller = node == null ? new List<List<Node>>() : world.Net.Smaller(node);
        }

        /// <summary>Those that have not been ordered in another size yet.</summary>
        private List<int> Upgradable(BuildingDef def)
        {
            var cells = new List<int>();
            foreach (List<Node> stretch in Smaller())
                foreach (Node small in stretch)
                    if (!def.IsReplacementLayerOccupied(small.Cell)) cells.Add(small.Cell);
            return cells;
        }

        private void OnRefreshUserMenu(object data)
        {
            searched = -1f;
            int places = Smaller().Count;
            if (places == 0) return;
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo("action_follow_cam", ModStrings.ShowSmaller, ShowNext,
                Action.NumActions, null, null, null, string.Format(ModStrings.ShowSmallerTooltip, places)));
            BuildingDef def = GetComponent<Building>().Def;
            int count = Upgradable(def).Count;
            if (count == 0) return;
            Element element = GetComponent<PrimaryElement>().Element;
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo("action_repair", ModStrings.Upgrade, Upgrade,
                Action.NumActions, null, null, null, string.Format(ModStrings.UpgradeTooltip, count, this.GetProperName(),
                    GameUtil.GetFormattedMass(count * def.Mass[0]), element.name)));
        }

        /// <summary>Moves the camera to one place after the other. This pipe stays selected, so the button stays too.</summary>
        private void ShowNext()
        {
            List<List<Node>> places = Smaller();
            if (places.Count == 0) return;
            int index = shown++ % places.Count;
            List<Node> stretch = places[index];
            int cell = stretch[0].Cell;
            GameUtil.FocusCamera(cell);
            GameObject go = Grid.Objects[cell, (int)PipeKind.Of(type).Layer];
            if (go != null)
                PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building,
                    string.Format(ModStrings.SmallerHere, index + 1, places.Count, stretch.Count), go.transform, 5f);
        }

        /// <summary>Orders this size, in the same material, on top of all the smaller pipes, just as when the player drags it over them.</summary>
        private void Upgrade()
        {
            searched = -1f;
            BuildingDef def = GetComponent<Building>().Def;
            var material = new List<Tag> { GetComponent<PrimaryElement>().Element.tag };
            foreach (int cell in Upgradable(def))
            {
                GameObject old = def.GetReplacementCandidate(cell);
                if (old == null || !def.CanReplace(old)) continue;
                GameObject blueprint = def.TryReplaceTile(def.BuildingPreview, Grid.CellToPosCBC(cell, Grid.SceneLayer.Building), Orientation.Neutral, material);
                if (blueprint == null) continue;
                Grid.Objects[cell, (int)def.ReplacementLayer] = blueprint;
                if (PlanScreen.Instance != null && blueprint.TryGetComponent(out Prioritizable priority))
                    priority.SetMasterPriority(PlanScreen.Instance.GetBuildingPriority());
            }
            Game.Instance.userMenu.Refresh(gameObject);
        }

        /// <summary>Another size has been built on top of this pipe: it takes over the content.</summary>
        private void OnReplaced(object data)
        {
            if (node == null) return;
            world.Move(node.Cell, world.Net.Remove(node));
            node = null;
        }

        protected override void OnCleanUp()
        {
            if (node != null)
            {
                Fluid[] content = world.Net.Remove(node);
                if (!App.IsExiting && !KMonoBehaviour.isLoadingScene) Spill(HandOver(content));
                node = null;
            }
            base.OnCleanUp();
        }

        /// <summary>Instant building replaces a pipe without telling it, so look for a new pipe in the cell.</summary>
        private Fluid[] HandOver(Fluid[] content)
        {
            GameObject go = Grid.Objects[node.Cell, (int)PipeKind.Of(type).Layer];
            if (go == null || go == gameObject || !go.TryGetComponent(out MultiPipe next)) return content;
            if (next.node != null) return world.Net.Give(next.node, content);
            world.Move(node.Cell, content);
            return new Fluid[0];
        }

        private void Spill(Fluid[] content)
        {
            foreach (Fluid fluid in content)
                if (!fluid.IsEmpty)
                    SimMessages.AddRemoveSubstance(node.Cell, (SimHashes)fluid.Element,
                        CellEventLogger.Instance.ConduitFlowEmptyConduit, fluid.Mass, fluid.Temperature,
                        fluid.Disease, fluid.Germs);
        }

        private string Describe()
        {
            string text = ModStrings.WholeLine + "\n";
            float flow = size;
            for (int c = 0; c < Network.Channels; c++)
            {
                Pool pool = world.Net.GetPool(Grid.PosToCell(this), c);
                if (pool != null) flow = Mathf.Min(flow, pool.Flow);
                text += PipeWorld.ChannelName(c) + ": " + PipeWorld.Describe(pool, c) + "\n";
            }
            text += string.Format(ModStrings.Flow, GameUtil.GetFormattedMass(flow, GameUtil.TimeSlice.PerSecond));
            if (flow >= size) return text;
            int count = 0;
            foreach (List<Node> stretch in Smaller()) count += stretch.Count;
            return text + "\n" + string.Format(ModStrings.LimitedFlow, count);
        }

        [OnSerializing]
        private void Save()
        {
            if (node == null) return;
            Fluid[] shares = world.Net.GetShares(node);
            int n = shares.Length;
            elements = new int[n];
            masses = new float[n];
            temperatures = new float[n];
            diseases = new int[n];
            germs = new int[n];
            for (int c = 0; c < n; c++)
            {
                elements[c] = shares[c].Element;
                masses[c] = shares[c].Mass;
                temperatures[c] = shares[c].Temperature;
                germs[c] = shares[c].Germs;
                // The index of a germ type can change between game versions; its hash does not.
                if (shares[c].Germs > 0) diseases[c] = Db.Get().Diseases[shares[c].Disease].id.HashValue;
            }
        }

        private Fluid[] Load()
        {
            if (elements == null) return null;
            var content = new Fluid[elements.Length];
            for (int c = 0; c < content.Length; c++)
            {
                bool known = elements[c] != 0 && ElementLoader.FindElementByHash((SimHashes)elements[c]) != null;
                content[c] = known
                    ? new Fluid(elements[c], masses[c], temperatures[c],
                        germs[c] > 0 ? Db.Get().Diseases.GetIndex(diseases[c]) : Fluid.NoDisease, germs[c])
                    : Fluid.Empty;
            }
            return content;
        }
    }

    /// <summary>The channel buttons in the side screen, for finished ports and for their blueprints.</summary>
    public abstract class ChannelChoice : KMonoBehaviour, FewOptionSideScreen.IFewOptionSideScreen
    {
        /// <summary>Not for outputs.</summary>
        [SerializeField] public bool canSort;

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

        /// <summary>The channel of another port, unless this one does not have it.</summary>
        internal void TakeChannel(int channel)
        {
            if (channel < Network.Sort || channel >= Network.Channels || channel == Network.Sort && !canSort) return;
            Channel = channel;
        }

        private static Tag TagOf(int channel) => new Tag("MultiPipeChannel" + channel);

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            var options = new List<FewOptionSideScreen.IFewOptionSideScreen.Option> { OptionOf(Network.Closed, ModStrings.ClosedTooltip) };
            // Before the channels: the list only shows four rows without scrolling.
            if (canSort) options.Add(OptionOf(Network.Sort, ModStrings.SortTooltip));
            for (int c = 0; c < Network.Channels; c++) options.Add(OptionOf(c, ModStrings.ChannelTooltip));
            return options.ToArray();
        }

        private static FewOptionSideScreen.IFewOptionSideScreen.Option OptionOf(int channel, string tooltip) =>
            new FewOptionSideScreen.IFewOptionSideScreen.Option(TagOf(channel), ModStrings.NameOf(channel),
                new Tuple<Sprite, Color>(Assets.GetSprite("icon_category_plumbing"), ModStrings.ColorOf(channel)), tooltip);

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            for (int c = Network.Sort; c < Network.Channels; c++)
                if (option.tag == TagOf(c)) Channel = c;
        }

        public Tag GetSelectedOption() => TagOf(Channel);
    }

    /// <summary>The channel picked on a blueprint; the finished port takes it over.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiPipePortPlan : ChannelChoice
    {
        [Serialize] private int channel = Network.Closed;

        public override int Channel { get => channel; set => channel = value; }
    }

    /// <summary>The piece of ordinary pipe in a connector.</summary>
    [SkipSaveFileSerialization]
    public class ConnectorConduit : Conduit
    {
        /// <summary>An ordinary pipe warns here when it leads nowhere, but this one leads to the Multi-Pipe.</summary>
        protected override void OnConduitFlowRebuilt(object data) { }
    }

    /// <summary>Joins an ordinary pipe in the same cell to one channel. A connector is that pipe itself.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiPipePort : ChannelChoice, IPort
    {
        [SerializeField] public bool isInput;
        /// <summary>Goes the way the building in the cell needs, instead of always in or out.</summary>
        [SerializeField] public bool isConnector;
        [SerializeField] public ConduitType type = ConduitType.Liquid;
        // Closed until a channel is picked, so a new port never lets the wrong thing through.
        [Serialize] private int channel = Network.Closed;

        [Serialize] private int[] sorted = new int[Network.Channels];

        private static StatusItem status;
        private PipeWorld world;
        private int cell;

        public int[] Sorted => sorted;

        private GameObject building;
        private bool fills, empties;

        public int Cell => cell;
        public bool IsInput => isConnector ? FindBuilding() && fills : isInput;
        int IPort.Channel => isConnector && !FindBuilding() ? Network.Closed : channel;

        /// <summary>Whether a finished building has a pipe connection here. Only looks closer when it is another building.</summary>
        private bool FindBuilding()
        {
            GameObject found = Grid.Objects[cell, (int)PipeKind.Of(type).PortLayer];
            if (found != building || found == null)
            {
                building = found;
                fills = empties = false;
                if (found != null && found.TryGetComponent(out BuildingComplete complete)) Inspect(complete);
            }
            // Tried until it succeeds: the game sorts out its pipe networks a moment after something is built.
            if (building != null && !fills && !empties) InspectNetwork();
            return fills || empties;
        }

        /// <summary>Main and extra connections, found the same way as the buildings do it themselves.</summary>
        private void Inspect(BuildingComplete target)
        {
            BuildingDef def = target.Def;
            fills = def.OutputConduitType == type && target.GetUtilityOutputCell() == cell;
            empties = def.InputConduitType == type && target.GetUtilityInputCell() == cell;
            int origin = target.NaturalBuildingCell();
            foreach (ISecondaryOutput extra in target.GetComponents<ISecondaryOutput>())
                fills |= extra.HasSecondaryConduitType(type) && Grid.OffsetCell(origin, extra.GetSecondaryConduitOffset(type)) == cell;
            foreach (ISecondaryInput extra in target.GetComponents<ISecondaryInput>())
                empties |= extra.HasSecondaryConduitType(type) && Grid.OffsetCell(origin, extra.GetSecondaryConduitOffset(type)) == cell;
        }

        /// <summary>
        /// Other mods can give a building ports of their own kind, which only the pipe network knows. Used last, since
        /// the game's own overflow valve is listed there with an output as an input.
        /// </summary>
        private void InspectNetwork()
        {
            if (!(Conduit.GetNetworkManager(type).GetNetworkForCell(cell) is FlowUtilityNetwork network)) return;
            foreach (FlowUtilityNetwork.IItem item in network.sources) fills |= item.Cell == cell && item.GameObject == building;
            foreach (FlowUtilityNetwork.IItem item in network.sinks) empties |= item.Cell == cell && item.GameObject == building;
        }

        public override int Channel
        {
            get => channel;
            set
            {
                channel = value;
                // Picking again starts the sorting over.
                sorted = new int[Network.Channels];
                if (isSpawned) ShowChannel();
            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.NewConstruction, OnBuilt);
        }

        private void OnBuilt(object data)
        {
            var plan = (data as Component)?.GetComponent<MultiPipePortPlan>();
            if (plan == null) return;
            Channel = plan.Channel;
            built = GameClock.Instance.GetTime();
        }

        private float built = float.NegativeInfinity;

        /// <summary>Built from a plan within the last second, so the channel comes from there.</summary>
        internal bool JustBuilt => GameClock.Instance.GetTime() - built < 1f;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Deconstruct.KeepSign(this);
            cell = Grid.PosToCell(this);
            if (channel >= Network.Channels || channel < 0 && !(canSort && channel == Network.Sort)) channel = Network.Closed;
            if (sorted == null || sorted.Length != Network.Channels) sorted = new int[Network.Channels];
            world = PipeWorld.Of(type);
            world.AddPort(this);
            if (status == null)
                status = new StatusItem("MultiPipePort", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((MultiPipePort)data).Describe());
            GetComponent<KSelectable>().AddStatusItem(status, this);
            ShowChannel();
        }

        protected override void OnCleanUp()
        {
            world?.RemovePort(this);
            PipeWorld.Redraw(type, cell);
            base.OnCleanUp();
        }

        private void ShowChannel()
        {
            GetComponent<KBatchedAnimController>().Play(channel == Network.Sort ? "sort" : channel == Network.Closed ? "off" : "channel" + channel);
            PipeWorld.Redraw(type, cell);
        }

        private string Describe()
        {
            if (channel == Network.Closed) return ModStrings.PickChannel;
            if (channel == Network.Sort) return DescribeSorting();
            string name = PipeWorld.ChannelName(channel) + ": ";
            Pool pool = world.Net.GetPool(cell, channel);
            if (pool == null) return name + ModStrings.NoMultiPipe;
            if (isConnector)
            {
                if (!FindBuilding()) return name + ModStrings.NoBuilding;
                name = string.Format(fills ? ModStrings.TakesFrom : ModStrings.DeliversTo, building.GetProperName()) + "\n" + name;
            }
            if (IsInput && !pool.Content.CanMix(Peek()))
                return name + string.Format(ModStrings.Blocked, PipeWorld.Describe(pool.Content)) + "\n" + ModStrings.TrySort;
            return name + PipeWorld.Describe(pool, channel) + "\n" + string.Format(IsInput ? ModStrings.PutsIn : ModStrings.TakesOut,
                PipeWorld.PerSecond(Mathf.Abs(world.Net.Find(cell).Mean(channel)))) + (IsInput && pool.IsFull ? "\n" + ModStrings.Full : "");
        }

        private string DescribeSorting()
        {
            if (world.Net.Find(cell) == null) return ModStrings.SortName + ": " + ModStrings.NoMultiPipe;
            if (isConnector && !FindBuilding()) return ModStrings.SortName + ": " + ModStrings.NoBuilding;
            if (!IsInput) return ModStrings.SortWrongWay;
            string text = ModStrings.Sorts;
            if (isConnector) text = string.Format(ModStrings.TakesFrom, building.GetProperName()) + "\n" + text;
            for (int c = 0; c < Network.Channels; c++)
                if (sorted[c] != 0)
                    text += "\n" + PipeWorld.ChannelName(c) + ": " + ElementName(sorted[c])
                        + (world.Net.GetPool(cell, c).IsFull ? ". " + ModStrings.Full : "");
            Fluid waiting = Peek();
            if (!waiting.IsEmpty && System.Array.IndexOf(sorted, waiting.Element) < 0)
                text += "\n" + string.Format(ModStrings.SortNoChannel, ElementName(waiting.Element));
            return text;
        }

        private static string ElementName(int element) => ElementLoader.FindElementByHash((SimHashes)element)?.name ?? "?";

        public Fluid Peek() => Convert(Conduit.GetFlowManager(type).GetContents(cell));

        public Fluid Take(float mass) => Convert(Conduit.GetFlowManager(type).RemoveElement(cell, mass));

        public float Give(Fluid fluid)
        {
            ConduitFlow flow = Conduit.GetFlowManager(type);
            Node node = isConnector ? world.Net.Find(cell) : null;
            if (node == null) return flow.AddElement(cell, (SimHashes)fluid.Element, fluid.Mass, fluid.Temperature, fluid.Disease, fluid.Germs);
            // No ordinary pipe has to carry this, so a building gets as much as the Multi-Pipe can move.
            if (!flow.HasConduit(cell)) return 0f;
            Fluid held = Peek();
            if (!held.CanMix(fluid)) return 0f;
            Fluid part = fluid.Part(node.Size - held.Mass);
            if (part.IsEmpty) return 0f;
            held.Add(part);
            flow.SetContents(cell, new ConduitFlow.ConduitContents((SimHashes)held.Element, held.Mass, held.Temperature, held.Disease, held.Germs));
            return part.Mass;
        }

        /// <summary>What a building had no room for goes back, since a save only keeps what an ordinary pipe can hold.</summary>
        internal void TakeBack()
        {
            if (!isConnector || channel < 0) return;
            float excess = Peek().Mass - PipeKind.Of(type).Unit;
            if (excess <= Fluid.Epsilon || IsInput) return;
            if (world.Net.GetPool(cell, channel)?.Content.CanMix(Peek()) == true) world.Net.GiveBack(cell, channel, Take(excess));
        }

        private static Fluid Convert(ConduitFlow.ConduitContents contents) =>
            contents.element == SimHashes.Vacuum || contents.mass <= 0f
                ? Fluid.Empty
                : new Fluid((int)contents.element, contents.mass, contents.temperature, contents.diseaseIdx, contents.diseaseCount);
    }
}
