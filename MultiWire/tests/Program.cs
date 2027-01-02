using System;
using System.Collections.Generic;
using System.Linq;
using MultiWire;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }

const int Width = 100;
Network Cable(params int[] cells)
{
    var net = new Network(c => new[] { c - 1, c + 1, c + Width, c - Width });
    foreach (int cell in cells) net.Add(cell);
    return net;
}

{
    Network net = Cable(1, 2, 3, 103, 7);
    Check("joined cables share a channel", net.Find(1, 0) != null && net.Find(1, 0) == net.Find(103, 0));
    Check("the channels are apart", net.Find(1, 0) != net.Find(1, 1) && net.Find(1, 2).Number == 2);
    Check("separate cables are apart", net.Find(1, 0) != net.Find(7, 0));
    Check("no cable or no channel is nothing", net.Find(5, 0) == null && net.Find(1, Network.Closed) == null && net.Find(1, 4) == null);
    Channel before = net.Find(1, 0);
    net.Add(2);
    Check("nothing changes when nothing is built", net.Find(1, 0) == before);
    net.Remove(2);
    Check("a cut divides the line", net.Find(1, 0) != net.Find(3, 0) && net.Find(3, 0) == net.Find(103, 0) && net.Find(2, 0) == null);
    net.Add(2);
    Check("and mending it joins it again", net.Find(1, 3) == net.Find(103, 3));
}
{
    var game = new FakeGame(); Network net = Cable(1, 2, 3, 4, 5); var links = new Links(net, game);
    Port a = new(1, 0), b = new(5, 0), blue = new(3, 1), closed = new(4, Network.Closed);
    foreach (Port port in new[] { a, b, blue, closed }) { game.Wires.Add(port.Cell); links.Add(port); }
    links.Update();
    Check("two red ports are one circuit", game.Joined(1, 5) && a.Linked && b.Linked);
    Check("blue is another circuit", !game.Joined(1, 3) && blue.Linked);
    Check("a closed port joins nothing and does not count", game.Get(4) == null && !closed.Linked && closed.Calls == 0);
    Check("the line knows its ports", links.On(net.Find(2, 0)).SequenceEqual(new IPort[] { a, b }) && links.On(null).Count == 0);

    int changes = game.Changes;
    links.Update();
    Check("nothing is touched when nothing has changed", game.Changes == changes && a.Calls == 1);

    blue.Channel = 0; links.Update();
    Check("a port that changes channel moves over", game.Joined(1, 3) && blue.Calls == 1);
    blue.Channel = Network.Closed; links.Update();
    Check("and one that is closed is cut off", game.Get(3) == null && !blue.Linked);

    net.Remove(2); links.Update();
    Check("a cut in the cable divides the circuit", !game.Joined(1, 5) && a.Linked && b.Linked);
    net.Add(2); links.Update();
    Check("and mending joins it", game.Joined(1, 5));

    game.Wires.Remove(5); links.Update();
    Check("without a wire there is no link", game.Get(5) == null && !b.Linked);
    game.Wires.Add(5); links.Update();
    Check("a new wire joins by itself", game.Joined(1, 5) && b.Linked);

    a.Broken = true; links.Update();
    Check("a broken port is cut off", game.Get(1) == null && !a.Linked);
    a.Broken = false; links.Update();
    Check("a repaired one comes back", game.Joined(1, 5));

    links.Remove(a);
    Check("a removed port leaves nothing behind", game.Get(1) == null && !a.Linked && !links.IsLinked(a));
    links.Remove(a);
    foreach (int cell in new[] { 1, 2, 3, 4, 5 }) net.Remove(cell);
    links.Update();
    Check("without cables there are no links", game.Keys.Count == 0 && !b.Linked);
}
{
    var game = new FakeGame(); Network net = Cable(1, 2, 3); var links = new Links(net, game);
    var rocket = new object();
    game.Wires.UnionWith(new[] { 1, 2, 3 });
    game.Keys[1] = rocket;
    Port a = new(1, 0), b = new(3, 0); links.Add(a); links.Add(b);
    links.Update();
    Check("the power plug of a rocket keeps its link", game.Get(1) == rocket && !a.Linked && links.IsTaken(a) && !links.IsTaken(b));
    game.Keys.Remove(1); links.Update();
    Check("the port takes over when it is gone", game.Joined(1, 3) && !links.IsTaken(a));
    game.Keys[1] = rocket; links.Update();
    Check("a plug that comes later is respected too", game.Get(1) == rocket && !a.Linked && links.IsTaken(a));
    links.Remove(a);
    Check("removing the port leaves the plug alone", game.Get(1) == rocket);
}
{
    Check("below the limit nothing fails", !Overload.HitsCable(1999, 2000, float.PositiveInfinity) && !Overload.HitsCable(2000, 2000, 50000));
    Check("above it the cable fails", Overload.HitsCable(2001, 2000, float.PositiveInfinity) && Overload.HitsCable(2001, 2000, 2000));
    Check("a weaker wire fails first", !Overload.HitsCable(60000, 50000, 2000));
}
{
    var copied = new CopiedChannel();
    Check("nothing is copied from the start", !copied.Find("Port", out _) && !copied.Find(null, out _));
    copied.Remember("Port", 1);
    Check("a copy of a blue port is blue", copied.Find("Port", out int one) && one == 1);
    Check("another building does not take the channel", !copied.Find("Other", out _));
    copied.Forget();
    Check("one picked in the menu is no copy", !copied.Find("Port", out _));
}
{
    foreach (string name in new[] { "multiwire_port", "multiwire_plug" })
    {
    string build = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(System.IO.Path.Combine(Folder(), "..", "anim", "assets", name, name + "_build.bytes")));
    Check(name + ": every channel has a picture in its own colour", new[] { "iconoff", "icon0", "icon1", "icon2", "icon3" }.All(build.Contains));
    }
}
static string Folder([System.Runtime.CompilerServices.CallerFilePath] string file = "") => System.IO.Path.GetDirectoryName(file);
Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed");
return failed;

class Port : IPort
{
    public int Cell { get; }
    public int Channel { get; set; }
    public bool Broken { get; set; }
    public bool Linked;
    public int Calls;
    public Port(int cell, int channel) { Cell = cell; Channel = channel; }
    public void OnLinked(bool linked) { Linked = linked; Calls++; }
}

/// <summary>Like semiVirtualLinks in the game: one key per cell, and the same key is the same circuit.</summary>
class FakeGame : IGameLinks
{
    public readonly Dictionary<int, object> Keys = new();
    public readonly HashSet<int> Wires = new();
    public int Changes;
    public object Get(int cell) => Keys.TryGetValue(cell, out object key) ? key : null;
    public void Add(int cell, object key) { Keys[cell] = key; Changes++; }
    public void Remove(int cell, object key) { Keys.Remove(cell); Changes++; }
    public bool HasWire(int cell) => Wires.Contains(cell);
    public bool Joined(int a, int b) => Get(a) != null && Get(a) == Get(b);
}
