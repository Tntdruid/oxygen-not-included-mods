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
            flow.AddConduitUpdater(dt => Net.Step(ports));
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
            string text = "";
            float flow = size;
            for (int c = 0; c < Network.Channels; c++)
            {
                Pool pool = world.Net.GetPool(Grid.PosToCell(this), c);
                if (pool != null) flow = Mathf.Min(flow, pool.Flow);
                text += PipeWorld.ChannelName(c) + ": " + PipeWorld.Describe(pool == null ? Fluid.Empty : pool.Content) + "\n";
            }
            return text + string.Format(flow < size ? ModStrings.LimitedFlow : ModStrings.Flow,
                GameUtil.GetFormattedMass(flow, GameUtil.TimeSlice.PerSecond));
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
        public abstract int Channel { get; set; }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<ChannelChoice>();
            if (source != null) Channel = source.Channel;
        }

        private static Tag TagOf(int channel) => new Tag("MultiPipeChannel" + channel);

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            var options = new FewOptionSideScreen.IFewOptionSideScreen.Option[Network.Channels + 1];
            Sprite icon = Assets.GetSprite("icon_category_plumbing");
            for (int c = Network.Closed; c < Network.Channels; c++)
                options[c + 1] = new FewOptionSideScreen.IFewOptionSideScreen.Option(TagOf(c), ModStrings.NameOf(c),
                    new Tuple<Sprite, Color>(icon, ModStrings.ColorOf(c)),
                    c == Network.Closed ? ModStrings.ClosedTooltip : ModStrings.ChannelTooltip);
            return options;
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            for (int c = Network.Closed; c < Network.Channels; c++)
                if (option.tag == TagOf(c)) Channel = c;
        }

        public Tag GetSelectedOption() => TagOf(Channel);
    }

    /// <summary>The channel picked on a blueprint; the finished port takes it over.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiPipePortPlan : ChannelChoice
    {
        [SerializeField] public ConduitType type = ConduitType.Liquid;
        [Serialize] private int channel = Network.Closed;

        public override int Channel { get => channel; set => channel = value; }
    }

    /// <summary>Joins an ordinary pipe in the same cell to one channel.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MultiPipePort : ChannelChoice, IPort
    {
        [SerializeField] public bool isInput;
        [SerializeField] public ConduitType type = ConduitType.Liquid;
        // Closed until a channel is picked, so a new port never lets the wrong thing through.
        [Serialize] private int channel = Network.Closed;

        private static StatusItem status;
        private PipeWorld world;
        private int cell;

        public int Cell => cell;
        public bool IsInput => isInput;

        public override int Channel
        {
            get => channel;
            set { channel = value; if (isSpawned) ShowChannel(); }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.NewConstruction, OnBuilt);
        }

        private void OnBuilt(object data)
        {
            var plan = (data as Component)?.GetComponent<MultiPipePortPlan>();
            if (plan != null) Channel = plan.Channel;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            cell = Grid.PosToCell(this);
            if (channel < 0 || channel >= Network.Channels) channel = Network.Closed;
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
            GetComponent<KBatchedAnimController>().Play(channel == Network.Closed ? "off" : "channel" + channel);
            PipeWorld.Redraw(type, cell);
        }

        private string Describe()
        {
            if (channel == Network.Closed) return ModStrings.PickChannel;
            string name = PipeWorld.ChannelName(channel) + ": ";
            Pool pool = world.Net.GetPool(cell, channel);
            if (pool == null) return name + ModStrings.NoMultiPipe;
            if (isInput && !pool.Content.CanMix(Peek()))
                return name + string.Format(ModStrings.Blocked, PipeWorld.Describe(pool.Content));
            return name + PipeWorld.Describe(pool.Content);
        }

        public Fluid Peek() => Convert(Conduit.GetFlowManager(type).GetContents(cell));

        public Fluid Take(float mass) => Convert(Conduit.GetFlowManager(type).RemoveElement(cell, mass));

        public float Give(Fluid fluid) => Conduit.GetFlowManager(type).AddElement(cell, (SimHashes)fluid.Element,
            fluid.Mass, fluid.Temperature, fluid.Disease, fluid.Germs);

        private static Fluid Convert(ConduitFlow.ConduitContents contents) =>
            contents.element == SimHashes.Vacuum || contents.mass <= 0f
                ? Fluid.Empty
                : new Fluid((int)contents.element, contents.mass, contents.temperature, contents.diseaseIdx, contents.diseaseCount);
    }
}
