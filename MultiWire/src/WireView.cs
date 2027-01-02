using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace MultiWire
{
    /// <summary>
    /// Draws cables and ports in the power overlay, since the game paints everything there in one colour. One mesh for each
    /// part of the map, only made again when something in it changes. Taken from FlowView in Multi-Pipe.
    /// </summary>
    public sealed class WireView
    {
        private const int ChunkSize = 32;
        /// <summary>Cable, port and plug.</summary>
        private const int Pictures = 3, CablePicture = 0, PortPicture = 1, PlugPicture = 2;

        private sealed class Chunk
        {
            public Mesh Mesh;
            public bool Dirty = true;
            public readonly bool[] Has = new bool[Pictures];
        }

        private static readonly List<Vector3> points = new List<Vector3>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<Color32> colours = new List<Color32>();
        private static readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        /// <summary>Material.mainTextureOffset can be missing in the game of some players, since the game does not use it.</summary>
        private static readonly int PictureArea = Shader.PropertyToID("_MainTex_ST");

        private readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        private readonly KAnim.Build.Symbol[] symbols = new KAnim.Build.Symbol[Pictures];
        private readonly Material[] materials = new Material[Pictures];
        /// <summary>For the building under the mouse and the selected one.</summary>
        private Material hovered, selected;
        private Mesh square;
        private MaterialPropertyBlock part;

        public void Dispose()
        {
            foreach (Chunk chunk in chunks.Values) Object.Destroy(chunk.Mesh);
            foreach (Material material in materials) Object.Destroy(material);
            Object.Destroy(hovered);
            Object.Destroy(selected);
            Object.Destroy(square);
            chunks.Clear();
        }

        private static int Key(int column, int row) => row * 4096 + column;

        /// <summary>A cable or a port looks different, is new or is gone.</summary>
        public void Redraw(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            int key = Key(x / ChunkSize, y / ChunkSize);
            if (!chunks.TryGetValue(key, out Chunk chunk)) chunks[key] = chunk = new Chunk();
            chunk.Dirty = true;
        }

        /// <summary>Just in front of the building's own graphics; a smaller z is closer.</summary>
        private static float Depth(int picture) => Grid.GetLayerZ(picture == CablePicture ? CableConfig.Scene : PortConfig.Scene) - 0.1f;

        public void Draw()
        {
            if (chunks.Count == 0 || OverlayScreen.Instance == null || OverlayScreen.Instance.GetMode() != OverlayModes.Power.ID) return;
            int layer = LayerMask.NameToLayer("MaskedOverlay");
            GridArea area = GridVisibleArea.GetVisibleArea();
            for (int row = Mathf.Max(0, area.Min.y) / ChunkSize; row <= area.Max.y / ChunkSize; row++)
                for (int column = Mathf.Max(0, area.Min.x) / ChunkSize; column <= area.Max.x / ChunkSize; column++)
                {
                    if (!chunks.TryGetValue(Key(column, row), out Chunk chunk)) continue;
                    if (chunk.Dirty) Build(chunk, column, row);
                    for (int i = 0; i < Pictures; i++)
                        if (chunk.Has[i])
                            Graphics.DrawMesh(chunk.Mesh, new Vector3(0f, 0f, Depth(i)), Quaternion.identity, materials[i], layer, null, i, null);
                }
            if (SelectTool.Instance == null) return;
            KSelectable chosen = SelectTool.Instance.selected, pointed = SelectTool.Instance.hover;
            Highlight(chosen, ref selected, KSelectable.selectedColor, layer);
            if (pointed != chosen) Highlight(pointed, ref hovered, KSelectable.hoverColor, layer);
        }

        /// <summary>The game's own highlight is hidden behind the pictures, so light up the picture as well.</summary>
        private void Highlight(KSelectable target, ref Material material, Color colour, int layer)
        {
            if (target == null || !Look(target.gameObject, out int picture, out int frameNumber) || materials[picture] == null) return;
            if (square == null) MakeSquare();
            if (material == null)
            {
                material = MakeMaterial(null);
                // Blending (picture + white) over the picture adds just the alpha, like the highlight of the game.
                material.SetVector("_TextureSampleAdd", new Vector4(1f, 1f, 1f, 0f));
            }
            KAnim.Build.SymbolFrameInstance frame = symbols[picture].GetFrame(frameNumber);
            Vector2 half = HalfSize(frame);
            material.mainTexture = materials[picture].mainTexture;
            material.color = new Color(1f, 1f, 1f, colour.a);
            part.SetVector(PictureArea, new Vector4(frame.uvMax.x - frame.uvMin.x, frame.uvMin.y - frame.uvMax.y, frame.uvMin.x, frame.uvMax.y));
            Grid.CellToXY(Grid.PosToCell(target), out int x, out int y);
            Graphics.DrawMesh(square, Matrix4x4.TRS(new Vector3(x + 0.5f, y + 0.5f, Depth(picture) - 0.05f), Quaternion.identity,
                new Vector3(half.x, half.y, 1f)), material, layer, null, 0, part);
        }

        /// <summary>Which picture and frame a finished building shows.</summary>
        private static bool Look(GameObject go, out int picture, out int frame)
        {
            picture = frame = 0;
            if (go.TryGetComponent(out Cable _) && go.TryGetComponent(out CableVisual visual))
            {
                frame = visual.Arms;
                return true;
            }
            if (!go.TryGetComponent(out WirePort port)) return false;
            picture = port.isPlug ? PlugPicture : PortPicture;
            frame = port.Channel + 1;
            return true;
        }

        private static Vector2 HalfSize(KAnim.Build.SymbolFrameInstance frame) =>
            new Vector2(Mathf.Abs(frame.bboxMax.x - frame.bboxMin.x), Mathf.Abs(frame.bboxMax.y - frame.bboxMin.y)) / 400f;

        private void Build(Chunk chunk, int column, int row)
        {
            chunk.Dirty = false;
            points.Clear(); uvs.Clear(); colours.Clear();
            foreach (List<int> list in triangles) list.Clear();
            int endX = Mathf.Min(Grid.WidthInCells, (column + 1) * ChunkSize), endY = Mathf.Min(Grid.HeightInCells, (row + 1) * ChunkSize);
            for (int y = row * ChunkSize; y < endY; y++)
                for (int x = column * ChunkSize; x < endX; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    AddPicture(Grid.Objects[cell, (int)CableConfig.Layer], x + 0.5f, y + 0.5f);
                    AddPicture(Grid.Objects[cell, (int)PortConfig.Layer], x + 0.5f, y + 0.5f);
                    AddPicture(Grid.Objects[cell, (int)ObjectLayer.Wire], x + 0.5f, y + 0.5f);
                }
            if (chunk.Mesh == null) chunk.Mesh = new Mesh { name = "MultiWireArt", indexFormat = IndexFormat.UInt32 };
            chunk.Mesh.Clear();
            for (int i = 0; i < Pictures; i++) chunk.Has[i] = triangles[i].Count > 0;
            if (points.Count == 0) return;
            chunk.Mesh.SetVertices(points);
            chunk.Mesh.SetUVs(0, uvs);
            chunk.Mesh.SetColors(colours);
            chunk.Mesh.subMeshCount = Pictures;
            for (int i = 0; i < Pictures; i++) chunk.Mesh.SetTriangles(triangles[i], i);
        }

        /// <summary>One frame of the building's own graphics, around the middle of the cell.</summary>
        private void AddPicture(GameObject go, float x, float y)
        {
            if (go == null || !Look(go, out int picture, out int frameNumber)) return;
            if (materials[picture] == null)
            {
                KAnim.Build build = go.GetComponent<KBatchedAnimController>().AnimFiles[0].GetData().build;
                symbols[picture] = build.GetSymbol(new KAnimHashedString("body"));
                materials[picture] = MakeMaterial(build.GetTexture(0));
            }
            KAnim.Build.SymbolFrameInstance frame = symbols[picture].GetFrame(frameNumber);
            Vector2 half = HalfSize(frame);
            int first = points.Count;
            // Like Def.GetSpriteFromKAnimFile: uvMin is the top left.
            Add(-1f, -1f, frame.uvMin.x, frame.uvMax.y); Add(-1f, 1f, frame.uvMin.x, frame.uvMin.y);
            Add(1f, -1f, frame.uvMax.x, frame.uvMax.y); Add(1f, 1f, frame.uvMax.x, frame.uvMin.y);
            foreach (int corner in new[] { 0, 1, 2, 2, 1, 3 }) triangles[picture].Add(first + corner);

            void Add(float right, float up, float u, float v)
            {
                points.Add(new Vector3(x + right * half.x, y + up * half.y, 0f));
                uvs.Add(new Vector2(u, v));
                colours.Add(White);
            }
        }

        private void MakeSquare()
        {
            part = new MaterialPropertyBlock();
            square = new Mesh
            {
                name = "MultiWireHighlight",
                vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, -1f), new Vector3(1f, 1f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f) },
                colors32 = new[] { White, White, White, White },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
        }

        private static Material MakeMaterial(Texture2D texture)
        {
            var material = new Material(Canvas.GetDefaultCanvasMaterial().shader) { mainTexture = texture, renderQueue = RenderQueues.WorldTransparent };
            // The overlays use alpha to decide what is lit, so leave it alone.
            material.SetInt("_ColorMask", (int)(ColorWriteMask.Red | ColorWriteMask.Green | ColorWriteMask.Blue));
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            return material;
        }
    }

    /// <summary>The game draws the contents of its gas pipes once per frame, also in other overlays, so draw along with that.</summary>
    [HarmonyPatch(typeof(ConduitFlowVisualizer), nameof(ConduitFlowVisualizer.Render))]
    public static class DrawPatch
    {
        public static void Postfix(ConduitFlow ___flowManager)
        {
            if (___flowManager.conduitType == ConduitType.Gas) WireWorld.Existing?.View.Draw();
        }
    }
}
