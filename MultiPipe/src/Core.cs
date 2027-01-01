// The channel network. No game types in here, so tests/ can run it without the game.
using System;
using System.Collections.Generic;

namespace MultiPipe
{
    /// <summary>An amount of one liquid or gas. Element 0 means empty.</summary>
    public struct Fluid
    {
        public const byte NoDisease = byte.MaxValue;
        public const float Epsilon = 0.00001f;

        public int Element;
        public float Mass;
        public float Temperature;
        public byte Disease;
        public int Germs;

        public static readonly Fluid Empty = new Fluid { Disease = NoDisease };

        public Fluid(int element, float mass, float temperature, byte disease = NoDisease, int germs = 0)
        {
            Element = element;
            Mass = mass;
            Temperature = temperature;
            Disease = germs > 0 ? disease : NoDisease;
            Germs = disease == NoDisease ? 0 : germs;
        }

        public bool IsEmpty => Element == 0 || Mass <= 0f;

        public bool CanMix(Fluid other) => IsEmpty || other.IsEmpty || Element == other.Element;

        /// <summary>Adds the same liquid. The germ type with the highest count wins.</summary>
        public void Add(Fluid other)
        {
            if (other.IsEmpty) return;
            if (IsEmpty) { this = other; return; }
            if (Element != other.Element) throw new InvalidOperationException("Different liquids cannot be mixed");
            float total = Mass + other.Mass;
            Temperature = (Temperature * Mass + other.Temperature * other.Mass) / total;
            Mass = total;
            if (Disease == other.Disease) Germs += other.Germs;
            else if (other.Germs > Germs) { Disease = other.Disease; Germs = other.Germs; }
        }

        /// <summary>What Take(mass) would return, without removing it.</summary>
        public Fluid Part(float mass)
        {
            if (IsEmpty || mass <= 0f) return Empty;
            if (mass >= Mass) return this;
            return new Fluid(Element, mass, Temperature, Disease, (int)((double)Germs * mass / Mass));
        }

        public Fluid Take(float mass)
        {
            Fluid part = Part(mass);
            if (part.IsEmpty) return part;
            Mass -= part.Mass;
            Germs -= part.Germs;
            if (Germs <= 0) { Germs = 0; Disease = NoDisease; }
            if (Mass <= Epsilon) this = Empty;
            return part;
        }
    }

    /// <summary>The connected pipes that share the liquid of one channel.</summary>
    public sealed class Pool
    {
        public Fluid Content = Fluid.Empty;
        public readonly List<Node> Members = new List<Node>();
        /// <summary>A neighbouring pipe holds another liquid in this channel.</summary>
        public bool HasBorder;
        internal float InBudget, OutBudget;
        /// <summary>The pipes with an input or output on this channel.</summary>
        internal readonly List<Node> Ins = new List<Node>(), Outs = new List<Node>();

        /// <summary>The pipes as a tree, each after the one it hangs on. Made when flow is first shown.</summary>
        internal List<Node> Tree;
        internal readonly List<int> Parents = new List<int>();
        internal readonly List<int> ParentArms = new List<int>();
        /// <summary>The element and stillness last reported as changed.</summary>
        internal int ShownElement = -1;
        internal bool Resting;

        /// <summary>What all pipes together have room for.</summary>
        public float Capacity { get; internal set; }
        /// <summary>More comes in than goes out, so inputs have to wait.</summary>
        public bool IsFull => !Content.IsEmpty && Capacity - Content.Mass <= Capacity * 0.001f;
        /// <summary>Per second: the smallest pipe decides.</summary>
        public float Flow { get; internal set; }

        /// <summary>What all ports together put in and take out per second, over some ten seconds.</summary>
        public void Traffic(int channel, out float into, out float from)
        {
            into = from = 0f;
            foreach (Node node in Members)
            {
                float mean = node.Mean(channel);
                if (mean > 0f) into += mean; else from -= mean;
            }
        }

        /// <summary>One pipe's part of the content, by its size; the parts always add up to the whole.</summary>
        public Fluid Share(Node node)
        {
            if (Content.IsEmpty) return Fluid.Empty;
            float before = 0f;
            foreach (Node member in Members)
            {
                if (member == node) return ShareAt(before, node.Size);
                before += member.Size;
            }
            return Fluid.Empty;
        }

        internal Fluid ShareAt(float before, float size)
        {
            if (Content.IsEmpty) return Fluid.Empty;
            // The difference between two rounded sums, so no germ is counted twice or left out.
            int germs = GermsBefore(before + size) - GermsBefore(before);
            return new Fluid(Content.Element, Content.Mass * size / Capacity, Content.Temperature, Content.Disease, germs);
        }

        private int GermsBefore(float size) => (int)Math.Round(Content.Germs * Math.Min(1.0, (double)size / Capacity));
    }

    /// <summary>The channel of the building that is being copied, until something else is picked to build.</summary>
    public sealed class CopiedChannel
    {
        private string building;
        private int channel;

        public void Remember(string building, int channel) { this.building = building; this.channel = channel; }

        public void Forget() => building = null;

        /// <summary>Only for the same kind of building.</summary>
        public bool Find(string building, out int channel)
        {
            channel = this.channel;
            return building != null && building == this.building;
        }
    }

    public sealed class Node
    {
        public readonly int Cell;
        /// <summary>Room in one channel in kg, and also its flow per second.</summary>
        public readonly float Size;
        internal readonly Fluid[] Local = new Fluid[Network.Channels];
        internal readonly Pool[] Pools = new Pool[Network.Channels];
        /// <summary>What ports put in (or take out, negative) here per second, smoothed.</summary>
        internal readonly float[] Rates = new float[Network.Channels];
        internal readonly float[] Moved = new float[Network.Channels];
        /// <summary>The same as the rates over some ten seconds, for the text.</summary>
        internal readonly float[] Means = new float[Network.Channels];

        /// <summary>What the port here puts in per second, or takes out when negative.</summary>
        public float Mean(int channel) => Means[channel];
        internal readonly sbyte[] Levels = new sbyte[Network.Channels * 4];

        /// <summary>The flow to a neighbour, by its place in the list of neighbours: 0 still, 1 to 3 away from here, negative towards here.</summary>
        public int Level(int channel, int arm) => Levels[channel * 4 + arm];

        public Node(int cell, float size, Fluid[] content)
        {
            Cell = cell;
            Size = size;
            for (int c = 0; c < Network.Channels; c++)
                Local[c] = content != null && c < content.Length && !content[c].IsEmpty ? content[c] : Fluid.Empty;
        }
    }

    /// <summary>Where a channel meets an ordinary pipe.</summary>
    public interface IPort
    {
        int Cell { get; }
        /// <summary>Network.Closed until the player has picked one. Network.Sort: an input that picks by what comes.</summary>
        int Channel { get; }
        /// <summary>For sorting: the element each channel was picked for, or 0. Kept, so a channel that runs empty is not given away.</summary>
        int[] Sorted { get; }
        bool IsInput { get; }
        /// <summary>Input: what is waiting in the ordinary pipe.</summary>
        Fluid Peek();
        /// <summary>Input: removes liquid from the ordinary pipe.</summary>
        Fluid Take(float mass);
        /// <summary>Output: offers liquid to the ordinary pipe; returns the accepted mass.</summary>
        float Give(Fluid fluid);
    }

    public sealed class Network
    {
        public const int Channels = 4;
        public const int Closed = -1;
        public const int Sort = -2;

        private readonly Dictionary<int, Node> nodes = new Dictionary<int, Node>();
        private readonly Func<int, int[]> neighbours;
        private bool dirty;
        private int turn;

        /// <summary>The flow or the element in a pipe is no longer what it was.</summary>
        public event Action<Node> Changed;

        /// <summary>Neighbours in pairs, so the opposite of number n is n ^ 1.</summary>
        public Network(Func<int, int[]> neighbours) { this.neighbours = neighbours; }

        public Node Find(int cell) => nodes.TryGetValue(cell, out Node node) ? node : null;

        public void Add(Node node)
        {
            nodes[node.Cell] = node;
            dirty = true;
        }

        /// <summary>Removes a pipe and returns the liquid that was in it.</summary>
        public Fluid[] Remove(Node node)
        {
            var spilled = new Fluid[Channels];
            for (int c = 0; c < Channels; c++)
            {
                Pool pool = node.Pools[c];
                if (pool == null) spilled[c] = node.Local[c];
                else
                {
                    Fluid share = pool.Share(node);
                    // The last pipe takes everything, so rounding cannot leave a residue.
                    spilled[c] = pool.Content.Take(pool.Members.Count == 1 ? pool.Content.Mass : share.Mass);
                    pool.Members.Remove(node);
                    pool.Capacity -= node.Size;
                }
                node.Pools[c] = null;
                node.Local[c] = Fluid.Empty;
            }
            if (nodes.TryGetValue(node.Cell, out Node current) && current == node) nodes.Remove(node.Cell);
            dirty = true;
            Changed?.Invoke(node);
            return spilled;
        }

        /// <summary>Puts content in a pipe, and returns what does not mix with what is there.</summary>
        public Fluid[] Give(Node node, Fluid[] content)
        {
            var rest = new Fluid[Channels];
            for (int c = 0; c < Channels; c++)
            {
                rest[c] = content[c];
                Pool pool = node.Pools[c];
                if (!content[c].CanMix(pool != null ? pool.Content : node.Local[c])) continue;
                if (pool != null) pool.Content.Add(content[c]);
                else node.Local[c].Add(content[c]);
                rest[c] = Fluid.Empty;
            }
            return rest;
        }

        /// <summary>Returns what an output had no use for. It came from here, so it fits, and it does not count as flow.</summary>
        public void GiveBack(int cell, int channel, Fluid fluid)
        {
            GetPool(cell, channel).Content.Add(fluid);
            Find(cell).Moved[channel] += fluid.Mass;
        }

        /// <summary>The part of the content that is saved with this pipe.</summary>
        public Fluid[] GetShares(Node node)
        {
            var shares = new Fluid[Channels];
            for (int c = 0; c < Channels; c++)
                shares[c] = node.Pools[c] != null ? node.Pools[c].Share(node) : node.Local[c];
            return shares;
        }

        public Pool GetPool(int cell, int channel)
        {
            Rebuild();
            return Find(cell)?.Pools[channel];
        }

        /// <summary>
        /// The smaller pipes that hold this one back, in stretches of joined pipes, the nearest first. Only looks where one
        /// of its channels leads.
        /// </summary>
        public List<List<Node>> Smaller(Node start)
        {
            Rebuild();
            var stretches = new List<List<Node>>();
            var seen = new HashSet<Node> { start };
            var queue = new Queue<Node>();
            queue.Enqueue(start);
            var small = new List<Node>();
            while (queue.Count > 0)
            {
                Node node = queue.Dequeue();
                if (node.Size < start.Size) small.Add(node);
                foreach (int cell in neighbours(node.Cell))
                    if (nodes.TryGetValue(cell, out Node other) && !seen.Contains(other) && Shares(start, other))
                    {
                        seen.Add(other);
                        queue.Enqueue(other);
                    }
            }
            var left = new HashSet<Node>(small);
            foreach (Node first in small)
            {
                if (!left.Remove(first)) continue;
                var stretch = new List<Node> { first };
                for (int i = 0; i < stretch.Count; i++)
                    foreach (int cell in neighbours(stretch[i].Cell))
                        if (nodes.TryGetValue(cell, out Node other) && left.Remove(other)) stretch.Add(other);
                stretches.Add(stretch);
            }
            return stretches;
        }

        private static bool Shares(Node a, Node b)
        {
            for (int c = 0; c < Channels; c++) if (a.Pools[c] == b.Pools[c]) return true;
            return false;
        }

        private void Rebuild()
        {
            if (!dirty) return;
            dirty = false;
            for (int c = 0; c < Channels; c++) RebuildChannel(c);
        }

        private void RebuildChannel(int c)
        {
            foreach (Node node in nodes.Values)
            {
                Pool old = node.Pools[c];
                if (old == null) continue;
                float before = 0f;
                foreach (Node member in old.Members)
                {
                    member.Local[c] = old.ShareAt(before, member.Size);
                    member.Pools[c] = null;
                    before += member.Size;
                }
            }
            // Pipes with liquid first, so empty pipes join a filled neighbour.
            foreach (Node node in nodes.Values)
                if (!node.Local[c].IsEmpty) Fill(node, c);
            foreach (Node node in nodes.Values)
                Fill(node, c);
            foreach (Node node in nodes.Values)
                foreach (int cell in neighbours(node.Cell))
                    if (nodes.TryGetValue(cell, out Node other) && other.Pools[c] != node.Pools[c])
                        node.Pools[c].HasBorder = true;
        }

        /// <summary>Collects connected pipes. Pipes with another liquid are left out, so nothing is ever mixed.</summary>
        private void Fill(Node start, int c)
        {
            if (start.Pools[c] != null) return;
            var pool = new Pool { Flow = start.Size };
            var queue = new Queue<Node>();
            start.Pools[c] = pool;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                Node node = queue.Dequeue();
                pool.Members.Add(node);
                pool.Capacity += node.Size;
                pool.Flow = Math.Min(pool.Flow, node.Size);
                pool.Content.Add(node.Local[c]);
                node.Local[c] = Fluid.Empty;
                foreach (int cell in neighbours(node.Cell))
                {
                    if (!nodes.TryGetValue(cell, out Node other) || other.Pools[c] != null) continue;
                    if (!pool.Content.CanMix(other.Local[c])) continue;
                    other.Pools[c] = pool;
                    queue.Enqueue(other);
                }
            }
        }

        /// <summary>Moves one second of flow.</summary>
        public void Step(IList<IPort> ports)
        {
            Rebuild();
            if (ports.Count > 0) MoveAll(ports);
            FindEnds(ports);
            UpdateFlow();
        }

        private void MoveAll(IList<IPort> ports)
        {
            int count = ports.Count;
            foreach (IPort port in ports)
            {
                if (port.Channel == Sort)
                {
                    Node node = Find(port.Cell);
                    if (node == null) continue;
                    foreach (Pool each in node.Pools) each.InBudget = each.OutBudget = each.Flow;
                    continue;
                }
                Pool pool = PoolOf(port);
                if (pool != null) pool.InBudget = pool.OutBudget = pool.Flow;
            }
            // A new port goes first each second, so ports on the same channel share the flow.
            turn = (turn + 1) % count;
            for (int i = 0; i < count; i++)
            {
                IPort port = ports[(turn + i) % count];
                if (!port.IsInput) Send(port);
            }
            for (int i = 0; i < count; i++)
            {
                IPort port = ports[(turn + i) % count];
                if (port.IsInput) Receive(port, ports);
            }
        }

        private Pool PoolOf(IPort port) => port.Channel < 0 ? null : Find(port.Cell)?.Pools[port.Channel];

        private void Send(IPort port)
        {
            Pool pool = PoolOf(port);
            if (pool == null || pool.Content.IsEmpty || pool.OutBudget <= 0f) return;
            float accepted = port.Give(pool.Content.Part(pool.OutBudget));
            if (accepted <= 0f) return;
            pool.Content.Take(accepted);
            pool.OutBudget -= accepted;
            Find(port.Cell).Moved[port.Channel] -= accepted;
            // Empty again: pipes that were kept apart by the liquid can now join.
            if (pool.Content.IsEmpty && pool.HasBorder) dirty = true;
        }

        /// <summary>
        /// The channel for an element: the one used before, else one that holds it, else the one another sorter in the
        /// network uses for it, else an empty one that no other input counts on.
        /// </summary>
        private int PickChannel(IPort port, int element, IList<IPort> ports)
        {
            Node node = Find(port.Cell);
            if (node == null) return Closed;
            int known = Array.IndexOf(port.Sorted, element);
            if (known >= 0 && (node.Pools[known].Content.IsEmpty || node.Pools[known].Content.Element == element)) return known;
            int held = Closed, shared = Closed, free = Closed;
            for (int c = Channels - 1; c >= 0; c--)
            {
                Pool pool = node.Pools[c];
                if (!pool.Content.IsEmpty)
                {
                    if (pool.Content.Element == element) held = c;
                    continue;
                }
                bool taken = port.Sorted[c] != 0;
                foreach (IPort other in ports)
                {
                    if (other == port || !other.IsInput || other.Channel != c && other.Channel != Sort) continue;
                    if (Find(other.Cell)?.Pools[c] != pool) continue;
                    if (other.Channel == c) taken = true;
                    else if (other.Sorted[c] == element) shared = c;
                    else if (other.Sorted[c] != 0) taken = true;
                }
                if (!taken) free = c;
            }
            int picked = held != Closed ? held : shared != Closed ? shared : free;
            if (picked == Closed) return Closed;
            if (known >= 0) port.Sorted[known] = 0;
            port.Sorted[picked] = element;
            return picked;
        }

        private void Receive(IPort port, IList<IPort> ports)
        {
            Fluid waiting = port.Peek();
            if (waiting.IsEmpty) return;
            int channel = port.Channel == Sort ? PickChannel(port, waiting.Element, ports) : port.Channel;
            Pool pool = channel < 0 ? null : Find(port.Cell)?.Pools[channel];
            if (pool == null || !pool.Content.CanMix(waiting)) return;
            float mass = Math.Min(waiting.Mass, Math.Min(pool.InBudget, pool.Capacity - pool.Content.Mass));
            if (mass <= 0f) return;
            Fluid taken = port.Take(mass);
            pool.Content.Add(taken);
            pool.InBudget -= taken.Mass;
            Find(port.Cell).Moved[channel] += taken.Mass;
        }

        /// <summary>The element in a channel, or 0.</summary>
        public int Element(Node node, int channel)
        {
            Fluid content = node.Pools[channel] != null ? node.Pools[channel].Content : node.Local[channel];
            return content.IsEmpty ? 0 : content.Element;
        }

        private readonly HashSet<Pool> seen = new HashSet<Pool>();
        private float[] sums = new float[0], flows = new float[0];

        /// <summary>Where each channel comes in and goes out, also while nothing moves there.</summary>
        private void FindEnds(IList<IPort> ports)
        {
            foreach (Node node in nodes.Values)
                foreach (Pool pool in node.Pools)
                    if (pool != null) { pool.Ins.Clear(); pool.Outs.Clear(); }
            foreach (IPort port in ports)
            {
                Node node = Find(port.Cell);
                if (node == null) continue;
                for (int c = 0; c < Channels; c++)
                    if (node.Pools[c] != null && (port.Channel == c || port.Channel == Sort && port.Sorted[c] != 0))
                        (port.IsInput ? node.Pools[c].Ins : node.Pools[c].Outs).Add(node);
            }
        }

        /// <summary>
        /// What is taken from store is shown as coming from the inputs, and what is stored as going to the outputs.
        /// Spread over all pipes, a branch that is not in use would be shown running backwards.
        /// </summary>
        private void Balance(Pool pool, int c, float total)
        {
            int count = pool.Members.Count;
            float sign = total < 0f ? 1f : -1f, missing = Math.Abs(total), moving = 0f;
            for (int i = 0; i < count; i++)
            {
                sums[i] = pool.Tree[i].Rates[c];
                moving += Math.Max(0f, sums[i] * sign);
            }
            List<Node> ends = total < 0f ? pool.Ins : pool.Outs;
            for (int i = 0; i < count; i++)
            {
                Node node = pool.Tree[i];
                if (moving > 0f) sums[i] += sign * missing * Math.Max(0f, node.Rates[c] * sign) / moving;
                else if (ends.Count == 0) sums[i] += sign * missing * node.Size / pool.Capacity;
                else foreach (Node end in ends) if (end == node) sums[i] += sign * missing / ends.Count;
            }
        }

        /// <summary>
        /// Finds which way each channel runs, only to show it. A tree has one path between two pipes, so what enters
        /// on one side of a joint is what leaves on the other.
        /// </summary>
        private void UpdateFlow()
        {
            seen.Clear();
            foreach (Node node in nodes.Values)
                for (int c = 0; c < Channels; c++)
                    if (node.Pools[c] != null && seen.Add(node.Pools[c])) UpdateFlow(node.Pools[c], c);
        }

        private void UpdateFlow(Pool pool, int c)
        {
            Node source = null;
            float total = 0f, most = 0f, least = pool.Flow * 0.005f;
            foreach (Node node in pool.Members)
            {
                // Ordinary pipes often deliver every other second, so look at more than the last one.
                float rate = node.Rates[c] * 0.7f + node.Moved[c] * 0.3f;
                if (Math.Abs(rate) < least) rate = 0f;
                node.Rates[c] = rate;
                float mean = node.Means[c] * 0.9f + node.Moved[c] * 0.1f;
                node.Means[c] = Math.Abs(mean) < pool.Flow * 0.001f ? 0f : mean;
                node.Moved[c] = 0f;
                total += rate;
                if (Math.Abs(rate) > most) { most = Math.Abs(rate); source = node; }
            }
            int element = pool.Content.IsEmpty ? 0 : pool.Content.Element;
            bool all = element != pool.ShownElement;
            pool.ShownElement = element;
            if (source == null && pool.Resting && !all) return;
            pool.Resting = source == null;

            int count = pool.Members.Count;
            if (sums.Length < count) { sums = new float[count * 2]; flows = new float[count * 8]; }
            Array.Clear(flows, 0, count * 4);
            if (source != null)
            {
                // Keep the tree while its root is in use, so the picture does not jump.
                if (pool.Tree == null || pool.Tree[0].Rates[c] == 0f) Grow(pool, source, c);
                Balance(pool, c, total);
                for (int i = count - 1; i > 0; i--)
                {
                    int parent = pool.Parents[i], arm = pool.ParentArms[i];
                    sums[parent] += sums[i];
                    flows[i * 4 + arm] = sums[i];
                    flows[parent * 4 + (arm ^ 1)] = -sums[i];
                }
            }
            List<Node> order = pool.Tree ?? pool.Members;
            for (int i = 0; i < count; i++)
            {
                bool changed = all;
                for (int arm = 0; arm < 4; arm++)
                {
                    ref sbyte shown = ref order[i].Levels[c * 4 + arm];
                    float flow = flows[i * 4 + arm] / pool.Flow;
                    // Keep the level near a limit, so it does not flicker.
                    if (shown >= LevelOf(flow - 0.05f) && shown <= LevelOf(flow + 0.05f) && Math.Sign(shown) == Math.Sign(LevelOf(flow))) continue;
                    shown = (sbyte)LevelOf(flow);
                    changed = true;
                }
                if (changed) Changed?.Invoke(order[i]);
            }
        }

        private static int LevelOf(float flow)
        {
            float size = Math.Abs(flow);
            int level = size < 0.02f ? 0 : size < 0.3f ? 1 : size < 0.65f ? 2 : 3;
            return flow < 0f ? -level : level;
        }

        private void Grow(Pool pool, Node root, int c)
        {
            var places = new HashSet<Node> { root };
            pool.Tree = new List<Node>(pool.Members.Count) { root };
            pool.Parents.Clear(); pool.Parents.Add(-1);
            pool.ParentArms.Clear(); pool.ParentArms.Add(-1);
            for (int i = 0; i < pool.Tree.Count; i++)
            {
                int[] cells = neighbours(pool.Tree[i].Cell);
                for (int arm = 0; arm < cells.Length; arm++)
                {
                    if (!nodes.TryGetValue(cells[arm], out Node next) || next.Pools[c] != pool || !places.Add(next)) continue;
                    pool.Tree.Add(next);
                    pool.Parents.Add(i);
                    pool.ParentArms.Add(arm ^ 1);
                }
            }
        }
    }
}
