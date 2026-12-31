using System.Collections.Generic;
using System.Linq;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Lets duplicants bring everything that lies loose to a terminal. It goes into a storage of its own, so it never mixes with
    /// what is kept ready there, and from that to the drives.
    /// </summary>
    public class Deliveries
    {
        public const float Capacity = 2000f;

        /// <summary>Eggs are left to hatch, and suits and clothes to be worn. The game does not tick these in a new storage either.</summary>
        private static readonly HashSet<Tag> LeftAlone = new HashSet<Tag> { GameTags.Egg, GameTags.Clothes };
        /// <summary>Not what is still in the water or the gas: otherwise duplicants would pump for ever.</summary>
        private static readonly Tag[] Sources = { GameTags.LiquidSource, GameTags.GasSource };

        private readonly Storage inbox;
        private HashSet<Tag> wanted = new HashSet<Tag>();
        private FetchList2 errands;

        public Deliveries(Storage inbox) { this.inbox = inbox; }

        /// <summary>The drives have room for something.</summary>
        public bool Open => wanted.Count > 0;

        public static bool IsInbox(Storage storage) => storage.TryGetComponent(out StorageTerminal terminal) && terminal.Inbox == storage;

        /// <summary>Only what lies loose or is in a duplicant's hands already, so nothing is carried from one storage to another.</summary>
        public static bool MayFetch(Pickupable item) => item.storage == null || !item.storage.TryGetComponent(out Building _);

        public void Update(Group group, bool on)
        {
            HashSet<Tag> now = on && group != null && group.Online ? Wanted(group) : new HashSet<Tag>();
            if (errands != null && (errands.IsComplete || !now.SetEquals(wanted))) Stop();
            wanted = now;
            if (errands != null || !Open || inbox.RemainingCapacity() < Capacity / 2f) return;
            errands = new FetchList2(inbox, Db.Get().ChoreTypes.StorageFetch) { ShowStatusItem = false };
            errands.Add(wanted, Sources, inbox.RemainingCapacity());
            errands.Submit(null, check_storage_contents: false);
        }

        public void Stop()
        {
            errands?.Cancel("StorageNetwork");
            errands = null;
        }

        private HashSet<Tag> Wanted(Group group)
        {
            var tags = new HashSet<Tag>();
            foreach (Tag category in Items.WithFluids)
                if (!LeftAlone.Contains(category) && DiscoveredResources.Instance.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> found)) tags.UnionWith(found);
            tags.RemoveWhere(tag =>
            {
                int kind = tag.GetHash();
                return !Network.Welcomes(wanted.Contains(tag), group.DrivesFor(Machine.FormOf(tag)).Where(drive => drive.Wants(kind) > 0).Sum(drive => drive.Free));
            });
            return tags;
        }
    }
}
