using System.Collections.Generic;
using HarmonyLib;
using KMod;
using KSerialization;
using UnityEngine;

namespace MoveBuilding
{
    public class Mod : UserMod2 { }

    public static class ModStrings
    {
        public const string Move = "Move";
        public const string MoveTooltip = "Choose a new place for this building. A Duplicant goes there and moves it, with its contents and settings. It costs no materials, "
            + "and the building works where it is until then.\n\nPipes, wires and cables stay behind.";
        public const string Stop = "Cancel Move";
        public const string StopTooltip = "Leave this building where it is.";
        public const string Plant = "Cannot be moved while something grows in it.";
        public const string Passenger = "Cannot be moved while a Duplicant is inside.";
        public const string Waiting = "Waits to be moved";
        public const string WaitingTooltip = "A Duplicant moves this building when the new place is ready.";
        public const string Coming = "{0} will be moved here";
        public const string ComingTooltip = "No materials needed: the building comes from its old place with its contents and settings.";
    }

    /// <summary>On a building site: the finished building that is to stand here. 0 on ordinary sites.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class MoveOrder : KMonoBehaviour, ISim1000ms
    {
        private static readonly List<MoveOrder> All = new List<MoveOrder>();
        private static StatusItem waiting, coming;

        /// <summary>The building keeps its number when a save is loaded, and when it is moved.</summary>
        [Serialize] private int building;
        [Serialize] private bool active;
        private bool moving;

        public bool Active => active;
        public GameObject Source
        {
            get
            {
                KPrefabID id = active ? KPrefabIDTracker.Get().GetInstance(building) : null;
                return id == null || id.pendingDestruction ? null : id.gameObject;
            }
        }

        public static MoveOrder For(GameObject source)
        {
            int id = source.GetComponent<KPrefabID>().InstanceID;
            return All.Find(order => order != null && order.active && order.building == id);
        }

        public void Set(GameObject source)
        {
            building = source.GetComponent<KPrefabID>().InstanceID;
            active = true;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (!active) return;
            All.Add(this);
            if (waiting == null)
            {
                waiting = new StatusItem("MoveBuildingWaiting", ModStrings.Waiting, ModStrings.WaitingTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false);
                coming = new StatusItem("MoveBuildingComing", ModStrings.Coming, ModStrings.ComingTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false,
                    (text, data) => string.Format(text, (data as GameObject)?.GetProperName()));
            }
            GameObject source = Source;
            if (source == null) return;
            source.GetComponent<KSelectable>().AddStatusItem(waiting, source);
            GetComponent<KSelectable>().AddStatusItem(coming, source);
        }

        protected override void OnCleanUp()
        {
            All.Remove(this);
            GameObject source = Source;
            if (source != null && waiting != null) source.GetComponent<KSelectable>().RemoveStatusItem(waiting);
            base.OnCleanUp();
        }

        public void Sim1000ms(float dt)
        {
            if (active && !moving && Source == null) Cancel();
        }

        public void Cancel() => gameObject.Trigger((int)GameHashes.Cancel);

        /// <summary>The duplicant is done. Nothing is used: there never were any materials here.</summary>
        public void Complete()
        {
            if (moving) return;
            moving = true;
            var site = GetComponent<Building>();
            Mover.Begin(Source, Grid.PosToCell(transform.GetPosition()), site.Orientation, GetComponent<Constructable>());
        }
    }

    [HarmonyPatch(typeof(BuildingLoader), nameof(BuildingLoader.CreateBuildingUnderConstruction))]
    public static class SitePatch
    {
        public static void Postfix(GameObject __result)
        {
            if (__result != null) __result.AddOrGet<MoveOrder>();
        }
    }

    /// <summary>A site for a move needs no materials, but it may have to be dug out.</summary>
    [HarmonyPatch(typeof(Constructable), "OnSpawn")]
    public static class NoMaterialsPatch
    {
        public static void Postfix(Constructable __instance, FetchList2 ___fetchList)
        {
            if (___fetchList == null || !__instance.TryGetComponent(out MoveOrder order) || !order.Active) return;
            ___fetchList.Cancel("Move Building");
            AccessTools.Method(typeof(Constructable), "OnFetchListComplete").Invoke(__instance, null);
        }
    }

    [HarmonyPatch(typeof(Constructable), "OnCompleteWork")]
    public static class CompletePatch
    {
        public static bool Prefix(Constructable __instance)
        {
            if (!__instance.TryGetComponent(out MoveOrder order) || !order.Active) return true;
            order.Complete();
            return false;
        }
    }

    [HarmonyPatch(typeof(Deconstructable), "OnRefreshUserMenu")]
    public static class ButtonPatch
    {
        public static void Postfix(Deconstructable __instance)
        {
            GameObject go = __instance.gameObject;
            Verdict verdict = Rules.Judge(Mover.Describe(go));
            if (verdict == Verdict.Never) return;
            MoveOrder order = MoveOrder.For(go);
            Game.Instance.userMenu.AddButton(go, order != null
                ? new KIconButtonMenu.ButtonInfo("action_cancel", ModStrings.Stop, () =>
                {
                    order.Cancel();
                    Game.Instance.userMenu.Refresh(go);
                }, Action.NumActions, null, null, null, ModStrings.StopTooltip)
                : new KIconButtonMenu.ButtonInfo("action_move_to_storage", ModStrings.Move, () => PlacePatch.Choose(go), Action.NumActions, null, null, null,
                    verdict == Verdict.Plant ? ModStrings.Plant : verdict == Verdict.Passenger ? ModStrings.Passenger : ModStrings.MoveTooltip, verdict == Verdict.Yes));
        }
    }

    /// <summary>The place is chosen with the game's own tool for building.</summary>
    [HarmonyPatch(typeof(BuildTool), "TryBuild")]
    public static class PlacePatch
    {
        /// <summary>What is being moved. Null when the tool is used to build.</summary>
        private static GameObject chosen;

        public static void Choose(GameObject source)
        {
            var building = source.GetComponent<Building>();
            BuildTool.Instance.Activate(building.Def, Mover.Materials(source), source.TryGetComponent(out BuildingFacade look) ? look.CurrentFacade : null);
            BuildTool.Instance.SetToolOrientation(building.Orientation);
            chosen = source;
        }

        public static void Forget() => chosen = null;

        public static bool Prefix(int cell, GameObject ___visualizer, BuildingDef ___def, Orientation ___buildingOrientation)
        {
            GameObject source = chosen;
            if (source is null) return true;
            // From here on nothing may be built, also when the building is gone.
            if (source == null || source.GetComponent<Building>().Def != ___def)
            {
                SelectTool.Instance.Activate();
                return false;
            }
            if (___visualizer == null || Grid.PosToCell(___visualizer) != cell || !Grid.IsValidBuildingCell(cell) || Grid.WorldIdx[cell] != source.GetMyWorldId()) return false;
            Vector3 position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Building);
            string facade = source.TryGetComponent(out BuildingFacade look) ? look.CurrentFacade : null;
            if (!___def.IsValidPlaceLocation(___visualizer, position, ___buildingOrientation, out string _)) return false;
            bool instant = DebugHandler.InstantBuildMode || (Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance.settings.InstantBuild);
            if (instant && Empty(___def, cell, ___buildingOrientation) && ___def.IsValidBuildLocation(___visualizer, position, ___buildingOrientation))
                Mover.Begin(source, cell, ___buildingOrientation, null);
            else
            {
                GameObject site = ___def.TryPlace(___visualizer, position, ___buildingOrientation, Mover.Materials(source), facade);
                if (site == null) return false;
                // Before the site is ready, so that it never asks for materials.
                site.GetComponent<MoveOrder>().Set(source);
                string sound = GlobalAssets.GetSound("Place_Building_" + ___def.AudioSize);
                if (sound != null) KMonoBehaviour.PlaySound(sound);
            }
            SelectTool.Instance.Activate();
            return false;
        }

        private static bool Empty(BuildingDef def, int cell, Orientation orientation)
        {
            bool empty = true;
            def.RunOnArea(cell, orientation, at => empty &= !Grid.Solid[at] && Grid.Objects[at, (int)ObjectLayer.Building] == null && Grid.Objects[at, (int)ObjectLayer.Plants] == null);
            return empty;
        }
    }

    [HarmonyPatch(typeof(BuildTool), "OnDeactivateTool")]
    public static class ToolPutAwayPatch
    {
        public static void Postfix() => PlacePatch.Forget();
    }
}
