using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// What the building sites wait for, and what the network could bring them. Duplicants fetch it from a terminal, so that it
    /// also works when they may not take from the drives, or when the drives are on another planetoid.
    /// </summary>
    public static class BuildSites
    {
        /// <summary>Real seconds, as the player also plans while the game is paused.</summary>
        private const float Fresh = 1f;

        public static readonly HashSet<StorageTerminal> Terminals = new HashSet<StorageTerminal>();

        private static readonly Dictionary<Tag, float> Nothing = new Dictionary<Tag, float>();
        private static readonly AccessTools.FieldRef<FetchListStatusItemUpdater, List<FetchList2>> Lists =
            AccessTools.FieldRefAccess<FetchListStatusItemUpdater, List<FetchList2>>("fetchLists");

        private static Dictionary<int, Dictionary<Tag, float>> needs = new Dictionary<int, Dictionary<Tag, float>>();
        private static readonly Dictionary<int, Dictionary<Tag, float>> Hidden = new Dictionary<int, Dictionary<Tag, float>>();
        private static float needsAt = float.NegativeInfinity, hiddenAt = float.NegativeInfinity;

        /// <summary>The planetoid, also for the inside of a rocket that stands on it.</summary>
        public static int Home(WorldContainer world) => world == null ? -1 : world.IsModuleInterior ? world.ParentWorldId : world.id;

        /// <summary>Kilograms per item that the sites on a planetoid still lack.</summary>
        public static Dictionary<Tag, float> Needs(int home)
        {
            if (Time.unscaledTime - needsAt >= Fresh)
            {
                needsAt = Time.unscaledTime;
                needs = new Dictionary<int, Dictionary<Tag, float>>();
                if (FetchListStatusItemUpdater.instance != null)
                    foreach (FetchList2 list in Lists(FetchListStatusItemUpdater.instance))
                    {
                        if (list.Destination == null || !list.Destination.TryGetComponent(out Constructable _)) continue;
                        int place = Home(list.Destination.GetMyWorld());
                        if (!needs.TryGetValue(place, out Dictionary<Tag, float> here)) needs[place] = here = new Dictionary<Tag, float>();
                        foreach (FetchOrder2 order in list.FetchOrders)
                        {
                            float units = order.AmountWaitingToFetch();
                            if (units <= Network.Epsilon) continue;
                            foreach (Tag tag in order.Tags)
                            {
                                here.TryGetValue(tag, out float mass);
                                here[tag] = mass + units * FetchChore.GetMassPerUnit(tag);
                            }
                        }
                    }
            }
            return needs.TryGetValue(home, out Dictionary<Tag, float> found) ? found : Nothing;
        }

        /// <summary>What a terminal on this planetoid can bring, but the game does not count: in units, as the game counts.</summary>
        private static float Uncounted(int home, Tag tag)
        {
            if (Time.unscaledTime - hiddenAt >= Fresh)
            {
                hiddenAt = Time.unscaledTime;
                Hidden.Clear();
            }
            if (!Hidden.TryGetValue(home, out Dictionary<Tag, float> amounts)) Hidden[home] = amounts = Count(home);
            return amounts.TryGetValue(tag, out float units) ? units : 0f;
        }

        private static Dictionary<Tag, float> Count(int home)
        {
            var amounts = new Dictionary<Tag, float>();
            IEnumerable<Group> groups = Terminals.Where(terminal => terminal != null && terminal.Group != null && terminal.Group.Online && Home(terminal.GetMyWorld()) == home).Select(terminal => terminal.Group).Distinct();
            foreach (Group group in groups)
                foreach (Drive drive in group.DrivesFor(Form.Solid).Cast<Drive>())
                {
                    bool near = Home(drive.GetMyWorld()) == home;
                    foreach (GameObject go in drive.Storage.items)
                    {
                        if (go == null || !go.TryGetComponent(out Pickupable item)) continue;
                        if (near && !item.KPrefabID.HasTag(GameTags.StoredPrivate)) continue; // the game has counted it
                        Tag tag = item.KPrefabID.PrefabTag;
                        amounts.TryGetValue(tag, out float units);
                        amounts[tag] = units + item.TotalAmount;
                    }
                }
            return amounts;
        }

        /// <summary>The game's number with the network's added. What other sites have ordered is taken off, as in the game.</summary>
        public static float Available(WorldInventory inventory, Tag tag, float counted)
        {
            int home = Home(inventory.WorldContainer);
            float extra = Uncounted(home, tag);
            if (extra <= 0f) return counted;
            float free = extra;
            foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
                if (world.worldInventory != null && Home(world) == home)
                    free += world.worldInventory.GetTotalAmount(tag, includeRelatedWorlds: false) - MaterialNeeds.GetAmount(tag, world.id, includeRelatedWorlds: false);
            return Mathf.Max(counted, free);
        }
    }

    /// <summary>Only the screens and tools for building count the network in.</summary>
    [HarmonyPatch]
    public static class BuildStockScopePatch
    {
        /// <summary>These call each other.</summary>
        public static int Depth { get; private set; }

        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MaterialSelectionPanel), nameof(MaterialSelectionPanel.Filter));
            yield return AccessTools.Method(typeof(MaterialSelector), "SetToggleBGImage");
            yield return AccessTools.Method(typeof(MaterialSelector), nameof(MaterialSelector.RefreshToggleContents));
            yield return AccessTools.Method(typeof(MaterialSelector), "IsEnoughMass");
            yield return AccessTools.Method(typeof(MaterialSelector), "AutoSelectAvailableMaterialInternal");
            yield return AccessTools.Method(typeof(ProductInfoScreen), "Update");
            yield return AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.MaterialsAvailable));
            yield return AccessTools.Method(typeof(ResourceRemainingDisplayScreen), nameof(ResourceRemainingDisplayScreen.GetString));
        }

        public static void Prefix() => Depth++;
        public static void Finalizer() => Depth--;
    }

    [HarmonyPatch(typeof(WorldInventory), nameof(WorldInventory.GetAmount))]
    public static class BuildStockPatch
    {
        public static void Postfix(WorldInventory __instance, Tag tag, bool includeRelatedWorlds, ref float __result)
        {
            if (BuildStockScopePatch.Depth > 0 && includeRelatedWorlds) __result = BuildSites.Available(__instance, tag, __result);
        }
    }
}
