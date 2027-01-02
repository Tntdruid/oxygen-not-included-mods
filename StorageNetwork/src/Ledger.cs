using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// What the storages hold, counted once for all that ask. The game goes through every pile of a storage for each question, and
    /// a large network asks thousands of times a second. What the network moves itself is noted at once; what others bring or
    /// take shows within a second.
    /// </summary>
    public static class Ledger
    {
        private static readonly Dictionary<Storage, Tally<Tag>> pages = new Dictionary<Storage, Tally<Tag>>();
        private static readonly Dictionary<Tag, Tag[]> kinds = new Dictionary<Tag, Tag[]>();

        /// <summary>When another save has been loaded.</summary>
        public static void Clear() => pages.Clear();

        public static void Forget(Storage storage) => pages.Remove(storage);

        public static Tally<Tag> Of(Storage storage)
        {
            if (!pages.TryGetValue(storage, out Tally<Tag> page)) pages[storage] = page = new Tally<Tag>();
            float now = GameClock.Instance == null ? 0f : GameClock.Instance.GetTime();
            if (!page.Due(now)) return page;
            page.Begin(now);
            foreach (GameObject go in storage.items)
                if (go != null && go.TryGetComponent(out PrimaryElement element)) page.Add(go.PrefabID(), element.Mass);
            return page;
        }

        /// <summary>A storage nobody has asked about has no page to correct.</summary>
        public static void Moved(Storage from, Storage to, Tag item, float mass)
        {
            if (from != null && pages.TryGetValue(from, out Tally<Tag> page)) page.Add(item, -mass);
            if (to != null && pages.TryGetValue(to, out page)) page.Add(item, mass);
        }

        /// <summary>The items a tag stands for. Mostly itself, but a plant or a machine can ask for a whole category.</summary>
        private static Tag[] Kinds(Tag tag)
        {
            if (!kinds.TryGetValue(tag, out Tag[] items))
                kinds[tag] = items = new[] { tag }.Concat(ElementLoader.elements.Where(element => element.HasTag(tag)).Select(element => element.tag))
                    .Concat(Assets.GetPrefabsWithTag(tag).Select(prefab => prefab.PrefabID())).Distinct().ToArray();
            return items;
        }

        public static float Mass(Tally<Tag> page, Tag tag)
        {
            float mass = 0f;
            foreach (Tag item in Kinds(tag)) mass += page.Of(item);
            return mass;
        }

        public static float Mass(Storage storage, Tag tag) => Mass(Of(storage), tag);

        public static float InDrives(List<IDrive> drives, Tag tag)
        {
            float mass = 0f;
            foreach (IDrive drive in drives) mass += Mass(((Drive)drive).Storage, tag);
            return mass;
        }

        /// <summary>Everything in some storages, for when many items are looked up at the same time.</summary>
        public static Tally<Tag> Together(IEnumerable<Storage> storages)
        {
            var all = new Tally<Tag>();
            foreach (Storage storage in storages) all.Add(Of(storage));
            return all;
        }
    }
}
