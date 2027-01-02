using HarmonyLib;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Shows where a building meets the cable, with the game's own port icon in the Conveyor Overlay.
    /// Every cell of the building can take the cable, so the icon moves to the cell where the cable runs.
    /// Without one it is grey, unless a building next to it shares its connection.
    /// </summary>
    public static class PortIcon
    {
        public static bool IsOurs(BuildingDef def) => def.PrefabID.StartsWith("StorageNetwork") && def.PrefabID != CableConfig.ID && def.PrefabID != WirelessChargerConfig.ID;

        public static bool HasCable(int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            GameObject go = Grid.Objects[cell, (int)CableConfig.Layer];
            return go != null && go.GetComponent<Cable>() != null;
        }

        /// <summary>The game only redraws icons when the overlay changes, not when a cable is built.</summary>
        public static void Refresh(Component building)
        {
            if (OverlayScreen.Instance == null || OverlayScreen.Instance.GetMode() != OverlayModes.SolidConveyor.ID) return;
            var visualizer = building.GetComponent<BuildingCellVisualizer>();
            if (visualizer != null) visualizer.DrawIcons(OverlayModes.SolidConveyor.ID);
        }
    }

    [HarmonyPatch(typeof(BuildingDef), nameof(BuildingDef.CheckRequiresBuildingCellVisualizer))]
    public static class NeedsIconPatch
    {
        public static void Postfix(BuildingDef __instance, ref bool __result) => __result |= PortIcon.IsOurs(__instance);
    }

    [HarmonyPatch(typeof(BuildingCellVisualizer), "DefinePorts")]
    public static class AddIconPatch
    {
        public static void Postfix(BuildingCellVisualizer __instance)
        {
            if (PortIcon.IsOurs(__instance.GetComponent<Building>().Def))
                __instance.AddPort(EntityCellVisualizer.Ports.SolidIn, new CellOffset(0, 0), CableConfig.Tint, CableConfig.Tint, 1f);
        }
    }

    [HarmonyPatch(typeof(EntityCellVisualizer), "DrawUtilityIcon",
        new[] { typeof(int), typeof(Sprite), typeof(GameObject), typeof(Color), typeof(float), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
    public static class DrawIconPatch
    {
        public static void Prefix(EntityCellVisualizer __instance, ref int cell, Sprite icon_img, ref Color tint)
        {
            // The controller also has a power port, which is drawn by the same method with another icon.
            if (icon_img != __instance.Resources.liquidInputIcon) return;
            // A liquid pipe uses the same icon in its own overlay.
            if (OverlayScreen.Instance.GetMode() != OverlayModes.SolidConveyor.ID) return;
            var building = __instance.GetComponent<Building>();
            if (building == null || !PortIcon.IsOurs(building.Def)) return;
            var cells = new int[building.Def.PlacementOffsets.Length];
            for (int i = 0; i < cells.Length; i++) cells[i] = Grid.OffsetCell(cell, building.Def.PlacementOffsets[i]);
            int port = Network.PortCell(cells, PortIcon.HasCable);
            if (port >= 0) cell = port;
            else if (StorageWorld.Attach().FindNear(cells) == null) tint = Color.gray;
        }
    }
}
