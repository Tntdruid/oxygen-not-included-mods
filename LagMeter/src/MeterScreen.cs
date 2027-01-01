using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LagMeter
{
    /// <summary>The window, and the clock of the frames. Hidden and idle until Shift+L is pressed.</summary>
    public class MeterScreen : KScreen
    {
        private enum State { Idle, Preparing, Measuring, Done }

        private const string Key = "Tntdruid.LagMeter.";
        private const float Width = 470f, TitleHeight = 24f, LineHeight = 17f;
        private const int Parts = 12, Mods = 6, LongestName = 52;
        /// <summary>Frames after preparing that are not counted: the first calls are slow.</summary>
        private const int WarmUp = 30;

        private static MeterScreen instance;

        private RectTransform window;
        private CanvasGroup group;
        private TextMeshProUGUI title, names, numbers;
        private State state;
        private Meter meter;
        private int self, collections, warm;
        private bool running, focused = true;
        private float nextText;
        private double wanted, got;

        public static void Create()
        {
            if (instance != null || GameScreenManager.Instance == null) return;
            var go = new GameObject("LagMeter", typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(GameScreenManager.Instance.ssOverlayCanvas.transform, false);
            go.layer = go.transform.parent.gameObject.layer;
            instance = go.AddComponent<MeterScreen>();
            instance.Build();
            go.SetActive(true);
            instance.Activate();
        }

        private static RectTransform Child(Transform parent, string name, params Type[] parts)
        {
            var go = new GameObject(name, parts);
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            return rect;
        }

        private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        private static TextMeshProUGUI Label(RectTransform parent, TextAlignmentOptions alignment)
        {
            RectTransform rect = Child(parent, "Label", typeof(RectTransform));
            Stretch(rect, 8, 0, 8, 0);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Localization.FontAsset != null) label.font = Localization.FontAsset;
            label.fontSize = 13; label.alignment = alignment; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        private void Build()
        {
            window = (RectTransform)transform;
            window.anchorMin = window.anchorMax = window.pivot = Vector2.zero;
            group = gameObject.AddComponent<CanvasGroup>();
            gameObject.AddComponent<Image>().color = new Color32(30, 33, 43, 235);

            RectTransform bar = Child(window, "Title", typeof(RectTransform), typeof(Image), typeof(TitleBar));
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = bar.pivot = Vector2.one;
            bar.offsetMin = new Vector2(0, -TitleHeight); bar.offsetMax = Vector2.zero;
            bar.GetComponent<Image>().color = new Color32(127, 61, 94, 255);
            bar.GetComponent<TitleBar>().Owner = this;
            title = Label(bar, TextAlignmentOptions.Left);

            RectTransform close = Child(bar, "Close", typeof(RectTransform), typeof(Image), typeof(Button));
            close.anchorMin = new Vector2(1, 0); close.anchorMax = Vector2.one; close.pivot = new Vector2(1, 0.5f);
            close.sizeDelta = new Vector2(TitleHeight, 0);
            close.GetComponent<Image>().color = new Color32(90, 43, 66, 255);
            close.GetComponent<Button>().onClick.AddListener(() => { if (state == State.Measuring) Stop(); else if (state == State.Done) Show(State.Idle); });
            TextMeshProUGUI cross = Label(close, TextAlignmentOptions.Center);
            Stretch(cross.rectTransform, 0, 0, 0, 0);
            cross.text = "x";

            // Own canvas, so the text that changes does not make the game redraw its interface.
            RectTransform body = Child(window, "Body", typeof(RectTransform), typeof(Canvas));
            Stretch(body, 0, 6, 0, TitleHeight + 4);
            names = Label(body, TextAlignmentOptions.TopLeft);
            numbers = Label(body, TextAlignmentOptions.TopRight);
            Show(State.Idle);
        }

        private void Show(State now)
        {
            state = now;
            group.alpha = now == State.Idle ? 0 : 1;
            group.blocksRaycasts = now != State.Idle;
        }

        private static bool Typing()
        {
            GameObject selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            return selected != null && (selected.GetComponent<TMP_InputField>() != null || selected.GetComponent<InputField>() != null);
        }

        private static bool Paused => SpeedControlScreen.Instance == null || SpeedControlScreen.Instance.IsPaused;

        private void Update()
        {
            // First, so the frame is cut at the same place every time.
            if (state == State.Measuring) Frame();
            if (Input.GetKeyDown(KeyCode.L) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !Typing())
            {
                if (state == State.Measuring) Stop();
                else if (state != State.Preparing) Prepare();
            }
            else if (state == State.Preparing && Catalog.Prepare(25)) Measure();
            else if (state == State.Preparing) Write("Preparing " + (int)(Catalog.Progress * 100) + " %", "The game is paused while the methods get their clock.", "");
        }

        /// <summary>In the background the game runs slowly on purpose.</summary>
        private void OnApplicationFocus(bool has) => focused = has;

        private void Prepare()
        {
            if (Game.Instance == null || SpeedControlScreen.Instance == null) return;
            // Nothing should run through a method while it is changed.
            SpeedControlScreen.Instance.Pause(false);
            float savedTop = KPlayerPrefs.GetFloat(Key + "Top", -1);
            Vector2 full = ((RectTransform)window.parent).rect.size;
            window.sizeDelta = new Vector2(Width, TitleHeight + 60);
            MoveTo(new Vector2(KPlayerPrefs.GetFloat(Key + "X", (full.x - Width) / 2), (savedTop < 0 ? full.y - 120 : savedTop) - window.sizeDelta.y));
            Show(State.Preparing);
            Write("Preparing", "The game is paused while the methods get their clock.", "");
        }

        private void Measure()
        {
            meter = Catalog.NewMeter();
            self = meter.Add("this window", "Lag Meter");
            meter.CostPerCallNs = CostOfCall();
            wanted = got = 0;
            warm = WarmUp;
            running = false;
            nextText = 0;
            Show(State.Measuring);
            SpeedControlScreen.Instance.Unpause(false);
        }

        private static double CostOfCall()
        {
            const int calls = 20000;
            var test = new Meter(Stopwatch.GetTimestamp, Stopwatch.Frequency);
            int part = test.Add("test", "");
            test.Begin();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < calls; i++) { test.Enter(part); test.Exit(part); }
            return (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / calls;
        }

        private void Frame()
        {
            int now = GC.CollectionCount(0);
            if (running)
            {
                double seconds = meter.EndFrame(now - collections) / 1000;
                wanted += seconds * Time.timeScale;
                // The game never moves more than this in one frame.
                got += Mathf.Min(Time.deltaTime, 0.2f);
            }
            collections = now;
            bool run = !Paused && focused;
            if (run && warm > 0) { warm--; run = false; }
            if (run && !running) meter.Begin();
            running = run;
            Hooks.Active = run ? meter : null;
            if (Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + 1f;
            if (run) meter.Enter(self);
            Live();
            if (run) meter.Exit(self);
        }

        private static string Cut(string text) => text.Length <= LongestName ? text : text.Substring(0, LongestName - 2) + "..";

        private void Live()
        {
            var left = new StringBuilder();
            var right = new StringBuilder();
            void Line(string name, string number = "") { left.Append(Cut(name)).Append('\n'); right.Append(number).Append('\n'); }
            Line("Average frame", meter.Average.ToString("0.0") + " ms");
            Line("Not measured (drawing, waiting for the screen)", meter.Unmeasured.ToString("0.0") + " ms");
            Line("Stutters", meter.StutterCount.ToString());
            Stutter last = meter.Stutters.OrderByDescending(s => s.At).FirstOrDefault();
            Line(last == null ? "" : "Last: " + Meter.Cause(last), last == null ? "" : last.Ms.ToString("0") + " ms");
            Line("");
            Line("PARTS", "ms per frame");
            foreach (Section part in meter.Sections.OrderByDescending(s => s.Total).Take(Parts)) Line(Meter.Label(part), meter.PerFrame(part.Total).ToString("0.00"));
            Line("");
            Line("MODS", "ms per frame");
            foreach (KeyValuePair<string, double> owner in meter.ByOwner().Where(o => o.Key != Meter.Game).Take(Mods)) Line(owner.Key, owner.Value.ToString("0.00"));
            string time = ((int)meter.Seconds / 60).ToString("0") + ":" + ((int)meter.Seconds % 60).ToString("00");
            Write("Lag Meter  " + time + (running ? "" : "  (waiting: the game is paused)") + "   Shift+L stops and writes the report", left.ToString(), right.ToString());
        }

        private void Write(string heading, string left, string right)
        {
            title.text = heading;
            names.text = left;
            numbers.text = right;
            float height = TitleHeight + 14 + LineHeight * (left.Count(c => c == '\n') + 1);
            if (window.sizeDelta.y == height) return;
            float top = window.anchoredPosition.y + window.sizeDelta.y;
            window.sizeDelta = new Vector2(Width, height);
            MoveTo(new Vector2(window.anchoredPosition.x, top - height));
        }

        private void Stop()
        {
            Hooks.Active = null;
            Buckets.Forget();
            running = false;
            Show(State.Done);
            string path = Save();
            Live();
            title.text = path == null ? "Lag Meter   The report could not be written, see Player.log" : "Lag Meter   Saved: LagMeter\\" + Path.GetFileName(path);
        }

        private string Save()
        {
            try
            {
                string folder = Path.Combine(Util.RootFolder(), "LagMeter");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "report-" + System.DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".txt");
                File.WriteAllText(path, Report.Write(meter, Heading()));
                UnityEngine.Debug.Log("[LagMeter] report: " + path);
                return path;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[LagMeter] the report could not be written: " + e);
                return null;
            }
        }

        private string Heading()
        {
            int mods = Global.Instance.modManager.mods.Count(m => m.loaded_mod_data != null);
            string speed = meter.Seconds > 0 ? $"wanted {wanted / meter.Seconds:0.00}x, got {got / meter.Seconds:0.00}x" : "-";
            return $"{System.DateTime.Now:yyyy-MM-dd HH:mm}, cycle {(GameClock.Instance != null ? GameClock.Instance.GetCycle() + 1 : 0)}, "
                + $"{Components.LiveMinionIdentities.Count} duplicants, {Components.Brains.Count} brains (duplicants, critters, robots), "
                + $"{Components.Pickupables.Count} loose or stored items, {Components.BuildingCompletes.Count} buildings, {mods} mods with code\n"
                + $"Game speed: {speed}\n{Catalog.Hooked} methods measured, {Catalog.Failed} could not be";
        }

        private void MoveTo(Vector2 position)
        {
            Vector2 full = ((RectTransform)window.parent).rect.size;
            window.anchoredPosition = new Vector2(Mathf.Clamp(position.x, 0, Mathf.Max(0, full.x - window.sizeDelta.x)),
                Mathf.Clamp(position.y, 0, Mathf.Max(0, full.y - window.sizeDelta.y)));
        }

        public void Drag(PointerEventData e)
        {
            var parent = (RectTransform)window.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out Vector2 now)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position - e.delta, e.pressEventCamera, out Vector2 before))
                MoveTo(window.anchoredPosition + now - before);
        }

        public void SavePosition()
        {
            KPlayerPrefs.SetFloat(Key + "X", window.anchoredPosition.x);
            KPlayerPrefs.SetFloat(Key + "Top", window.anchoredPosition.y + window.sizeDelta.y);
            KPlayerPrefs.Save();
        }

        public override void OnKeyDown(KButtonEvent e) { }
        public override void OnKeyUp(KButtonEvent e) { }

        protected override void OnCleanUp()
        {
            // The world is closed while measuring: keep what there is.
            if (state == State.Measuring) { Hooks.Active = null; Buckets.Forget(); Save(); }
            if (instance == this) instance = null;
            base.OnCleanUp();
        }
    }

    public class TitleBar : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public MeterScreen Owner;
        public void OnDrag(PointerEventData e) => Owner.Drag(e);
        public void OnEndDrag(PointerEventData e) => Owner.SavePosition();
    }
}
