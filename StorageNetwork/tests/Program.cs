using System;
using System.Collections.Generic;
using System.Linq;
using StorageNetwork;

const int Coal = 1, Iron = 2;
int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
bool Near(double a, double b) => Math.Abs(a - b) < 0.01;
Network Line(int length)
{
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    for (int i = 0; i < length; i++) net.AddCable(i);
    return net;
}
void Steps(Network net, int n) { for (int i = 0; i < n; i++) net.Step(); }

{
    var net = Line(5);
    var power = new Controller(0); var drive = new Drive(1000, 1);
    var from = new Importer(3); from.Pile[Coal] = 120;
    var to = new Exporter(4) { Kind = Coal, Capacity = 70 };
    foreach (IDevice d in new IDevice[] { power, drive, from, to }) net.Add(d);
    net.Step();
    Check("an importer moves 50 kg a second", Near(from.Pile[Coal], 70));
    Steps(net, 5);
    Check("the importer empties the pile and the exporter stops when full", Near(from.Pile[Coal], 0) && Near(to.Got, 70) && Near(drive.Total, 50));
    Check("both are idle afterwards", from.State == PortState.Idle && to.State == PortState.Idle);
    to.Got = 0; to.Kind = Iron; net.Step();
    Check("a missing item is reported", to.State == PortState.Missing);
    power.Powered = false; to.Kind = Coal; net.Step();
    Check("nothing moves without power", Near(to.Got, 0) && to.State == PortState.Offline);
    var spare = new Controller(2); net.Add(spare); net.Step();
    Check("a second controller takes over", Near(to.Got, 50) && to.State == PortState.Working);
}
{
    // A plant that grows between 22 and 37 degrees, in a cell where one degree takes 2 kDTU.
    float Heat(double celsius, bool running = false, float perDegree = 2) => Network.Climate((float)celsius, 22, 37, perDegree, 4, running);
    Check("a farm tile leaves a plant alone that is fine", Heat(30) == 0 && Heat(30, true) == 0);
    Check("a farm tile cools a hot plant with its full power", Near(Heat(50), -4));
    Check("a farm tile heats a cold plant with its full power", Near(Heat(10), 4));
    Check("a farm tile never cools further than it means to", Near(Heat(36, perDegree: 0.1f), -(36 - 33.25) * 0.1));
    Check("a farm tile starts near the limit and goes on until it is well inside", Heat(34) == 0 && Heat(34, true) < 0);
    Check("a farm tile does nothing in a vacuum", Heat(50, perDegree: 0) == 0);
    // 480 kg of Polluted Water stayed on order from duplicants although the network brought it.
    Check("duplicants bring nothing to a plant that the network provides for", Network.Provides(true, 1900, 0, 160) && Network.Provides(true, 0, 160, 160));
    Check("duplicants bring it when the network has none or is down", !Network.Provides(true, 0, 60, 160) && !Network.Provides(false, 1900, 160, 160));
    double at = 45; bool on = false; int starts = 0;
    for (int i = 0; i < 200; i++) { float q = Heat(at, on); if (q != 0 && !on) starts++; on = q != 0; at += q / 2 + 0.3; }
    Check("a farm tile holds the plant below its limit in a warm room", at < 37 && at > 30);
}
{
    Check("the skimmer washes out as much as two of the game's own", Near(CarbonWash.Request(60, 1), 0.6) && Near(CarbonWash.Speed * CarbonWash.Water, 2));
    Check("the skimmer never takes more gas than it has water for", Near(CarbonWash.Request(1, 1), 0.3) && CarbonWash.Request(0, 1) == 0);
}
{
    Check("deliveries wait until there is room for a good load", !Network.Welcomes(false, 1000) && Network.Welcomes(false, 3000));
    Check("deliveries go on until there is nearly no room", Network.Welcomes(true, 1000) && !Network.Welcomes(true, 100));
}
{
    // A terminal that takes deliveries counted every drive again for each of some hundred items: a stutter of 190 ms every 4 s.
    var open = new Drive(5000); var picky = new Drive(3000); picky.Chosen.Add(Iron); var gas = new Drive(900) { Form = Form.Gas };
    var rooms = new Rooms(new List<IDrive> { open, picky, gas });
    bool right = true;
    for (int i = 0; i < 300; i++) right &= rooms.For(Form.Solid, Coal) == 5000 && rooms.For(Form.Solid, Iron) == 8000 && rooms.For(Form.Gas, Coal) == 900;
    Check("the room for an item is that of the drives that take it", right);
    Check("each drive is counted once, however many items there are", open.Counted == 1 && picky.Counted == 1 && gas.Counted == 1);
}
{
    // All ports were served in the same frame once a second, which took 20 ms and more in a large colony.
    Network Busy(out List<Importer> ports, out Drive drive, out Controller power)
    {
        var net = Line(12);
        power = new Controller(0); drive = new Drive(100000, 1);
        net.Add(power); net.Add(drive);
        ports = new List<Importer>();
        for (int i = 2; i < 12; i++) { var port = new Importer(i) { Priority = i }; port.Pile[Coal] = 1000; ports.Add(port); net.Add(port); }
        return net;
    }
    Network whole = Busy(out _, out Drive one, out _), parts = Busy(out List<Importer> ports, out Drive other, out Controller power);
    int most = 0;
    for (int second = 0; second < 5; second++)
    {
        whole.Step();
        parts.Begin();
        for (int tick = 1; tick <= 20; tick++)
        {
            double before = other.Total;
            parts.Advance(tick / 20f);
            most = Math.Max(most, (int)Math.Round((other.Total - before) / 50));
        }
    }
    Check("spread over the second the same is moved", Near(one.Total, 2500) && Near(other.Total, 2500) && ports.All(p => Near(p.Pile[Coal], 750)));
    Check("no single tick has to do it all", most == 1);
    parts.Begin(); parts.Advance(0.5f);
    Check("the highest priority still goes first", Near(ports[9].Pile[Coal], 700) && Near(ports[0].Pile[Coal], 750));
    parts.Remove(ports[0]); parts.Remove(ports[1]);
    parts.Advance(1f);
    Check("a port that is taken down in the middle is left alone", Near(ports[0].Pile[Coal], 750) && Near(ports[2].Pile[Coal], 700));
    parts.Begin(); parts.Advance(0.5f); power.Powered = false; parts.Advance(1f);
    Check("when the power fails in the middle the rest stops", Near(ports[9].Pile[Coal], 650) && Near(ports[2].Pile[Coal], 700) && ports[2].State == PortState.Offline);
    power.Powered = true; parts.Begin(); parts.Begin();
    Check("what was not done in time is done before the next second", Near(ports[2].Pile[Coal], 650));
    parts.Remove(other); parts.Advance(1f);
    Check("without the drive nothing is lost", Near(ports[2].Pile[Coal], 650) && ports[2].State == PortState.NoDrive);
}
{
    // A full network with an importer that has many kinds waiting.
    var net = Line(4);
    var full = new Drive(100, 1); full.Pile[Coal] = 100; var near = new Drive(130, 2); near.Pile[Iron] = 100;
    var from = new Importer(3); for (int kind = 10; kind < 210; kind++) from.Pile[kind] = 1;
    foreach (IDevice d in new IDevice[] { new Controller(0), full, near, from }) net.Add(d);
    net.Step();
    Check("a drive is never filled beyond its size when many kinds come at once", Near(near.Total, 130) && Near(full.Total, 100) && Near(from.Pile.Values.Sum(), 170));
    Check("a full drive is not counted again for each kind", full.Counted < 5 && near.Counted < 50);
}
{
    string wrapped = Network.Wrap("Takes the chosen gases out of the air in reach\nOffline: no powered controller", 38);
    Check("a long status line is broken between words", wrapped == "Takes the chosen gases out of the air\nin reach\nOffline: no powered controller");
    Check("a broken line keeps its indent", Network.Wrap("    Pepper Bread: lacks Grain", 20) == "    Pepper Bread:\n    lacks Grain");
    Check("a link takes no room and stays whole", Network.Wrap("Serves <link=\"A B\">Oil Well</link>", 15) == "Serves <link=\"A B\">Oil Well</link>");
    Check("an empty line and a long word are left alone", Network.Wrap("a\n\nabcdefgh", 4) == "a\n\nabcdefgh");
}
{
    Check("part of a bottle takes its share of the germs along", Network.Germs(1000, 50, 200) == 250 && Network.Germs(1000, 200, 200) == 1000);
    Check("germs never come from nothing", Network.Germs(0, 50, 200) == 0 && Network.Germs(5, 0, 0) == 5 && Network.Germs(1000000000, 1, 2) == 500000000);
}
{
// A freezer: at most its power at a time, never below the target, and nothing out of what is cold.
Check("warm food gives up what the freezer can take", Network.HeatOut(300f, 250f, 10f, 16f) == 16f);
Check("nearly cold food stops at the target", Network.HeatOut(251f, 250f, 10f, 16f) == 10f);
Check("cold food is left alone", Network.HeatOut(240f, 250f, 10f, 16f) == 0f);
Check("nothing is taken without power left", Network.HeatOut(300f, 250f, 10f, -1f) == 0f);
    Check("a small generator with the same yield does not replace the strong one", !Network.BetterGenerator(666.6667f, 2f / 3f, 2000, 2) && Network.BetterGenerator(2000, 2, 666.6667f, 2f / 3f)
        && !Network.BetterGenerator(266.7f, 0.03f, 800, 0.09f));
    Check("a generator with a better yield does", Network.BetterGenerator(1000, 0.5f, 2000, 2) && !Network.BetterGenerator(2000, 2, 1000, 0.5f));
    string Pick(string current, string backup, params (string, float, float)[] fuels) => Network.PickFuel(fuels.ToList(), current, backup);
    Check("a generator takes its backup last, even if there is more of it", Pick(null, "H2", ("H2", 50, 9000), ("Oil", 0, 20)) == "Oil");
    Check("it runs on the backup when the other is used up", Pick("Oil", "H2", ("H2", 0, 9000), ("Oil", 0.5f, 0.4f)) == "H2");
    Check("it goes back to the better fuel, but not for a few drops", Pick("H2", "H2", ("H2", 50, 9000), ("Oil", 0, 99)) == "H2"
        && Pick("H2", "H2", ("H2", 50, 9000), ("Oil", 0, 100)) == "Oil");
    Check("without a backup it stays with one fuel, then takes the one that lasts longest", Pick("Oil", null, ("H2", 0, 9000), ("Oil", 0, 2)) == "Oil"
        && Pick("Oil", null, ("Coal", 0, 10), ("H2", 0, 9000), ("Oil", 0, 0)) == "H2");
    Check("without any fuel it waits for another than the backup, and with none chosen for nothing", Pick("H2", "H2", ("H2", 0, 0), ("Oil", 0, 0)) == "Oil" && Pick("H2", "H2") == null);
    Check("a generator starts when the batteries are low, and goes on until they are nearly full", !Network.Charging(false, 0.6f, 0.5f) && Network.Charging(false, 0.4f, 0.5f)
        && Network.Charging(true, 0.9f, 0.5f) && !Network.Charging(true, 0.96f, 0.5f));
    Check("at 0 % it still saves empty batteries, and at 100 % it can rest", Network.Charging(false, 0, 0) && !Network.Charging(false, 0.1f, 0) && !Network.Charging(false, 1, 1) && Network.Charging(false, 0.9f, 1));
}
{
    Check("no oxygen is taken from the drives without bionic duplicants", Network.OxygenFor(0, 240) == 0);
    Check("one tank for one of them, and two are enough for many", Network.OxygenFor(1, 240) == 240 && Network.OxygenFor(12, 240) == 480);
    Check("a building site gets the last kilograms too", Network.ForSites(800, 1, 10000) == 800 && Network.ForSites(0, 1, 10000) == 0);
    Check("a large plan comes in portions, and shares the terminal with other materials", Network.ForSites(50000, 1, 10000) == 2000 && Network.ForSites(800, 1, 300) == 300 && Network.ForSites(800, 1, 0) == 0);
    Check("building materials in pieces come as whole ones", Network.ForSites(25, 10, 10000) == 30 && Network.ForSites(20, 10, 10000) == 20);
}
{
    var history = new History<string>();
    Check("it says nothing before it has watched for a while", history.Change("Algae", 5, 1) == null && history.Due(1));
    history.Add(10, new Dictionary<string, float> { ["Algae"] = 900, ["Coal"] = 100 });
    Check("it notes the stock ten times per cycle", !history.Due(10.05f) && history.Due(10.11f) && history.Change("Algae", 890, 10.1f) == null);
    Check("use and gain are per cycle", history.Change("Algae", 700, 12) == -100 && history.Change("Coal", 200, 12) == 50 && history.Change("Iron", 20, 12) == 10);
    for (int i = 1; i <= 50; i++) history.Add(10 + i * 0.1f, new Dictionary<string, float> { ["Algae"] = 900 - i * 10 });
    Check("only the last three cycles count", history.Count <= 32 && Math.Abs(history.Change("Algae", 400, 15).Value + 100) < 0.1f && !history.Keys.Contains("Coal"));
    history.Pack(out var times, out var keys, out var amounts);
    var loaded = History<string>.Unpack(times, keys, amounts);
    Check("the history survives a save", loaded.Count == history.Count && loaded.Change("Algae", 400, 15) == history.Change("Algae", 400, 15));
    var power = new History<string>(0.1f, 0.01f, 0.02f);
    for (int i = 0; i <= 30; i++) power.Add(5 + i * 0.01f, new Dictionary<string, float> { ["Power"] = i < 15 ? 1000 : 1000 - (i - 15) * 10 });
    Check("power is measured over the last minute", power.Count <= 12 && Math.Abs(power.Change("Power", 850, 5.3f).Value + 1000) < 50);
    Check("the charge warns below 20 % until 30 %", !Network.PowerLow(false, 0.25f) && Network.PowerLow(false, 0.19f) && Network.PowerLow(true, 0.25f) && !Network.PowerLow(true, 0.31f));
    Check("a save without a history starts afresh", History<string>.Unpack(null, null, null).Count == 0 && History<string>.Unpack(times, keys, new List<float>()).Count == 0);
    Check("six cycles left at 100 a cycle", Network.CyclesLeft(600, -100) == 6 && Network.CyclesLeft(600, 20) == null && Network.CyclesLeft(600, null) == null);
    Check("it warns in time, and does not flicker at the limit", !Network.RunsLow(false, 600, -100, 5) && Network.RunsLow(false, 490, -100, 5) && Network.RunsLow(true, 600, -100, 5) && !Network.RunsLow(true, 700, -100, 5));
    Check("what is used up is low, and what grows is not", Network.RunsLow(false, 0, null, 5) && !Network.RunsLow(true, 10, 1, 5) && !Network.RunsLow(false, 10, null, 5));
}
{
    var net = Line(8);
    var home = new Drive(100, 0) { Collects = true, Priority = 1 }; var old = new Drive(1000, 1); var high = new Drive(1000, 2) { Priority = 9 }; var power = new Controller(3) { Powered = false };
    home.Chosen.Add(Iron); old.Pile[Iron] = 60; old.Pile[Coal] = 40; high.Pile[Iron] = 20; home.Pile[Coal] = 5;
    foreach (IDevice d in new IDevice[] { home, old, high, power }) net.Add(d);
    net.Step();
    Check("nothing is gathered without power", Near(home.Total, 5));
    power.Powered = true; Steps(net, 3);
    Check("a gathering drive gets the chosen item from all others, whatever the priority", Near(home.Pile[Iron], 80) && Near(old.Pile[Iron], 0) && Near(high.Pile[Iron], 0));
    Check("and leaves the rest where it is", Near(old.Pile[Coal], 40) && Near(home.Pile[Coal], 5));
    var from = new Importer(4); from.Pile[Iron] = 30; net.Add(from); Steps(net, 3);
    Check("new ones go there first, and then to the others when it is full", Near(home.Pile[Iron], 95) && Near(high.Pile[Iron], 15) && Near(from.Pile[Iron], 0));
    var second = new Drive(1000, 5) { Collects = true }; second.Chosen.Add(Iron); net.Add(second); Steps(net, 5);
    Check("two gathering drives do not pull at each other", Near(home.Pile[Iron], 95) && Near(second.Pile[Iron], 15) && Near(high.Pile[Iron], 0));
    home.Collects = second.Collects = false; home.Chosen.Clear(); second.Chosen.Clear(); Steps(net, 3);
    Check("without the choice everything stays", Near(home.Pile[Iron], 95) && Near(second.Pile[Iron], 15));
}
{
    Check("a cooler never takes more than half of the heat at once", Network.HeatToMove(new[] { 10f, 30f }, 30) == 20 && Network.HeatToMove(new[] { 100f, 300f }, 30) == 30 && Network.HeatToMove(new float[0], 30) == 0);
    Check("the warmest cells give the most", Network.Spread(new[] { 10f, 0f, 30f }, 20).SequenceEqual(new[] { 5f, 0f, 15f }) && Network.Spread(new[] { 0f }, 20)[0] == 0);
}
{
    Check("a sensor starts at the low limit", Network.Filling(false, 5, 5, 20) && !Network.Filling(false, 6, 5, 20));
    Check("a sensor goes on until the high limit", Network.Filling(true, 19, 5, 20) && !Network.Filling(true, 20, 5, 20));
    Check("a sensor with equal limits does not flicker at the limit", !Network.Filling(false, 5, 5, 5) && !Network.Filling(true, 5, 5, 5) && Network.Filling(false, 4, 5, 5));
}
{
    float[] shares = Network.ShareCharge(new float[] { 100, 20, 118 }, 120, 105);
    Check("the emptiest power bank is charged first, and none too much", shares.SequenceEqual(new float[] { 5, 100, 0 }));
    Check("a charger saves up for a Flydo on the floor, also while another is near", Network.Spendable(480, 2000, true) == 0);
    Check("and otherwise gives what it has, up to its limit", Network.Spendable(480, 2000, false) == 480 && Network.Spendable(9000, 2000, false) == 2000);
    Check("with plenty of charge all are filled", Network.ShareCharge(new float[] { 100, 20, 120 }, 120, 1000).SequenceEqual(new float[] { 20, 100, 0 }));
    Check("and without any nobody gets any", Network.ShareCharge(new float[] { 100, 20 }, 120, 0).Sum() == 0 && Network.ShareCharge(new float[0], 120, 50).Length == 0);
}
{
    var ready = new SuitDock { Kind = "Jet", Ready = true };
    var full = new SuitDock { Kind = "Jet" };
    var ordered = new SuitDock { Kind = "Jet", Ordered = true };
    var expected = new SuitDock { Kind = "Jet", Ready = true, Expected = true };
    var other = new SuitDock { Kind = "Atmo", Ready = true };
    var jet = new[] { "Jet" };
    Check("a suit on the floor goes to a free dock of its own kind", SuitPlan.Next(jet, 0, new[] { other, full, ready }, 4, out int suit, out int dock) && suit == 0 && dock == 2);
    Check("a dock that has ordered one comes first", SuitPlan.Next(jet, 0, new[] { ready, ordered }, 4, out _, out dock) && dock == 1);
    var orderedOut = new SuitDock { Kind = "Jet", Ordered = true, Expected = true };
    Check("the dock of a suit that is out does not order another, or the duplicant drops its own", SuitPlan.TakesBack(orderedOut, false));
    Check("nobody is sent for a suit on the floor here", SuitPlan.TakesBack(ordered, true));
    Check("other orders stand", !SuitPlan.TakesBack(ordered, false) && !SuitPlan.TakesBack(ready, true));
    var last = new Dictionary<int, int> { [1] = 10, [2] = 20 };
    SuitPlan.Remember(last, 3, 10);
    Check("a suit is expected in the last dock it was in only", last.Count == 2 && last[3] == 10 && last[2] == 20);
    Check("a dock takes another suit when the drives have room, or else keeps a few itself",
        SuitPlan.Takes(true, true, 4, 4) && SuitPlan.Takes(true, false, 3, 4) && !SuitPlan.Takes(true, false, 4, 4) && !SuitPlan.Takes(false, true, 0, 4));
    var docks = new List<int> { 1, 2, 3, 4, 5 };
    SuitPlan.ToEnd(docks, n => n % 2 == 1);
    Check("docks with a suit come after the empty ones, in the same order", docks.SequenceEqual(new[] { 2, 4, 1, 3, 5 }));
    Check("the fuel there is most of is used", SuitPlan.Most(new Dictionary<string, float> { ["Ethanol"] = 5, ["Petroleum"] = 9 }, out string fuel) && fuel == "Petroleum");
    Check("and none without any", !SuitPlan.Most(new Dictionary<string, float> { ["Ethanol"] = 0 }, out _));
    Check("with all docks full it is kept", SuitPlan.Next(jet, 0, new[] { full, other }, 4, out suit, out dock) && suit == 0 && dock == -1);
    Check("and stays there", !SuitPlan.Next(jet, 1, new[] { full }, 4, out _, out _));
    Check("the dock of a suit that is out is left for it", !SuitPlan.Next(jet, 1, new[] { expected }, 4, out _, out _));
    Check("no more are kept than there is room for", !SuitPlan.Next(new[] { "Jet", "Jet", "Jet" }, 2, new[] { full }, 2, out _, out _));
    Check("each worn suit is ordered once", SuitPlan.Orders(3, new[] { 1, 1 }, -1) == 1 && SuitPlan.Orders(2, new[] { 0, 2 }, -1) == 0);
    Check("and not when the queue is endless, or longer already", SuitPlan.Orders(3, new[] { 0, -1 }, -1) == 0 && SuitPlan.Orders(1, new[] { 5 }, -1) == 0);
    Check("a repair uses what terminals keep when the drives have none", SuitPlan.Find(1, 0, 90) == SuitPlan.Source.Terminals
        && SuitPlan.Find(1, 1, 90) == SuitPlan.Source.Drives && SuitPlan.Find(1, 0, 0) == SuitPlan.Source.None);
    Check("a kept suit without a dock does not hold up another", SuitPlan.Next(new[] { null, "Jet", "Atmo" }, 2, new[] { full, other }, 2, out suit, out dock) && suit == 2 && dock == 1);
}
{
    Check("only full loads go into the pipe when there are any", Network.FullLoads(new float[] { 2, 0.2f, 1, 0 }, 1).SequenceEqual(new[] { 0, 2 }));
    Check("and otherwise what there is", Network.FullLoads(new float[] { 0.3f, 0, 0.2f }, 1).SequenceEqual(new[] { 0, 2 }));
    // Three gases and one that only trickles in, as the exporter and the pipe handle them each second.
    var held = new float[4]; float sent = 0; int turn = 0;
    for (int second = 0; second < 100; second++)
    {
        for (int i = 0; i < 4; i++) held[i] += i == 3 ? 0.1f : Network.Refill(held[i], 2, 1);
        List<int> ready = Network.FullLoads(held, 1);
        int next = ready[turn++ % ready.Count];
        float load = Math.Min(1, held[next]);
        held[next] -= load; sent += load;
    }
    Check("several gases fill the pipe as well as one", sent > 99.5f);
}
{
    Check("an upgrade needs no duplicants when the drives have the materials", Network.ToBring(400, 0, 400) == 0 && Network.ToBring(400, 300, 100) == 0);
    Check("another mod's alternative to a material is understood", string.Join(",", Network.Alternatives("Steel&HardenedAlloy")) == "Steel,HardenedAlloy" && Network.Alternatives("Plastic").Length == 1);
    Check("the first material there is enough of", Network.Pick(new[] { 300f, 900f }, 200) == 0 && Network.Pick(new[] { 50f, 900f }, 200) == 1);
    Check("or else the most, and the usual one when there is none", Network.Pick(new[] { 50f, 90f }, 200) == 1 && Network.Pick(new[] { 0f, 0f }, 200) == 0);
    Check("and otherwise they bring all that is still missing", Network.ToBring(400, 0, 399) == 400 && Network.ToBring(400, 300, 50) == 100);
    Check("and nothing when they have brought it all", Network.ToBring(400, 400, 0) == 0);
}
{
    Check("the terrarium makes as much as ten of the game's own", Near(AlgaeFarm.Speed * AlgaeFarm.Oxygen, 0.4) && Near(AlgaeFarm.Speed * AlgaeFarm.Water, 3));
    Check("the terrarium neither makes nor loses mass", Near(AlgaeFarm.OxygenShare + AlgaeFarm.DirtyShare, 1) && Near(3.3f * AlgaeFarm.DirtyShare, 2.9));
    Check("the terrarium uses no more algae than it has, or has water for", Near(AlgaeFarm.Request(9, 90, 1), 0.3) && Near(AlgaeFarm.Request(9, 1, 1), 0.1)
        && Near(AlgaeFarm.Request(0.2f, 90, 1), 0.2) && AlgaeFarm.Request(9, 0, 1) == 0 && AlgaeFarm.Request(0, 90, 1) == 0);
}
{
    Check("the deodorizer neither makes nor loses mass", Near(1 + CleanAir.Sand, CleanAir.Oxygen + CleanAir.Clay));
    Check("the deodorizer takes 500 g of air a second", Near(CleanAir.Request(20, 1), 0.5));
    Check("the deodorizer never takes more air than it has sand for", Near(CleanAir.Request(0.2f, 1), 0.15) && CleanAir.Request(0, 1) == 0);
}
{
    // Two kinds on the floor, 1 is Water and 2 is something else.
    float[] Suck((int, float)[] puddles, float leave = 0, Func<int, float> waiting = null) => Network.Sweep(puddles, leave, 5, 10, waiting ?? (_ => 0));
    float[] got = Suck(new[] { (1, 1000f), (1, 0.5f), (1, 2f) });
    Check("a sweeper takes the small puddles whole and the rest from the pool", Near(got[1], 0.5) && Near(got[2], 2) && Near(got[0], 2.5));
    got = Suck(new[] { (1, 100f), (1, 102f), (1, 40f) }, leave: 100);
    Check("a sweeper leaves the chosen amount in each tile", Near(got[0], 0) && Near(got[1], 2) && Near(got[2], 0));
    Check("a sweeper stops when its buffer is full", Suck(new[] { (1, 100f) }, waiting: _ => 10).Sum() == 0);
    got = Suck(new[] { (1, 1f), (2, 100f) }, waiting: kind => kind == 1 ? 5 : 0);
    Check("a liquid the drives have no room for does not hold up another", Near(got[0], 0) && Near(got[1], 5));
    // As the air purifier calls it: 500 g a second, with room for 1 kg.
    got = Network.Sweep(new[] { (1, 1.8f), (1, 0.1f), (2, 0.3f) }, 0, 0.5f, 1, _ => 0);
    Check("the air purifier takes no more than 500 g a second in all, thin air first", Near(got.Sum(), 0.5) && Near(got[1], 0.1) && Near(got[2], 0.3) && Near(got[0], 0.1));
    Check("a dry floor gives nothing", Suck(new (int, float)[0]).Length == 0);
}
{
    // Three bases without a common cable: 0-2, 10-12 and 20-22.
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    foreach (int start in new[] { 0, 10, 20 }) for (int i = 0; i < 3; i++) net.AddCable(start + i);
    var drive = new Drive(1000, 0); var from = new Importer(10); from.Pile[Coal] = 500;
    var home = new Link(1); var away = new Link(11); var third = new Link(21) { Channel = 2 };
    foreach (IDevice d in new IDevice[] { new Controller(2), drive, from, home, away, third }) net.Add(d);
    net.Step();
    Check("links on one channel join two bases", Near(drive.Total, 50) && net.FindAt(0) == net.FindAt(10));
    Check("another channel stays apart", net.FindAt(20) != net.FindAt(0) && net.FindAt(20).Id != net.FindAt(0).Id && net.FindAt(0).Links.Count == 2);
    third.Channel = 1; net.Changed();
    Check("three bases can share a channel", net.FindAt(20) == net.FindAt(0) && net.FindAt(0).Links.Count == 3);
    away.Powered = false; net.Changed(); net.Step();
    Check("a link without power parts them", net.FindAt(0) != net.FindAt(10) && from.State == PortState.Offline && Near(drive.Total, 50));
    away.Powered = true; net.Changed(); net.Step();
    Check("and power joins them again", Near(drive.Total, 100));
    net.Remove(home); net.Step();
    Check("so does removing one", net.FindAt(0) != net.FindAt(10) && Near(drive.Total, 100));
    var loose = new Link(99); net.Add(loose); net.Step();
    Check("a link without cable joins nothing", net.Find(loose) == null && net.FindAt(0) != net.FindAt(10));
}
{
    // Cables at 0 and 20 only; the buildings stand at 0-3 and 17-20.
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    net.AddCable(0); net.AddCable(20);
    var power = new Controller(0); var drive = new Drive(1000, 1, 2); var from = new Importer(3); from.Pile[Coal] = 500;
    foreach (IDevice d in new IDevice[] { from, drive, power }) net.Add(d);
    net.Step();
    Check("buildings that touch share the cable", Near(drive.Total, 50) && net.Find(from) == net.FindAt(0) && net.IsBeside(from) && net.IsBeside(drive) && !net.IsBeside(power));
    Check("a new building there would be connected", net.FindNear(new[] { 4 }) == net.FindAt(0) && net.FindNear(new[] { 5 }) == null);
    var far = new Importer(5); net.Add(far); net.Step();
    Check("a gap needs a cable", net.Find(far) == null && far.State == PortState.NoCable);
    net.Remove(drive); net.Step();
    Check("without the one between, the far one is cut off", net.Find(from) == null && from.State == PortState.NoCable);
}
{
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    net.AddCable(0); net.AddCable(3);
    var left = new Controller(0, 1); var right = new Controller(2, 3);
    net.Add(left); net.Add(right);
    Check("two cabled networks that touch stay apart", net.Find(left) != net.Find(right) && net.Find(left).Id != net.Find(right).Id);
    net.RemoveCable(3);
    Check("until one loses its cable", net.Find(left) == net.Find(right));
}
{
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    net.AddCable(0); net.AddCable(10);
    var home = new Link(1); var away = new Link(11);
    foreach (IDevice d in new IDevice[] { new Controller(0), home, new Importer(10), away }) net.Add(d);
    Check("links without a cable of their own join two bases", net.FindAt(0) == net.FindAt(10) && net.FindAt(0).Links.Count == 2);
    away.Powered = false; net.Changed();
    Check("and part them without power", net.FindAt(0) != net.FindAt(10) && net.Find(away) == net.FindAt(10));
}
{
    var net = Line(5);
    var drive = new Drive(1000, 0); var from = new Importer(4); from.Pile[Coal] = 500;
    var lonely = new Importer(9);
    foreach (IDevice d in new IDevice[] { new Controller(0), drive, from, lonely }) net.Add(d);
    net.Step(); net.RemoveCable(2); Steps(net, 3);
    Check("a cut cable stops the far side", Near(drive.Total, 50) && from.State == PortState.Offline);
    net.AddCable(2); net.Step();
    Check("a joined network has one id", net.FindAt(0).Id == net.FindAt(4).Id && net.FindAt(0).Id < -1);
    net.RemoveCable(2);
    Check("separate networks have their own ids", net.FindAt(0).Id != net.FindAt(4).Id && net.FindAt(4).Id < -1);
    net.AddCable(2);
    Check("mending it starts again", Near(drive.Total, 100));
    Check("a port without cable says so", lonely.State == PortState.NoCable);
    net.Remove(drive); net.Step();
    Check("a network without drives says so", from.State == PortState.NoDrive && Near(from.Pile[Coal], 400));
}
{
    var net = new Network(cell => new[] { cell - 1, cell + 1 });
    net.AddCable(0); net.AddCable(10);
    var power = new Controller(0, 10); var from = new Importer(10); net.Add(power); net.Add(from);
    Check("a building across two cables joins them", net.FindAt(0) == net.FindAt(10) && net.Find(from).Online);
    net.Remove(power);
    Check("and parts them when removed", net.FindAt(0) != net.FindAt(10));
}
{
    var net = Line(4);
    var a = new Drive(1000, 1); var b = new Drive(60, 2); b.Pile[Coal] = 40;
    var from = new Importer(3); from.Pile[Coal] = 50;
    foreach (IDevice d in new IDevice[] { new Controller(0), a, b, from }) net.Add(d);
    net.Step();
    Check("a drive with the same item is filled first, the rest goes on", Near(b.Total, 60) && Near(a.Total, 30));
    var small = Line(2); var full = new Drive(10, 0); var more = new Importer(1); more.Pile[Iron] = 100;
    foreach (IDevice d in new IDevice[] { new Controller(0), full, more }) small.Add(d);
    Steps(small, 3);
    Check("full drives are never overfilled", Near(full.Total, 10) && Near(more.Pile[Iron], 90) && more.State == PortState.Full);
}
{
    var net = Line(3);
    var drive = new Drive(1000, 0); drive.Pile[Coal] = 100;
    var one = new Exporter(1) { Kind = Coal, Capacity = 1000 }; var two = new Exporter(2) { Kind = Coal, Capacity = 1000 };
    foreach (IDevice d in new IDevice[] { new Controller(0), drive, one, two }) net.Add(d);
    Steps(net, 1); drive.Pile[Coal] = 50; Steps(net, 1); drive.Pile[Coal] = 50; Steps(net, 1);
    Check("exporters take turns when there is too little", Near(one.Got, 100) && Near(two.Got, 100));
}
{
    var net = Line(4);
    var drive = new Drive(1000, 0); drive.Pile[Coal] = 30;
    var low = new Exporter(1) { Kind = Coal, Capacity = 1000 }; var high = new Exporter(2) { Kind = Coal, Capacity = 1000, Priority = 9 };
    foreach (IDevice d in new IDevice[] { new Controller(0), drive, low, high }) net.Add(d);
    for (int i = 0; i < 4; i++) { net.Step(); drive.Pile[Coal] = 30; }
    Check("an exporter with higher priority always goes first", Near(high.Got, 120) && Near(low.Got, 0));
}
{
    var net = Line(4);
    var low = new Drive(1000, 0) { Priority = 1 }; var high = new Drive(60, 1) { Priority = 9 }; low.Pile[Coal] = 10;
    var from = new Importer(2); from.Pile[Coal] = 100;
    foreach (IDevice d in new IDevice[] { new Controller(0), low, high, from }) net.Add(d);
    Steps(net, 2);
    Check("a drive with higher priority is filled first", Near(high.Total, 60) && Near(low.Total, 50));
    var to = new Exporter(3) { Kind = Coal, Capacity = 80 }; net.Add(to); Steps(net, 2);
    Check("and emptied last", Near(low.Total, 0) && Near(high.Total, 30));
}
{
    var net = Line(4);
    var drive = new Drive(70, 0);
    var low = new Importer(1); low.Pile[Coal] = 100; var high = new Importer(2) { Priority = 9 }; high.Pile[Iron] = 60;
    foreach (IDevice d in new IDevice[] { new Controller(0), drive, low, high }) net.Add(d);
    net.Step();
    Check("an importer with higher priority gets the space first", Near(high.Pile[Iron], 10) && Near(low.Pile[Coal], 80));
}
{
    Check("loose material moves by weight", Near(Network.Portion(80, 1, 30, 50), 30));
    Check("countable items move whole", Near(Network.Portion(100, 20, 100, 50), 40));
    Check("a heavy piece moves alone", Near(Network.Portion(400, 200, 1000, 50), 200));
    Check("a heavy piece waits when something has moved", Near(Network.Portion(400, 200, 1000, 40), 0));
    Check("a piece that does not fit stays", Near(Network.Portion(400, 200, 150, 50), 0));
    Check("rounding does not lose a piece", Near(Network.Portion(0.3f, 0.1f, 0.3f, 50), 0.3));
}
{
    var net = Line(3);
    var drive = new Drive(1000, 0); drive.Pile[Coal] = 500;
    var terminal = new Terminal(2) { Kind = Coal, Capacity = 80 };
    foreach (IDevice d in new IDevice[] { new Controller(0), drive, terminal }) net.Add(d);
    Steps(net, 3);
    Check("a terminal takes what it should keep", Near(terminal.Got, 80) && terminal.State == PortState.Idle);
    terminal.Pile[Iron] = 30; net.Step();
    Check("and hands back what is no longer chosen", Near(drive.Pile[Iron], 30) && terminal.State == PortState.Working);
    drive.Pile[Coal] = 0; terminal.Got = 0; net.Step();
    Check("and says when the item is not in stock", terminal.State == PortState.Missing);
}
{
    Check("a terminal refills to the chosen amount", Near(Network.Refill(20, 100, 1), 80));
    Check("but not for a crumb", Near(Network.Refill(95, 100, 1), 0));
    Check("countable items are kept whole", Near(Network.Refill(0, 100, 30), 90) && Near(Network.Refill(90, 100, 30), 0));
    Check("one piece is kept even if it is heavier", Near(Network.Refill(0, 100, 200), 200) && Near(Network.Refill(200, 100, 200), 0));
}
{
    var net = Line(6);
    var solids = new Drive(1000, 0); var liquids = new Drive(1000, 1) { Form = Form.Liquid };
    var pipe = new Importer(2) { Form = Form.Liquid }; pipe.Pile[Iron] = 10;
    var rail = new Importer(3); rail.Pile[Coal] = 10;
    var tap = new Exporter(4) { Form = Form.Liquid, Kind = Iron, Capacity = 4 };
    var gas = new Importer(5) { Form = Form.Gas }; gas.Pile[Coal] = 10;
    foreach (IDevice d in new IDevice[] { new Controller(0), solids, liquids, pipe, rail, tap, gas }) net.Add(d);
    Steps(net, 3);
    Check("liquids go to liquid drives and solids to disk drives",
        Near(liquids.Pile[Iron], 6) && Near(solids.Pile[Coal], 10) && !solids.Pile.ContainsKey(Iron) && !liquids.Pile.ContainsKey(Coal));
    Check("a liquid exporter takes from the liquid drive", Near(tap.Got, 4));
    Check("a gas port without a gas drive says so", gas.State == PortState.NoDrive && Near(gas.Pile[Coal], 10));
}
{
    const int Dirty = 41, Pure = 42, Mud = 43;
    var net = Line(6);
    var solids = new Drive(1000, 0); var liquids = new Drive(1000, 1) { Form = Form.Liquid };
    solids.Pile[Coal] = 100; liquids.Pile[Dirty] = 300;
    var mixer = new Mixer(3);
    foreach (IDevice d in new IDevice[] { new Controller(0), solids, liquids, mixer }) net.Add(d);
    Steps(net, 4);
    Check("a machine gets solids and liquids from the network", Near(mixer.Solid.Got, 20) && Near(mixer.Liquid.Got, 100) && Near(liquids.Total, 200));
    mixer.Dirt.Pile[Mud] = 4; mixer.Clean.Pile[Pure] = 100; Steps(net, 4);
    Check("and its products go to drives of the right kind", Near(solids.Pile[Mud], 4) && Near(liquids.Pile[Pure], 100)
        && !solids.Pile.ContainsKey(Pure) && !liquids.Pile.ContainsKey(Mud));
    net.Remove(liquids); mixer.Clean.Pile[Pure] = 10; mixer.Liquid.Got = 0; net.Step();
    Check("a liquid without a liquid drive stays in the machine", Near(mixer.Clean.Pile[Pure], 10) && Near(solids.Total, 84) && Near(mixer.Liquid.Got, 0));
}
{
    // Ore 10 -> iron 5; iron 7 + carbon 3 -> steel 10; coal 12 -> carbon 10.
    const int Ore = 11, Steel = 12, Carbon = 13, Plant = 14, Egg = 15;
    Craft Recipe(string name, (int, float)[] needs, (int, float)[] gives)
    {
        var craft = new Craft { Source = name };
        foreach ((int k, float m) in needs) craft.Needs[k] = m;
        foreach ((int k, float m) in gives) craft.Gives[k] = m;
        return craft;
    }
    Craft iron = Recipe("iron", new[] { (Ore, 10f) }, new[] { (Iron, 5f) }), steel = Recipe("steel", new[] { (Iron, 7f), (Carbon, 3f) }, new[] { (Steel, 10f) });
    Craft carbon = Recipe("carbon", new[] { (Coal, 12f) }, new[] { (Carbon, 10f) });
    CraftState Plan(Dictionary<int, float> stock, int goal, float wanted, out int lacking, params Crafter[] machines) =>
        new Planner(machines.Cast<ICrafter>().ToList(), k => stock.GetValueOrDefault(k)).Keep(goal, stock.GetValueOrDefault(goal), wanted, out lacking);

    var refinery = new Crafter(iron, steel); var kiln = new Crafter(carbon);
    var stock = new Dictionary<int, float> { [Ore] = 1000, [Iron] = 100, [Carbon] = 100, [Coal] = 1000 };
    Check("enough in stock orders nothing", Plan(stock, Iron, 100, out _, refinery) == CraftState.Stocked && refinery.Total == 0);
    Check("a shortage orders the batches it takes", Plan(stock, Steel, 25, out _, refinery, kiln) == CraftState.Making && refinery.Queue["steel"] == 3);
    Plan(stock, Steel, 25, out _, refinery, kiln);
    Check("what is on order is not ordered again", refinery.Queue["steel"] == 3);
    Plan(stock, Steel, 1000, out _, refinery, kiln);
    Check("a large goal is ordered in portions", refinery.Queue["steel"] == Planner.MaxBatches);

    refinery = new Crafter(iron, steel); kiln = new Crafter(carbon);
    stock = new Dictionary<int, float> { [Ore] = 1000, [Coal] = 1000 };
    Check("missing ingredients are made first", Plan(stock, Steel, 10, out _, refinery, kiln) == CraftState.Making
        && refinery.Queue["iron"] == 2 && kiln.Queue["carbon"] == 1 && refinery.Queue["steel"] == 0);
    Plan(stock, Steel, 10, out _, refinery, kiln);
    Check("and only once", refinery.Queue["iron"] == 2 && kiln.Queue["carbon"] == 1);

    refinery = new Crafter(iron, steel); kiln = new Crafter(carbon);
    stock = new Dictionary<int, float> { [Ore] = 1000 };
    Check("a missing raw material is named and nothing is started", Plan(stock, Steel, 10, out int lacking, refinery, kiln) == CraftState.Missing
        && lacking == Coal && refinery.Total == 0);
    // Like Lime from Fossil from Diamond.
    var forge = new Crafter(steel); var mine = new Crafter(carbon);
    var goods = new Dictionary<int, float> { [Iron] = 100, [Coal] = 1000 };
    carbon.Locked = true; mine.Queue["carbon"] = 3;
    Check("a locked machine gets no orders, and its queue does not count", Plan(goods, Steel, 10, out lacking, forge, mine) == CraftState.Missing
        && lacking == Carbon && mine.Queue["carbon"] == 3 && forge.Total == 0);
    carbon.Locked = false; mine.Queue["carbon"] = 0;
    Check("once it is open it makes what is missing", Plan(goods, Steel, 10, out _, forge, mine) == CraftState.Making && mine.Queue["carbon"] == 1);
    Check("an ingredient that could be made from several things, all missing, is named itself",
        Plan(new() { [Iron] = 100 }, Steel, 10, out lacking, new Crafter(steel), new Crafter(carbon, Recipe("wood", new[] { (Plant, 20f) }, new[] { (Carbon, 10f) }))) == CraftState.Missing && lacking == Carbon);
    Dictionary<int, float> Gaps(float inside, float drives, float terminals) =>
        Planner.FromTerminals(steel, k => k == Carbon ? inside : 7, k => k == Carbon ? drives : 0, k => k == Carbon ? terminals : 0);
    Check("what the drives lack for a batch comes from the terminals", Gaps(0, 1, 100) is { Count: 1 } gaps && gaps[Carbon] == 2);
    Check("but nothing when the drives have enough, or when it would not do", Gaps(1, 2, 100).Count == 0 && Gaps(0, 1, 1).Count == 0);
    Check("an item without a recipe says so", Plan(stock, Ore, 2000, out _, refinery) == CraftState.NoRecipe);

    var a = new Crafter(iron); var b = new Crafter(iron);
    Plan(new Dictionary<int, float> { [Ore] = 1000 }, Iron, 40, out _, a, b);
    Check("two machines share a large order", a.Queue["iron"] == 5 && b.Queue["iron"] == 3);
    a = new Crafter(iron) { Finished = { [Iron] = 40 } };
    Check("products waiting at the machine count", Plan(stock, Iron, 40, out _, a) == CraftState.Making && a.Total == 0);
    a = new Crafter(iron, steel); a.Queue["steel"] = 2; a.Inside[Iron] = 7;
    Plan(new Dictionary<int, float> { [Iron] = 14, [Carbon] = 100, [Ore] = 0 }, Steel, 100, out _, a);
    Check("ingredients for what is queued are not used twice", a.Queue["steel"] == 3);
    a = new Crafter(iron); a.Queue["iron"] = -1;
    Check("the player's endless queue is left alone", Plan(stock, Iron, 40, out _, a) == CraftState.Making && a.Queue["iron"] == -1);

    Craft there = Recipe("there", new[] { (Plant, 1f) }, new[] { (Egg, 1f) }), back = Recipe("back", new[] { (Egg, 1f) }, new[] { (Plant, 1f) });
    a = new Crafter(there, back);
    Check("recipes that go in a ring do not hang", Plan(new Dictionary<int, float>(), Egg, 5, out _, a) == CraftState.Missing && a.Total == 0);
    Craft grow = Recipe("grow", new[] { (Egg, 1f), (Ore, 1f) }, new[] { (Egg, 3f) });
    a = new Crafter(grow);
    Plan(new Dictionary<int, float> { [Egg] = 2, [Ore] = 9 }, Egg, 6, out _, a);
    Check("a recipe that uses its own product counts the rest", a.Queue["grow"] == 2);

    Craft fromRare = Recipe("rare", new[] { (Egg, 10f) }, new[] { (Plant, 10f) }), fromCommon = Recipe("common", new[] { (Ore, 10f) }, new[] { (Plant, 10f) });
    a = new Crafter(fromRare, fromCommon);
    Plan(new Dictionary<int, float> { [Egg] = 50, [Ore] = 900 }, Plant, 10, out _, a);
    Check("the most plentiful ingredient is used", a.Queue["common"] == 1 && a.Queue["rare"] == 0);
    Craft melt = Recipe("melt", new[] { (Ore, 10f) }, new[] { (Iron, 10f) });
    var crusher = new Crafter(iron); var smelter = new Crafter(melt);
    Plan(new Dictionary<int, float> { [Ore] = 9000 }, Iron, 900, out _, crusher, smelter);
    Check("ore is not wasted in a crusher while a smelter runs", crusher.Total == 0 && smelter.Total == Planner.MaxBatches);
    smelter = new Crafter(melt) { Ready = false };
    Plan(new Dictionary<int, float> { [Ore] = 9000 }, Iron, 900, out _, crusher, smelter);
    Check("but it is used when the smelter has no power", crusher.Total == Planner.MaxBatches);
    Craft withCoal = Recipe("withCoal", new[] { (Ore, 10f), (Coal, 2f) }, new[] { (Iron, 7f) });
    crusher = new Crafter(iron); smelter = new Crafter(withCoal);
    Plan(new() { [Ore] = 1000, [Coal] = 100 }, Iron, 20, out _, crusher, smelter);
    Check("a smelter that also takes coal still goes before the crusher", crusher.Total == 0 && smelter.Total == 3);
    crusher = new Crafter(iron); smelter = new Crafter(withCoal);
    Plan(new() { [Ore] = 1000 }, Iron, 20, out _, crusher, smelter);
    Check("but not without coal", crusher.Total == 4 && smelter.Total == 0);
    Craft withWater = Recipe("water", new[] { (Ore, 75f) }, new[] { (Plant, 1f) }), withMucus = Recipe("mucus", new[] { (Ore, 75f) }, new[] { (Plant, 1f) });
    const int Water = 21, Mucus = 22;
    withWater.Need(Water, 75, Form.Liquid); withMucus.Need(Mucus, 75, Form.Liquid); withWater.Give(Mucus, 5, Form.Liquid);
    a = new Crafter(withWater, withMucus);
    Check("water from the machine's own pipe is not looked for in the drives", Plan(new Dictionary<int, float> { [Ore] = 900 }, Plant, 2, out _, a) == CraftState.Making
        && a.Queue["water"] == 2 && !withWater.Needs.ContainsKey(Water) && !withWater.Gives.ContainsKey(Mucus));
    a = new Crafter(withWater, withMucus) { Inside = { [Mucus] = 20 } };
    Plan(new Dictionary<int, float> { [Ore] = 900 }, Plant, 2, out _, a);
    Check("of two liquids the one in the machine is used", a.Queue["mucus"] == 2 && a.Queue["water"] == 0);
    a = new Crafter(withWater);
    Check("a missing solid is still named", Plan(new Dictionary<int, float>(), Plant, 2, out lacking, a) == CraftState.Missing && lacking == Ore);
    Craft coal = Recipe("coal", new[] { (Coal, 12f) }, new[] { (Carbon, 10f) }), wood = Recipe("wood", new[] { (Plant, 20f) }, new[] { (Carbon, 10f) });
    var fuels = new Dictionary<int, float> { [Coal] = 9000, [Plant] = 400 };
    a = new Crafter(coal, wood); Plan(fuels, Carbon, 30, out _, a);
    Check("the most plentiful material is used", a.Queue["coal"] == 3 && a.Queue["wood"] == 0);
    coal.Barred = true;
    a = new Crafter(coal, wood); Plan(fuels, Carbon, 1000, out _, a);
    Check("a material that is not chosen is never ordered", a.Queue["coal"] == 0 && a.Queue["wood"] == Planner.MaxBatches);
    a = new Crafter(coal, wood) { Queue = { ["coal"] = 3 } }; Plan(fuels, Carbon, 30, out _, a);
    Check("but what is queued of it still counts", a.Queue["wood"] == 0);
    fuels[Plant] = 0;
    Check("and the chosen one is named when it runs out", Plan(fuels, Carbon, 30, out lacking, new Crafter(coal, wood)) == CraftState.Missing && lacking == Plant);
    coal.Barred = false;
    coal.Reserved = true; fuels[Plant] = 400;
    a = new Crafter(coal, wood); Plan(fuels, Carbon, 1000, out _, a);
    Check("what is to stay in the network is not used while there is another material", a.Queue["coal"] == 0 && a.Queue["wood"] == Planner.MaxBatches);
    a = new Crafter(coal);
    Check("and without another it counts as lacking", Plan(fuels, Carbon, 30, out lacking, a) == CraftState.Missing && lacking == Coal && a.Queue["coal"] == 0);
    coal.Reserved = false;
    Plan(fuels, Carbon, 30, out _, a);
    Check("and is used again when there is more", a.Queue["coal"] == 3);
    var involved = new Planner(new List<ICrafter> { new Crafter(iron, steel, there), new Crafter(carbon) }, k => 0).Involved(new[] { Steel });
    Check("the recipes of the whole chain are known", involved.SetEquals(new object[] { "iron", "steel", "carbon" }));
    Check("an amount per duplicant is for all of them", Planner.Goal(2, 1, 5) == 10 && Planner.Goal(2, 1, 6) == 12);
    Check("and for nobody it is nothing", Planner.Goal(2, 1, 0) == 0 && Planner.Goal(2, 200, 0) == 0);
    Check("heavy pieces are kept whole, and at least one", Planner.Goal(100, 200, 1) == 200 && Planner.Goal(100, 200, 5) == 400);
    var shops = new List<ICrafter> { new Crafter(iron, steel), new Crafter(carbon) };
    Check("everything the machines can make can be chosen, with nothing in stock", Planner.Products(shops, _ => true).SetEquals(new[] { Iron, Steel, Carbon }));
    Check("but not from a recipe the game still hides", Planner.Products(shops, craft => craft != steel).SetEquals(new[] { Iron, Carbon }));
    Check("and it is made without ever having been in stock", Plan(new() { [Iron] = 100, [Carbon] = 100 }, Steel, 10, out _, new Crafter(steel)) == CraftState.Making);
}
{
    var net = Line(6);
    var any = new Drive(1000, 0); var coal = new Drive(60, 1); var iron = new Drive(1000, 2);
    coal.Chosen.Add(Coal); iron.Chosen.Add(Iron);
    var from = new Importer(3); from.Pile[Coal] = 100;
    foreach (IDevice d in new IDevice[] { new Controller(4), any, coal, iron, from }) net.Add(d);
    Steps(net, 3);
    Check("a drive chosen for the item is filled first, then one for anything", Near(coal.Total, 60) && Near(any.Total, 40) && Near(iron.Total, 0));
    net.Remove(any); from.Pile[Coal] = 0; from.Pile[3] = 10; net.Step();
    Check("an item no drive takes is reported", from.State == PortState.Refused && Near(from.Pile[3], 10));
    from.Pile[3] = 0; from.Pile[Coal] = 10; net.Step();
    Check("which is not the same as full", from.State == PortState.Full);
}
{
    var net = Line(6);
    var old = new Drive(1000, 0); var next = new Drive(1000, 1); var power = new Controller(2);
    old.Pile[Coal] = 120; old.Pile[Iron] = 30;
    foreach (IDevice d in new IDevice[] { old, power }) net.Add(d);
    old.Chosen.Add(Iron); Steps(net, 3);
    Check("what is not chosen stays when there is nowhere else", Near(old.Pile[Coal], 120));
    net.Add(next); net.Step();
    Check("and moves to another drive at the usual speed, without any port", Near(next.Total, 50));
    Steps(net, 5);
    Check("the chosen item stays", Near(next.Pile[Coal], 120) && Near(old.Pile[Iron], 30));
    old.Emptying = true; power.Powered = false; net.Step();
    Check("nothing is emptied without power", Near(old.Total, 30));
    power.Powered = true; Steps(net, 3);
    Check("emptying a drive moves everything", Near(old.Total, 0) && Near(next.Total, 150));
}
{
    Check("a pile that is nearly full gets a neighbour", Network.PileFor(new[] { 99990f, 500f }, 50, 100000) == 1 && Network.PileFor(new[] { 99990f }, 50, 100000) == -1
        && Network.PileFor(new[] { 99950f }, 50, 100000) == 0);
}
{
    const int Hydrogen = 31, Oxygen = 32;
    var net = Line(6);
    var tank = new Drive(100, 0); tank.Chosen.Add(Hydrogen);
    var pipe = new Importer(1); var power = new Controller(2);
    foreach (IDevice d in new IDevice[] { tank, pipe, power }) net.Add(d);
    pipe.Pile[Hydrogen] = 130; Steps(net, 5);
    Check("without the choice a full drive leaves the surplus alone", Near(pipe.Pile[Hydrogen], 30) && pipe.State == PortState.Full);
    tank.DeletesSurplus = true; power.Powered = false; net.Step();
    Check("nothing is deleted without power", Near(pipe.Pile[Hydrogen], 30));
    power.Powered = true; net.Step();
    Check("the surplus is deleted and the drive stays full", Near(pipe.Pile[Hydrogen], 0) && Near(tank.Total, 100) && pipe.State == PortState.Deleting);
    pipe.Pile[Oxygen] = 10; net.Step();
    Check("what no drive accepts is not deleted", Near(pipe.Pile[Oxygen], 10) && pipe.State == PortState.Refused);
    var spare = new Drive(5, 3); net.Add(spare); pipe.Pile[Oxygen] = 0; pipe.Pile[Hydrogen] = 8; net.Step();
    Check("every drive is filled before anything is deleted", Near(spare.Total, 5) && Near(pipe.Pile[Hydrogen], 0));
    tank.Pile[Hydrogen] = 50; pipe.Pile[Hydrogen] = 20; net.Step();
    Check("with room again nothing is deleted", Near(tank.Total, 70) && pipe.State == PortState.Working);
    var other = new Drive(100, 4); other.Pile[Hydrogen] = 30; other.Chosen.Add(Oxygen);
    tank.Pile[Hydrogen] = 100; pipe.Pile[Hydrogen] = 0; net.Add(other); Steps(net, 3);
    Check("what waits in another drive is not deleted", Near(other.Pile[Hydrogen], 30));
    net.Remove(tank); net.Remove(spare); pipe.Pile[Hydrogen] = 20; net.Step();
    Check("nothing is deleted without a drive", Near(pipe.Pile[Hydrogen], 20));
}
{
    Check("kinds share the flow of a pipe", Near(Network.Share(1, 1, 0), 1) && Near(Network.Share(1, 4, 0), 0.25) && Near(Network.Share(1, 0, 0), 1));
    Check("kinds in one pipe take turns", Network.Next(new[] { 7, 8, 9 }, 7) == 8 && Network.Next(new[] { 7, 8, 9 }, 9) == 7 && Network.Next(new[] { 7 }, 7) == 7
        && Network.Next(new[] { 7, 8 }, 3) == 7 && Network.Next(new int[0], 7) == 0);
    Check("a tank of something else gets only what it has held", Network.Suits(new int[0], Coal) && Network.Suits(new[] { Coal }, Coal) && !Network.Suits(new[] { Coal }, Iron));
    Check("a kind that is stuck gets no more", Near(Network.Share(1, 2, 0.5f), 0) && Near(Network.Share(1, 2, 2), 0) && Near(Network.Share(1, 2, 0.2f), 0.3));
}
{
    string[] names = { "Coal", "Steel", "Refined Carbon", "Copper Ore", "Iron Ore", "Iron" };
    string Closest(string search) => string.Join(", ", Network.Closest(search, names));
    Check("a misspelled search finds the name", Closest("steal") == "Steel" && Closest("refned carbn") == "Refined Carbon" && Closest("cooper") == "Copper Ore");
    Check("equally close names are all given, the most alike first", Closest("irom") == "Iron, Iron Ore");
    Check("nothing is suggested when nothing is close", Closest("xyzzy") == "" && Closest("zz") == "" && Network.Closest("steal", new string[0]).Count == 0);
}
{
    Check("the port sits where the cable runs", Network.PortCell(new[] { 4, 5, 14, 15 }, c => c >= 14) == 14);
    Check("no cable, no port", Network.PortCell(new[] { 4, 5 }, c => false) == -1);
}
{
    // Random building and removing: nothing is made or lost, and no drive is overfilled.
    var random = new Random(1);
    var net = Line(20);
    var drives = Enumerable.Range(0, 4).Select(i => new Drive(300, i * 5)).ToList();
    var ins = Enumerable.Range(0, 5).Select(i => { var p = new Importer(random.Next(20)); p.Pile[1 + i % 2] = 400; return p; }).ToList();
    var outs = Enumerable.Range(0, 5).Select(i => new Exporter(random.Next(20)) { Kind = 1 + i % 2, Capacity = 200 }).ToList();
    foreach (IDevice d in drives.Concat<IDevice>(ins).Concat(outs).Append(new Controller(10))) net.Add(d);
    bool fits = true;
    for (int i = 0; i < 5000; i++)
    {
        int cell = random.Next(20);
        if (random.Next(3) == 0) net.RemoveCable(cell); else net.AddCable(cell);
        if (random.Next(50) == 0) { var e = outs[random.Next(5)]; ins[(e.Kind - 1)].Pile[e.Kind] += e.Got; e.Got = 0; }
        if (random.Next(40) == 0) { var d = drives[random.Next(4)]; d.Emptying = !d.Emptying; if (random.Next(2) == 0) d.Chosen.Clear(); else d.Chosen.Add(1 + random.Next(2)); }
        net.Step();
        fits &= drives.All(d => d.Total <= 300.01);
    }
    double total = drives.Sum(d => d.Total) + ins.Sum(p => p.Pile.Values.Sum(v => (double)v)) + outs.Sum(e => e.Got);
    Check("5000 random steps keep the mass", Math.Abs(total - 2000) < 0.5 && fits);
}
{
    // A chain of ingredients where each can be made in several ways. The Autocrafter looked through every recipe of every machine at each step.
    var crafts = new List<Craft>();
    for (int kind = 1; kind <= 8; kind++)
        for (int way = 0; way < 4; way++)
        {
            var craft = new Craft { Source = kind + "/" + way };
            craft.Need(kind + 1, 1, Form.Solid);
            craft.Need(100 + 10 * kind + way, 1, Form.Solid);
            craft.Give(kind, 1, Form.Solid);
            crafts.Add(craft);
        }
    var shop = new Crafter(crafts.ToArray());
    CraftState state = new Planner(new List<ICrafter> { shop }, k => 0).Keep(1, 0, 5, out int _);
    Check("a long chain that cannot be made does not read all recipes at every step", state == CraftState.Missing && shop.Read <= 10);
}
{
    var tally = new Tally<string>();
    Check("never counted", tally.Due(0));
    tally.Begin(100);
    tally.Add("Iron", 30); tally.Add("Iron", 20); tally.Add("Coal", 5);
    Check("counts piles together", tally.Of("Iron") == 50 && tally.Total == 55 && tally.Has("Coal") && !tally.Has("Gold") && tally.Of("Gold") == 0);
    Check("good for a second", !tally.Due(100.9f) && tally.Due(101) && tally.Due(50));
    tally.Add("Coal", -5); tally.Add("Gold", 7);
    Check("what the network moves is noted at once", !tally.Has("Coal") && tally.Of("Gold") == 7 && tally.Total == 57);
    tally.Add("Gold", -9);
    Check("never below nothing", !tally.Has("Gold") && tally.Total == 50);
    var both = new Tally<string>();
    both.Add(tally); both.Add(tally);
    Check("several storages together", both.Of("Iron") == 100 && both.Total == 100);
    tally.Begin(101);
    Check("a new count starts from nothing", tally.Total == 0 && !tally.Has("Iron") && !tally.Due(101.5f));
}
Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
return failed;

class Link : ILink
{
    public int[] Cells { get; }
    public int Channel { get; set; } = 1;
    public bool Powered { get; set; } = true;
    public Link(params int[] cells) { Cells = cells; }
}
class Controller : IController
{
    public int[] Cells { get; }
    public bool Powered { get; set; } = true;
    public Controller(params int[] cells) { Cells = cells; }
}
class Drive : IDrive
{
    public readonly Dictionary<int, float> Pile = new();
    private readonly float capacity;
    public int Priority { get; set; } = 5;
    public Form Form { get; set; }
    public int[] Cells { get; }
    public float Total => Pile.Values.Sum();
    public int Counted;
    public float Free { get { Counted++; return capacity - Total; } }
    public bool Has(int kind) => Pile.TryGetValue(kind, out float m) && m > 0;
    /// <summary>Empty takes everything.</summary>
    public readonly HashSet<int> Chosen = new();
    public bool Emptying;
    public bool DeletesSurplus { get; set; }
    /// <summary>Then it takes other kinds too, as a Disk Drive does.</summary>
    public bool Collects { get; set; }
    public List<IOffer> Stored(Func<int, bool> wanted) => Pile.Where(p => p.Value > 0 && wanted(p.Key)).Select(p => (IOffer)new Importer.Offer { From = Pile, Kind = p.Key, Form = Form }).ToList();
    public int Wants(int kind) => Emptying ? 0 : Chosen.Count == 0 ? 1 : Chosen.Contains(kind) ? 2 : Collects ? 1 : 0;
    public List<IOffer> Misplaced() => Pile.Where(p => p.Value > 0 && Wants(p.Key) == 0).Select(p => (IOffer)new Importer.Offer { From = Pile, Kind = p.Key, Form = Form }).ToList();
    public Drive(float capacity, params int[] cells) { this.capacity = capacity; Cells = cells; }
}
class Importer : IImporter
{
    public readonly Dictionary<int, float> Pile = new();
    public int[] Cells { get; }
    public PortState State { get; set; }
    public int Priority { get; set; } = 5;
    public Form Form { get; set; }
    public Importer(params int[] cells) { Cells = cells; }
    public List<IOffer> Offers() => Pile.Where(p => p.Value > 0).Select(p => (IOffer)new Offer { From = Pile, Kind = p.Key, Form = Form }).ToList();
    public class Offer : IOffer
    {
        public Dictionary<int, float> From; public int Kind { get; set; } public Form Form { get; set; }
        public float Delete(float budget) { float mass = Math.Min(From[Kind], budget); From[Kind] -= mass; return mass; }
        public float MoveTo(IDrive drive, float limit, float budget)
        {
            float mass = Network.Portion(From[Kind], 1, limit, budget);
            From[Kind] -= mass;
            var pile = ((Drive)drive).Pile; pile[Kind] = pile.GetValueOrDefault(Kind) + mass;
            return mass;
        }
    }
}
class Crafter : ICrafter
{
    public readonly Dictionary<string, int> Queue = new();
    public readonly Dictionary<int, float> Inside = new(), Finished = new();
    private readonly List<Craft> crafts;
    /// <summary>How often the whole list was gone through.</summary>
    public int Read;
    public List<Craft> Crafts { get { Read++; return crafts; } }
    public bool Ready { get; set; } = true;
    public int Total => Queue.Values.Sum();
    public Crafter(params Craft[] crafts) { this.crafts = crafts.ToList(); foreach (Craft c in crafts) Queue[(string)c.Source] = 0; }
    public int Queued(Craft craft) => Queue[(string)craft.Source];
    public float Holds(int kind) => Inside.GetValueOrDefault(kind);
    public float Waiting(int kind) => Finished.GetValueOrDefault(kind);
    public void Order(Craft craft, int batches) => Queue[(string)craft.Source] += batches;
}
class Terminal : Exporter, IImporter
{
    private readonly Importer returns = new();
    public Dictionary<int, float> Pile => returns.Pile;
    public Terminal(params int[] cells) : base(cells) { }
    public List<IOffer> Offers() => returns.Offers();
}
/// <summary>Takes a solid and a liquid, and gives the same back.</summary>
class Mixer : IImporter, IExporter
{
    public readonly Exporter Solid = new() { Kind = 1, Capacity = 20 }, Liquid = new() { Kind = 41, Capacity = 100, Form = Form.Liquid };
    public readonly Importer Dirt = new(), Clean = new() { Form = Form.Liquid };
    public int[] Cells { get; }
    public PortState State { get; set; }
    public int Priority => 5;
    public Form Form => Form.Solid;
    public Mixer(params int[] cells) { Cells = cells; }
    public List<IOffer> Offers() => Dirt.Offers().Concat(Clean.Offers()).ToList();
    public List<IWish> Wishes() => Liquid.Wishes().Concat(Solid.Wishes()).ToList();
}
class Exporter : IExporter, IWish
{
    public int Kind; public float Capacity, Got;
    public int[] Cells { get; }
    public PortState State { get; set; }
    public int Priority { get; set; } = 5;
    public Form Form { get; set; }
    public float Mass => Capacity - Got;
    public Exporter(params int[] cells) { Cells = cells; }
    public List<IWish> Wishes() => Mass > 0 ? new List<IWish> { this } : new List<IWish>();
    public float TakeFrom(IDrive drive, float limit, float budget)
    {
        var pile = ((Drive)drive).Pile;
        float mass = Network.Portion(pile.GetValueOrDefault(Kind), 1, limit, budget);
        if (mass > 0) pile[Kind] -= mass;
        Got += mass;
        return mass;
    }
}
