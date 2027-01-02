// The cables and which ports they join. No game types in here, so tests/ can run it without the game.
using System;
using System.Collections.Generic;

namespace MultiWire
{
    /// <summary>One colour of one cable. The game joins all cells that are linked to the same one.</summary>
    public sealed class Channel
    {
        public readonly int Number;
        public Channel(int number) { Number = number; }
    }

    /// <summary>Finds which cables are joined.</summary>
    public sealed class Network
    {
        public const int Channels = 4;
        public const int Closed = -1;

        private readonly HashSet<int> cables = new HashSet<int>();
        private readonly Dictionary<int, Channel[]> lines = new Dictionary<int, Channel[]>();
        private readonly Func<int, int[]> neighbours;
        private bool dirty;

        public Network(Func<int, int[]> neighbours) { this.neighbours = neighbours; }

        public void Add(int cell) { if (cables.Add(cell)) dirty = true; }

        public void Remove(int cell) { if (cables.Remove(cell)) dirty = true; }

        /// <summary>The channel of the whole line that passes this cell, or null without a cable.</summary>
        public Channel Find(int cell, int channel)
        {
            if (channel < 0 || channel >= Channels) return null;
            if (dirty) Rebuild();
            return lines.TryGetValue(cell, out Channel[] line) ? line[channel] : null;
        }

        private void Rebuild()
        {
            dirty = false;
            lines.Clear();
            var queue = new Queue<int>();
            foreach (int start in cables)
            {
                if (lines.ContainsKey(start)) continue;
                var line = new Channel[Channels];
                for (int c = 0; c < Channels; c++) line[c] = new Channel(c);
                lines[start] = line;
                queue.Enqueue(start);
                while (queue.Count > 0)
                    foreach (int next in neighbours(queue.Dequeue()))
                    {
                        if (!cables.Contains(next) || lines.ContainsKey(next)) continue;
                        lines[next] = line;
                        queue.Enqueue(next);
                    }
            }
        }
    }

    public interface IPort
    {
        int Cell { get; }
        int Channel { get; }
        /// <summary>Damaged by overload.</summary>
        bool Broken { get; }
        /// <summary>Called when the port has been joined to its channel or cut off.</summary>
        void OnLinked(bool linked);
    }

    /// <summary>The game's own list of cells that are joined without a wire. One key per cell.</summary>
    public interface IGameLinks
    {
        object Get(int cell);
        void Add(int cell, object key);
        void Remove(int cell, object key);
        bool HasWire(int cell);
    }

    /// <summary>Keeps the links of the game the same as the ports and cables.</summary>
    public sealed class Links
    {
        private readonly Network net;
        private readonly IGameLinks game;
        private readonly Dictionary<IPort, Channel> ports = new Dictionary<IPort, Channel>();
        private readonly List<IPort> order = new List<IPort>();

        public Links(Network net, IGameLinks game) { this.net = net; this.game = game; }

        public IReadOnlyList<IPort> Ports => order;

        public void Add(IPort port)
        {
            if (ports.ContainsKey(port)) return;
            ports[port] = null;
            order.Add(port);
        }

        public void Remove(IPort port)
        {
            if (!ports.ContainsKey(port)) return;
            Set(port, null);
            ports.Remove(port);
            order.Remove(port);
        }

        public bool IsLinked(IPort port) => ports.TryGetValue(port, out Channel channel) && channel != null;

        /// <summary>Something else, like the power plug of a rocket, already has the only link of the cell.</summary>
        public bool IsTaken(IPort port)
        {
            object key = game.Get(port.Cell);
            return key != null && (!ports.TryGetValue(port, out Channel mine) || key != mine);
        }

        /// <summary>The ports that are joined to a channel.</summary>
        public List<IPort> On(Channel channel)
        {
            var found = new List<IPort>();
            if (channel == null) return found;
            foreach (IPort port in order) if (ports[port] == channel) found.Add(port);
            return found;
        }

        public void Update()
        {
            // By index, since a port is told about it while this runs.
            for (int i = 0; i < order.Count; i++)
            {
                IPort port = order[i];
                // Without a wire there is nothing to join, and the game would mark the cell as part of the circuit for good.
                Set(port, !port.Broken && game.HasWire(port.Cell) ? net.Find(port.Cell, port.Channel) : null);
            }
        }

        private void Set(IPort port, Channel wanted)
        {
            Channel before = ports[port], now = before;
            // Taken over by something else: then it is not ours to remove either.
            if (now != null && game.Get(port.Cell) != now) now = null;
            if (now != wanted)
            {
                if (now != null) game.Remove(port.Cell, now);
                now = null;
                if (wanted != null && game.Get(port.Cell) == null)
                {
                    game.Add(port.Cell, wanted);
                    now = wanted;
                }
            }
            ports[port] = now;
            if (before != null != (now != null)) port.OnLinked(now != null);
        }
    }

    public static class Overload
    {
        /// <summary>Whether the cable is what fails, and not a weaker ordinary wire or bridge on the circuit.</summary>
        public static bool HitsCable(float watts, float cable, float weakestOther) => watts > cable && cable <= weakestOther;
    }

    /// <summary>The channel of the port that is being copied, until something else is picked to build.</summary>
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
}
