using System;
using System.Linq;
using Minimap;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;

{
    long time = 0;
    var painter = new Painter(4, 10, 0, (x, y) => { time++; return (uint)(y * 4 + x + 1); });
    Check("stops when the time of the frame is used", !painter.Step(8, () => time) && time == 8 && painter.InSweep);
    int steps = 1;
    while (painter.InSweep) { painter.Step(8, () => time); steps++; }
    Check("goes on from the same row until all is painted", steps == 5 && painter.Pixels.Select((p, i) => p == i + 1).All(p => p));
    Check("counts sweeps", painter.Sweeps == 1);
    Check("unchanged map is not sent again", !painter.Step(1000, () => time) && painter.Sweeps == 2);
}
{
    long time = 0; uint corner = 1;
    var painter = new Painter(2, 3, 1, (x, y) => { time++; return x == 0 && y == 0 ? corner : 1u; });
    Check("a map like the background is not sent", !painter.Step(1000, () => time));
    corner = 9;
    Check("a change early in the sweep is not sent yet", !painter.Step(0, () => time));
    Check("no time left still paints one row", painter.InSweep && time == 8);
    painter.Step(0, () => time);
    Check("the change is sent when the sweep ends", painter.Step(0, () => time));
}
{
    Check("red is the lowest byte", Paint.Rgb(1, 2, 3) == 0xFF030201);
    Check("mix", Paint.Mix(Paint.Rgb(200, 0, 100), Paint.Rgb(0, 100, 100), 0.5f) == Paint.Rgb(100, 50, 100));
}
{
    var area = new MapArea(100, 50, 200, 400);
    Check("to the map and back", Near(area.ToWorldX(area.ToMapX(180)), 180) && Near(area.ToWorldY(area.ToMapY(333)), 333));
    Check("a click outside stays on the planetoid", Near(area.ToWorldX(1.5f), 300) && Near(area.ToWorldY(-1), 50));
    Box cut = area.ToMap(new Box(50, 250, 200, 1000));
    Check("the camera frame is cut at the edge", Near(cut.X0, 0) && Near(cut.Y0, 0.5f) && Near(cut.X1, 0.5f) && Near(cut.Y1, 1) && !cut.Empty);
    Check("a camera on another planetoid gives no frame", area.ToMap(new Box(400, 100, 500, 200)).Empty);
}
{
    Layout.Fit(256, 384, 300, 1920, 1080, out float w, out float h);
    Check("keeps the shape", Near(h, 300) && Near(w, 200));
    Layout.Fit(256, 384, 1000, 1280, 600, out w, out h);
    Check("fits on a small screen", h + Layout.TitleHeight <= 600.01f && Near(w / h, 256f / 384));
    Layout.Fit(100, 100, 5, 1920, 1080, out w, out h);
    Check("never too small", Near(w, Layout.MinSize));
    Check("window stays on the screen", Layout.Keep(1900, 200, 1920) == 1720 && Layout.Keep(-5, 200, 1920) == 0 && Layout.Keep(50, 3000, 1920) == 0);
}
Console.WriteLine(failed == 0 ? "All tests passed." : failed + " failed.");
return failed == 0 ? 0 : 1;
