using System;
using System.Collections.Generic;
using System.Linq;

namespace MoveBuilding
{
    /// <summary>What matters about a building when it is to be moved.</summary>
    public struct Traits
    {
        /// <summary>A finished building that the player can build and tear down.</summary>
        public bool Buildable;
        /// <summary>A machine or a piece of furniture, and not a pipe, a wire, a wall or a tile.</summary>
        public bool Freestanding;
        /// <summary>Other things hang on it where it is: tiles, doors, ladders, rocket parts, and what stands on a geyser.</summary>
        public bool Anchored;
        public bool HasPlant, HasPassenger;
    }

    public enum Verdict { Yes, Never, Plant, Passenger }

    public static class Rules
    {
        /// <summary>Never means that there is no button at all.</summary>
        public static Verdict Judge(Traits traits)
        {
            if (!traits.Buildable || !traits.Freestanding || traits.Anchored) return Verdict.Never;
            return traits.HasPlant ? Verdict.Plant : traits.HasPassenger ? Verdict.Passenger : Verdict.Yes;
        }

        /// <summary>One material for each part of the building. Old saves and other mods can have another number of them than the building has now.</summary>
        public static List<T> Materials<T>(IList<T> has, IList<T> usual) =>
            usual.Select((material, i) => has != null && i < has.Count ? has[i] : material).ToList();

        /// <summary>Which of the new building's storages gets what was in number <paramref name="index"/>, or -1. It is the same one, unless another mod has added any.</summary>
        public static int StorageFor(int index, int count) => count == 0 ? -1 : Math.Min(index, count - 1);
    }
}
