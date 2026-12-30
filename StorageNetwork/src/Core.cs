// The storage network. No game types in here, so tests/ can run it without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageNetwork
{
    public enum PortState { NoCable, Offline, NoDrive, Idle, Working, Full, Missing }

    /// <summary>What a drive holds and a port moves. Goods only go between drives and ports of the same form.</summary>
    public enum Form { Solid, Liquid, Gas }

    /// <summary>A building on the network. It joins every cable that lies in one of its cells.</summary>
    public interface IDevice { int[] Cells { get; } }

    public interface IController : IDevice { bool Powered { get; } }

    /// <summary>Joins the cable it stands on with those of all other powered links on the same channel, however far away.</summary>
    public interface ILink : IDevice
    {
        int Channel { get; }
        bool Powered { get; }
    }

    public interface IDrive : IDevice
    {
        /// <summary>Higher is filled first and emptied last.</summary>
        int Priority { get; }
        Form Form { get; }
        float Free { get; }
        bool Has(int kind);
    }

    /// <summary>Something an importer can take.</summary>
    public interface IOffer
    {
        int Kind { get; }
        /// <summary>Moves at most <paramref name="limit"/> kg, see <see cref="Network.Portion"/>. Returns the moved mass.</summary>
        float MoveTo(IDrive drive, float limit, float budget);
    }

    /// <summary>Something the building at an exporter needs.</summary>
    public interface IWish
    {
        float Mass { get; }
        float TakeFrom(IDrive drive, float limit, float budget);
    }

    public interface IPort : IDevice
    {
        /// <summary>Higher goes first when goods or space are scarce.</summary>
        int Priority { get; }
        Form Form { get; }
        PortState State { get; set; }
    }
    public interface IImporter : IPort { List<IOffer> Offers(); }
    public interface IExporter : IPort { List<IWish> Wishes(); }

    /// <summary>Everything joined by the same cables.</summary>
    public sealed class Group
    {
        /// <summary>Below -1: the game uses -1 for "no network" and 0 and up for conveyor rails.</summary>
        public readonly int Id;
        public Group(int id) { Id = id; }

        public readonly List<IController> Controllers = new List<IController>();
        public readonly List<IDrive> Drives = new List<IDrive>();
        public readonly List<IPort> Ports = new List<IPort>();
        public readonly List<ILink> Links = new List<ILink>();

        public List<IDrive> DrivesFor(Form form) => Drives.FindAll(drive => drive.Form == form);

        /// <summary>One powered controller is enough; more of them are backups.</summary>
        public bool Online
        {
            get
            {
                foreach (IController controller in Controllers) if (controller.Powered) return true;
                return false;
            }
        }
    }

    public sealed class Network
    {
        /// <summary>Per importer or exporter and second.</summary>
        public const float MaxFlow = 50f;
        public const float Epsilon = 0.001f;

        private readonly Func<int, int[]> neighbours;
        private readonly HashSet<int> cables = new HashSet<int>();
        private readonly List<IDevice> devices = new List<IDevice>();
        private readonly Dictionary<IDevice, Group> groupOf = new Dictionary<IDevice, Group>();
        private readonly Dictionary<int, Group> groupAt = new Dictionary<int, Group>();
        private readonly List<Group> groups = new List<Group>();
        private bool dirty;
        private int turn;

        public Network(Func<int, int[]> neighbours) { this.neighbours = neighbours; }

        public void AddCable(int cell) { if (cables.Add(cell)) dirty = true; }
        public void RemoveCable(int cell) { if (cables.Remove(cell)) dirty = true; }
        public void Add(IDevice device) { devices.Add(device); dirty = true; }
        public void Remove(IDevice device) { if (devices.Remove(device)) dirty = true; }

        /// <summary>To be called when a link has changed channel, or gained or lost power.</summary>
        public void Changed() { dirty = true; }

        public Group Find(IDevice device)
        {
            Rebuild();
            return groupOf.TryGetValue(device, out Group group) ? group : null;
        }

        public Group FindAt(int cell)
        {
            Rebuild();
            return groupAt.TryGetValue(cell, out Group group) ? group : null;
        }

        private void Rebuild()
        {
            if (!dirty) return;
            dirty = false;
            groups.Clear();
            groupOf.Clear();
            groupAt.Clear();

            // A building across two cables joins them, so it is a link just like a neighbouring cable.
            var devicesAt = new Dictionary<int, List<IDevice>>();
            foreach (IDevice device in devices)
                foreach (int cell in device.Cells)
                {
                    if (!cables.Contains(cell)) continue;
                    if (!devicesAt.TryGetValue(cell, out List<IDevice> list)) devicesAt[cell] = list = new List<IDevice>();
                    list.Add(device);
                }

            ILookup<int, ILink> channels = devices.OfType<ILink>().Where(link => link.Powered).ToLookup(link => link.Channel);

            foreach (int start in cables)
            {
                if (groupAt.ContainsKey(start)) continue;
                var group = new Group(-2 - groups.Count);
                groups.Add(group);
                var queue = new Queue<int>();
                void Visit(int cell)
                {
                    if (!cables.Contains(cell) || groupAt.ContainsKey(cell)) return;
                    groupAt[cell] = group;
                    queue.Enqueue(cell);
                }
                Visit(start);
                while (queue.Count > 0)
                {
                    int cell = queue.Dequeue();
                    foreach (int next in neighbours(cell)) Visit(next);
                    if (!devicesAt.TryGetValue(cell, out List<IDevice> here)) continue;
                    foreach (IDevice device in here)
                    {
                        groupOf[device] = group;
                        foreach (int other in device.Cells) Visit(other);
                        if (!(device is ILink link) || !link.Powered) continue;
                        foreach (ILink far in channels[link.Channel])
                            foreach (int other in far.Cells) Visit(other);
                    }
                }
            }
            // In the order they were built, so the result does not depend on the shape of the cable.
            foreach (IDevice device in devices)
            {
                if (!groupOf.TryGetValue(device, out Group group)) continue;
                if (device is IController controller) group.Controllers.Add(controller);
                if (device is IDrive drive) group.Drives.Add(drive);
                if (device is IPort port) group.Ports.Add(port);
                if (device is ILink link) group.Links.Add(link);
            }
        }

        /// <summary>Moves one second of goods.</summary>
        public void Step()
        {
            Rebuild();
            turn = turn == int.MaxValue ? 0 : turn + 1;
            foreach (IDevice device in devices)
                if (device is IPort port && !groupOf.ContainsKey(device)) port.State = PortState.NoCable;
            foreach (Group group in groups)
            {
                bool online = group.Online;
                int count = group.Ports.Count;
                if (count == 0) continue;
                // Among equal priorities a new port goes first each second, so they share scarce goods and space.
                int first = turn % count;
                foreach (IPort port in group.Ports.Skip(first).Concat(group.Ports.Take(first)).OrderByDescending(p => p.Priority).ToList())
                {
                    List<IDrive> drives = group.DrivesFor(port.Form);
                    if (!online) port.State = PortState.Offline;
                    else if (drives.Count == 0) port.State = PortState.NoDrive;
                    else
                    {
                        // A terminal is both: it hands back what is no longer chosen, then takes what it needs.
                        PortState given = port is IImporter importer ? Import(drives, importer) : PortState.Idle;
                        PortState taken = port is IExporter exporter ? Export(drives, exporter) : PortState.Idle;
                        port.State = given == PortState.Working || taken == PortState.Idle ? given : taken;
                    }
                }
            }
        }

        private static PortState Import(List<IDrive> all, IImporter importer)
        {
            List<IOffer> offers = importer.Offers();
            if (offers.Count == 0) return PortState.Idle;
            float budget = MaxFlow;
            foreach (IOffer offer in offers)
            {
                // Among equal priorities the drives that already hold the item come first, so it stays in one pile.
                foreach (IDrive drive in all.Where(d => d.Free > Epsilon)
                    .OrderByDescending(d => d.Priority).ThenByDescending(d => d.Has(offer.Kind)).ToList())
                {
                    if (budget <= Epsilon) return PortState.Working;
                    budget -= offer.MoveTo(drive, drive.Free, budget);
                }
            }
            return budget < MaxFlow ? PortState.Working : PortState.Full;
        }

        private static PortState Export(List<IDrive> all, IExporter exporter)
        {
            List<IWish> wishes = exporter.Wishes();
            if (wishes.Count == 0) return PortState.Idle;
            float budget = MaxFlow;
            List<IDrive> drives = all.OrderBy(d => d.Priority).ToList();
            foreach (IWish wish in wishes)
            {
                float missing = wish.Mass;
                foreach (IDrive drive in drives)
                {
                    if (budget <= Epsilon) return PortState.Working;
                    if (missing <= Epsilon) break;
                    float moved = wish.TakeFrom(drive, missing, budget);
                    budget -= moved;
                    missing -= moved;
                }
            }
            return budget < MaxFlow ? PortState.Working : PortState.Missing;
        }

        /// <summary>How much a terminal should fetch: whole pieces only, at least one, and not for a small shortage.</summary>
        public static float Refill(float stored, float keep, float unit)
        {
            if (unit > 0f && unit != 1f) keep = (float)(Math.Max(1.0, Math.Floor(keep / unit + Epsilon)) * unit);
            return stored < keep * 0.9f ? keep - stored : 0f;
        }

        /// <summary>The first cell of a building that has a cable, or -1.</summary>
        public static int PortCell(int[] cells, Func<int, bool> hasCable)
        {
            foreach (int cell in cells) if (hasCable(cell)) return cell;
            return -1;
        }

        /// <summary>
        /// How much of a pile to move. Countable items (unit other than 1 kg) move in whole pieces, and a piece heavier
        /// than the flow of one second is still allowed when nothing else has moved this second.
        /// </summary>
        public static float Portion(float available, float unit, float limit, float budget)
        {
            float most = Math.Min(available, limit);
            if (most <= Epsilon || budget <= Epsilon) return 0f;
            if (unit == 1f || unit <= 0f) return Math.Min(most, budget);
            double pieces = Math.Floor(Math.Min(most, budget) / unit + Epsilon);
            if (pieces < 1 && budget >= MaxFlow && most / unit + Epsilon >= 1) pieces = 1;
            return (float)(pieces * unit);
        }
    }
}
