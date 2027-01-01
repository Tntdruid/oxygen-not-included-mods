// The storage network. No game types in here, so tests/ can run it without the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace StorageNetwork
{
    public enum PortState { NoCable, Offline, NoDrive, Idle, Working, Full, Missing, Refused, Deleting }

    /// <summary>What goes in and out per kilogram of polluted oxygen, the same as in the game's own Deodorizer.</summary>
    public static class CleanAir
    {
        public const float Sand = 4f / 3f, Oxygen = 0.9f, Clay = 43f / 30f;
        /// <summary>Kilograms of air per second, five times that of the game's own.</summary>
        public const float Speed = 0.5f;

        /// <summary>How much air to take in: never more than there is sand for.</summary>
        public static float Request(float sand, float seconds)
        {
            float air = Math.Min(Speed * seconds, sand / Sand);
            return air > Network.Epsilon ? air : 0f;
        }
    }

    /// <summary>What goes in and out per kilogram of algae, the same as in the game's own Algae Terrarium.</summary>
    public static class AlgaeFarm
    {
        public const float Water = 10f, Oxygen = 4f / 3f;
        /// <summary>Of everything that goes in.</summary>
        public const float OxygenShare = Oxygen / (1f + Water), DirtyShare = 1f - OxygenShare;
        /// <summary>Kilograms of algae per second, ten times that of the game's own.</summary>
        public const float Speed = 0.3f;

        /// <summary>How much algae to use: never more than there is water for.</summary>
        public static float Request(float algae, float water, float seconds)
        {
            float use = Math.Min(Speed * seconds, Math.Min(algae, water / Water));
            return use > Network.Epsilon ? use : 0f;
        }
    }

    /// <summary>What it takes to wash out a kilogram of carbon dioxide, the same as in the game's own Carbon Skimmer.</summary>
    public static class CarbonWash
    {
        /// <summary>All of it comes out again as polluted water. The gas is gone, as in the game.</summary>
        public const float Water = 10f / 3f;
        /// <summary>Kilograms of gas per second, twice that of the game's own.</summary>
        public const float Speed = 0.6f;

        /// <summary>How much gas to take in: never more than there is water for.</summary>
        public static float Request(float water, float seconds)
        {
            float gas = Math.Min(Speed * seconds, water / Water);
            return gas > Network.Epsilon ? gas : 0f;
        }
    }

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
        /// <summary>0: not here. 1: like anything else. 2: chosen for this drive, so it goes here before the others.</summary>
        int Wants(int kind);
        /// <summary>Chosen by the player: what this drive wants is deleted when it and all others that want it are full.</summary>
        bool DeletesSurplus { get; }
        /// <summary>What should move to other drives, because it is no longer wanted here.</summary>
        List<IOffer> Misplaced();
    }

    /// <summary>Something an importer can take.</summary>
    public interface IOffer
    {
        int Kind { get; }
        Form Form { get; }
        /// <summary>Moves at most <paramref name="limit"/> kg, see <see cref="Network.Portion"/>. Returns the moved mass.</summary>
        float MoveTo(IDrive drive, float limit, float budget);
        /// <summary>Deletes at most <paramref name="budget"/> kg for good. Returns the deleted mass.</summary>
        float Delete(float budget);
    }

    /// <summary>Something the building at an exporter needs.</summary>
    public interface IWish
    {
        float Mass { get; }
        Form Form { get; }
        float TakeFrom(IDrive drive, float limit, float budget);
    }

    public interface IPort : IDevice
    {
        /// <summary>Higher goes first when goods or space are scarce.</summary>
        int Priority { get; }
        /// <summary>What it cannot do without. A machine can move goods of other forms too.</summary>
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
        /// <summary>
        /// Whether duplicants may bring something, by the room in the drives that take it. It takes more room to begin than to
        /// go on: every change calls off the errands under way.
        /// </summary>
        public static bool Welcomes(bool before, float room) => room > (before ? 200f : 2000f);

        /// <summary>Whether a sensor wants more: from the lower limit and until the upper one is reached.</summary>
        public static bool Filling(bool before, float mass, float low, float high) => before ? mass < Math.Max(low, high) : mass <= low && mass < Math.Max(low, high);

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
                if (online)
                    foreach (IDrive drive in group.Drives)
                    {
                        List<IOffer> misplaced = drive.Misplaced();
                        if (misplaced.Count > 0) Distribute(group.Drives, misplaced);
                    }
                int count = group.Ports.Count;
                if (count == 0) continue;
                // Among equal priorities a new port goes first each second, so they share scarce goods and space.
                int first = turn % count;
                foreach (IPort port in group.Ports.Skip(first).Concat(group.Ports.Take(first)).OrderByDescending(p => p.Priority).ToList())
                {
                    if (!online) port.State = PortState.Offline;
                    else if (group.DrivesFor(port.Form).Count == 0) port.State = PortState.NoDrive;
                    else
                    {
                        // A terminal is both: it hands back what is no longer chosen, then takes what it needs.
                        PortState given = port is IImporter importer ? Import(group.Drives, importer) : PortState.Idle;
                        PortState taken = port is IExporter exporter ? Export(group.Drives, exporter) : PortState.Idle;
                        port.State = given == PortState.Working || taken == PortState.Idle ? given : taken;
                    }
                }
            }
        }

        private static PortState Import(List<IDrive> all, IImporter importer)
        {
            List<IOffer> offers = importer.Offers();
            return offers.Count == 0 ? PortState.Idle : Distribute(all, offers, mayDelete: true);
        }

        private static PortState Distribute(List<IDrive> all, List<IOffer> offers, bool mayDelete = false)
        {
            float budget = MaxFlow;
            bool refused = true, deleted = false;
            foreach (IOffer offer in offers)
            {
                // Among equal priorities the drives that already hold the item come first, so it stays in one pile.
                List<IDrive> willing = all.FindAll(d => d.Form == offer.Form && d.Wants(offer.Kind) > 0);
                refused &= willing.Count == 0;
                foreach (IDrive drive in willing.Where(d => d.Free > Epsilon).OrderByDescending(d => d.Priority)
                    .ThenByDescending(d => d.Wants(offer.Kind)).ThenByDescending(d => d.Has(offer.Kind)).ToList())
                {
                    if (budget <= Epsilon) return PortState.Working;
                    budget -= offer.MoveTo(drive, drive.Free, budget);
                }
                if (!mayDelete || budget <= Epsilon || !willing.Exists(d => d.DeletesSurplus) || willing.Exists(d => d.Free > Epsilon)) continue;
                float gone = offer.Delete(budget);
                deleted |= gone > 0f;
                budget -= gone;
            }
            return deleted ? PortState.Deleting : budget < MaxFlow ? PortState.Working : refused ? PortState.Refused : PortState.Full;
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
                    if (drive.Form != wish.Form) continue;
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

        /// <summary>The first pile with room for all of it, or -1. The game cuts off what goes above the limit of a pile.</summary>
        public static int PileFor(IReadOnlyList<float> piles, float mass, float most)
        {
            for (int i = 0; i < piles.Count; i++) if (piles[i] + mass <= most) return i;
            return -1;
        }

        /// <summary>
        /// How much of one kind a buffer may still take when several kinds share the flow. A kind the drives have no room
        /// for then fills only its own part, and the others keep moving.
        /// </summary>
        public static float Share(float flow, int kinds, float waiting) => Math.Max(0f, flow / Math.Max(1, kinds) - waiting);

        /// <summary>
        /// How much to suck out of each puddle this second. The smallest go first, so that a floor is soon dry. Several kinds
        /// share the buffer, and one the drives have no room for does not hold up the others.
        /// </summary>
        public static float[] Sweep(IReadOnlyList<(int kind, float mass)> puddles, float leave, float budget, float buffer, Func<int, float> waiting)
        {
            var amounts = new float[puddles.Count];
            List<int> order = Enumerable.Range(0, puddles.Count).Where(i => puddles[i].mass > leave).OrderBy(i => puddles[i].mass).ToList();
            List<int> kinds = order.Select(i => puddles[i].kind).Distinct().ToList();
            Dictionary<int, float> room = kinds.ToDictionary(kind => kind, kind => Share(buffer, kinds.Count, waiting(kind)));
            foreach (int i in order)
            {
                int kind = puddles[i].kind;
                float amount = Math.Min(puddles[i].mass - leave, Math.Min(budget, room[kind]));
                if (amount <= 0f) continue;
                amounts[i] = amount;
                budget -= amount;
                room[kind] -= amount;
            }
            return amounts;
        }

        /// <summary>
        /// Whether duplicants need not bring something: the network has it, or there is still enough. An errand that was
        /// ordered before the network came first would otherwise wait forever.
        /// </summary>
        public static bool Provides(bool online, float inDrives, float stored, float keep) =>
            online && (inDrives > Epsilon || stored >= keep / 2f);

        /// <summary>
        /// The heat to give (or take, below 0) this second to keep a cell inside the limits of a plant, at most
        /// <paramref name="most"/>. It starts close to a limit and goes on until it is well inside, so it does not flicker.
        /// </summary>
        public static float Climate(float temperature, float low, float high, float perDegree, float most, bool running)
        {
            if (perDegree <= 0f || high <= low) return 0f;
            float start = Math.Min(2f, (high - low) / 8f), stop = start * 2f;
            float margin = running ? stop : start;
            if (temperature > high - margin) return -Math.Min(most, (temperature - (high - stop)) * perDegree);
            if (temperature < low + margin) return Math.Min(most, (low + stop - temperature) * perDegree);
            return 0f;
        }

        /// <summary>
        /// Whether a tank that belongs to something else may get this kind: only what it has held before, so that nothing
        /// foreign ends up in its pipes. One that has never held anything takes what comes.
        /// </summary>
        public static bool Suits(ICollection<int> held, int kind) => held.Count == 0 || held.Contains(kind);

        /// <summary>The kind whose turn it is when several share a pipe: the one after the last. 0 when there are none.</summary>
        public static int Next(IReadOnlyList<int> kinds, int last)
        {
            if (kinds.Count == 0) return 0;
            for (int i = 0; i < kinds.Count; i++) if (kinds[i] == last) return kinds[(i + 1) % kinds.Count];
            return kinds[0];
        }

        /// <summary>
        /// Breaks long lines between words: the game cuts off a status line at the edge of its panel. A line keeps its indent,
        /// and the tags around a name, such as links, take no room.
        /// </summary>
        public static string Wrap(string text, int width)
        {
            var lines = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                string indent = line.Substring(0, line.Length - line.TrimStart(' ').Length);
                string current = null;
                int length = 0;
                // A space inside a tag does not part two words.
                foreach (string word in Regex.Split(line.Substring(indent.Length), " (?![^<>]*>)"))
                {
                    int size = Regex.Replace(word, "<[^<>]*>", "").Length;
                    if (current != null && length + 1 + size <= width)
                    {
                        current += " " + word;
                        length += 1 + size;
                        continue;
                    }
                    if (current != null) lines.Add(current);
                    current = indent + word;
                    length = indent.Length + size;
                }
                lines.Add(current);
            }
            return string.Join("\n", lines);
        }

        /// <summary>The names, at most three, that a misspelled search is closest to. Empty when nothing is close.</summary>
        public static List<string> Closest(string search, IEnumerable<string> names)
        {
            search = search.Trim().ToUpperInvariant();
            if (search.Length < 3) return new List<string>();
            var found = names.Distinct().Select(name => (name, wrong: Misspellings(search, name.ToUpperInvariant())))
                .Where(n => n.wrong <= Math.Max(1, search.Length / 3)).ToList();
            if (found.Count == 0) return new List<string>();
            int best = found.Min(n => n.wrong);
            return found.Where(n => n.wrong == best).Select(n => n.name)
                .OrderBy(name => Math.Abs(name.Length - search.Length)).ThenBy(name => name, StringComparer.Ordinal).Take(3).ToList();
        }

        /// <summary>How many letters are wrong, missing or too many, compared with the part of the name that fits best.</summary>
        private static int Misspellings(string search, string name)
        {
            var row = new int[name.Length + 1];
            for (int i = 1; i <= search.Length; i++)
            {
                int diagonal = row[0];
                row[0] = i;
                for (int j = 1; j <= name.Length; j++)
                {
                    int above = row[j];
                    row[j] = Math.Min(diagonal + (search[i - 1] == name[j - 1] ? 0 : 1), Math.Min(above, row[j - 1]) + 1);
                    diagonal = above;
                }
            }
            return row.Min();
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
