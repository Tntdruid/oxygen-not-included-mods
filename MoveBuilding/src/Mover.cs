using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace MoveBuilding
{
    /// <summary>
    /// Moves a building the way the game saves and loads it: everything that would be in the save goes along, also what other mods
    /// keep in it, and it remains the same building to all that refer to it. What is stored in it is handed over as it is.
    /// </summary>
    public static class Mover
    {
        private static readonly System.Reflection.MethodInfo SetGameInfo = AccessTools.PropertySetter(typeof(SaveLoader), nameof(SaveLoader.GameInfo));

        public static Traits Describe(GameObject go)
        {
            var building = go.GetComponent<BuildingComplete>();
            var traits = new Traits();
            if (building == null || building.Def == null) return traits;
            BuildingDef def = building.Def;
            traits.Buildable = go.TryGetComponent(out Deconstructable tear) && tear.allowDeconstruction && go.TryGetComponent(out SaveLoadRoot _)
                && def.BuildingUnderConstruction != null && def.BuildingPreview != null && def.ShowInBuildMenu && !def.OnePerWorld;
            traits.Freestanding = def.ObjectLayer == ObjectLayer.Building && !def.IsTilePiece && !def.IsFoundation && !go.TryGetComponent(out SimCellOccupier _);
            traits.Anchored = def.BuildLocationRule == BuildLocationRule.BuildingAttachPoint || go.TryGetComponent(out Door _) || go.TryGetComponent(out Ladder _)
                || go.TryGetComponent(out RocketModule _) || go.TryGetComponent(out LaunchPad _) || go.TryGetComponent(out BuildingAttachPoint _) || go.HasTag(GameTags.RocketInSpace);
            traits.HasPlant = go.GetComponents<PlantablePlot>().Any(plot => plot.Occupant != null);
            traits.HasPassenger = go.TryGetComponent(out MinionStorage dupes) && dupes.GetStoredMinionInfo().Count > 0;
            return traits;
        }

        public static List<Tag> Materials(GameObject go)
        {
            BuildingDef def = go.GetComponent<Building>().Def;
            return Rules.Materials(go.GetComponent<Deconstructable>().constructionElements, def.DefaultElementsWithPrimary(go.GetComponent<PrimaryElement>().Element.tag));
        }

        /// <summary>Waits until the game is done with its own updates, since things are removed at once.</summary>
        public static void Begin(GameObject source, int cell, Orientation orientation, Constructable site) =>
            Game.Instance.StartCoroutine(Later(source, cell, orientation, site));

        private static IEnumerator Later(GameObject source, int cell, Orientation orientation, Constructable site)
        {
            yield return null;
            if (source != null && Rules.Judge(Describe(source)) == Verdict.Yes)
            {
                try { Move(source, cell, orientation, site); }
                catch (Exception e) { Debug.LogError("[MoveBuilding] " + e); }
            }
            if (site != null) site.gameObject.DeleteObject();
        }

        private static void Move(GameObject source, int cell, Orientation orientation, Constructable site)
        {
            BuildingDef def = source.GetComponent<Building>().Def;
            List<Tag> materials = Materials(source);
            float temperature = source.GetComponent<PrimaryElement>().Temperature;
            string facade = source.TryGetComponent(out BuildingFacade look) ? look.CurrentFacade : null;
            string name = source.GetProperName();
            Quaternion rotation = source.transform.rotation;
            Vector3 scale = source.transform.localScale;
            bool selected = SelectTool.Instance != null && SelectTool.Instance.selected == source.GetComponent<KSelectable>();

            // The contents are not written, but moved.
            Storage[] storages = source.GetComponents<Storage>();
            List<List<GameObject>> contents = storages.Select(storage => storage.items).ToList();
            byte[] state;
            try
            {
                foreach (Storage storage in storages) storage.items = new List<GameObject>();
                state = Write(source.GetComponent<SaveLoadRoot>());
            }
            catch
            {
                // Nothing has happened yet: it stays where it is.
                for (int i = 0; i < storages.Length; i++) storages[i].items = contents[i];
                throw;
            }
            foreach (GameObject item in contents.SelectMany(items => items))
                if (item != null) item.transform.parent = null;

            if (site != null) AccessTools.Method(typeof(Constructable), "UnmarkArea").Invoke(site, null);
            // At once, and not at the end of the frame: the new one has the same number, and the old one would strike it from the game's list.
            source.DeleteObject();
            UnityEngine.Object.DestroyImmediate(source);

            GameObject moved = null;
            try
            {
                moved = Read(def, state, Grid.CellToPosCBC(cell, def.SceneLayer), rotation, scale, orientation, contents);
            }
            catch (Exception e)
            {
                Debug.LogError("[MoveBuilding] " + name + " could not keep its settings: " + e);
                foreach (GameObject item in contents.SelectMany(items => items))
                    if (item != null) item.transform.parent = null;
                if (moved != null) UnityEngine.Object.DestroyImmediate(moved);
                moved = def.Build(cell, orientation, null, materials, temperature, facade, false, GameClock.Instance.GetTime());
                Store(moved, contents);
            }
            foreach (KMonoBehaviour part in moved.GetComponents<KMonoBehaviour>()) part.Spawn();

            PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Building, name, moved.transform);
            if (selected && SelectTool.Instance != null) SelectTool.Instance.Select(moved.GetComponent<KSelectable>());
            Debug.Log($"[MoveBuilding] {def.PrefabID} moved to {Grid.CellToXY(cell)} with {contents.Sum(items => items.Count)} stored items");
        }

        private static byte[] Write(SaveLoadRoot root)
        {
            using (var body = new MemoryStream())
            using (var writer = new BinaryWriter(body))
            {
                root.SaveWithoutTransform(writer);
                writer.Flush();
                // The game can only read types that were in the save it loaded, so it gets the list of them anew. It is complete only now.
                using (var head = new MemoryStream())
                using (var types = new BinaryWriter(head))
                {
                    Manager.SerializeDirectory(types);
                    types.Flush();
                    Manager.DeserializeDirectory(new FastReader(head.ToArray()));
                }
                return body.ToArray();
            }
        }

        private static GameObject Read(BuildingDef def, byte[] state, Vector3 position, Quaternion rotation, Vector3 scale, Orientation orientation, List<List<GameObject>> contents)
        {
            // What the game does to buildings from older versions was done when the save was loaded.
            SaveGame.GameInfo before = SaveLoader.Instance.GameInfo, now = before;
            now.saveMajorVersion = SaveManager.SAVE_MAJOR_VERSION;
            now.saveMinorVersion = new SaveGame.GameInfo(0, 0, "", false, "", "", null, before.colonyGuid, null).saveMinorVersion;
            SetGameInfo.Invoke(SaveLoader.Instance, new object[] { now });
            try
            {
                GameObject moved = SaveLoadRoot.Load(def.BuildingComplete, position, rotation, scale, new FastReader(state)).gameObject;
                if (moved.TryGetComponent(out Rotatable turn)) turn.SetOrientation(orientation);
                Store(moved, contents);
                return moved;
            }
            finally
            {
                SetGameInfo.Invoke(SaveLoader.Instance, new object[] { before });
            }
        }

        /// <summary>As the game does it with what it has loaded.</summary>
        private static void Store(GameObject building, List<List<GameObject>> contents)
        {
            Storage[] storages = building.GetComponents<Storage>();
            for (int i = 0; i < contents.Count; i++)
            {
                int to = Rules.StorageFor(i, storages.Length);
                if (to < 0) continue;
                foreach (GameObject item in contents[i])
                {
                    if (item == null || storages[to].items.Contains(item)) continue;
                    storages[to].Store(item, hide_popups: true, block_events: true, do_disease_transfer: false, is_deserializing: true);
                    if (item.TryGetComponent(out Pickupable piece)) piece.OnStore(storages[to]);
                    if (item.TryGetComponent(out Storable other)) other.OnStore(storages[to]);
                }
            }
        }
    }
}
