using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using LagMeter;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
bool Near(double a, double b) => Math.Abs(a - b) < 0.01;

long time = 0;
Meter New() { time = 0; var m = new Meter(() => Volatile.Read(ref time), 1000); m.Begin(); return m; }
Section Of(Meter m, string name) => m.Sections.First(s => s.Name == name);

{
    Meter m = New();
    int outer = m.Add("outer", Meter.Game), inner = m.Add("inner", "Mod A");
    Check("the same part is only there once", m.Add("inner", "Mod A") == inner && m.Add("inner", "Mod B") != inner);
    m.Enter(outer); time += 5; m.Enter(inner); time += 3; m.Exit(inner); time += 2; m.Exit(outer); time += 10;
    Check("length of the frame", Near(m.EndFrame(0), 20));
    Check("inner time is not counted twice", Of(m, "outer").Total == 7 && Of(m, "inner").Total == 3);
    Check("the rest is not measured", Near(m.Unmeasured, 10));
    Check("per mod", m.ByOwner()[0].Key == Meter.Game && Near(m.ByOwner()[1].Value, 3));
}
{
    Meter m = New();
    int a = m.Add("a", Meter.Game), b = m.Add("b", Meter.Game);
    m.Enter(a); time += 1; m.Enter(a); time += 1; m.Exit(a); time += 1; m.Exit(a);
    m.EndFrame(0);
    Check("a part inside itself", Of(m, "a").Total == 3 && Of(m, "a").Calls == 2);
    m.Enter(a); time += 1; m.Enter(b); time += 4; m.Exit(a); time += 7;
    m.EndFrame(0);
    Check("left by an exception", Of(m, "a").Total == 4 && Of(m, "b").Total == 4);
    m.Enter(b); time += 2; m.EndFrame(0); time += 9; m.Exit(b); m.EndFrame(0);
    Check("nothing leaks into the next frame", Of(m, "b").Total == 6);
    for (int i = 0; i < 300; i++) m.Enter(a);
    for (int i = 0; i < 300; i++) m.Exit(a);
    for (int i = 0; i < 600; i++) m.Add("n" + i, "x");
    m.Enter(m.Add("n599", "x")); time += 2; m.Exit(m.Add("n599", "x")); m.EndFrame(0);
    Check("deep calls and many parts", Of(m, "n599").Total == 2);
}
{
    Meter m = New();
    int save = m.Add("save", Meter.Game), mod = m.Add("work", "Mod A");
    void Frame(long ms, int id, int gc = 0) { m.Enter(id); time += ms; m.Exit(id); time += 10; m.EndFrame(gc); }
    for (int i = 0; i < 50; i++) Frame(6, mod);
    Check("even frames are no stutters", m.StutterCount == 0);
    Frame(500, save); Frame(90, mod); time += 300; m.EndFrame(1);
    Check("finds the stutters, the longest first", m.StutterCount == 3 && m.Stutters[0].Ms == 510 && m.Stutters[2].Ms == 100);
    Check("knows the causes", Meter.Cause(m.Stutters[0]) == "save" && Meter.Cause(m.Stutters[2]) == "Mod A: work" && Meter.Cause(m.Stutters[1]).Contains("memory"));
    Check("percentiles", Near(m.Percentile(0.5), 16) && Near(m.Percentile(1), 510));
    string report = Report.Write(m, "Test");
    Check("the report has it all", report.Contains("510 ms at") && report.Contains("Mod A: work") && report.Contains("Stutters: 3"));
    for (int i = 0; i < 400; i++) { for (int k = 0; k < 20; k++) Frame(6, mod); Frame(100 + i, mod); }
    Check("keeps the longest when there are many", m.StutterCount == 403 && m.Stutters.Count == Meter.KeptStutters && m.Stutters[0].Ms == 510
        && m.Stutters.Zip(m.Stutters.Skip(1), (x, y) => x.Ms >= y.Ms).All(x => x));
}
{
    Meter m = New();
    for (int i = 0; i < 40; i++) { time += 100; m.EndFrame(0); }
    Check("a game that is always slow does not stutter", m.StutterCount == 0);
}
{
    Meter m = New();
    int a = m.Add("a", Meter.Game), b = m.Add("b", Meter.Game);
    m.Enter(a); time += 1;
    var thread = new Thread(() => { m.Enter(b); Interlocked.Add(ref time, 5); m.Exit(b); });
    thread.Start(); thread.Join();
    m.Exit(a); m.EndFrame(0);
    Check("other threads are kept apart", Of(m, "b").Total == 0 && Of(m, "b").Other == 5 && Of(m, "a").Total == 6);
}
Check("an empty report", Report.Write(New(), "").Contains("0 frames"));
{
    // The mod finds these by name, so a new build of the game can take them away without an error from the compiler.
    const string managed = @"C:\Games\Steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed\";
    var members = new HashSet<string>();
    foreach (string dll in new[] { "Assembly-CSharp", "Assembly-CSharp-firstpass", "UnityEngine.UI", "Unity.TextMeshPro" })
    {
        using var pe = new PEReader(File.OpenRead(managed + dll + ".dll"));
        MetadataReader reader = pe.GetMetadataReader();
        foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            string name = reader.GetString(type.Name);
            for (TypeDefinitionHandle outer = type.GetDeclaringType(); !outer.IsNil; outer = reader.GetTypeDefinition(outer).GetDeclaringType())
                name = reader.GetString(reader.GetTypeDefinition(outer).Name) + "+" + name;
            string space = reader.GetString(type.Namespace);
            if (space != "") name = space + "." + name;
            foreach (MethodDefinitionHandle method in type.GetMethods()) members.Add(name + "." + reader.GetString(reader.GetMethodDefinition(method).Name));
            foreach (FieldDefinitionHandle field in type.GetFields()) members.Add(name + "." + reader.GetString(reader.GetFieldDefinition(field).Name));
        }
    }
    string source = File.ReadAllText(Path.Combine(args[0], "Mod.cs"));
    List<string> wanted = Regex.Matches(source, "Named\\(\"[^\"]*\", \"([^\"]*)\", \"([^\"]*)\"\\)").Select(m => m.Groups[1].Value + "." + m.Groups[2].Value).ToList();
    wanted.AddRange(new[] { "StateMachineUpdater+BucketGroup.bucketFrames", "StateMachineUpdater+BucketGroup.nextUpdateIndex", "ConduitFlow.conduitUpdaters",
        "SolidConduitFlow.conduitUpdaters", "ConduitFlow+ConduitUpdater.callback", "SolidConduitFlow+ConduitUpdater.callback" });
    List<string> gone = wanted.Where(w => !members.Contains(w)).ToList();
    Check("the game has all that is measured by name" + (gone.Count > 0 ? ", but not " + string.Join(", ", gone) : ""), wanted.Count > 20 && gone.Count == 0);
}
Console.WriteLine(failed == 0 ? "All tests passed." : failed + " failed.");
return failed == 0 ? 0 : 1;
