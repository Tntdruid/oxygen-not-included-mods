using System;
using System.Collections.Generic;
using System.Linq;
using MultiPipe;

const int Water = 1, Oil = 2;
int failed = 0;

void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;
Network Line(int length, Func<int, Fluid[]> content = null, Func<int, float> size = null)
{
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    for (int i = 0; i < length; i++) net.Add(new Node(i, size?.Invoke(i) ?? 10, content?.Invoke(i)));
    return net;
}
float Total(Network net, int length, int element) => Enumerable.Range(0, length).Select(net.Find).Where(n => n != null)
    .SelectMany(net.GetShares).Where(f => f.Element == element).Sum(f => f.Mass);

{
    var net = Line(5);
    var ports = new List<IPort>
    {
        new Port(0, 0, true) { Pipe = new Fluid(Water, 100, 300) }, new Port(4, 0, false),
        new Port(0, 1, true) { Pipe = new Fluid(Oil, 100, 350) }, new Port(4, 1, false)
    };
    for (int i = 0; i < 4; i++) net.Step(ports);
    var water = ((Port)ports[1]).Pipe; var oil = ((Port)ports[3]).Pipe;
    Check("two liquids share the pipe and arrive apart", water.Element == Water && oil.Element == Oil);
    Check("10 kg/s after the first second", Near(water.Mass, 30) && Near(oil.Mass, 30));
    Check("temperature is kept", Near(water.Temperature, 300) && Near(oil.Temperature, 350));
}
{
    var net = Line(3);
    var into = new Port(0, 0, true) { Pipe = new Fluid(Water, 10000, 300) };
    var slow = new Port(1, 0, true);
    var ports = new List<IPort> { into, slow, new Port(2, 0, false) };
    for (int i = 0; i < 100; i++) { if (i % 2 == 0) slow.Pipe = new Fluid(Water, 2, 300); into.Pipe = new Fluid(Water, 4, 300); net.Step(ports); }
    net.GetPool(0, 0).Traffic(0, out float comes, out float goes);
    Check("the text tells what comes in and goes out per second", Math.Abs(comes - 5) < 0.2f && Math.Abs(goes - 5) < 0.2f);
    Check("and what one port does", Math.Abs(net.Find(0).Mean(0) - 4) < 0.1f && net.Find(2).Mean(0) < -4.8f);
    net.Add(new Node(3, 10, null));
    net.GetPool(0, 0).Traffic(0, out float still, out _);
    Check("also right after a pipe has been added", Near(still, comes));
    into.Pipe = slow.Pipe = Fluid.Empty;
    for (int i = 0; i < 100; i++) net.Step(ports);
    net.GetPool(0, 0).Traffic(0, out comes, out goes);
    Check("and nothing when it stands still", comes == 0 && goes == 0);
}
{
    var net = Line(3);
    var ins = new[] { new Port(0, 0, true) { Pipe = new Fluid(Water, 100, 300) }, new Port(1, 0, true) { Pipe = new Fluid(Water, 100, 300) } };
    var outs = new[] { new Port(2, 0, false), new Port(1, 0, false) };
    var ports = ins.Concat<IPort>(outs).ToList();
    for (int i = 0; i < 9; i++) net.Step(ports);
    Check("several inputs still give 10 kg/s in all", Near(200 - ins.Sum(p => p.Pipe.Mass), 90));
    Check("several outputs still give 10 kg/s in all", Near(outs.Sum(p => p.Pipe.Mass), 80));
    Check("ports take turns", ins.All(p => p.Pipe.Mass < 90) && outs.All(p => p.Pipe.Mass > 10));
}
{
    var net = Line(2);
    var input = new Port(0, 0, true) { Pipe = new Fluid(Water, 100, 300) };
    for (int i = 0; i < 9; i++) net.Step(new List<IPort> { input });
    Check("a full channel says so, an empty one does not", net.GetPool(0, 0).IsFull && !net.GetPool(0, 1).IsFull);
    net.GiveBack(0, 0, new Fluid(Water, 3, 300));
    Check("what a building gives back fits, also when full", Near(net.GetPool(0, 0).Content.Mass, 23));
    net.GetPool(0, 0).Content.Take(3);
    Check("a full channel stops the input", Near(net.GetPool(0, 0).Content.Mass, 20) && Near(input.Pipe.Mass, 80));
    var other = new Port(1, 0, true) { Pipe = new Fluid(Oil, 10, 300) };
    net.Step(new List<IPort> { other, new Port(0, 0, false) });
    Check("another liquid is not let into the channel", Near(other.Pipe.Mass, 10));
}
{
    var net = Line(5);
    net.Step(new List<IPort> { new Port(0, 0, true) { Pipe = new Fluid(Water, 10, 300, 3, 1001) } });
    var spilled = net.Remove(net.Find(2));
    Check("a removed pipe gives its own part", Near(spilled[0].Mass, 2) && Near(Total(net, 5, Water), 8));
    Check("the pipe is split in two", net.GetPool(1, 0) != net.GetPool(3, 0) && Near(net.GetPool(1, 0).Content.Mass, 4));
    int germs = spilled[0].Germs + net.GetPool(1, 0).Content.Germs + net.GetPool(3, 0).Content.Germs;
    Check("no germs lost or made", germs == 1001);
    net.Add(new Node(2, 10, null));
    Check("mending joins the halves", net.GetPool(1, 0) == net.GetPool(3, 0) && Near(net.GetPool(1, 0).Content.Mass, 8));
}
{
    var net = Line(3);
    net.Step(new List<IPort> { new Port(0, 2, true) { Pipe = new Fluid(Oil, 7, 333, 2, 100) } });
    var saved = Enumerable.Range(0, 3).Select(i => net.GetShares(net.Find(i))).ToArray();
    var loaded = Line(3, i => saved[i]);
    var f = loaded.GetPool(1, 2).Content;
    Check("save and load keep everything", f.Element == Oil && Near(f.Mass, 7) && Near(f.Temperature, 333) && f.Germs == 100 && f.Disease == 2);
    Check("saving before the first rebuild keeps everything", Near(Total(Line(3, i => saved[i]), 3, Oil), 7));
}
{
    // Joining a water pipe and an oil pipe on the same channel must not mix or lose anything.
    Fluid[] One(int e) => new[] { new Fluid(e, 5, 300) };
    var net = Line(4, i => i < 2 ? One(Water) : One(Oil));
    Check("different liquids stay apart when pipes are joined", net.GetPool(0, 0) != net.GetPool(3, 0)
        && Near(Total(net, 4, Water), 10) && Near(Total(net, 4, Oil), 10));
    var drain = new Port(3, 0, false);
    for (int i = 0; i < 3; i++) net.Step(new List<IPort> { drain });
    Check("the channel becomes one when one side is empty", net.GetPool(0, 0) == net.GetPool(3, 0) && drain.Pipe.Element == Oil && Near(drain.Pipe.Mass, 10));
}
{
    var net = Line(3);
    var closedIn = new Port(0, Network.Closed, true) { Pipe = new Fluid(Water, 50, 300) };
    var closedOut = new Port(2, Network.Closed, false);
    var ports = new List<IPort> { closedIn, closedOut, new Port(1, 0, true) { Pipe = new Fluid(Oil, 50, 300) } };
    for (int i = 0; i < 5; i++) net.Step(ports);
    Check("a port without a channel moves nothing", Near(closedIn.Pipe.Mass, 50) && closedOut.Pipe.IsEmpty);
}
{
    // Four ordinary pipes in and four out: a huge pipe moves 40 kg/s, and one small pipe holds it back to 10.
    float Moved(Func<int, float> size)
    {
        var net = Line(8, null, size);
        var outs = Enumerable.Range(4, 4).Select(i => new Port(i, 0, false) { Room = 10 }).ToList();
        var ports = Enumerable.Range(0, 4).Select(i => new Port(i, 0, true) { Pipe = new Fluid(Water, 1000, 300), Offer = 10 }).Concat<IPort>(outs).ToList();
        for (int i = 0; i < 11; i++) net.Step(ports);
        return outs.Sum(p => p.Pipe.Mass);
    }
    Check("a large pipe moves 20 kg/s", Near(Moved(i => 20), 200));
    Check("a huge pipe moves 40 kg/s", Near(Moved(i => 40), 400));
    Check("the smallest pipe decides the flow", Near(Moved(i => i == 3 ? 10 : 40), 100));
}
{
    var net = Line(1, null, i => 40);
    var full = new Port(0, 0, false) { Room = 10, Pipe = new Fluid(Water, 7, 300), Pile = false };
    net.Give(net.Find(0), new[] { new Fluid(Water, 40, 300), Fluid.Empty, Fluid.Empty, Fluid.Empty });
    net.Step(new List<IPort> { full });
    Check("an ordinary pipe only gets what it has room for", Near(full.Pipe.Mass, 10) && Near(net.GetPool(0, 0).Content.Mass, 37));
}
{
    var net = Line(3, i => new[] { new Fluid(Water, 10, 300, 1, 7) });
    net.GetPool(0, 0);
    var content = net.Remove(net.Find(1));
    net.Add(new Node(1, 40, content));
    var pool = net.GetPool(0, 0);
    Check("a bigger pipe takes over the content", Near(pool.Content.Mass, 30) && pool.Content.Germs == 21 && Near(pool.Capacity, 60) && Near(pool.Flow, 10));
    Check("bigger pipes hold a bigger part", Near(net.GetShares(net.Find(1))[0].Mass, 20) && Near(Total(net, 3, Water), 30));
    var rest = net.Give(net.Find(1), new[] { new Fluid(Oil, 5, 300), new Fluid(Oil, 6, 300), Fluid.Empty, Fluid.Empty });
    Check("handed over content never mixes", Near(rest[0].Mass, 5) && rest[1].IsEmpty && Near(net.GetPool(2, 1).Content.Mass, 6));
}
{
    var net = Line(3, null, i => 1);
    var gas = new Port(0, 0, true) { Pipe = new Fluid(Water, 100, 300), Offer = 1 };
    var end = new Port(2, 0, false) { Room = 1 };
    for (int i = 0; i < 6; i++) net.Step(new List<IPort> { gas, end });
    Check("gas moves 1 kg/s", Near(end.Pipe.Mass, 5));
}
{
    // A T: in at 0, out at the end of both branches. 0-1-2-3-4 with 102 and 202 above 2.
    var net = new Network(cell => new[] { cell - 1, cell + 1, cell + 100, cell - 100 });
    foreach (int cell in new[] { 0, 1, 2, 3, 4, 102, 202 }) net.Add(new Node(cell, 10, null));
    int changes = 0;
    net.Changed += _ => changes++;
    var tap = new Port(0, 0, true) { Pipe = new Fluid(Water, 100000, 300), Offer = 10 };
    var ports = new List<IPort> { tap, new Port(4, 0, false) { Room = 8 }, new Port(202, 0, false) { Room = 2 } };
    for (int i = 0; i < 30; i++) net.Step(ports);
    Check("flow runs from input to output", net.Find(1).Level(0, 1) == 3 && net.Find(1).Level(0, 0) == -3 && net.Find(4).Level(0, 0) == -3);
    Check("a branch shows its own amount", net.Find(2).Level(0, 2) == 1 && net.Find(102).Level(0, 3) == -1);
    Check("other channels are not shown", net.Element(net.Find(1), 0) == Water && net.Element(net.Find(1), 1) == 0 && net.Find(1).Level(1, 1) == 0);
    changes = 0;
    for (int i = 0; i < 20; i++) net.Step(ports);
    Check("steady flow changes nothing", changes == 0);
    for (int i = 0; i < 20; i++) { tap.Offer = i % 2 * 10; net.Step(ports); }
    changes = 0;
    for (int i = 0; i < 20; i++) { tap.Offer = i % 2 * 10; net.Step(ports); }
    Check("a pulsing pipe never seems to stop", net.Find(1).Level(0, 1) > 0);
    ports.Clear();
    for (int i = 0; i < 30; i++) net.Step(ports);
    Check("flow stops when the ports are gone", Enumerable.Range(0, 5).All(i => Enumerable.Range(0, 4).All(a => net.Find(i).Level(0, a) == 0)));
    changes = 0;
    net.Remove(net.Find(3));
    net.Step(ports);
    Check("a removed pipe is redrawn", changes > 0);
}
{
    // Speed: 4000 pipes with all channels running.
    var net = Line(4000);
    var ports = Enumerable.Range(0, 4).SelectMany(c => new IPort[]
        { new Port(0, c, true) { Pipe = new Fluid(Water, 1e6f, 300), Offer = 10 }, new Port(3999, c, false) { Room = 5 } }).ToList();
    for (int i = 0; i < 200; i++) net.Step(ports);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    for (int i = 0; i < 200; i++) net.Step(ports);
    double ms = watch.Elapsed.TotalMilliseconds / 200;
    Console.WriteLine($"      4000 pipes: {ms:0.00} ms per second of game time");
    Check("showing flow is cheap", ms < 10);
}
{
    // Random building, removing and flow: mass and germs are never made or lost.
    var random = new Random(1);
    var net = Line(0);
    var ports = new List<IPort>();
    double outside = 0;
    for (int i = 0; i < 12; i++) ports.Add(new Port(random.Next(20), random.Next(4), i % 2 == 0) { Pipe = i % 2 == 0 ? new Fluid(1 + random.Next(2), 500, 300, 1, 50000) : Fluid.Empty });
    long Germs() => ports.Sum(p => (long)((Port)p).Pipe.Germs) + Enumerable.Range(0, 20).Select(net.Find).Where(n => n != null).SelectMany(net.GetShares).Sum(f => (long)f.Germs);
    double Mass() => ports.Sum(p => (double)((Port)p).Pipe.Mass) + Total(net, 20, Water) + Total(net, 20, Oil);
    double mass = Mass(); long germs = Germs(), outsideGerms = 0;
    for (int i = 0; i < 5000; i++)
    {
        int cell = random.Next(20);
        if (random.Next(3) == 0)
        {
            if (net.Find(cell) == null) net.Add(new Node(cell, new[] { 10, 20, 40 }[random.Next(3)], null));
            else if (random.Next(2) == 0) foreach (var f in net.Remove(net.Find(cell))) { outside += f.Mass; outsideGerms += f.Germs; }
        }
        net.Step(ports);
    }
    Check("5000 random steps keep the mass", Math.Abs(Mass() + outside - mass) < 0.5);
    Check("5000 random steps keep the germs", Math.Abs(Germs() + outsideGerms - germs) < 50);
}
{
    // A connector on a building: the building only looks after the step, and stops if its pipe is not empty.
    var net = Line(3);
    var producer = new Port(0, 0, true) { Pile = false, Room = 10 };
    var consumer = new Port(2, 0, false) { Pile = false, Room = 10 };
    bool alwaysEmpty = true; float used = 0;
    for (int i = 0; i < 20; i++)
    {
        net.Step(new List<IPort> { producer, consumer });
        alwaysEmpty &= producer.Pipe.IsEmpty;
        used += consumer.Pipe.Take(10).Mass;
        producer.Give(new Fluid(Water, 10, 300));
    }
    Check("a building at a connector always finds its output pipe empty", alwaysEmpty);
    Check("a connector carries the full 10 kg/s", used >= 170);
    // The producer is torn down, and a consumer is built in its place.
    producer.Channel = Network.Closed;
    float before = producer.Pipe.Mass;
    net.Step(new List<IPort> { producer, consumer });
    Check("a connector without a building does nothing", Near(producer.Pipe.Mass, before));
    producer.Channel = 0; producer.IsInput = false; producer.Pipe = Fluid.Empty; consumer.IsInput = true;
    consumer.Pipe = new Fluid(Water, 10, 300);
    for (int i = 0; i < 3; i++) net.Step(new List<IPort> { producer, consumer });
    Check("a connector turns with the building", producer.Pipe.Mass > 0 && consumer.Pipe.IsEmpty);
}
{
    // One output that sends hydrogen and oxygen in turn, like the Master Electrolyzer.
    const int Oxygen = 5, Hydrogen = 6;
    var net = Line(4);
    Port Sorter(int cell) => new Port(cell, Network.Sort, true) { Pile = false, Room = 10 };
    var a = Sorter(0); var b = Sorter(1);
    var ports = new List<IPort> { a, b, new Port(1, 0, true) };
    bool blocked = false;
    void Run(Port port, int first, int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            port.Give(new Fluid(i % 2 == 0 ? first : Oxygen + Hydrogen - first, 1, 300));
            net.Step(ports);
            blocked |= !port.Pipe.IsEmpty;
        }
    }
    Run(a, Oxygen, 10);
    int red = net.Element(net.Find(3), 0), blue = net.Element(net.Find(3), 1), green = net.Element(net.Find(3), 2);
    Check("sorting never blocks on two gases in one output", !blocked);
    Check("sorting gives each gas its own channel", blue == Oxygen && green == Hydrogen);
    Check("sorting keeps off the channel of another input", red == 0);
    var drains = new List<IPort> { new Port(3, 1, false), new Port(3, 2, false) };
    void Drain() { var all = ports.Concat(drains).ToList(); for (int i = 0; i < 5; i++) net.Step(all); }
    Drain();
    Check("the channels ran empty", net.GetPool(3, 1).Content.IsEmpty && net.GetPool(3, 2).Content.IsEmpty);
    Run(a, Hydrogen, 2);
    Check("an empty channel stays with its gas", net.Element(net.Find(3), 1) == Oxygen && net.Element(net.Find(3), 2) == Hydrogen);
    Drain();
    Run(b, Hydrogen, 2);
    Check("a second sorter uses the same channels", net.Element(net.Find(3), 1) == Oxygen && net.Element(net.Find(3), 2) == Hydrogen);
    b.Give(new Fluid(Water, 1, 300)); net.Step(ports);
    Check("a third kind gets the last channel", net.Element(net.Find(3), 3) == Water && b.Pipe.IsEmpty);
    b.Give(new Fluid(Oil, 1, 300)); net.Step(ports);
    Check("without a free channel it waits and mixes nothing", Near(b.Pipe.Mass, 1) && Near(Total(net, 4, Oil), 0));
}
{
    // Large pipes, with a stretch of two smaller ones at 3 and 4 and a single one at 8.
    var net = Line(10, null, i => i == 3 || i == 4 || i == 8 ? 10 : 20);
    string Found(int from) => string.Join(" ", net.Smaller(net.Find(from)).Select(s => string.Join(",", s.Select(n => n.Cell))));
    Check("the smaller pipes are found in stretches, the nearest first", Found(0) == "3,4 8" && Found(9) == "8 4,3");
    Check("a small pipe is not held back by its equals", Found(3) == "");
    net.Remove(net.Find(6));
    Check("a gap in the pipe ends the search", Found(0) == "3,4" && Found(9) == "8");
    net.Remove(net.Find(3)); net.Add(new Node(3, 40, null)); net.Remove(net.Find(4)); net.Add(new Node(4, 20, null));
    Check("larger pipes in their place end it", Found(0) == "" && Near(net.GetPool(0, 0).Flow, 20));
}
{
    // A T: in from below (cell 3), out on the left (100) and at the top (300). Arms: left, right, above, below.
    string Backwards(Func<int, float> brought, Func<int, bool> left, Func<int, bool> top)
    {
        int[] Around(int cell) => cell switch
        {
            0 => new[] { 102, -1, 200, 1 },
            >= 1 and <= 3 => new[] { -1, -1, cell - 1, cell == 3 ? -1 : cell + 1 },
            >= 100 and <= 102 => new[] { cell == 100 ? -1 : cell - 1, cell == 102 ? 0 : cell + 1, -1, -1 },
            _ => new[] { -1, -1, cell == 202 ? -1 : cell + 1, cell == 200 ? 0 : cell - 1 }
        };
        var net = new Network(Around);
        foreach (int cell in new[] { 0, 1, 2, 3, 100, 101, 102, 200, 201, 202 }) net.Add(new Node(cell, 10, null));
        var input = new Port(3, 0, true); var a = new Port(100, 0, false); var b = new Port(202, 0, false);
        string wrong = "";
        for (int i = 0; i < 120; i++)
        {
            if (brought(i) > 0) input.Give(new Fluid(Water, brought(i), 300));
            a.Room = left(i) ? 4 : 0; b.Room = top(i) ? 4 : 0;
            net.Step(new List<IPort> { input, a, b });
            if (net.Find(2).Level(0, 2) < 0) wrong += " stem" + i;
            if (net.Find(101).Level(0, 0) < 0) wrong += " left" + i;
            if (net.Find(201).Level(0, 2) < 0) wrong += " top" + i;
        }
        return wrong;
    }
    void Forward(string name, Func<int, float> brought, Func<int, bool> left, Func<int, bool> top)
    {
        string wrong = Backwards(brought, left, top);
        Check("a T never runs backwards: " + name + (wrong == "" ? "" : " (" + wrong.Trim().Split(' ').Length + " times)"), wrong == "");
    }
    Forward("both take", i => 8, i => true, i => true);
    Forward("one is satisfied", i => i < 20 ? 10 : 2, i => true, i => i < 20);
    Forward("they take turns", i => 3, i => i / 15 % 2 == 0, i => i / 15 % 2 == 1);
    Forward("the supply stops and comes back", i => i / 20 % 2 == 0 ? 10 : 0, i => true, i => i % 30 < 10);
    Forward("everything comes in pulses", i => i % 4 == 0 ? 10 : 0, i => i % 3 == 0, i => i % 7 == 0);
}
{
    var copied = new CopiedChannel();
    Check("nothing is copied from the start", !copied.Find("Connector", out _) && !copied.Find(null, out _));
    copied.Remember("Connector", 1);
    Check("a copy of a blue connector is blue, every time", copied.Find("Connector", out int one) && one == 1 && copied.Find("Connector", out int two) && two == 1);
    Check("another building does not take the channel", !copied.Find("Output", out _));
    copied.Remember("Connector", Network.Sort);
    Check("sorting is copied too", copied.Find("Connector", out int sort) && sort == Network.Sort);
    copied.Forget();
    Check("one picked in the menu is no copy", !copied.Find("Connector", out _));
}
Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
return failed;

class Port : IPort
{
    public Fluid Pipe = Fluid.Empty;
    /// <summary>What an ordinary pipe brings, or has room for, per second.</summary>
    public float Offer = float.MaxValue, Room = float.MaxValue;
    /// <summary>The pipe is emptied every second; otherwise Room is for all of it.</summary>
    public bool Pile = true;
    public int Cell { get; }
    public int Channel { get; set; }
    public bool IsInput { get; set; }
    public int[] Sorted { get; } = new int[Network.Channels];
    public Port(int cell, int channel, bool input) { Cell = cell; Channel = channel; IsInput = input; }
    public Fluid Peek() => Pipe.Part(Offer);
    public Fluid Take(float mass) => Pipe.Take(mass);
    public float Give(Fluid fluid)
    {
        if (!Pipe.CanMix(fluid)) return 0;
        Fluid part = fluid.Part(Pile ? Room : Room - Pipe.Mass);
        Pipe.Add(part);
        return part.Mass;
    }
}
