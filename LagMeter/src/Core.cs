using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;

namespace LagMeter
{
    /// <summary>A part of the game or of a mod that time is counted for.</summary>
    public sealed class Section
    {
        public string Name, Owner;
        /// <summary>Own time and calls: in this frame, and in all frames that count.</summary>
        public long Frame, Total, Worst;
        public int FrameCalls;
        public long Calls;
        /// <summary>Time on other threads, which does not hold up the frame.</summary>
        public long Other, FrameOther;
    }

    public sealed class Stutter
    {
        public double At, Ms;
        public bool Collected;
        public double Unmeasured;
        public List<KeyValuePair<Section, double>> Parts;
    }

    /// <summary>
    /// Counts own time: what runs inside another section is taken out of the outer one, so all sections can be added up.
    /// A section can be left by an exception without Exit; the next Exit below it, or the end of the frame, closes it.
    /// </summary>
    public sealed class Meter
    {
        public const string Game = "The game";
        public const int KeptStutters = 200, PartsPerStutter = 6;

        private sealed class Track
        {
            public Meter Meter;
            public bool Main;
            public int[] Ids = new int[64];
            public int Depth;
            public long Since;
        }

        [ThreadStatic] private static Track current;

        private readonly Func<long> clock;
        private readonly double msPerTick;
        private readonly int mainThread;
        private volatile Section[] sections = new Section[256];
        private readonly Dictionary<string, int> ids = new Dictionary<string, int>();
        private readonly List<float> frames = new List<float>();
        private long frameStart;
        private double typical;

        public int Count { get; private set; }
        public double Seconds { get; private set; }
        public int Collections { get; private set; }
        public int StutterCount { get; private set; }
        /// <summary>The longest ones, the longest first.</summary>
        public readonly List<Stutter> Stutters = new List<Stutter>();
        public int Frames => frames.Count;
        public double CostPerCallNs;

        /// <summary>Must be made on the main thread.</summary>
        public Meter(Func<long> clock, long ticksPerSecond)
        {
            this.clock = clock;
            msPerTick = 1000.0 / ticksPerSecond;
            mainThread = Thread.CurrentThread.ManagedThreadId;
        }

        public IEnumerable<Section> Sections => sections.Take(Count);

        /// <summary>The same name and owner give the same section. Only on the main thread.</summary>
        public int Add(string name, string owner)
        {
            string key = owner + "\n" + name;
            if (ids.TryGetValue(key, out int id)) return id;
            if (Count == sections.Length)
            {
                var more = new Section[Count * 2];
                sections.CopyTo(more, 0);
                sections = more;
            }
            sections[Count] = new Section { Name = name, Owner = owner };
            return ids[key] = Count++;
        }

        private Track Mine()
        {
            Track track = current;
            if (track == null || track.Meter != this)
                current = track = new Track { Meter = this, Main = Thread.CurrentThread.ManagedThreadId == mainThread };
            return track;
        }

        public void Enter(int id)
        {
            Track track = Mine();
            long now = clock();
            if (track.Depth > 0) Book(track, now);
            if (track.Depth == track.Ids.Length) Array.Resize(ref track.Ids, track.Depth * 2);
            track.Ids[track.Depth++] = id;
            track.Since = now;
            if (track.Main) sections[id].FrameCalls++;
        }

        public void Exit(int id)
        {
            Track track = Mine();
            int at = track.Depth - 1;
            while (at >= 0 && track.Ids[at] != id) at--;
            // Entered before the meter was started.
            if (at < 0) return;
            long now = clock();
            Book(track, now);
            track.Depth = at;
            track.Since = now;
        }

        private void Book(Track track, long now)
        {
            Section section = sections[track.Ids[track.Depth - 1]];
            if (track.Main) section.Frame += now - track.Since;
            else Interlocked.Add(ref section.FrameOther, now - track.Since);
        }

        /// <summary>Starts a frame without counting the time before it.</summary>
        public void Begin()
        {
            Mine().Depth = 0;
            for (int i = 0; i < Count; i++) Clear(sections[i]);
            frameStart = clock();
        }

        private static void Clear(Section section)
        {
            section.Frame = 0;
            section.FrameCalls = 0;
            Interlocked.Exchange(ref section.FrameOther, 0);
        }

        /// <summary>Ends the frame and begins the next one. Gives the length of the frame in ms.</summary>
        public double EndFrame(int collections)
        {
            Track track = Mine();
            long now = clock();
            if (track.Depth > 0) Book(track, now);
            track.Depth = 0;
            double ms = (now - frameStart) * msPerTick;
            frameStart = now;
            frames.Add((float)ms);
            Seconds += ms / 1000;
            Collections += collections;

            bool stutter = frames.Count > 10 && ms >= 50 && ms >= 2 * typical;
            typical = frames.Count == 1 ? ms : typical + (Math.Min(ms, 2 * typical) - typical) * 0.05;
            if (stutter)
            {
                StutterCount++;
                if (Stutters.Count < KeptStutters || ms > Stutters[Stutters.Count - 1].Ms) Keep(ms, collections > 0);
            }
            for (int i = 0; i < Count; i++)
            {
                Section section = sections[i];
                if (section.FrameCalls > 0)
                {
                    section.Total += section.Frame;
                    section.Calls += section.FrameCalls;
                    if (section.Frame > section.Worst) section.Worst = section.Frame;
                    section.Frame = 0;
                    section.FrameCalls = 0;
                }
                if (section.FrameOther != 0) section.Other += Interlocked.Exchange(ref section.FrameOther, 0);
            }
            return ms;
        }

        private void Keep(double ms, bool collected)
        {
            List<Section> ran = Sections.Where(s => s.Frame > 0).OrderByDescending(s => s.Frame).ToList();
            var stutter = new Stutter
            {
                At = Seconds, Ms = ms, Collected = collected, Unmeasured = Math.Max(0, ms - ran.Sum(s => s.Frame) * msPerTick),
                Parts = ran.Take(PartsPerStutter).Select(s => new KeyValuePair<Section, double>(s, s.Frame * msPerTick)).ToList()
            };
            int at = Stutters.FindIndex(s => s.Ms < ms);
            Stutters.Insert(at < 0 ? Stutters.Count : at, stutter);
            if (Stutters.Count > KeptStutters) Stutters.RemoveAt(KeptStutters);
        }

        public double PerFrame(long ticks) => frames.Count == 0 ? 0 : ticks * msPerTick / frames.Count;
        public double Ms(long ticks) => ticks * msPerTick;
        public double Average => frames.Count == 0 ? 0 : Seconds * 1000 / frames.Count;
        public double Unmeasured => Math.Max(0, Average - PerFrame(Sections.Sum(s => s.Total)));
        public double Cost => frames.Count == 0 ? 0 : Sections.Sum(s => s.Calls) * CostPerCallNs / 1e6 / frames.Count;

        /// <summary>The length that this share of the frames stays under.</summary>
        public double Percentile(double share)
        {
            if (frames.Count == 0) return 0;
            List<float> sorted = frames.OrderBy(f => f).ToList();
            return sorted[Math.Min(sorted.Count - 1, (int)(share * sorted.Count))];
        }

        public List<KeyValuePair<string, double>> ByOwner() => Sections.GroupBy(s => s.Owner)
            .Select(g => new KeyValuePair<string, double>(g.Key, PerFrame(g.Sum(s => s.Total)))).OrderByDescending(p => p.Value).ToList();

        /// <summary>What took the most time in each stutter, and how often.</summary>
        public List<KeyValuePair<string, int>> Causes() => Stutters.GroupBy(Cause)
            .Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).OrderByDescending(p => p.Value).ToList();

        public static string Cause(Stutter stutter)
        {
            if (stutter.Parts.Count > 0 && stutter.Parts[0].Value >= stutter.Unmeasured) return Label(stutter.Parts[0].Key);
            return stutter.Collected ? "Not measured, while memory was cleaned up" : "Not measured (drawing, interface, waiting)";
        }

        public static string Label(Section section) => section.Owner == Game ? section.Name : section.Owner + ": " + section.Name;
    }

    public static class Report
    {
        private static string N(double value, string format = "0.00") => value.ToString(format, CultureInfo.InvariantCulture);

        public static string Write(Meter meter, string heading)
        {
            var text = new StringBuilder();
            void Line(string line = "") => text.AppendLine(line);
            Line("LAG METER");
            Line(heading);
            Line();
            Line($"Measured {N(meter.Seconds, "0")} s, {meter.Frames} frames, {N(meter.Average > 0 ? 1000 / meter.Average : 0, "0.0")} frames per second on average");
            Line($"Frame: average {N(meter.Average)} ms, half are under {N(meter.Percentile(0.5))}, 99 % under {N(meter.Percentile(0.99))}, longest {N(meter.Percentile(1))}");
            Line($"Stutters: {meter.StutterCount}. Memory cleaned up: {meter.Collections} times");
            Line($"Not measured: {N(meter.Unmeasured)} ms per frame (drawing, interface, cleaning of memory, waiting for the screen)");
            Line($"The meter itself: about {N(meter.Cost)} ms per frame, spread over the lines below");
            Line();
            Line("WHAT TOOK THE MOST TIME IN THE STUTTERS");
            foreach (KeyValuePair<string, int> cause in meter.Causes().Take(20)) Line($"{cause.Value,6} x  {cause.Key}");
            Line();
            Line("PER MOD (ms per frame)");
            foreach (KeyValuePair<string, double> owner in meter.ByOwner().Where(o => o.Value >= 0.0005)) Line($"{N(owner.Value, "0.000"),9}  {owner.Key}");
            Line();
            Line("PER PART (own time)");
            Line("ms/frame   longest  calls/frame  part");
            foreach (Section s in meter.Sections.Where(s => s.Calls > 0).OrderByDescending(s => s.Total).Take(120))
                Line($"{N(meter.PerFrame(s.Total), "0.000"),8} {N(meter.Ms(s.Worst)),9} {N((double)s.Calls / Math.Max(1, meter.Frames), "0.0"),12}  {Meter.Label(s)}");
            List<Section> other = meter.Sections.Where(s => s.Other > 0).OrderByDescending(s => s.Other).Take(20).ToList();
            if (other.Count > 0)
            {
                Line();
                Line("ON OTHER THREADS (ms per frame)");
                foreach (Section s in other) Line($"{N(meter.PerFrame(s.Other), "0.000"),8}  {Meter.Label(s)}");
            }
            Line();
            Line("THE LONGEST STUTTERS");
            foreach (Stutter s in meter.Stutters.Take(50))
            {
                Line($"{N(s.Ms, "0"),6} ms at {N(s.At, "0.0")} s{(s.Collected ? ", memory was cleaned up" : "")}, not measured {N(s.Unmeasured, "0")} ms");
                foreach (KeyValuePair<Section, double> part in s.Parts.Where(p => p.Value >= 1)) Line($"{N(part.Value, "0.0"),12} ms  {Meter.Label(part.Key)}");
            }
            return text.ToString();
        }
    }
}
