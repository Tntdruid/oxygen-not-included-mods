using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Minimap
{
    /// <summary>The window: a title bar to move it by, and the map below.</summary>
    public class MinimapScreen : KScreen
    {
        private const string Key = "Tntdruid.Minimap.";
        private const float DefaultSize = 300f, Border = 2f;
        // Time to paint per frame. A new planetoid gets more, so its map is there at once.
        private const double PaintMs = 0.25, FirstPaintMs = 2;
        private const float PauseBetweenSweeps = 0.5f, PauseWhenPaused = 2f, DupeInterval = 0.1f;
        private const int SweepsBeforeForget = 120;

        private static MinimapScreen instance;
        private static readonly System.Func<long> Clock = Stopwatch.GetTimestamp;

        private RectTransform window, mapRect;
        private RawImage picture;
        private Markers markers;
        private TextMeshProUGUI title, foldLabel;
        private CanvasGroup group;
        private Texture2D texture;
        private Painter painter;
        private CellColors colors;
        private MapArea area;
        private int worldId = -1;
        private bool shown, folded, drawn = true;
        private float size, nextSweep, nextDupes;
        private Vector2 screen;

        public MapArea Area => area;

        public static void Create()
        {
            if (instance != null || GameScreenManager.Instance == null) return;
            var go = new GameObject("Minimap", typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(GameScreenManager.Instance.ssOverlayCanvas.transform, false);
            go.layer = go.transform.parent.gameObject.layer;
            // First, so every other window lies on top of it.
            go.transform.SetAsFirstSibling();
            instance = go.AddComponent<MinimapScreen>();
            instance.Build();
            go.SetActive(true);
            instance.Activate();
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

        private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        private static TextMeshProUGUI Label(RectTransform parent, TextAlignmentOptions alignment)
        {
            RectTransform rect = Child(parent, "Label", typeof(RectTransform));
            Stretch(rect, 6, 0, 2, 0);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Localization.FontAsset != null) label.font = Localization.FontAsset;
            label.fontSize = 13; label.alignment = alignment; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        private void Build()
        {
            size = KPlayerPrefs.GetFloat(Key + "Size", DefaultSize);
            shown = KPlayerPrefs.GetInt(Key + "Shown", 1) == 1;
            folded = KPlayerPrefs.GetInt(Key + "Folded", 0) == 1;

            window = (RectTransform)transform;
            window.anchorMin = window.anchorMax = window.pivot = Vector2.zero;
            group = gameObject.AddComponent<CanvasGroup>();
            gameObject.AddComponent<Image>().color = new Color32(48, 52, 67, 255);

            RectTransform bar = Child(window, "Title", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(TitleBar));
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = bar.pivot = Vector2.one;
            bar.offsetMin = new Vector2(0, -Layout.TitleHeight); bar.offsetMax = Vector2.zero;
            bar.GetComponent<Image>().color = new Color32(127, 61, 94, 255);
            bar.GetComponent<TitleBar>().Owner = this;
            title = Label(bar, TextAlignmentOptions.Left);
            title.rectTransform.offsetMax = new Vector2(-Layout.TitleHeight, 0);

            RectTransform fold = Child(bar, "Fold", typeof(RectTransform), typeof(Image), typeof(Button));
            fold.anchorMin = new Vector2(1, 0); fold.anchorMax = Vector2.one; fold.pivot = new Vector2(1, 0.5f);
            fold.sizeDelta = new Vector2(Layout.TitleHeight, 0);
            fold.GetComponent<Image>().color = new Color32(90, 43, 66, 255);
            fold.GetComponent<Button>().onClick.AddListener(() => { folded = !folded; Save(); Arrange(true); });
            foldLabel = Label(fold, TextAlignmentOptions.Center);
            Stretch(foldLabel.rectTransform, 0, 0, 0, 0);

            mapRect = Child(window, "Map", typeof(RectTransform), typeof(RawImage), typeof(MapClicks));
            Stretch(mapRect, Border, Border, Border, Layout.TitleHeight);
            picture = mapRect.GetComponent<RawImage>();
            mapRect.GetComponent<MapClicks>().Owner = this;

            // Own canvas: when the camera or a duplicant moves, only these few shapes are rebuilt, not the game's UI.
            RectTransform top = Child(mapRect, "Markers", typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(Markers));
            Stretch(top, 0, 0, 0, 0);
            markers = top.GetComponent<Markers>();
            markers.raycastTarget = false;
        }

        private void Save()
        {
            KPlayerPrefs.SetFloat(Key + "Size", size);
            KPlayerPrefs.SetInt(Key + "Shown", shown ? 1 : 0);
            KPlayerPrefs.SetInt(Key + "Folded", folded ? 1 : 0);
            KPlayerPrefs.Save();
        }

        private Vector2 ScreenSize => ((RectTransform)window.parent).rect.size;

        private void Arrange(bool keepTop)
        {
            if (painter == null) return;
            screen = ScreenSize;
            float oldTop = window.anchoredPosition.y + window.sizeDelta.y;
            Layout.Fit(area.Width, area.Height, size, screen.x - 2 * Border, screen.y - Border, out float width, out float height);
            window.sizeDelta = new Vector2(width + 2 * Border, Layout.TitleHeight + (folded ? 0 : height + Border));
            mapRect.gameObject.SetActive(!folded);
            foldLabel.text = folded ? "+" : "-";
            float y = keepTop ? oldTop - window.sizeDelta.y : window.anchoredPosition.y;
            MoveTo(new Vector2(window.anchoredPosition.x, y));
            texture.filterMode = width * window.lossyScale.x >= area.Width * 2 ? FilterMode.Point : FilterMode.Bilinear;
        }

        private void MoveTo(Vector2 position)
        {
            Vector2 full = ScreenSize;
            window.anchoredPosition = new Vector2(Layout.Keep(position.x, window.sizeDelta.x, full.x), Layout.Keep(position.y, window.sizeDelta.y, full.y));
        }

        public void Drag(PointerEventData e)
        {
            var parent = (RectTransform)window.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out Vector2 now)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position - e.delta, e.pressEventCamera, out Vector2 before))
                MoveTo(window.anchoredPosition + now - before);
        }

        /// <summary>Saved from the top left corner, which stays put when the size of the planetoid differs.</summary>
        public void SavePosition()
        {
            KPlayerPrefs.SetFloat(Key + "X", window.anchoredPosition.x);
            KPlayerPrefs.SetFloat(Key + "Top", window.anchoredPosition.y + window.sizeDelta.y);
            KPlayerPrefs.Save();
        }

        public void LookAt(PointerEventData e)
        {
            if (CameraController.Instance == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRect, e.position, e.pressEventCamera, out Vector2 point)) return;
            Rect rect = mapRect.rect;
            CameraController.Instance.SnapTo(new Vector3(area.ToWorldX((point.x - rect.xMin) / rect.width), area.ToWorldY((point.y - rect.yMin) / rect.height)));
        }

        /// <summary>The wheel over the window changes its size and leaves the camera alone.</summary>
        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.Consumed || !mouseOver || !shown) return;
            float factor = e.TryConsume(Action.ZoomIn) ? 1.1f : e.TryConsume(Action.ZoomOut) ? 1 / 1.1f : 1f;
            if (factor == 1f || folded) return;
            size = Mathf.Clamp(size * factor, Layout.MinSize, Layout.MaxSize);
            Save();
            Arrange(true);
        }

        public override void OnKeyUp(KButtonEvent e) { }

        private static bool Typing()
        {
            GameObject selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            return selected != null && (selected.GetComponent<TMP_InputField>() != null || selected.GetComponent<InputField>() != null);
        }

        private void LateUpdate()
        {
            if (Input.GetKeyDown(KeyCode.M) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !Typing())
            {
                shown = !shown;
                mouseOver = false;
                Save();
            }
            bool visible = shown && !DebugHandler.HideUI && Game.Instance != null && ClusterManager.Instance?.activeWorld != null
                && (ManagementMenu.Instance == null || !ManagementMenu.Instance.IsFullscreenUIActive());
            if (drawn != visible)
            {
                drawn = visible;
                group.alpha = visible ? 1 : 0;
                group.blocksRaycasts = visible;
            }
            // Nothing below runs while the map is hidden.
            if (!visible) return;

            if (ClusterManager.Instance.activeWorldId != worldId) Open(ClusterManager.Instance.activeWorld);
            else if (ScreenSize != screen) Arrange(true);
            if (folded) return;

            PaintSome();
            if (Time.unscaledTime >= nextDupes)
            {
                nextDupes = Time.unscaledTime + DupeInterval;
                markers.SetDupes(area, worldId);
            }
            markers.SetView(area.ToMap(CameraView()));
        }

        private void Open(WorldContainer world)
        {
            bool first = painter == null;
            worldId = world.id;
            area = new MapArea(world.WorldOffset.x, world.WorldOffset.y, world.Width, world.Height - world.HiddenYOffset);
            colors = new CellColors(worldId, area);
            painter = new Painter(area.Width, area.Height, CellColors.Unknown, colors.At);
            if (texture != null) Destroy(texture);
            texture = new Texture2D(area.Width, area.Height, TextureFormat.RGBA32, false) { name = "Minimap", wrapMode = TextureWrapMode.Clamp };
            Upload();
            picture.texture = texture;
            nextSweep = 0;
            nextDupes = 0;
            ClusterGridEntity entity = world.GetComponent<ClusterGridEntity>();
            title.text = entity != null ? entity.Name : "Minimap";
            Arrange(!first);
            if (!first) return;
            float x = KPlayerPrefs.GetFloat(Key + "X", 12f);
            float top = KPlayerPrefs.GetFloat(Key + "Top", (screen.y + window.sizeDelta.y) / 2);
            MoveTo(new Vector2(x, top - window.sizeDelta.y));
        }

        private void Upload()
        {
            // The way the game fills its own textures. SetPixelData is missing in the game of some players.
            GCHandle pixels = GCHandle.Alloc(painter.Pixels, GCHandleType.Pinned);
            try { texture.LoadRawTextureData(pixels.AddrOfPinnedObject(), painter.Pixels.Length * sizeof(uint)); }
            finally { pixels.Free(); }
            texture.Apply();
        }

        private void PaintSome()
        {
            if (!painter.InSweep && Time.unscaledTime < nextSweep) return;
            int sweeps = painter.Sweeps;
            double ms = sweeps == 0 ? FirstPaintMs : PaintMs;
            if (painter.Step((long)(ms * Stopwatch.Frequency / 1000), Clock)) Upload();
            if (painter.Sweeps == sweeps) return;
            bool paused = SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused;
            nextSweep = Time.unscaledTime + (paused ? PauseWhenPaused : PauseBetweenSweeps);
            if (painter.Sweeps % SweepsBeforeForget == 0) colors.Forget();
        }

        private static Box CameraView()
        {
            Camera camera = Camera.main;
            if (camera == null) return default;
            Vector3 low = OnGround(camera.ViewportPointToRay(Vector3.zero)), high = OnGround(camera.ViewportPointToRay(Vector3.one));
            return new Box(low.x, low.y, high.x, high.y);
        }

        private static Vector3 OnGround(Ray ray) => ray.GetPoint(Mathf.Abs(ray.origin.z / ray.direction.z));

        protected override void OnCleanUp()
        {
            if (texture != null) Destroy(texture);
            if (instance == this) instance = null;
            base.OnCleanUp();
        }
    }

    public class TitleBar : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public MinimapScreen Owner;
        public void OnDrag(PointerEventData e) => Owner.Drag(e);
        public void OnEndDrag(PointerEventData e) => Owner.SavePosition();
    }

    public class MapClicks : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public MinimapScreen Owner;
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Owner.LookAt(e); }
        public void OnDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Owner.LookAt(e); }
    }

    /// <summary>The frame of the camera and a dot per duplicant, drawn as one mesh.</summary>
    public class Markers : MaskableGraphic
    {
        private const float Line = 1.5f, Dot = 2.5f;
        private static readonly Color32 Frame = new Color32(255, 255, 255, 230), Dupe = new Color32(255, 235, 60, 255), Edge = new Color32(0, 0, 0, 255);
        private readonly List<Vector2> dupes = new List<Vector2>();
        private Box view;

        public void SetView(Box box)
        {
            if (box.X0 == view.X0 && box.Y0 == view.Y0 && box.X1 == view.X1 && box.Y1 == view.Y1) return;
            view = box;
            SetVerticesDirty();
        }

        public void SetDupes(MapArea area, int worldId)
        {
            int count = 0;
            bool moved = false;
            List<MinionIdentity> all = Components.LiveMinionIdentities.Items;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                Vector3 position = all[i].transform.position;
                int cell = Grid.PosToCell(position);
                if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId) continue;
                var point = new Vector2(area.ToMapX(position.x), area.ToMapY(position.y + 0.5f));
                if (count == dupes.Count) { dupes.Add(point); moved = true; }
                else if (dupes[count] != point) { dupes[count] = point; moved = true; }
                count++;
            }
            if (count < dupes.Count) { dupes.RemoveRange(count, dupes.Count - count); moved = true; }
            if (moved) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            foreach (Vector2 dupe in dupes)
            {
                float x = rect.xMin + dupe.x * rect.width, y = rect.yMin + dupe.y * rect.height;
                Quad(mesh, x - Dot - 1, y - Dot - 1, x + Dot + 1, y + Dot + 1, Edge);
                Quad(mesh, x - Dot, y - Dot, x + Dot, y + Dot, Dupe);
            }
            if (view.Empty) return;
            float x0 = rect.xMin + view.X0 * rect.width, x1 = rect.xMin + view.X1 * rect.width;
            float y0 = rect.yMin + view.Y0 * rect.height, y1 = rect.yMin + view.Y1 * rect.height;
            Quad(mesh, x0, y0, x1, y0 + Line, Frame);
            Quad(mesh, x0, y1 - Line, x1, y1, Frame);
            Quad(mesh, x0, y0, x0 + Line, y1, Frame);
            Quad(mesh, x1 - Line, y0, x1, y1, Frame);
        }

        private static UIVertex Corner(float x, float y, Color32 color)
        {
            UIVertex corner = UIVertex.simpleVert;
            corner.position = new Vector3(x, y);
            corner.color = color;
            return corner;
        }

        private static void Quad(VertexHelper mesh, float x0, float y0, float x1, float y1, Color32 color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(Corner(x0, y0, color));
            mesh.AddVert(Corner(x0, y1, color));
            mesh.AddVert(Corner(x1, y1, color));
            mesh.AddVert(Corner(x1, y0, color));
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first + 2, first + 3, first);
        }
    }
}
