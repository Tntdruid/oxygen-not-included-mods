using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StorageNetwork
{
    /// <summary>The window of a Network Monitor: one line per item, scrolled with the wheel.</summary>
    public class MonitorScreen : KScreen
    {
        private const string Key = "Tntdruid.StorageNetwork.Monitor.";
        private const int Lines = 18, Notch = 3;
        private const float Width = 500f, TitleHeight = 24f, HeadHeight = 22f, LineHeight = 22f, Edge = 4f, Interval = 1f;
        private const float IconX = 26f, IconY = 2f, IconSize = 18f;
        private const float Height = TitleHeight + HeadHeight + Lines * LineHeight + Edge;
        private static readonly Color32 Back = new Color32(48, 52, 67, 255), Bar = new Color32(127, 61, 94, 255), Dark = new Color32(90, 43, 66, 255),
            Head = new Color32(62, 67, 87, 255), Even = new Color32(54, 59, 76, 255), Box = new Color32(30, 33, 43, 255), Bell = new Color32(255, 176, 60, 255),
            White = new Color32(235, 235, 235, 255), Grey = new Color32(150, 155, 170, 255), Good = new Color32(130, 220, 130, 255), Bad = new Color32(255, 130, 110, 255);

        private static MonitorScreen instance;

        private sealed class Line
        {
            public GameObject Root;
            public Image Warn, Icon;
            public TextMeshProUGUI Name, Stock, Change, Left;
            public Tag Tag;
        }

        private enum Order { Name, Stock, Change, Left }

        private readonly List<Line> lines = new List<Line>();
        private readonly Dictionary<Order, TextMeshProUGUI> heads = new Dictionary<Order, TextMeshProUGUI>();
        private readonly Dictionary<TextMeshProUGUI, string> written = new Dictionary<TextMeshProUGUI, string>();
        private RectTransform window, thumb;
        private TextMeshProUGUI title;
        private CanvasGroup group;
        private NetworkMonitor monitor;
        private List<Tag> kinds = new List<Tag>();
        private Order order = Order.Left;
        private bool reversed;
        private int first;
        private float next;

        /// <summary>Opens the window on this monitor, or with toggle closes it when it is open there.</summary>
        public static void Show(NetworkMonitor monitor, bool toggle)
        {
            if (instance == null)
            {
                if (GameScreenManager.Instance == null) return;
                var go = new GameObject("StorageNetworkMonitor", typeof(RectTransform));
                go.SetActive(false);
                go.transform.SetParent(GameScreenManager.Instance.ssOverlayCanvas.transform, false);
                go.layer = go.transform.parent.gameObject.layer;
                // First, so the game's own windows lie on top of it.
                go.transform.SetAsFirstSibling();
                instance = go.AddComponent<MonitorScreen>();
                instance.Build();
                go.SetActive(true);
                instance.Activate();
            }
            instance.monitor = toggle && instance.monitor == monitor ? null : monitor;
            instance.first = 0;
            instance.next = 0f;
        }

        private static RectTransform Child(Transform parent, string name, params System.Type[] parts)
        {
            var go = new GameObject(name, parts);
            var rect = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            // The camera of the UI only draws the UI layer.
            go.layer = parent.gameObject.layer;
            return rect;
        }

        /// <summary>Measured from the top left corner of its parent.</summary>
        private static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image Block(Transform parent, float x, float y, float width, float height, Color32 colour, params System.Type[] parts)
        {
            RectTransform rect = Place(Child(parent, "Block", new[] { typeof(RectTransform), typeof(Image) }.Concat(parts).ToArray()), x, y, width, height);
            var image = rect.GetComponent<Image>();
            image.color = colour;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, float x, float y, float width, float height, TextAlignmentOptions alignment)
        {
            RectTransform rect = Place(Child(parent, "Label", typeof(RectTransform)), x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Localization.FontAsset != null) label.font = Localization.FontAsset;
            label.fontSize = 13f;
            label.alignment = alignment;
            label.color = White;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        /// <summary>
        /// Writes the text, and ends it with dots when it is too long. The text can do that itself, but the game does not use it,
        /// and then it can be missing in the game of some players.
        /// </summary>
        private void Write(TextMeshProUGUI label, string text)
        {
            if (written.TryGetValue(label, out string before) && before == text) return;
            written[label] = text;
            float width = label.rectTransform.sizeDelta.x;
            if (Fits(text)) return;
            int fits = 0, over = text.Length;
            while (over - fits > 1)
            {
                int middle = (fits + over) / 2;
                if (Fits(Shortened(middle))) fits = middle;
                else over = middle;
            }
            label.text = Shortened(fits);

            string Shortened(int length) => text.Substring(0, length) + "...";

            bool Fits(string part)
            {
                label.text = part;
                return label.GetPreferredValues().x <= width;
            }
        }

        private void Build()
        {
            window = (RectTransform)transform;
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(0f, 1f);
            window.sizeDelta = new Vector2(Width, Height);
            group = gameObject.AddComponent<CanvasGroup>();
            gameObject.AddComponent<Image>().color = Back;

            Image bar = Block(window, 0f, 0f, Width, TitleHeight, Bar, typeof(MonitorTitle));
            bar.GetComponent<MonitorTitle>().Owner = this;
            title = Label(bar.transform, 8f, 0f, Width - TitleHeight - 12f, TitleHeight, TextAlignmentOptions.Left);
            Image close = Block(bar.transform, Width - TitleHeight, 0f, TitleHeight, TitleHeight, Dark, typeof(Button));
            close.GetComponent<Button>().onClick.AddListener(() => monitor = null);
            Label(close.transform, 0f, 0f, TitleHeight, TitleHeight, TextAlignmentOptions.Center).text = "X";

            Image head = Block(window, 0f, TitleHeight, Width, HeadHeight, Head);
            Label(head.transform, 6f, 0f, 40f, HeadHeight, TextAlignmentOptions.Left).text = ModStrings.ColumnWarn;
            AddHead(head.transform, Order.Name, 48f, 172f, TextAlignmentOptions.Left);
            AddHead(head.transform, Order.Stock, 222f, 88f, TextAlignmentOptions.Right);
            AddHead(head.transform, Order.Change, 312f, 88f, TextAlignmentOptions.Right);
            AddHead(head.transform, Order.Left, 402f, 84f, TextAlignmentOptions.Right);

            for (int i = 0; i < Lines; i++) lines.Add(AddLine(i));
            thumb = (RectTransform)Block(window, Width - 5f, 0f, 4f, 10f, Grey).transform;
            thumb.GetComponent<Image>().raycastTarget = false;

            Vector2 full = ScreenSize;
            MoveTo(new Vector2(KPlayerPrefs.GetFloat(Key + "X", 320f), KPlayerPrefs.GetFloat(Key + "Y", (Height - full.y) / 2f)));
        }

        private void AddHead(Transform parent, Order column, float x, float width, TextAlignmentOptions alignment)
        {
            Image area = Block(parent, x, 0f, width, HeadHeight, Head, typeof(Button));
            area.GetComponent<Button>().onClick.AddListener(() =>
            {
                reversed = order == column && !reversed;
                order = column;
                first = 0;
                next = 0f;
            });
            heads[column] = Label(area.transform, 0f, 0f, width, HeadHeight, alignment);
        }

        private Line AddLine(int index)
        {
            Image back = Block(window, 0f, TitleHeight + HeadHeight + index * LineHeight, Width - 6f, LineHeight, index % 2 == 0 ? Back : Even, typeof(Button));
            Transform root = back.transform;
            var line = new Line
            {
                Root = back.gameObject,
                Warn = Block(root, 8f, 4f, 14f, 14f, Box),
                Icon = Block(root, IconX, IconY, IconSize, IconSize, Color.white),
                Name = Label(root, 48f, 0f, 172f, LineHeight, TextAlignmentOptions.Left),
                Stock = Label(root, 222f, 0f, 88f, LineHeight, TextAlignmentOptions.Right),
                Change = Label(root, 312f, 0f, 88f, LineHeight, TextAlignmentOptions.Right),
                Left = Label(root, 402f, 0f, 84f, LineHeight, TextAlignmentOptions.Right)
            };
            line.Warn.raycastTarget = line.Icon.raycastTarget = false;
            back.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (monitor == null) return;
                monitor.ToggleWarning(line.Tag);
                Fill();
            });
            return line;
        }

        private Vector2 ScreenSize => ((RectTransform)window.parent).rect.size;

        private void MoveTo(Vector2 position)
        {
            Vector2 full = ScreenSize;
            window.anchoredPosition = new Vector2(Mathf.Max(0f, Mathf.Min(position.x, full.x - Width)), Mathf.Min(0f, Mathf.Max(position.y, Height - full.y)));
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
            KPlayerPrefs.SetFloat(Key + "Y", window.anchoredPosition.y);
            KPlayerPrefs.Save();
        }

        /// <summary>The wheel over the window scrolls it and leaves the camera alone.</summary>
        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.Consumed || !mouseOver || monitor == null) return;
            int step = e.TryConsume(Action.ZoomIn) ? -Notch : e.TryConsume(Action.ZoomOut) ? Notch : 0;
            if (step == 0) return;
            first += step;
            Fill();
        }

        public override void OnKeyUp(KButtonEvent e) { }

        private void LateUpdate()
        {
            bool visible = monitor != null && !DebugHandler.HideUI && Game.Instance != null && (ManagementMenu.Instance == null || !ManagementMenu.Instance.IsFullscreenUIActive());
            // Whether it takes the mouse always follows the alpha.
            if (group.alpha != (visible ? 1f : 0f))
            {
                group.alpha = visible ? 1f : 0f;
                group.blocksRaycasts = visible;
                if (!visible) mouseOver = false;
            }
            if (!visible || Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            Sort();
            Fill();
            MoveTo(window.anchoredPosition);
        }

        private void Sort()
        {
            monitor.Measure();
            IEnumerable<Tag> all = monitor.Kinds;
            // The first click gives what one most likely looks for: the largest stock, the fastest drop, what runs out first.
            IOrderedEnumerable<Tag> sorted = order == Order.Name ? all.OrderBy(NetworkMonitor.NameOf)
                : order == Order.Stock ? all.OrderByDescending(monitor.Amount)
                : order == Order.Change ? all.OrderBy(tag => monitor.Change(tag) ?? float.MaxValue)
                : all.OrderByDescending(monitor.Low).ThenBy(tag => monitor.Left(tag) ?? float.MaxValue);
            kinds = sorted.ThenByDescending(monitor.Amount).ThenBy(NetworkMonitor.NameOf).ToList();
            if (reversed) kinds.Reverse();
            Head(Order.Name, ModStrings.ColumnItem);
            Head(Order.Stock, ModStrings.ColumnStock);
            Head(Order.Change, ModStrings.ColumnChange);
            Head(Order.Left, ModStrings.ColumnLeft);
            Write(title, monitor.Counts ? string.Format(ModStrings.MonitorTitle, kinds.Count) : ModStrings.MonitorOffline);

            void Head(Order column, string text)
            {
                heads[column].text = text;
                heads[column].color = column == order ? Bell : White;
            }
        }

        private void Fill()
        {
            int most = Mathf.Max(0, kinds.Count - Lines);
            first = Mathf.Clamp(first, 0, most);
            thumb.gameObject.SetActive(most > 0);
            if (most > 0)
            {
                float track = Lines * LineHeight, size = Mathf.Max(20f, track * Lines / kinds.Count);
                Place(thumb, Width - 5f, TitleHeight + HeadHeight + (track - size) * first / most, 4f, size);
            }
            for (int i = 0; i < Lines; i++)
            {
                Line line = lines[i];
                bool used = first + i < kinds.Count;
                if (line.Root.activeSelf != used) line.Root.SetActive(used);
                if (used) Fill(line, kinds[first + i]);
            }
        }

        private void Fill(Line line, Tag tag)
        {
            if (line.Tag != tag)
            {
                line.Tag = tag;
                Tag pictured = tag == NetworkMonitor.Power ? new Tag(NetworkBatteryConfig.ID) : tag;
                Tuple<Sprite, Color> picture = Assets.TryGetPrefab(pictured) == null ? null : Def.GetUISprite(pictured);
                line.Icon.enabled = picture != null && picture.first != null;
                if (line.Icon.enabled)
                {
                    line.Icon.sprite = picture.first;
                    // As large as there is room for, in its own shape.
                    Vector2 shape = picture.first.rect.size;
                    float longest = Mathf.Max(shape.x, shape.y);
                    if (longest > 0f) Place(line.Icon.rectTransform, IconX, IconY, IconSize * shape.x / longest, IconSize * shape.y / longest);
                    line.Icon.color = picture.second;
                }
            }
            Write(line.Name, monitor.Title(tag));
            float amount = monitor.Amount(tag);
            float? change = monitor.Change(tag), left = monitor.Left(tag);
            bool low = monitor.Low(tag), still = !change.HasValue || Mathf.Abs(change.Value) < 0.01f;
            line.Warn.color = monitor.Warns(tag) ? Bell : Box;
            line.Name.color = low ? Bad : White;
            Write(line.Stock, NetworkMonitor.Format(tag, amount));
            Write(line.Change, !change.HasValue ? "..." : still ? "-" : (change.Value > 0f ? "+" : "-") + NetworkMonitor.Format(tag, Mathf.Abs(change.Value)));
            line.Change.color = still ? Grey : change.Value > 0f ? Good : Bad;
            Write(line.Left, amount <= Network.Epsilon ? ModStrings.UsedUp : !left.HasValue ? "-" : NetworkMonitor.Lasts(tag, left.Value));
            line.Left.color = low || amount <= Network.Epsilon ? Bad : left.HasValue ? White : Grey;
        }

        protected override void OnCleanUp()
        {
            if (instance == this) instance = null;
            base.OnCleanUp();
        }
    }

    public class MonitorTitle : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public MonitorScreen Owner;
        public void OnDrag(PointerEventData e) => Owner.Drag(e);
        public void OnEndDrag(PointerEventData e) => Owner.SavePosition();
    }
}
