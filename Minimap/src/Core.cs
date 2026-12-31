using System;

namespace Minimap
{
    /// <summary>Colours are stored the way a RGBA32 texture wants them: red in the lowest byte.</summary>
    public static class Paint
    {
        public static uint Rgb(int r, int g, int b) => (uint)(r | g << 8 | b << 16) | 0xFF000000u;

        /// <summary>Mixes two colours; share is how much of the first there is, 0 to 1.</summary>
        public static uint Mix(uint a, uint b, float share)
        {
            int Part(int shift) => (int)Math.Round((a >> shift & 255) * share + (b >> shift & 255) * (1 - share));
            return Rgb(Part(0), Part(8), Part(16));
        }
    }

    /// <summary>
    /// Repaints the map a few rows at a time. It stops when the time for this frame is used,
    /// and goes on from the same row in the next one.
    /// </summary>
    public sealed class Painter
    {
        public readonly int Width, Height;
        public readonly uint[] Pixels;
        private readonly Func<int, int, uint> colorOf;
        private int row;
        private bool changed;

        public Painter(int width, int height, uint background, Func<int, int, uint> colorOf)
        {
            Width = width; Height = height; this.colorOf = colorOf;
            Pixels = new uint[width * height];
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = background;
        }

        /// <summary>How many times the whole map has been painted.</summary>
        public int Sweeps { get; private set; }
        public bool InSweep => row > 0;

        /// <summary>
        /// Paints at least one row. True when that finished the map and a pixel changed,
        /// so the picture must be sent to the graphics card.
        /// </summary>
        public bool Step(long ticks, Func<long> clock)
        {
            long end = clock() + ticks;
            do
            {
                int start = row * Width;
                for (int x = 0; x < Width; x++)
                {
                    uint color = colorOf(x, row);
                    if (Pixels[start + x] == color) continue;
                    Pixels[start + x] = color;
                    changed = true;
                }
                if (++row < Height) continue;
                row = 0;
                Sweeps++;
                bool send = changed;
                changed = false;
                return send;
            }
            while (clock() < end);
            return false;
        }
    }

    public struct Box
    {
        public float X0, Y0, X1, Y1;
        public Box(float x0, float y0, float x1, float y1) { X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; }
        public bool Empty => X1 <= X0 || Y1 <= Y0;
    }

    /// <summary>Translates between the cells of a planetoid and places on the map (0 to 1).</summary>
    public struct MapArea
    {
        public int X, Y, Width, Height;
        public MapArea(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }

        public float ToMapX(float worldX) => (worldX - X) / Width;
        public float ToMapY(float worldY) => (worldY - Y) / Height;
        public float ToWorldX(float mapX) => X + Clamp(mapX) * Width;
        public float ToWorldY(float mapY) => Y + Clamp(mapY) * Height;

        /// <summary>What the camera sees, cut off at the edge of the map.</summary>
        public Box ToMap(Box world) => new Box(Clamp(ToMapX(world.X0)), Clamp(ToMapY(world.Y0)), Clamp(ToMapX(world.X1)), Clamp(ToMapY(world.Y1)));

        public static float Clamp(float value) => value < 0 ? 0 : value > 1 ? 1 : value;
    }

    public static class Layout
    {
        public const float MinSize = 120f, MaxSize = 1000f, TitleHeight = 22f;

        /// <summary>Size of the picture: the longest side is as asked, but the window must fit on the screen.</summary>
        public static void Fit(int cellsWide, int cellsHigh, float longest, float screenWidth, float screenHeight, out float width, out float height)
        {
            longest = Math.Max(MinSize, Math.Min(MaxSize, longest));
            float scale = longest / Math.Max(cellsWide, cellsHigh);
            scale = Math.Min(scale, Math.Min(screenWidth / cellsWide, (screenHeight - TitleHeight) / cellsHigh));
            width = cellsWide * scale;
            height = cellsHigh * scale;
        }

        /// <summary>Keeps a window inside the screen, also after a change of resolution.</summary>
        public static float Keep(float position, float size, float screen) => Math.Max(0, Math.Min(position, screen - size));
    }
}
