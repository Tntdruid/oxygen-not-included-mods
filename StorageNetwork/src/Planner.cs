// Decides what the machines should make. No game types in here, so tests/ can run it without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageNetwork
{
    public sealed class Craft
    {
        public object Source;
        /// <summary>The player wants another material for it. Never ordered, but what is already queued still counts.</summary>
        public bool Barred;
        /// <summary>The machine cannot work at all until the player has done something else. What is queued there does not count either.</summary>
        public bool Locked;
        /// <summary>The player wants to keep what is left of the ingredients, so for now it counts as lacking them.</summary>
        public bool Reserved;
        /// <summary>Kind and mass for one batch.</summary>
        public readonly Dictionary<int, float> Needs, Gives;

        /// <summary>
        /// Liquids and gases it takes through the machine's own pipe, so the network neither has nor brings them. A machine
        /// that gets them from the network has them in <see cref="Needs"/>.
        /// </summary>
        public readonly HashSet<int> Piped;

        public Craft()
        {
            Needs = new Dictionary<int, float>();
            Gives = new Dictionary<int, float>();
            Piped = new HashSet<int>();
        }

        /// <summary>The same recipe on another machine. What goes in and out is shared, and must not be changed.</summary>
        public Craft(Craft same)
        {
            Source = same.Source;
            Needs = same.Needs;
            Gives = same.Gives;
            Piped = same.Piped;
        }

        public void Need(int kind, float mass, Form form)
        {
            if (form == Form.Solid) Sum(Needs, kind, mass);
            else Piped.Add(kind);
        }

        public void Give(int kind, float mass, Form form)
        {
            if (form == Form.Solid) Sum(Gives, kind, mass);
        }

        private static void Sum(Dictionary<int, float> sums, int kind, float mass)
        {
            sums.TryGetValue(kind, out float sum);
            sums[kind] = sum + mass;
        }

        /// <summary>What one batch adds. A recipe that uses some of its own product only counts for the rest.</summary>
        public float Net(int kind)
        {
            Gives.TryGetValue(kind, out float gives);
            Needs.TryGetValue(kind, out float needs);
            return gives - needs;
        }

        /// <summary>How much of a kind comes out of each kilogram of these ingredients.</summary>
        public float Yield(int kind, IEnumerable<int> ingredients) => Net(kind) / Math.Max(Network.Epsilon, ingredients.Sum(need => Needs[need]));
    }

    public interface ICrafter
    {
        List<Craft> Crafts { get; }
        /// <summary>Has power and is switched on.</summary>
        bool Ready { get; }
        /// <summary>Batches ordered, with the one being made. Negative is "forever".</summary>
        int Queued(Craft craft);
        /// <summary>Ingredients that are already in the machine.</summary>
        float Holds(int kind);
        /// <summary>Products that have not been fetched yet.</summary>
        float Waiting(int kind);
        void Order(Craft craft, int batches);
    }

    public enum CraftState { Stocked, Making, NoRecipe, Missing }

    /// <summary>
    /// Orders only what can be made from the stock at once, a few batches at a time. When an ingredient runs short and a
    /// machine can make it, that is ordered instead. Nothing is remembered: queues and stock tell all, so it survives a reload.
    /// </summary>
    public sealed class Planner
    {
        /// <summary>The longest queue it makes, so a cancelled goal is not followed by a long tail.</summary>
        public const int MaxBatches = 5;
        private const float Epsilon = Network.Epsilon;

        // Recipes that lead to each other in many ways could take for ever to follow.
        private int steps;
        private readonly Func<int, float> stock;
        private readonly Dictionary<int, float> free = new Dictionary<int, float>(), coming = new Dictionary<int, float>();

        /// <summary>Which recipes make each kind. Asked for again and again while it follows a chain of ingredients.</summary>
        private readonly Dictionary<int, List<(ICrafter crafter, Craft craft)>> makers = new Dictionary<int, List<(ICrafter crafter, Craft craft)>>();

        public Planner(List<ICrafter> crafters, Func<int, float> stock)
        {
            this.stock = stock;
            foreach (ICrafter crafter in crafters)
            {
                var needs = new Dictionary<int, float>();
                var products = new HashSet<int>();
                foreach (Craft craft in crafter.Crafts)
                {
                    products.UnionWith(craft.Gives.Keys);
                    if (!craft.Barred && !craft.Locked)
                        foreach (int kind in craft.Gives.Keys)
                        {
                            if (craft.Net(kind) <= Epsilon) continue;
                            if (!makers.TryGetValue(kind, out List<(ICrafter crafter, Craft craft)> list)) makers[kind] = list = new List<(ICrafter crafter, Craft craft)>();
                            list.Add((crafter, craft));
                        }
                    if (craft.Locked) continue;
                    int queued = crafter.Queued(craft);
                    if (queued == 0) continue;
                    foreach (KeyValuePair<int, float> give in craft.Gives)
                        Add(coming, give.Key, queued < 0 ? float.PositiveInfinity : queued * give.Value);
                    foreach (KeyValuePair<int, float> need in craft.Needs) Add(needs, need.Key, (queued < 0 ? 2 : queued) * need.Value);
                }
                foreach (KeyValuePair<int, float> need in needs)
                    free[need.Key] = Free(need.Key) - Math.Max(0f, need.Value - crafter.Holds(need.Key));
                foreach (int kind in products) Add(coming, kind, crafter.Waiting(kind));
            }
        }

        private static void Add(Dictionary<int, float> sums, int kind, float mass)
        {
            sums.TryGetValue(kind, out float sum);
            sums[kind] = sum + mass;
        }

        private float Free(int kind)
        {
            if (!free.TryGetValue(kind, out float mass)) free[kind] = mass = stock(kind);
            return mass;
        }

        private float Coming(int kind) => coming.TryGetValue(kind, out float mass) ? mass : 0f;

        /// <summary>How much to keep of an item: in whole pieces, and at least one. Nobody needs nothing.</summary>
        /// <param name="unit">The weight of a piece.</param>
        /// <param name="heads">How many it is for.</param>
        public static float Goal(float target, float unit, int heads)
        {
            if (heads <= 0) return 0f;
            float mass = target * heads;
            return unit > 0f && unit != 1f ? Math.Max(1f, (float)Math.Floor(mass / unit + Epsilon)) * unit : mass;
        }

        /// <summary>Everything the machines can make, whether there has ever been any of it or not.</summary>
        public static HashSet<int> Products(IEnumerable<ICrafter> crafters, Func<Craft, bool> known) => new HashSet<int>(
            crafters.SelectMany(crafter => crafter.Crafts).Where(known).SelectMany(craft => craft.Gives.Keys.Where(kind => craft.Net(kind) > Epsilon)));

        private static readonly List<(ICrafter crafter, Craft craft)> Nobody = new List<(ICrafter crafter, Craft craft)>();

        private List<(ICrafter crafter, Craft craft)> Makers(int kind) => makers.TryGetValue(kind, out List<(ICrafter crafter, Craft craft)> list) ? list : Nobody;

        /// <summary>A crusher gets half the metal out of the ore that a smelter does, so it only gets ore when no smelter is running.</summary>
        private bool Wasteful(Craft craft, int kind, List<(ICrafter crafter, Craft craft)> makers) => makers.Exists(other =>
            other.crafter.Ready && Better(other.craft, craft, kind) && other.craft.Piped.All(liquid => other.crafter.Holds(liquid) > Epsilon));

        /// <summary>
        /// Gets more out of the same ingredients. It may take something on top of them, such as the coal that some mods add to
        /// smelting, when there is enough of that and it gets a good deal more.
        /// </summary>
        private bool Better(Craft other, Craft craft, int kind)
        {
            if (!craft.Needs.Keys.All(other.Needs.ContainsKey)) return false;
            List<KeyValuePair<int, float>> extra = other.Needs.Where(need => !craft.Needs.ContainsKey(need.Key)).ToList();
            if (extra.Count > 0 && (other.Reserved || extra.Any(need => Free(need.Key) + Epsilon < need.Value))) return false;
            return other.Yield(kind, craft.Needs.Keys) > craft.Yield(kind, craft.Needs.Keys) * (extra.Count > 0 ? 1.25f : 1.01f);
        }

        private int Possible(Craft craft)
        {
            if (craft.Reserved) return 0;
            float batches = 1e6f;
            foreach (KeyValuePair<int, float> need in craft.Needs)
                if (need.Value > 0f) batches = Math.Min(batches, (Free(need.Key) + Epsilon) / need.Value);
            return (int)Math.Max(0f, batches);
        }

        /// <summary>Brings an item up to the wanted mass. <paramref name="lacking"/> is what stands in the way, or 0.</summary>
        public CraftState Keep(int kind, float have, float wanted, out int lacking)
        {
            lacking = 0;
            steps = 0;
            if (have >= wanted - Epsilon) return CraftState.Stocked;
            float missing = wanted - have - Coming(kind);
            if (missing <= Epsilon) return CraftState.Making;
            return Make(kind, missing, new HashSet<int>(), out lacking);
        }

        private CraftState Make(int kind, float missing, HashSet<int> path, out int lacking)
        {
            lacking = kind;
            // Of the same dish with water or with something else, the one whose liquid is in the machine. Then
            // the most plentiful ingredients first, so rare ones are spared, then the machine with the least to do.
            List<(ICrafter crafter, Craft craft)> all = Makers(kind);
            // A machine is often there with many recipes, and its queue is the same for all of them.
            var queues = new Dictionary<ICrafter, int>();
            int Queue(ICrafter crafter)
            {
                if (!queues.TryGetValue(crafter, out int queue)) queues[crafter] = queue = crafter.Crafts.Sum(c => Math.Abs(crafter.Queued(c)));
                return queue;
            }
            var makers = all.Where(m => !Wasteful(m.craft, kind, all)).OrderByDescending(m => m.craft.Piped.All(liquid => m.crafter.Holds(liquid) > Epsilon))
                .ThenByDescending(m => Math.Min(Possible(m.craft), 1000))
                .ThenBy(m => Queue(m.crafter)).ToList();
            if (makers.Count == 0) return CraftState.NoRecipe;
            bool making = false, full = false;
            foreach ((ICrafter crafter, Craft craft) in makers)
            {
                int queued = crafter.Queued(craft);
                if (queued < 0 || queued >= MaxBatches) { making = full = true; continue; }
                float net = craft.Net(kind);
                int batches = Math.Min(Math.Min(Possible(craft), MaxBatches - queued), (int)Math.Min(1e6, Math.Ceiling(missing / net - Epsilon)));
                if (batches <= 0) continue;
                crafter.Order(craft, batches);
                foreach (KeyValuePair<int, float> need in craft.Needs) free[need.Key] = Free(need.Key) - batches * need.Value;
                foreach (KeyValuePair<int, float> give in craft.Gives) Add(coming, give.Key, batches * give.Value);
                missing -= batches * net;
                making = true;
                if (missing <= Epsilon) break;
            }
            if (missing > Epsilon && !full)
            {
                path.Add(kind);
                foreach ((ICrafter _, Craft craft) in makers)
                {
                    int batches = Math.Min(MaxBatches, (int)Math.Min(1e6, Math.Ceiling(missing / craft.Net(kind) - Epsilon)));
                    int blocked = Blocked(craft, path);
                    if (blocked != 0) { if (!making) lacking = blocked; continue; }
                    foreach (KeyValuePair<int, float> need in craft.Needs)
                    {
                        float shortage = batches * need.Value - Math.Max(0f, Free(need.Key)) - Coming(need.Key);
                        if (shortage > Epsilon) Make(need.Key, shortage, path, out int _);
                    }
                    making = true;
                    break;
                }
                path.Remove(kind);
            }
            if (!making) return CraftState.Missing;
            lacking = 0;
            return CraftState.Making;
        }

        /// <summary>The first ingredient there is not enough of for one batch and no way to make, or 0. With several ways to make it that lack
        /// different things, it is named itself: any one of those would be a guess.</summary>
        private int Blocked(Craft craft, HashSet<int> path)
        {
            foreach (KeyValuePair<int, float> need in craft.Needs)
            {
                if (craft.Reserved) return need.Key;
                if (Free(need.Key) + Coming(need.Key) + Epsilon >= need.Value) continue;
                if (path.Contains(need.Key) || path.Count > 8 || ++steps > 2000) return need.Key;
                path.Add(need.Key);
                int blocked = 0;
                bool tried = false;
                foreach ((ICrafter _, Craft maker) in Makers(need.Key))
                {
                    int deeper = Blocked(maker, path);
                    if (deeper == 0) { blocked = 0; break; }
                    blocked = tried && blocked != deeper ? need.Key : deeper;
                    tried = true;
                }
                if (!tried && blocked == 0 && Makers(need.Key).Count == 0) blocked = need.Key;
                path.Remove(need.Key);
                if (blocked != 0) return blocked;
            }
            return 0;
        }

        /// <summary>
        /// What one batch has to get from the terminals, because the drives do not have enough. Nothing when they cannot fill
        /// the gap either, so that they are not emptied in vain.
        /// </summary>
        public static Dictionary<int, float> FromTerminals(Craft craft, Func<int, float> holds, Func<int, float> drives, Func<int, float> terminals)
        {
            var gaps = new Dictionary<int, float>();
            foreach (KeyValuePair<int, float> need in craft.Needs)
            {
                float gap = need.Value - holds(need.Key) - drives(need.Key);
                if (gap <= Epsilon) continue;
                if (terminals(need.Key) + Epsilon < gap) return new Dictionary<int, float>();
                gaps[need.Key] = gap;
            }
            return gaps;
        }

        /// <summary>Every recipe that can take part in making these items, directly or as an ingredient.</summary>
        public HashSet<object> Involved(IEnumerable<int> goals)
        {
            var involved = new HashSet<object>();
            var seen = new HashSet<int>(goals);
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
                foreach ((ICrafter _, Craft craft) in Makers(queue.Dequeue()))
                {
                    if (!involved.Add(craft.Source)) continue;
                    foreach (int need in craft.Needs.Keys) if (seen.Add(need)) queue.Enqueue(need);
                }
            return involved;
        }
    }
}
