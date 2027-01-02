using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A drive for everything that rots. It freezes it, and the food in the other drives comes here by itself.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class Freezer : DiskDrive, ISim1000ms
    {
        /// <summary>Kelvin. Food does not rot of its own accord below 255.</summary>
        private const float Cold = 253.15f;
        /// <summary>It does not cool while it is hotter than this itself.</summary>
        private const float TooHot = 398.15f;
        /// <summary>kDTU per second out of the food, and how much more than that goes into the room.</summary>
        private const float Cooling = 16f, Loss = 1.25f;
        public const float IdleWatts = 40f, CoolingWatts = 160f;

        private static readonly Dictionary<int, bool> Known = new Dictionary<int, bool>();
        private bool cooling;

        private static bool Rots(int kind)
        {
            if (Known.TryGetValue(kind, out bool rots)) return rots;
            GameObject prefab = Assets.TryGetPrefab(new Tag(kind));
            return Known[kind] = prefab != null && prefab.GetDef<Rottable.Def>() != null;
        }

        public bool Works => Online;
        public override int Wants(int kind) => !Emptying && Rots(kind) ? 2 : 0;
        public override bool Collects => !Emptying;
        protected override bool MayChooseGathering => false;

        public void Sim1000ms(float dt)
        {
            cooling = Online && GetComponent<PrimaryElement>().Temperature < TooHot && Chill(Cooling * dt, dt);
            watts = cooling ? CoolingWatts : IdleWatts;
        }

        private bool Chill(float budget, float dt)
        {
            float moved = 0f;
            foreach (GameObject go in Storage.items)
            {
                if (go == null || budget - moved <= 0f) continue;
                var food = go.GetComponent<PrimaryElement>();
                float capacity = food.Mass * food.Element.specificHeatCapacity;
                float heat = Network.HeatOut(food.Temperature, Cold, capacity, budget - moved);
                if (heat <= 0f) continue;
                food.Temperature -= heat / capacity;
                moved += heat;
            }
            if (moved <= 0f) return false;
            HandleVector<int>.Handle building = GameComps.StructureTemperatures.GetHandle(gameObject);
            if (building.IsValid()) GameComps.StructureTemperatures.ProduceEnergy(building, moved * Loss, STRINGS.BUILDING.STATUSITEMS.OPERATINGENERGY.FOOD_TRANSFER, dt);
            return true;
        }

        protected override string Describe() => base.Describe() + "\n" + (!Online ? ModStrings.FreezerOff : cooling ? ModStrings.FreezerCools : ModStrings.FreezerCold);
    }

    /// <summary>Frozen food still goes bad slowly in ordinary air. There is none in a Freezer Drive, as long as it runs.</summary>
    [HarmonyPatch(typeof(Rottable), nameof(Rottable.AtmosphereQuality))]
    public static class FreezerAirPatch
    {
        public static void Postfix(IRottable rottable, ref Rottable.RotAtmosphereQuality __result)
        {
            if (rottable.gameObject.TryGetComponent(out Pickupable item) && item.storage != null && item.storage.TryGetComponent(out Freezer freezer) && freezer.Works)
                __result = Rottable.RotAtmosphereQuality.Sterilizing;
        }
    }

    public class FreezerConfig : DiskDriveConfig
    {
        public new const string ID = "StorageNetworkFreezer";
        protected override float Capacity => 10000f;
        protected override string Next => null;

        public override BuildingDef CreateBuildingDef() => CreateDef(ID, "storagenetwork_freezer_kanim", BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, new[] { "Steel" });

        protected override void AddDrive(GameObject go) => go.AddOrGet<Freezer>().watts = Freezer.IdleWatts;

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            // Duplicants eat from it, so a kitchen with one is a kitchen.
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.KitchenRefrigerator);
            Storage storage = go.GetComponent<Storage>();
            storage.storageFilters = STORAGEFILTERS.FOOD;
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
        }
    }
}
