using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LagMeter;

/// <summary>The kinds of methods that the meter meets in the game and in mods.</summary>
public class Target
{
    public int Value;
    [MethodImpl(MethodImplOptions.NoInlining)] public void Plain() { Value++; Inner(); }
    [MethodImpl(MethodImplOptions.NoInlining)] public void Inner() { Value += 10; }
    [MethodImpl(MethodImplOptions.NoInlining)] public static string Ways(int n)
    {
        if (n == 0) return "zero";
        for (int i = 0; i < 3; i++) if (i == n) return "loop" + i;
        switch (n) { case 5: return "five"; case 6: break; default: return "other"; }
        return "six";
    }
    [MethodImpl(MethodImplOptions.NoInlining)] public int Guarded(bool fail)
    {
        try { if (fail) throw new InvalidOperationException(); return 1; }
        catch (InvalidOperationException) { return 2; }
        finally { Value = 99; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)] public void Throws() => throw new ArgumentException();
    [MethodImpl(MethodImplOptions.NoInlining)] public static unsafe int* Pointer(int* p) => p + 1;
    [MethodImpl(MethodImplOptions.NoInlining)] public static int Patched(int n) => n * 2;
}

public static class OtherMod
{
    public static int Seen;
    public static bool Prefix(int n, ref int __result, out int __state) { __state = n; Seen++; if (n != 7) return true; __result = -1; return false; }
    public static void Postfix(ref int __result, int __state) => __result += __state;
}

public static class Program
{
    private static int failed;
    private static void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }

    public static unsafe int Main()
    {
        long time = 0;
        var meter = new Meter(() => ++time, 1000);
        var harmony = new Harmony("test");
        harmony.Patch(AccessTools.Method(typeof(Target), "Patched"), new HarmonyMethod(typeof(OtherMod), "Prefix"), new HarmonyMethod(typeof(OtherMod), "Postfix"));
        Check("the other mod works", Target.Patched(3) == 9 && Target.Patched(7) == 6);

        foreach (MethodInfo method in typeof(Target).GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Concat(typeof(OtherMod).GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Static)))
        {
            Check("can be hooked: " + method.Name, Hooks.Possible(method) && Hooks.Add(harmony, method, meter.Add(method.Name, "x")));
        }
        Check("not twice", !Hooks.Add(harmony, AccessTools.Method(typeof(Target), "Plain"), 0));
        long Calls(string name) { meter.EndFrame(0); return meter.Sections.First(s => s.Name == name).Calls; }

        var t = new Target();
        t.Plain();
        Check("nothing is counted before the start", t.Value == 11 && Calls("Plain") == 0);
        Hooks.Active = meter;
        meter.Begin();
        t.Plain();
        Check("counts calls, also inside", t.Value == 22 && Calls("Plain") == 1 && Calls("Inner") == 1);
        Check("every way out", string.Join(",", new[] { 0, 1, 2, 5, 6, 9 }.Select(Target.Ways)) == "zero,loop1,loop2,five,six,other" && Calls("Ways") == 6);
        Check("try and catch", t.Guarded(false) == 1 && t.Guarded(true) == 2 && t.Value == 99 && Calls("Guarded") == 2);
        bool thrown = false;
        try { t.Throws(); } catch (ArgumentException) { thrown = true; }
        t.Plain();
        Check("exceptions still come out", thrown && Calls("Plain") == 2);
        int* p = stackalloc int[2];
        Check("pointers", Target.Pointer(p) == p + 1);
        int seen = OtherMod.Seen;
        Check("patches of other mods are counted and still work", Target.Patched(3) == 9 && Target.Patched(7) == 6 && OtherMod.Seen == seen + 2
            && Calls("Prefix") == 2 && Calls("Postfix") == 2 && Calls("Patched") == 1);
        Hooks.Active = null;
        t.Plain();
        Check("nothing is counted after the stop", Calls("Plain") == 2);
        Console.WriteLine(failed == 0 ? "All tests passed." : failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
