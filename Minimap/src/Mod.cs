using System.Collections.Generic;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace Minimap
{
    public class Mod : UserMod2 { }

    [HarmonyPatch(typeof(ManagementMenu), "OnSpawn")]
    public static class ManagementMenu_OnSpawn
    {
        public static void Postfix() => MinimapScreen.Create();
    }

    /// <summary>Finds the colour of a cell from the game's own data. Runs for every cell, so it must stay cheap.</summary>
    public sealed class CellColors
    {
        public static readonly uint Unknown = Paint.Rgb(12, 13, 18);
        private static readonly uint Empty = Paint.Rgb(24, 26, 36);
        private static readonly uint Other = Paint.Rgb(235, 235, 235);
        private static readonly uint Feature = Paint.Rgb(255, 120, 220);
        private static readonly uint Tile = Paint.Rgb(176, 182, 194);

        private static readonly Dictionary<string, uint> CategoryColors = new Dictionary<string, uint>
        {
            { "Base", Paint.Rgb(205, 208, 216) }, { "Oxygen", Paint.Rgb(110, 225, 255) }, { "Power", Paint.Rgb(255, 214, 70) },
            { "Food", Paint.Rgb(130, 220, 90) }, { "Farm", Paint.Rgb(130, 220, 90) }, { "Plumbing", Paint.Rgb(90, 150, 255) },
            { "HVAC", Paint.Rgb(255, 160, 90) }, { "Refining", Paint.Rgb(240, 110, 80) }, { "Medical", Paint.Rgb(255, 130, 150) },
            { "Furniture", Paint.Rgb(200, 150, 255) }, { "Equipment", Paint.Rgb(170, 130, 240) }, { "Utilities", Paint.Rgb(120, 200, 190) },
            { "Automation", Paint.Rgb(100, 235, 170) }, { "Conveyance", Paint.Rgb(200, 170, 120) }, { "Rocketry", Paint.Rgb(255, 255, 255) },
            { "HEP", Paint.Rgb(200, 255, 90) }
        };

        private readonly int offsetX, offsetY;
        private readonly byte world;
        private readonly uint[] elements;
        private readonly Dictionary<int, GameObject> tiles, buildings;
        private readonly Dictionary<string, uint> byPrefab = new Dictionary<string, uint>();
        /// <summary>The colour of each building, so its components are only looked up once.</summary>
        private readonly Dictionary<GameObject, uint> known = new Dictionary<GameObject, uint>();

        public CellColors(int worldId, MapArea area)
        {
            world = (byte)worldId; offsetX = area.X; offsetY = area.Y;
            tiles = Grid.ObjectLayers[(int)ObjectLayer.FoundationTile];
            buildings = Grid.ObjectLayers[(int)ObjectLayer.Building];
            elements = new uint[ElementLoader.elements.Count];
            for (int i = 0; i < elements.Length; i++) elements[i] = ColorOf(ElementLoader.elements[i]);
            foreach (PlanScreen.PlanInfo plan in TUNING.BUILDINGS.PLANORDER)
                foreach (KeyValuePair<string, uint> category in CategoryColors)
                    if (plan.category == new HashedString(category.Key))
                        foreach (KeyValuePair<string, string> building in plan.buildingAndSubcategoryData) byPrefab[building.Key] = category.Value;
        }

        /// <summary>Forgets demolished buildings.</summary>
        public void Forget() => known.Clear();

        private static uint ColorOf(Element element)
        {
            if (element.IsVacuum || element.substance == null) return Empty;
            Color32 c = element.substance.uiColour;
            // Solid ground is calm, liquids are clear, and gases only tint the background: buildings must stand out.
            return Paint.Mix(Paint.Rgb(c.r, c.g, c.b), Empty, element.IsGas ? 0.25f : element.IsLiquid ? 0.9f : 0.55f);
        }

        public uint At(int x, int y)
        {
            int cell = (y + offsetY) * Grid.WidthInCells + x + offsetX;
            if (Grid.WorldIdx[cell] != world || !Grid.IsVisible(cell)) return Unknown;
            if (tiles.TryGetValue(cell, out GameObject go) || buildings.TryGetValue(cell, out go))
            {
                if (!known.TryGetValue(go, out uint color)) known[go] = color = ColorOf(go, elements[Grid.ElementIdx[cell]]);
                return color;
            }
            return elements[Grid.ElementIdx[cell]];
        }

        private uint ColorOf(GameObject go, uint ground)
        {
            if (go == null) return ground;
            Building building = go.GetComponent<Building>();
            if (building == null || building.Def == null) return Feature;
            uint color;
            if (building.Def.IsFoundation && building.Def.IsTilePiece) color = Tile;
            else if (!byPrefab.TryGetValue(building.Def.PrefabID, out color)) color = Other;
            return building is BuildingUnderConstruction ? Paint.Mix(color, Empty, 0.45f) : color;
        }
    }
}
