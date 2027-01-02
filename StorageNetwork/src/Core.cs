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
        /// <summary>Gathers what is chosen for it from the other drives.</summary>
        bool Collects { get; }
        /// <summary>What a gathering drive may take from it.</summary>
        /// <param name="wanted">Asked once for each kind, and not for each of the many piles.</param>
        List<IOffer> Stored(Func<int, bool> wanted);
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

    /// <summary>
    /// The room in some drives, for when it is needed many times over. A drive counts everything in it to answer, so each is asked
    /// only once, and again after something was put in.
    /// </summary>
    public sealed class Rooms
    {
        private readonly List<IDrive> drives;
        private readonly Dictionary<IDrive, float> free = new Dictionary<IDrive, float>();

        public Rooms(List<IDrive> drives) { this.drives = drives; }

        public float Of(IDrive drive)
        {
            if (!free.TryGetValue(drive, out float room)) free[drive] = room = drive.Free;
            return room;
        }

        public void Changed(IDrive drive) => free.Remove(drive);

        /// <summary>In all drives that take this kind.</summary>
        public float For(Form form, int kind)
        {
            float room = 0f;
            foreach (IDrive drive in drives) if (drive.Form == form && drive.Wants(kind) > 0) room += Of(drive);
            return room;
        }
    }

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

    /// <summary>How much there is of each kind, counted now and then and corrected in between.</summary>
    public sealed class Tally<T>
    {
        /// <summary>Seconds of game time.</summary>
        public const float MaxAge = 1f;

        private readonly Dictionary<T, float> masses = new Dictionary<T, float>();
        private float counted = float.NegativeInfinity;

        public float Total { get; private set; }
        public IEnumerable<T> Kinds => masses.Keys;

        /// <summary>Also when the clock has gone back, as it does when an older save is loaded.</summary>
        public bool Due(float now) => now < counted || now - counted >= MaxAge;

        /// <summary>Starts a new count.</summary>
        public void Begin(float now)
        {
            masses.Clear();
            Total = 0f;
            counted = now;
        }

        public void Add(T kind, float mass)
        {
            masses.TryGetValue(kind, out float before);
            float after = Math.Max(0f, before + mass);
            Total += after - before;
            if (mass < 0f && after <= Network.Epsilon) { Total -= after; masses.Remove(kind); }
            else masses[kind] = after;
        }

        public void Add(Tally<T> other)
        {
            foreach (KeyValuePair<T, float> kind in other.masses) Add(kind.Key, kind.Value);
        }

        public bool Has(T kind) => masses.ContainsKey(kind);
        public float Of(T kind) => masses.TryGetValue(kind, out float mass) ? mass : 0f;
    }

    /// <summary>What there was of everything in the last cycles, to see how fast it comes and goes.</summary>
    public sealed class History<T>
    {
        /// <summary>In cycles: how far back it goes, how often it notes the stock, and the least it needs for an answer.</summary>
        private readonly float window, step, least;

        public History(float window = 3f, float step = 0.1f, float least = 0.25f)
        {
            this.window = window;
            this.step = step;
            this.least = least;
        }

        private readonly List<KeyValuePair<float, Dictionary<T, float>>> notes = new List<KeyValuePair<float, Dictionary<T, float>>>();

        public int Count => notes.Count;
        public IEnumerable<T> Keys => notes.SelectMany(note => note.Value.Keys).Distinct();

        public bool Due(float now) => notes.Count == 0 || now - notes[notes.Count - 1].Key >= step;

        public void Add(float now, Dictionary<T, float> stock)
        {
            notes.Add(new KeyValuePair<float, Dictionary<T, float>>(now, new Dictionary<T, float>(stock)));
            while (notes.Count > 1 && now - notes[0].Key > window + step / 2f) notes.RemoveAt(0);
        }

        /// <summary>Per cycle since the oldest note, or null when that is too short ago.</summary>
        public float? Change(T key, float amount, float now)
        {
            if (notes.Count == 0 || now - notes[0].Key < least) return null;
            notes[0].Value.TryGetValue(key, out float before);
            return (amount - before) / (now - notes[0].Key);
        }

        /// <summary>As plain lists: one row of amounts per time.</summary>
        public void Pack(out List<float> times, out List<T> keys, out List<float> amounts)
        {
            times = notes.Select(note => note.Key).ToList();
            List<T> all = keys = Keys.ToList();
            amounts = notes.SelectMany(note => all.Select(key => note.Value.TryGetValue(key, out float amount) ? amount : 0f)).ToList();
        }

        public static History<T> Unpack(List<float> times, List<T> keys, List<float> amounts)
        {
            var history = new History<T>();
            if (times == null || keys == null || amounts == null || amounts.Count != times.Count * keys.Count) return history;
            for (int i = 0; i < times.Count; i++)
            {
                var stock = new Dictionary<T, float>();
                for (int j = 0; j < keys.Count; j++) if (amounts[i * keys.Count + j] > 0f) stock[keys[j]] = amounts[i * keys.Count + j];
                history.Add(times[i], stock);
            }
            return history;
        }
    }

    public sealed class Network
    {
        /// <summary>How much heat to move between cells: at most half of what there is, so the temperature settles instead of swinging.</summary>
        public static float HeatToMove(IReadOnlyList<float> cells, float most) => Math.Min(most, cells.Sum() / 2f);

        /// <summary>Shared out by how much each cell has to give or room for.</summary>
        public static float[] Spread(IReadOnlyList<float> cells, float heat)
        {
            float all = cells.Sum();
            return cells.Select(cell => all <= 0f ? 0f : heat * cell / all).ToArray();
        }

        /// <summary>Until nothing is left, or null when it does not go down.</summary>
        public static float? CyclesLeft(float amount, float? change) => change.HasValue && change.Value < -Epsilon ? amount / -change.Value : (float?)null;

        /// <summary>Whether to warn. It takes a little more to end the warning than to begin it, so it does not come and go.</summary>
        public static bool RunsLow(bool before, float amount, float? change, float limit)
        {
            if (amount <= Epsilon) return true;
            float? left = CyclesLeft(amount, change);
            return left.HasValue && left.Value < (before ? limit * 1.25f : limit);
        }

        /// <summary>Power goes too fast to count in cycles, so it is the charge (0 to 1) that gives the warning.</summary>
        public static bool PowerLow(bool before, float charge) => charge < (before ? 0.3f : 0.2f);

        /// <summary>The heat to take out of something to bring it down to a temperature, with at most this much at a time.</summary>
        /// <param name="capacity">kDTU for each degree.</param>
        public static float HeatOut(float temperature, float target, float capacity, float most) =>
            temperature <= target || capacity <= 0f ? 0f : Math.Min(Math.Max(0f, most), (temperature - target) * capacity);

        /// <summary>
        /// Whether to burn a fuel like this generator rather than that one: the one that gets the most out of a kilogram, or of two
        /// that get the same, the stronger. Within 1 % is the same, as their numbers are rounded.
        /// </summary>
        public static bool BetterGenerator(float watts, float rate, float otherWatts, float otherRate)
        {
            float yield = watts / rate, other = otherWatts / otherRate;
            return Math.Abs(yield - other) <= 0.01f * Math.Max(yield, other) ? watts > otherWatts : yield > other;
        }

        /// <summary>Seconds of a better fuel that must be there before a generator leaves its backup, so it does not go back and forth.</summary>
        public const float BackFromBackup = 100f;

        /// <summary>
        /// Which fuel a generator burns. It stays with one until that is used up, then takes the one that lasts longest. The
        /// backup is only used while there is nothing else.
        /// </summary>
        /// <param name="fuels">What may be burnt, with how many seconds of it are in the generator and in the drives.</param>
        public static T PickFuel<T>(List<(T fuel, float here, float drives)> fuels, T current, T backup)
        {
            bool Same(T one, T other) => EqualityComparer<T>.Default.Equals(one, other);
            bool Lasts((T fuel, float here, float drives) f) => f.here >= 1f || f.drives >= 1f;
            if (fuels.Any(f => Same(f.fuel, current) && Lasts(f))
                && (!Same(current, backup) || !fuels.Any(f => !Same(f.fuel, backup) && f.here + f.drives >= BackFromBackup))) return current;
            return fuels.OrderByDescending(Lasts).ThenBy(f => Same(f.fuel, backup)).ThenByDescending(f => f.here >= 1f).ThenByDescending(f => f.drives)
                .Select(f => f.fuel).FirstOrDefault();
        }

        /// <summary>Whether a generator runs: from when the batteries are below its limit until they are nearly full, so it does not flicker.</summary>
        public static bool Charging(bool before, float charge, float start) => charge <= Epsilon || charge < (before ? Math.Max(start, 0.95f) : Math.Min(start, 0.95f));

        /// <summary>The germs that go along when part of a pile is taken.</summary>
        public static int Germs(int count, float taken, float mass) => mass <= 0f || taken >= mass ? count : (int)(count * (double)taken / mass);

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
        /// <summary>Connected buildings by cell, with or without a cable in it.</summary>
        private readonly Dictionary<int, Group> coveredBy = new Dictionary<int, Group>();
        private readonly HashSet<IDevice> beside = new HashSet<IDevice>();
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

        /// <summary>The network a building in these cells is on, or would be on: through a cable in them, or else through a building it touches.</summary>
        public Group FindNear(int[] cells)
        {
            Rebuild();
            foreach (int cell in cells) if (groupAt.TryGetValue(cell, out Group group)) return group;
            foreach (int cell in cells) if (coveredBy.TryGetValue(cell, out Group group)) return group;
            foreach (int cell in cells)
                foreach (int next in neighbours(cell)) if (coveredBy.TryGetValue(next, out Group group)) return group;
            return null;
        }

        /// <summary>Whether it has no cable itself, and is connected through a building it touches.</summary>
        public bool IsBeside(IDevice device)
        {
            Rebuild();
            return beside.Contains(device);
        }

        private void Rebuild()
        {
            if (!dirty) return;
            dirty = false;
            groups.Clear();
            groupOf.Clear();
            groupAt.Clear();
            coveredBy.Clear();
            beside.Clear();

            // A building across two cables joins them, so it is a link just like a neighbouring cable.
            var devicesAt = new Dictionary<int, List<IDevice>>();
            foreach (IDevice device in devices)
                foreach (int cell in device.Cells)
                {
                    if (!cables.Contains(cell)) continue;
                    if (!devicesAt.TryGetValue(cell, out List<IDevice> list)) devicesAt[cell] = list = new List<IDevice>();
                    list.Add(device);
                }

            foreach (int start in cables)
            {
                if (groupAt.ContainsKey(start)) continue;
                var group = new Group(0);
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
                    }
                }
            }
            ShareWithNeighbours();
            JoinLinks();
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

        /// <summary>A building without a cable joins the nearest one it can reach through buildings that touch. Cables of two networks are never joined this way.</summary>
        private void ShareWithNeighbours()
        {
            var without = new Dictionary<int, List<IDevice>>();
            var queue = new Queue<IDevice>();
            foreach (IDevice device in devices)
            {
                if (groupOf.ContainsKey(device)) { queue.Enqueue(device); continue; }
                foreach (int cell in device.Cells)
                {
                    if (!without.TryGetValue(cell, out List<IDevice> list)) without[cell] = list = new List<IDevice>();
                    list.Add(device);
                }
            }
            while (queue.Count > 0)
            {
                IDevice device = queue.Dequeue();
                Group group = groupOf[device];
                void Share(int cell)
                {
                    if (!without.TryGetValue(cell, out List<IDevice> here)) return;
                    foreach (IDevice other in here)
                    {
                        if (groupOf.ContainsKey(other)) continue;
                        groupOf[other] = group;
                        beside.Add(other);
                        queue.Enqueue(other);
                    }
                }
                foreach (int cell in device.Cells)
                {
                    Share(cell);
                    foreach (int next in neighbours(cell)) Share(next);
                }
            }
        }

        /// <summary>Makes one network of those with powered links on the same channel, and numbers what is left.</summary>
        private void JoinLinks()
        {
            var into = new Dictionary<Group, Group>();
            Group Final(Group group)
            {
                while (into.TryGetValue(group, out Group next)) group = next;
                return group;
            }
            foreach (IGrouping<int, ILink> channel in devices.OfType<ILink>().Where(link => link.Powered && groupOf.ContainsKey(link)).GroupBy(link => link.Channel))
            {
                Group first = Final(groupOf[channel.First()]);
                foreach (ILink link in channel)
                {
                    Group other = Final(groupOf[link]);
                    if (other != first) into[other] = first;
                }
            }
            var final = new Dictionary<Group, Group>();
            Group Numbered(Group group)
            {
                group = Final(group);
                if (final.TryGetValue(group, out Group made)) return made;
                made = new Group(-2 - groups.Count);
                groups.Add(made);
                return final[group] = made;
            }
            foreach (int cell in groupAt.Keys.ToList()) groupAt[cell] = Numbered(groupAt[cell]);
            foreach (IDevice device in devices)
            {
                if (!groupOf.TryGetValue(device, out Group group)) continue;
                groupOf[device] = group = Numbered(group);
                foreach (int cell in device.Cells) if (!coveredBy.ContainsKey(cell)) coveredBy[cell] = group;
            }
        }

        private enum Job { Gather, Tidy, Serve }

        /// <summary>What is left to do of this second, and how much there was.</summary>
        private readonly Queue<KeyValuePair<Job, IDevice>> jobs = new Queue<KeyValuePair<Job, IDevice>>();
        private int planned;

        /// <summary>Moves one second of goods at once.</summary>
        public void Step()
        {
            Begin();
            Advance(1f);
        }

        /// <summary>Plans the next second, after the rest of the last one. <see cref="Advance"/> does the work, bit by bit.</summary>
        public void Begin()
        {
            Advance(1f);
            Rebuild();
            turn = turn == int.MaxValue ? 0 : turn + 1;
            foreach (IDevice device in devices)
                if (device is IPort port && !groupOf.ContainsKey(device)) port.State = PortState.NoCable;
            foreach (Group group in groups)
            {
                foreach (IDrive drive in group.Drives) Plan(Job.Gather, drive);
                foreach (IDrive drive in group.Drives) Plan(Job.Tidy, drive);
                int count = group.Ports.Count;
                if (count == 0) continue;
                // Among equal priorities a new port goes first each second, so they share scarce goods and space.
                int first = turn % count;
                foreach (IPort port in group.Ports.Skip(first).Concat(group.Ports.Take(first)).OrderByDescending(p => p.Priority)) Plan(Job.Serve, port);
            }
            planned = jobs.Count;
        }

        private void Plan(Job job, IDevice device) => jobs.Enqueue(new KeyValuePair<Job, IDevice>(job, device));

        /// <summary>Does what belongs to this part (0 to 1) of the second. All of it at once would be a stutter in a large network.</summary>
        public void Advance(float part)
        {
            int left = part >= 1f ? 0 : (int)(planned * (1f - Math.Max(0f, part)));
            while (jobs.Count > left)
            {
                KeyValuePair<Job, IDevice> job = jobs.Dequeue();
                // It may be gone since the plan was made, or be on another cable.
                Group group = Find(job.Value);
                if (group != null) Do(job.Key, job.Value, group);
            }
        }

        private static void Do(Job job, IDevice device, Group group)
        {
            bool online = group.Online;
            if (job == Job.Serve)
            {
                var port = (IPort)device;
                if (!online) port.State = PortState.Offline;
                else if (group.DrivesFor(port.Form).Count == 0) port.State = PortState.NoDrive;
                else
                {
                    // A terminal is both: it hands back what is no longer chosen, then takes what it needs.
                    PortState given = port is IImporter importer ? Import(group.Drives, importer) : PortState.Idle;
                    PortState taken = port is IExporter exporter ? Export(group.Drives, exporter) : PortState.Idle;
                    port.State = given == PortState.Working || taken == PortState.Idle ? given : taken;
                }
                return;
            }
            if (!online) return;
            var drive = (IDrive)device;
            if (job == Job.Gather) { Gather(group.Drives, drive); return; }
            List<IOffer> misplaced = drive.Misplaced();
            if (misplaced.Count > 0) Distribute(group.Drives, misplaced);
        }

        private static bool Collects(IDrive drive, int kind) => drive.Collects && drive.Wants(kind) == 2;

        /// <summary>Brings what is chosen for the gathering drives there from this drive. Another drive it is chosen for keeps its own.</summary>
        private static void Gather(List<IDrive> all, IDrive drive)
        {
            List<IDrive> collectors = all.FindAll(d => d.Collects && d != drive);
            if (collectors.Count == 0) return;
            var rooms = new Rooms(collectors);
            List<IOffer> strays = drive.Stored(kind => drive.Wants(kind) < 2 && collectors.Exists(d => d.Form == drive.Form && Collects(d, kind) && rooms.Of(d) > Epsilon));
            if (strays.Count > 0) Distribute(collectors, strays, gather: true);
        }

        private static PortState Import(List<IDrive> all, IImporter importer)
        {
            List<IOffer> offers = importer.Offers();
            return offers.Count == 0 ? PortState.Idle : Distribute(all, offers, mayDelete: true);
        }

        private static PortState Distribute(List<IDrive> all, List<IOffer> offers, bool mayDelete = false, bool gather = false)
        {
            float budget = MaxFlow;
            bool refused = true, deleted = false;
            var rooms = new Rooms(all);
            foreach (IOffer offer in offers)
            {
                // Among equal priorities the drives that already hold the item come first, so it stays in one pile.
                List<IDrive> willing = all.FindAll(d => d.Form == offer.Form && (gather ? Collects(d, offer.Kind) : d.Wants(offer.Kind) > 0));
                refused &= willing.Count == 0;
                foreach (IDrive drive in willing.Where(d => rooms.Of(d) > Epsilon).OrderByDescending(d => Collects(d, offer.Kind)).ThenByDescending(d => d.Priority)
                    .ThenByDescending(d => d.Wants(offer.Kind)).ThenByDescending(d => d.Has(offer.Kind)).ToList())
                {
                    if (budget <= Epsilon) return PortState.Working;
                    float moved = offer.MoveTo(drive, rooms.Of(drive), budget);
                    if (moved > 0f) rooms.Changed(drive);
                    budget -= moved;
                }
                if (!mayDelete || budget <= Epsilon || !willing.Exists(d => d.DeletesSurplus) || willing.Exists(d => rooms.Of(d) > Epsilon)) continue;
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

        /// <summary>
        /// What a charger may give to those that still fly. Nothing while it saves up to get one on the floor going again, or a
        /// single one that stays near would take it all for ever.
        /// </summary>
        public static float Spendable(float stored, float most, bool saving) => saving ? 0f : Math.Min(stored, most);

        /// <summary>Which of these masses fill a pipe. When none does, all there is will have to do.</summary>
        public static List<int> FullLoads(IList<float> masses, float load)
        {
            List<int> some = Enumerable.Range(0, masses.Count).Where(i => masses[i] > Epsilon).ToList();
            List<int> full = some.FindAll(i => masses[i] >= load - Epsilon);
            return full.Count > 0 ? full : some;
        }

        /// <summary>What each battery gets of a budget. The emptiest is filled first, since it is the next to run out.</summary>
        public static float[] ShareCharge(IList<float> charges, float capacity, float budget)
        {
            var shares = new float[charges.Count];
            foreach (int i in Enumerable.Range(0, charges.Count).OrderBy(n => charges[n]))
            {
                shares[i] = Math.Max(0f, Math.Min(budget, capacity - charges[i]));
                budget -= shares[i];
            }
            return shares;
        }

        /// <summary>
        /// What duplicants must bring of a material for an upgrade: nothing when the drives have the rest, and otherwise all of
        /// the rest, so that the drives are not emptied while it waits.
        /// </summary>
        public static float ToBring(float need, float brought, float stock) => brought + stock >= need - Epsilon ? 0f : need - brought;

        /// <summary>The materials that will do for a part of a building. The game, and mods, write them as "Steel&amp;Metal".</summary>
        public static string[] Alternatives(string material) => material.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Which alternative to ask for: the first there is enough of, or else the one there is most of.</summary>
        public static int Pick(IList<float> stock, float need)
        {
            int best = 0;
            for (int i = 0; i < stock.Count; i++)
            {
                if (stock[i] >= need - Epsilon) return i;
                if (stock[i] > stock[best]) best = i;
            }
            return best;
        }

        /// <summary>How much a terminal should fetch: whole pieces only, at least one, and not for a small shortage.</summary>
        public static float Refill(float stored, float keep, float unit)
        {
            if (unit > 0f && unit != 1f) keep = (float)(Math.Max(1.0, Math.Floor(keep / unit + Epsilon)) * unit);
            return stored < keep * 0.9f ? keep - stored : 0f;
        }

        /// <summary>
        /// How much oxygen a terminal has ready for bionic duplicants: enough for two of them at the same time. It is filled up
        /// again at once, and the rest stays in the drives, where suit docks need it.
        /// </summary>
        /// <param name="tank">What one of them holds.</param>
        public static float OxygenFor(int bionics, float tank) => Math.Min(bionics, 2) * tank;

        /// <summary>
        /// How much a terminal holds of one material for building sites. Unlike a refill it is exact, or the last kilograms would
        /// never come. Large plans come in portions, so they do not fill the terminal.
        /// </summary>
        public static float ForSites(float need, float unit, float left)
        {
            if (unit > 0f && unit != 1f) need = (float)(Math.Ceiling(need / unit - Epsilon) * unit);
            return Math.Max(0f, Math.Min(need, Math.Min(left, 2000f)));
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

    /// <summary>A suit dock, as the Suit Return sees it.</summary>
    public struct SuitDock
    {
        public string Kind;
        /// <summary>Empty, and takes a suit from a duplicant.</summary>
        public bool Ready;
        /// <summary>Empty, and waits for a suit to be brought. It takes none from a duplicant coming home.</summary>
        public bool Ordered;
        /// <summary>A duplicant is out with the suit from here.</summary>
        public bool Expected;
    }

    public static class SuitPlan
    {
        /// <summary>
        /// The next suit to move, and to which dock, or -1 to keep it. The first <paramref name="kept"/> suits are kept already.
        /// A dock whose suit is out stays empty, or the duplicant would drop that one on coming home.
        /// </summary>
        public static bool Next(IList<string> suits, int kept, IList<SuitDock> docks, int room, out int suit, out int dock)
        {
            for (suit = 0; suit < suits.Count; suit++)
            {
                string kind = suits[suit];
                if (kind == null) continue;
                dock = Find(docks, d => d.Kind == kind && d.Ordered);
                if (dock < 0) dock = Find(docks, d => d.Kind == kind && d.Ready && !d.Expected);
                if (dock >= 0) return true;
            }
            dock = -1;
            suit = kept;
            return kept < room && kept < suits.Count;
        }

        /// <summary>
        /// Whether to take back the order of a dock. One that waits for a suit takes none from a duplicant coming home, so the dock of
        /// a suit that is out must not. And an order that has someone fetch a suit from the floor here only keeps it from being moved.
        /// </summary>
        public static bool TakesBack(SuitDock dock, bool fetchesFromHere) => dock.Ordered && (dock.Expected || fetchesFromHere);

        /// <summary>Notes the suit in a dock. It is expected back there only, and not where it was before.</summary>
        public static void Remember(Dictionary<int, int> lastSuit, int dock, int suit)
        {
            if (lastSuit.TryGetValue(dock, out int known) && known == suit) return;
            var before = new List<int>();
            foreach (KeyValuePair<int, int> pair in lastSuit) if (pair.Value == suit) before.Add(pair.Key);
            foreach (int other in before) lastSuit.Remove(other);
            lastSuit[dock] = suit;
        }

        /// <summary>Whether a dock that has a suit can take another: the drives have room, or there is some left in the dock itself.</summary>
        public static bool Takes(bool online, bool drivesHaveRoom, int spares, int most) => online && (drivesHaveRoom || spares < most);

        /// <summary>What there is most of, or false when there is nothing.</summary>
        public static bool Most<T>(Dictionary<T, float> stock, out T best)
        {
            best = default;
            float most = Network.Epsilon;
            foreach (KeyValuePair<T, float> kind in stock)
            {
                if (kind.Value <= most) continue;
                most = kind.Value;
                best = kind.Key;
            }
            return most > Network.Epsilon;
        }

        /// <summary>Those that match go last. The order is otherwise kept.</summary>
        public static void ToEnd<T>(List<T> list, Func<T, bool> matches)
        {
            for (int i = 0, left = list.Count; left > 0; left--)
            {
                T item = list[i];
                if (!matches(item)) { i++; continue; }
                list.RemoveAt(i);
                list.Add(item);
            }
        }

        public enum Source { None, Drives, Terminals }

        /// <summary>Where a repair gets its material: from the drives if they have enough, otherwise from what terminals keep for duplicants.</summary>
        public static Source Find(float need, float inDrives, float inTerminals) =>
            inDrives >= need ? Source.Drives : inTerminals >= need ? Source.Terminals : Source.None;

        /// <summary>How many repairs to add to the queues. An endless one does them all.</summary>
        public static int Orders(int worn, IEnumerable<int> queues, int endless)
        {
            foreach (int queue in queues)
            {
                if (queue == endless) return 0;
                worn -= queue;
            }
            return Math.Max(0, worn);
        }

        private static int Find(IList<SuitDock> docks, Func<SuitDock, bool> fits)
        {
            for (int i = 0; i < docks.Count; i++) if (fits(docks[i])) return i;
            return -1;
        }
    }
}
