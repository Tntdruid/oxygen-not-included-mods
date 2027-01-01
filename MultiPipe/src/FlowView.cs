using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace MultiPipe
{
    /// <summary>
    /// Shows the flow as drops gliding along the lanes. The drops are a repeating picture on meshes that stand still:
    /// a mesh is only made again when the flow in its part of the map changes, and each frame just moves the picture.
    /// In the pipe overlay it also draws the pipes themselves, since the game paints everything there in one colour.
    /// </summary>
    public sealed class FlowView
    {
        private const int ChunkSize = 32;
        private const int RebuildsPerFrame = 2;
        /// <summary>Further out than this the drops are too small to see.</summary>
        private const float FarthestZoom = 30f;
        private const float CellsPerSecond = 1f;

        // Measures from art/make_art.py, where a cell is 200 wide.
        private const float Lane = 15f, ClampStart = 61f, ClampEnd = 85f, Border = 100f;
        private static readonly float[] Widths = { 1f, 1.22f, 1.48f };

        /// <summary>Three sizes of pipe, input, output and connector.</summary>
        private const int Pictures = 6, Connector = 5;

        private sealed class Chunk
        {
            public Mesh Mesh;
            public bool Dirty = true;
            public bool HasMoving, HasStill;
            /// <summary>The pipes and ports, one part for each picture. Only made when the overlay is opened.</summary>
            public Mesh Art;
            public bool ArtDirty = true;
            public readonly bool[] HasArt = new bool[Pictures];
        }

        private static readonly List<Vector3> points = new List<Vector3>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<Color32> colours = new List<Color32>();
        private static readonly List<int> movingTriangles = new List<int>(), stillTriangles = new List<int>();
        private static readonly List<int>[] artTriangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static Texture2D picture;
        private static Material moving, still;
        /// <summary>For the building under the mouse and the selected one.</summary>
        private static Material hovered, selected;
        private static Mesh square;
        /// <summary>
        /// Where in the picture a mesh looks: scale in x and y, offset in z and w. Material.mainTextureOffset does the same, but the
        /// game does not use it, and then it can be missing in the game of some players.
        /// </summary>
        private static readonly int PictureArea = Shader.PropertyToID("_MainTex_ST");
        private static MaterialPropertyBlock glide, part;

        private readonly Network net;
        private readonly PipeKind kind;
        private readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        private readonly KAnim.Build.Symbol[] symbols = new KAnim.Build.Symbol[Pictures];
        private readonly Material[] artMaterials = new Material[Pictures];

        public FlowView(Network net, PipeKind kind)
        {
            this.net = net;
            this.kind = kind;
            net.Changed += MarkDirty;
        }

        public void Dispose()
        {
            net.Changed -= MarkDirty;
            foreach (Chunk chunk in chunks.Values) { Object.Destroy(chunk.Mesh); Object.Destroy(chunk.Art); }
            foreach (Material material in artMaterials) Object.Destroy(material);
            chunks.Clear();
        }

        private static int Key(int column, int row) => row * 4096 + column;

        private void MarkDirty(Node node) => At(node.Cell).Dirty = true;

        /// <summary>A pipe or a port looks different, is new or is gone.</summary>
        public void Redraw(int cell)
        {
            Chunk chunk = At(cell);
            chunk.Dirty = chunk.ArtDirty = true;
        }

        private Chunk At(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            int key = Key(x / ChunkSize, y / ChunkSize);
            if (!chunks.TryGetValue(key, out Chunk chunk)) chunks[key] = chunk = new Chunk();
            return chunk;
        }

        public void Draw()
        {
            bool overlay = OverlayScreen.Instance.GetMode() == kind.Overlay;
            bool drops = CameraController.Instance.OrthographicSize <= FarthestZoom;
            if (chunks.Count == 0 || !drops && !overlay) return;
            if (moving == null) MakeMaterials();
            // Game time, so the drops stop when the game is paused.
            glide.SetVector(PictureArea, new Vector4(1f, 1f, 1f - Mathf.Repeat(Time.time * CellsPerSecond, 1f), 0f));
            int layer = overlay ? LayerMask.NameToLayer("MaskedOverlay") : 0;
            // In its overlay the game moves the pipe to 0.2 behind the ordinary pipes and the ports to 0.2 in front.
            float ordinary = Grid.GetLayerZ(kind.OverlayScene);
            var position = new Vector3(0f, 0f, overlay ? ordinary + 0.1f : Grid.GetLayerZ(kind.Scene) - 0.5f);
            GridArea area = GridVisibleArea.GetVisibleArea();
            int rebuilds = 0;
            // The game leaves the connector where it is, since it is a pipe.
            float connector = Grid.GetLayerZ(kind.PortScene) - 0.25f;
            for (int row = Mathf.Max(0, area.Min.y) / ChunkSize; row <= area.Max.y / ChunkSize; row++)
                for (int column = Mathf.Max(0, area.Min.x) / ChunkSize; column <= area.Max.x / ChunkSize; column++)
                {
                    if (!chunks.TryGetValue(Key(column, row), out Chunk chunk)) continue;
                    if (overlay)
                    {
                        if (chunk.ArtDirty) BuildArt(chunk, column, row);
                        for (int i = 0; i < Pictures; i++)
                            if (chunk.HasArt[i])
                                Graphics.DrawMesh(chunk.Art, new Vector3(0f, 0f, i == Connector ? connector : ordinary + (i < 3 ? 0.15f : -0.25f)),
                                    Quaternion.identity, artMaterials[i], layer, null, i, null);
                    }
                    if (!drops) continue;
                    if (chunk.Dirty && rebuilds++ < RebuildsPerFrame) Build(chunk, column, row);
                    if (chunk.HasMoving) Graphics.DrawMesh(chunk.Mesh, position, Quaternion.identity, moving, layer, null, 0, glide);
                    if (chunk.HasStill) Graphics.DrawMesh(chunk.Mesh, position, Quaternion.identity, still, layer, null, 1, null);
                }
            if (!overlay || SelectTool.Instance == null) return;
            KSelectable chosen = SelectTool.Instance.selected, pointed = SelectTool.Instance.hover;
            Highlight(chosen, selected, KSelectable.selectedColor, ordinary, layer);
            if (pointed != chosen) Highlight(pointed, hovered, KSelectable.hoverColor, ordinary, layer);
        }

        /// <summary>The game's own highlight is hidden behind the pictures, so light up the picture as well.</summary>
        private void Highlight(KSelectable target, Material material, Color colour, float ordinary, int layer)
        {
            if (target == null || !Look(target.gameObject, out int picture, out int frameNumber)) return;
            // Not drawn yet, so there is nothing to light up.
            if (artMaterials[picture] == null) return;
            KAnim.Build.SymbolFrameInstance frame = symbols[picture].GetFrame(frameNumber);
            Vector2 half = HalfSize(frame);
            material.mainTexture = artMaterials[picture].mainTexture;
            part.SetVector(PictureArea, new Vector4(frame.uvMax.x - frame.uvMin.x, frame.uvMin.y - frame.uvMax.y, frame.uvMin.x, frame.uvMax.y));
            // Blending (picture + white) over the picture adds just the alpha, like the highlight of the game.
            material.color = new Color(1f, 1f, 1f, colour.a);
            Grid.CellToXY(Grid.PosToCell(target), out int x, out int y);
            var position = new Vector3(x + 0.5f, y + 0.5f, picture == Connector ? Grid.GetLayerZ(kind.PortScene) - 0.3f : ordinary + (picture < 3 ? 0.05f : -0.3f));
            Graphics.DrawMesh(square, Matrix4x4.TRS(position, Quaternion.identity, new Vector3(half.x, half.y, 1f)), material, layer, null, 0, part);
        }

        /// <summary>Which picture and frame a building of this kind shows.</summary>
        private bool Look(GameObject go, out int picture, out int frame)
        {
            picture = frame = 0;
            if (go.TryGetComponent(out MultiPipe pipe) && pipe.type == kind.Type && go.TryGetComponent(out MultiPipeVisual visual))
            {
                picture = SizeOf(pipe.size);
                frame = visual.Arms;
                return true;
            }
            if (!go.TryGetComponent(out MultiPipePort port) || port.type != kind.Type) return false;
            picture = port.isConnector ? Connector : port.isInput ? 3 : 4;
            frame = port.Channel == Network.Sort ? Network.Channels + 1 : port.Channel + 1;
            return true;
        }

        private static Vector2 HalfSize(KAnim.Build.SymbolFrameInstance frame) =>
            new Vector2(Mathf.Abs(frame.bboxMax.x - frame.bboxMin.x), Mathf.Abs(frame.bboxMax.y - frame.bboxMin.y)) / 400f;

        private void BuildArt(Chunk chunk, int column, int row)
        {
            chunk.ArtDirty = false;
            points.Clear(); uvs.Clear();
            foreach (List<int> triangles in artTriangles) triangles.Clear();
            int endX = Mathf.Min(Grid.WidthInCells, (column + 1) * ChunkSize), endY = Mathf.Min(Grid.HeightInCells, (row + 1) * ChunkSize);
            for (int y = row * ChunkSize; y < endY; y++)
                for (int x = column * ChunkSize; x < endX; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    AddPicture(Grid.Objects[cell, (int)kind.Layer], x + 0.5f, y + 0.5f);
                    AddPicture(Grid.Objects[cell, (int)kind.PortLayer], x + 0.5f, y + 0.5f);
                    AddPicture(Grid.Objects[cell, (int)kind.ConduitLayer], x + 0.5f, y + 0.5f);
                }
            if (chunk.Art == null) chunk.Art = new Mesh { name = "MultiPipeArt", indexFormat = IndexFormat.UInt32 };
            chunk.Art.Clear();
            for (int i = 0; i < Pictures; i++) chunk.HasArt[i] = artTriangles[i].Count > 0;
            if (points.Count == 0) return;
            chunk.Art.SetVertices(points);
            chunk.Art.SetUVs(0, uvs);
            colours.Clear();
            for (int i = 0; i < points.Count; i++) colours.Add(White);
            chunk.Art.SetColors(colours);
            chunk.Art.subMeshCount = Pictures;
            for (int i = 0; i < Pictures; i++) chunk.Art.SetTriangles(artTriangles[i], i);
        }

        /// <summary>One frame of the building's own graphics, around the middle of the cell.</summary>
        private void AddPicture(GameObject go, float x, float y)
        {
            if (go == null || !Look(go, out int picture, out int frameNumber)) return;
            if (artMaterials[picture] == null)
            {
                KAnim.Build build = go.GetComponent<KBatchedAnimController>().AnimFiles[0].GetData().build;
                symbols[picture] = build.GetSymbol(new KAnimHashedString(picture < 3 ? "pipe" : "body"));
                artMaterials[picture] = MakeMaterial(build.GetTexture(0));
            }
            KAnim.Build.SymbolFrameInstance frame = symbols[picture].GetFrame(frameNumber);
            Vector2 half = HalfSize(frame);
            int first = points.Count;
            // Like Def.GetSpriteFromKAnimFile: uvMin is the top left.
            Add(-1f, -1f, frame.uvMin.x, frame.uvMax.y); Add(-1f, 1f, frame.uvMin.x, frame.uvMin.y);
            Add(1f, -1f, frame.uvMax.x, frame.uvMax.y); Add(1f, 1f, frame.uvMax.x, frame.uvMin.y);
            AddQuad(artTriangles[picture], first);

            void Add(float right, float up, float u, float v)
            {
                points.Add(new Vector3(x + right * half.x, y + up * half.y, 0f));
                uvs.Add(new Vector2(u, v));
            }
        }

        private static void AddQuad(List<int> triangles, int first)
        {
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first + 3);
        }

        private int SizeOf(float size) => size > kind.Unit * 3f ? 2 : size > kind.Unit * 1.5f ? 1 : 0;

        private void Build(Chunk chunk, int column, int row)
        {
            chunk.Dirty = false;
            points.Clear(); uvs.Clear(); colours.Clear(); movingTriangles.Clear(); stillTriangles.Clear();
            int endX = Mathf.Min(Grid.WidthInCells, (column + 1) * ChunkSize), endY = Mathf.Min(Grid.HeightInCells, (row + 1) * ChunkSize);
            for (int y = row * ChunkSize; y < endY; y++)
                for (int x = column * ChunkSize; x < endX; x++)
                {
                    Node node = net.Find(Grid.XYToCell(x, y));
                    if (node != null) AddPipe(node, x + 0.5f, y + 0.5f);
                }
            chunk.HasMoving = movingTriangles.Count > 0;
            chunk.HasStill = stillTriangles.Count > 0;
            if (chunk.Mesh == null)
            {
                chunk.Mesh = new Mesh { name = "MultiPipeFlow", indexFormat = IndexFormat.UInt32 };
                chunk.Mesh.MarkDynamic();
            }
            chunk.Mesh.Clear();
            if (points.Count == 0) return;
            chunk.Mesh.SetVertices(points);
            chunk.Mesh.SetUVs(0, uvs);
            chunk.Mesh.SetColors(colours);
            chunk.Mesh.subMeshCount = 2;
            chunk.Mesh.SetTriangles(movingTriangles, 0);
            chunk.Mesh.SetTriangles(stillTriangles, 1);
        }

        private void AddPipe(Node node, float x, float y)
        {
            int arms = 0;
            for (int arm = 0; arm < 4; arm++)
                if (net.Find(Neighbour(node.Cell, arm)) != null) arms |= 1 << arm;
            if (arms == 0) return;
            float width = Widths[SizeOf(node.Size)];
            // Only a straight piece is without a junction box in the middle.
            float start = arms == 3 || arms == 12 ? 0f
                : 46f * (1f + (width - 1f) * 0.75f) * (kind.Type == ConduitType.Gas ? 1.12f : 1f) + 4f;
            for (int channel = 0; channel < Network.Channels; channel++)
            {
                int element = net.Element(node, channel);
                if (element == 0) continue;
                Color32 colour = ElementLoader.FindElementByHash((SimHashes)element).substance.conduitColour;
                colour.a = 255;
                float lane = (channel - 1.5f) * Lane * width - width;
                for (int arm = 0; arm < 4; arm++)
                {
                    if ((arms & 1 << arm) == 0) continue;
                    int level = node.Level(channel, arm);
                    // The drops pass under the clamp.
                    AddLane(x, y, arm, lane, start, ClampStart, width, level, colour);
                    AddLane(x, y, arm, lane, ClampEnd, Border, width, level, colour);
                }
            }
        }

        /// <summary>Same order as the neighbours of the network: left, right, above, below.</summary>
        private static int Neighbour(int cell, int arm) =>
            arm == 0 ? Grid.CellLeft(cell) : arm == 1 ? Grid.CellRight(cell) : arm == 2 ? Grid.CellAbove(cell) : Grid.CellBelow(cell);

        private static void AddLane(float x, float y, int arm, float lane, float from, float to, float width, int level, Color32 colour)
        {
            if (from >= to) return;
            const float unit = 1f / 200f;
            bool flat = arm < 2;
            float sign = arm == 1 || arm == 2 ? 1f : -1f;
            float a = from * unit * sign, b = to * unit * sign, half = 6.5f * width * unit;
            // Level is positive away from the middle of the cell; the picture always glides towards higher u.
            float direction = level < 0 ? -sign : sign;
            // One picture per cell, and the rows of the picture have one, two and three drops.
            float bottom = (level == 0 ? 1 : System.Math.Abs(level) - 1) * 0.25f, top = bottom + 0.25f;
            int first = points.Count;
            // In the art the lanes go from top to bottom, and from left to right.
            float side = flat ? -lane * unit : lane * unit;
            Add(a, -half, bottom); Add(a, half, top); Add(b, -half, bottom); Add(b, half, top);
            AddQuad(level == 0 ? stillTriangles : movingTriangles, first);

            void Add(float along, float across, float v)
            {
                points.Add(flat ? new Vector3(x + along, y + side + across, 0f) : new Vector3(x + side + across, y + along, 0f));
                uvs.Add(new Vector2((along + 0.5f) * direction, v));
                colours.Add(colour);
            }
        }

        private static void MakeMaterials()
        {
            const int width = 128, rowHeight = 16, rows = 4;
            picture = new Texture2D(width, rowHeight * rows, TextureFormat.RGBA32, true)
            {
                name = "MultiPipeDrops", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * rowHeight * rows];
            for (int row = 0; row < rows; row++)
                for (int py = 0; py < rowHeight; py++)
                    for (int px = 0; px < width; px++)
                    {
                        // The picture repeats, so the unused last row lies next to the first one. Its upper half is the same as
                        // that row, so nothing else shows along the edge when the picture is small.
                        int drops = row == rows - 1 && py >= rowHeight / 2 ? 1 : row + 1;
                        float spacing = (float)width / drops;
                        float dx = Mathf.Abs(Mathf.Repeat(px + 0.5f, spacing) - spacing / 2f), dy = Mathf.Abs(py + 0.5f - rowHeight / 2f);
                        // A light capsule with a dark rim; the colour of the contents is multiplied on.
                        float edge = 7f - new Vector2(Mathf.Max(0f, dx - 6f), dy).magnitude;
                        byte light = (byte)Mathf.Lerp(20f, 255f, edge - 1.5f);
                        pixels[(row * rowHeight + py) * width + px] = new Color32(light, light, light, (byte)(255f * Mathf.Clamp01(edge)));
                    }
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            glide = new MaterialPropertyBlock();
            part = new MaterialPropertyBlock();
            moving = MakeMaterial(picture);
            still = MakeMaterial(picture);
            hovered = MakeMaterial(picture);
            selected = MakeMaterial(picture);
            hovered.SetVector("_TextureSampleAdd", new Vector4(1f, 1f, 1f, 0f));
            selected.SetVector("_TextureSampleAdd", new Vector4(1f, 1f, 1f, 0f));
            square = new Mesh
            {
                name = "MultiPipeHighlight",
                vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, -1f), new Vector3(1f, 1f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f) },
                colors32 = new[] { White, White, White, White },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
        }

        private static Material MakeMaterial(Texture2D texture)
        {
            var material = new Material(Canvas.GetDefaultCanvasMaterial().shader) { mainTexture = texture, renderQueue = RenderQueues.WorldTransparent };
            // The overlays use alpha to decide what is lit, so leave the alpha of the pipe alone.
            material.SetInt("_ColorMask", (int)(ColorWriteMask.Red | ColorWriteMask.Green | ColorWriteMask.Blue));
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            return material;
        }
    }

    /// <summary>Draws the drops when the game draws the contents of its own pipes.</summary>
    [HarmonyPatch(typeof(ConduitFlowVisualizer), nameof(ConduitFlowVisualizer.Render))]
    public static class DrawFlowPatch
    {
        public static void Postfix(ConduitFlow ___flowManager) => PipeWorld.Draw(___flowManager);
    }
}
