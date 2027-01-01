using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace LagMeter
{
    public class Mod : UserMod2
    {
        public static Harmony Harmony { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            Harmony = harmony;
            base.OnLoad(harmony);
        }
    }

    [HarmonyPatch(typeof(ManagementMenu), "OnSpawn")]
    public static class ManagementMenu_OnSpawn
    {
        public static void Postfix() => MeterScreen.Create();
    }

    /// <summary>Finds what to measure. The methods get their clock the first time the meter is started, and keep it until the game closes.</summary>
    public static class Catalog
    {
        private static readonly string[] UpdateNames = { "Update", "LateUpdate", "FixedUpdate", "OnGUI", "ScreenUpdate" };
        private static readonly List<KeyValuePair<string, string>> parts = new List<KeyValuePair<string, string>>();
        private static readonly Dictionary<string, int> known = new Dictionary<string, int>();
        private static readonly Dictionary<Assembly, string> owners = new Dictionary<Assembly, string>();
        private static readonly Dictionary<string, string> modTypes = new Dictionary<string, string>();
        private static Queue<KeyValuePair<MethodBase, int>> waiting;
        private static int all;

        public static int Failed { get; private set; }
        public static int Hooked { get; private set; }
        public static float Progress => waiting == null || all == 0 ? 0 : 1f - (float)waiting.Count / all;

        private static int Part(string name, string owner)
        {
            string key = owner + "\n" + name;
            if (known.TryGetValue(key, out int id)) return id;
            parts.Add(new KeyValuePair<string, string>(name, owner));
            return known[key] = parts.Count - 1;
        }

        /// <summary>A meter with the same numbers for the parts as the hooks have.</summary>
        public static Meter NewMeter()
        {
            var meter = new Meter(System.Diagnostics.Stopwatch.GetTimestamp, System.Diagnostics.Stopwatch.Frequency);
            foreach (KeyValuePair<string, string> part in parts) meter.Add(part.Key, part.Value);
            return meter;
        }

        /// <summary>Hooks methods for a few ms. Gives true when all are done.</summary>
        public static bool Prepare(double ms)
        {
            if (waiting == null)
            {
                waiting = new Queue<KeyValuePair<MethodBase, int>>();
                Collect();
                all = waiting.Count;
                return false;
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (waiting.Count > 0)
            {
                if (watch.Elapsed.TotalMilliseconds > ms) return false;
                KeyValuePair<MethodBase, int> next = waiting.Dequeue();
                try { if (Hooks.Add(Mod.Harmony, next.Key, next.Value)) Hooked++; }
                catch (Exception e)
                {
                    Failed++;
                    Debug.Log($"[LagMeter] cannot measure {next.Key.DeclaringType}.{next.Key.Name}: {e.GetType().Name} {e.Message}");
                }
            }
            return true;
        }

        private static void Want(MethodBase method, string name, string owner)
        {
            if (method != null && method.DeclaringType?.Assembly != typeof(Catalog).Assembly && Hooks.Possible(method))
                waiting.Enqueue(new KeyValuePair<MethodBase, int>(method, Part(name, owner)));
        }

        private static void Collect()
        {
            foreach (KMod.Mod mod in Global.Instance.modManager.mods)
                if (mod.loaded_mod_data?.dlls != null)
                    foreach (Assembly dll in mod.loaded_mod_data.dlls) owners[dll] = Regex.Replace(mod.title ?? dll.GetName().Name, "<[^>]*>", "");

            Mod.Harmony.Patch(AccessTools.Method(typeof(StateMachineUpdater.BucketGroup), nameof(StateMachineUpdater.BucketGroup.AdvanceOneSubTick)),
                new HarmonyMethod(typeof(Buckets), nameof(Buckets.Prefix)) { priority = Priority.Last });

            Named("Simulation of gas, liquid and heat (waiting for it)", "Game", "StepTheSim");
            Named("Changed ground and liquid", "World", "UpdateCellInfo");
            Named("Walkable ground (nav grids)", "Pathfinding", "UpdateNavGrids");
            Named("Paths: taking in results", "AsyncPathProber+Manager", "TickFrame");
            Named("Pipes", "ConduitFlow", "Sim200ms");
            Named("Conveyor rails", "SolidConduitFlow", "Sim200ms");
            Named("Power", "CircuitManager", "Sim200msFirst");
            Named("Power", "CircuitManager", "Sim200msLast");
            Named("Dupes and critters: thinking", "Brain", "UpdateBrain");
            Named("Dupes and critters: choosing errands", "ChoreConsumer", "FindNextChore");
            Named("Finding items to fetch", "FetchManager", "UpdatePickups");
            Named("Rooms", "RoomProber", "Refresh");
            Named("Saving", "SaveLoader", "Save");
            Named("Animations", "KBatchedAnimUpdater", "LateUpdate");
            Named("Drawing of animations", "KAnimBatchManager", "Render");
            Named("Drawing of pipe contents", "ConduitFlowVisualizer", "Render");
            Named("Drawing of rail contents", "SolidConduitFlowVisualizer", "Render");
            Named("Status icons", "StatusItemRenderer", "RenderEveryTick");
            Named("Sound", "KFMOD", "RenderEveryTick");
            Named("Interface: layout and redrawing", "UnityEngine.UI.CanvasUpdateRegistry", "PerformUpdate");
            Named("Interface: text", "TMPro.TMP_UpdateManager", "DoRebuilds");
            Named("Interface: mouse", "UnityEngine.EventSystems.EventSystem", "Update");

            Updates(typeof(Game).Assembly, Meter.Game);
            Updates(typeof(KMonoBehaviour).Assembly, Meter.Game);
            foreach (KeyValuePair<Assembly, string> mod in owners)
            {
                Updates(mod.Key, mod.Value);
                foreach (Type type in AccessTools.GetTypesFromAssembly(mod.Key))
                    if (typeof(Game).Assembly.GetType(type.Name) == null) modTypes[type.Name] = mod.Value;
            }
            foreach (MethodBase original in Harmony.GetAllPatchedMethods().ToList())
            {
                Patches patches = Harmony.GetPatchInfo(original);
                if (patches == null) continue;
                string name = "patch on " + original.DeclaringType?.Name + "." + original.Name;
                foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Finalizers)) OfMod(patch.PatchMethod, name);
            }
            PipeUpdaters(Game.Instance.gasConduitFlow);
            PipeUpdaters(Game.Instance.liquidConduitFlow);
            PipeUpdaters(Game.Instance.solidConduitFlow);
        }

        private static void Named(string name, string type, string method)
        {
            Type found = AccessTools.TypeByName(type);
            List<MethodInfo> methods = found == null ? new List<MethodInfo>() : AccessTools.GetDeclaredMethods(found).Where(m => m.Name == method).ToList();
            if (methods.Count == 0) Debug.Log($"[LagMeter] not in this build of the game: {type}.{method}");
            foreach (MethodInfo each in methods) Want(each, name, Meter.Game);
        }

        private static void Updates(Assembly assembly, string owner)
        {
            foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            {
                if (type == null || !typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                foreach (MethodInfo method in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (UpdateNames.Contains(method.Name)) Want(method, type.Name + "." + method.Name, owner);
            }
        }

        private static void OfMod(MethodBase method, string name)
        {
            if (method?.DeclaringType != null && owners.TryGetValue(method.DeclaringType.Assembly, out string owner)) Want(method, name, owner);
        }

        /// <summary>What mods do each time the pipes move. The game's own are left in the time of the pipes.</summary>
        private static void PipeUpdaters(object flow)
        {
            if (!(AccessTools.Field(flow.GetType(), "conduitUpdaters")?.GetValue(flow) is IEnumerable updaters)) return;
            foreach (object updater in updaters)
                if (AccessTools.Field(updater.GetType(), "callback")?.GetValue(updater) is Delegate callback) OfMod(callback.Method, "pipe update in " + Outer(callback.Method.DeclaringType));
        }

        private static string Outer(Type type)
        {
            while (type.DeclaringType != null && type.IsDefined(typeof(CompilerGeneratedAttribute), false)) type = type.DeclaringType;
            return type.Name;
        }

        /// <summary>A bucket holds one kind of object that is updated at one rate.</summary>
        public static int PartOf(StateMachineUpdater.BaseUpdateBucket bucket, Meter meter)
        {
            Type kind = bucket.GetType().GetGenericArguments().FirstOrDefault();
            if (kind == null || kind.IsInterface)
            {
                string type = bucket.name.Split(' ')[0];
                return meter.Add(bucket.name, modTypes.TryGetValue(type, out string owner) ? owner : Meter.Game);
            }
            string states = (kind.DeclaringType ?? kind).Name;
            return meter.Add(states + " (states)", owners.TryGetValue(kind.Assembly, out string mod) ? mod : Meter.Game);
        }
    }

    /// <summary>The game updates nearly everything through its buckets, so this one loop shows the time of every kind of object.</summary>
    public static class Buckets
    {
        private static readonly AccessTools.FieldRef<StateMachineUpdater.BucketGroup, List<List<StateMachineUpdater.BaseUpdateBucket>>> frames =
            AccessTools.FieldRefAccess<StateMachineUpdater.BucketGroup, List<List<StateMachineUpdater.BaseUpdateBucket>>>("bucketFrames");
        private static readonly AccessTools.FieldRef<StateMachineUpdater.BucketGroup, int> next =
            AccessTools.FieldRefAccess<StateMachineUpdater.BucketGroup, int>("nextUpdateIndex");
        private static readonly Dictionary<StateMachineUpdater.BaseUpdateBucket, int> parts = new Dictionary<StateMachineUpdater.BaseUpdateBucket, int>();
        private static Meter of;

        /// <summary>The same as the method of the game, with a clock around each bucket.</summary>
        public static bool Prefix(StateMachineUpdater.BucketGroup __instance, float dt)
        {
            Meter meter = Hooks.Active;
            if (meter == null) return true;
            if (of != meter) { parts.Clear(); of = meter; }
            List<List<StateMachineUpdater.BaseUpdateBucket>> all = frames(__instance);
            List<StateMachineUpdater.BaseUpdateBucket> buckets = all[next(__instance)];
            int count = buckets.Count;
            for (int i = 0; i < count; i++)
            {
                StateMachineUpdater.BaseUpdateBucket bucket = buckets[i];
                if (bucket.count == 0) continue;
                if (!parts.TryGetValue(bucket, out int part)) parts[bucket] = part = Catalog.PartOf(bucket, meter);
                meter.Enter(part);
                bucket.Update(dt);
                meter.Exit(part);
            }
            next(__instance) = (next(__instance) + 1) % all.Count;
            return false;
        }

        public static void Forget() { parts.Clear(); of = null; }
    }
}
