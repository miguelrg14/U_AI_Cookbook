// Miguel Rodríguez Gallego
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AICookbook.Shared;

namespace AICookbook.Menu
{
    /// <summary>
    ///     Demo selection menu, built at runtime from <see cref="DemoCatalog"/>:
    ///     <list type="bullet">
    ///         <item>on the left, the demos grouped by what their technique is for (moving, deciding...)</item>
    ///         <item>on the right, a preview of the demo under the mouse (or chosen with the arrow keys): a screenshot,
    ///               what it shows, what to watch and a Play button</item>
    ///     </list>
    ///     Clicking a demo (or Enter) plays it. In narrow windows only the list is shown.
    ///     Adding a demo only requires a new entry in the catalog and the scene in Build Profiles.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        static readonly Color Background = new Color32(14, 16, 23, 255);
        static readonly Color PanelColor = new Color32(24, 28, 40, 255);
        static readonly Color RowCurrent = new Color32(30, 36, 52, 255);
        static readonly Color TextColor = new Color32(232, 236, 244, 255);
        static readonly Color MutedText = new Color32(150, 158, 178, 255);
        static readonly Color Accent = new Color32(110, 205, 165, 255);

        /// <summary> Demo shown when coming back from a demo, so the menu opens where the user left it </summary>
        static string lastScene;

        // Reference canvas pixels (1920x1080)
        const float WideLayoutMinWidth = 1250f;
        const float RowHeight = 48f;

        RectTransform canvasRect, left, detail;
        ScrollRect listScroll;
        RectTransform listContent;
        Vector2 lastCanvasSize;
        bool wide;

        readonly List<Row> rows = new List<Row>();
        Row current;

        // Detail panel
        RawImage previewImage;
        AspectRatioFitter previewFitter;
        Image previewPlaceholder;
        TextMeshProUGUI placeholderText, detailTag, detailTitle, detailDescription, watchHeader, watchText;
        LayoutElement previewLayout;

        class Row
        {
            public DemoInfo Demo;
            public string Category;
            public Button Button;
            public RectTransform Rect;
            public Image CurrentBackground, Bar;
            public TextMeshProUGUI Title;
        }

        public static Color CategoryColor(string category) => category switch
        {
            "Moving" => new Color32(96, 190, 235, 255),
            "Deciding" => new Color32(110, 205, 165, 255),
            "Searching & learning" => new Color32(240, 186, 90, 255),
            _ => new Color32(184, 146, 236, 255),
        };

        void Awake()
        {
            // Demos can leave these changed (e.g. genetic algorithm speed-up, free camera)
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            EnsureEventSystem();
            BuildUI();
        }

        void Start()
        {
            var first = rows.Find(r => r.Demo.Scene == lastScene) ?? rows[0];
            Select(first);
            EventSystem.current.SetSelectedGameObject(first.Button.gameObject);
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        /// <summary>
        ///     Re-fits the layout whenever the window (and so the canvas) changes size
        /// </summary>
        void Update()
        {
            if (canvasRect == null) return;
            Vector2 size = canvasRect.rect.size;
            if (size == lastCanvasSize) return;
            lastCanvasSize = size;
            Relayout(size);
        }

        // ---------------------------------------------------------------- building

        void BuildUI()
        {
            var canvasGO = new GameObject("MenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)canvasGO.transform;

            Stretch(CreateImage("Background", canvasRect, Background).rectTransform);

            left = NewRect("List", canvasRect);
            BuildList(left);

            detail = NewRect("Detail", canvasRect);
            BuildDetail(detail);

            Relayout(canvasRect.rect.size);
        }

        void BuildList(RectTransform parent)
        {
            var column = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 6;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            var title = CreateText(parent, "AI Cookbook", 60, FontStyles.Bold, Color.white);
            title.characterSpacing = -1;
            CreateText(parent, "Interactive demos of game AI techniques, built in Unity", 23, FontStyles.Normal, MutedText);
            CreateText(parent, "Miguel Rodríguez Gallego", 20, FontStyles.Bold, Accent);
            Spacer(parent, 14);

            // Scrolls only when the list does not fit
            var scrollGO = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(LayoutElement));
            scrollGO.transform.SetParent(parent, false);
            scrollGO.GetComponent<LayoutElement>().flexibleHeight = 1;
            listScroll = scrollGO.GetComponent<ScrollRect>();
            listScroll.horizontal = false;
            listScroll.movementType = ScrollRect.MovementType.Clamped;
            listScroll.scrollSensitivity = 40;

            var viewport = NewRect("Viewport", scrollGO.transform);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear; // receives the mouse wheel
            listScroll.viewport = viewport;

            listContent = NewRect("Content", viewport);
            listContent.anchorMin = new Vector2(0, 1);
            listContent.anchorMax = new Vector2(1, 1);
            listContent.pivot = new Vector2(0.5f, 1);
            listContent.offsetMin = listContent.offsetMax = Vector2.zero;
            var contentLayout = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 4;
            contentLayout.padding = new RectOffset(0, 12, 0, 8);
            contentLayout.childControlWidth = contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            listScroll.content = listContent;

            foreach (string category in DemoCatalog.Categories)
            {
                bool any = false;
                foreach (var demo in DemoCatalog.Demos)
                {
                    if (DemoCatalog.CategoryOf(demo) != category) continue;
                    if (!any) CategoryHeader(listContent, category, rows.Count == 0);
                    any = true;
                    rows.Add(CreateRow(listContent, demo, category));
                }
            }

            // Arrow keys move through the list only
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i - 1 + rows.Count) % rows.Count].Button,
                    selectOnDown = rows[(i + 1) % rows.Count].Button,
                };
            }

        }

        void CategoryHeader(Transform parent, string category, bool first)
        {
            if (!first) Spacer(parent, 12);
            string color = ColorUtility.ToHtmlStringRGB(CategoryColor(category));
            string muted = ColorUtility.ToHtmlStringRGB(MutedText);
            var header = CreateText(parent, $"<color=#{color}><b><cspace=1.5>{category.ToUpperInvariant()}</cspace></b></color>    <color=#{muted}>{DemoCatalog.CategoryBlurb(category)}</color>", 15, FontStyles.Normal, MutedText);
            header.textWrappingMode = TextWrappingModes.NoWrap;
            header.overflowMode = TextOverflowModes.Ellipsis;
            header.gameObject.AddComponent<LayoutElement>().minHeight = 28;
        }

        Row CreateRow(Transform parent, DemoInfo demo, string category)
        {
            var go = new GameObject(demo.Scene, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = RowHeight;
            var rect = (RectTransform)go.transform;

            var row = new Row { Demo = demo, Category = category, Rect = rect };

            // Background of the demo being previewed, and the hover / press tint on top of it
            row.CurrentBackground = CreateImage("Current", rect, RowCurrent);
            row.CurrentBackground.sprite = UIShapes.RoundedSprite(8);
            row.CurrentBackground.type = Image.Type.Sliced;
            Stretch(row.CurrentBackground.rectTransform);

            var hover = CreateImage("Hover", rect, Color.white);
            hover.sprite = UIShapes.RoundedSprite(8);
            hover.type = Image.Type.Sliced;
            hover.raycastTarget = true;
            Stretch(hover.rectTransform);
            row.Button = go.AddComponent<Button>();
            row.Button.targetGraphic = hover;
            var colors = row.Button.colors;
            colors.normalColor = new Color(1, 1, 1, 0f);
            colors.highlightedColor = new Color(1, 1, 1, 0.04f);
            colors.selectedColor = new Color(1, 1, 1, 0.04f);
            colors.pressedColor = new Color(1, 1, 1, 0.1f);
            colors.fadeDuration = 0.06f;
            row.Button.colors = colors;
            string scene = demo.Scene;
            row.Button.onClick.AddListener(() => LoadDemo(scene));

            row.Bar = CreateImage("Bar", rect, CategoryColor(category));
            row.Bar.sprite = UIShapes.RoundedSprite(2);
            row.Bar.type = Image.Type.Sliced;
            var bar = row.Bar.rectTransform;
            bar.anchorMin = new Vector2(0, 0.2f);
            bar.anchorMax = new Vector2(0, 0.8f);
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchoredPosition = new Vector2(8, 0);
            bar.sizeDelta = new Vector2(4, 0);

            row.Title = CreateText(rect, demo.Technique, 23, FontStyles.Bold, TextColor);
            Stretch(row.Title.rectTransform);
            row.Title.rectTransform.offsetMin = new Vector2(26, 0);
            row.Title.alignment = TextAlignmentOptions.MidlineLeft;
            row.Title.textWrappingMode = TextWrappingModes.NoWrap;
            var scenario = CreateText(rect, ShortScenario(demo.Title), 16, FontStyles.Normal, MutedText);
            Stretch(scenario.rectTransform);
            scenario.rectTransform.offsetMin = new Vector2(280, 0);
            scenario.rectTransform.offsetMax = new Vector2(-16, 0);
            scenario.alignment = TextAlignmentOptions.MidlineRight;
            scenario.overflowMode = TextOverflowModes.Ellipsis;
            scenario.textWrappingMode = TextWrappingModes.NoWrap;

            var events = go.AddComponent<RowEvents>();
            events.OnHover = () => EventSystem.current.SetSelectedGameObject(go);
            events.OnSelected = () => { Select(row); ScrollTo(row); };
            return row;
        }

        /// <summary> Scenario without the algorithm list ("Connect Four · Minimax, ..." becomes "Connect Four") </summary>
        static string ShortScenario(string title)
        {
            int dot = title.IndexOf(" · ", System.StringComparison.Ordinal);
            return dot > 0 && !title.StartsWith("A*") ? title.Substring(0, dot) : title;
        }

        void BuildDetail(RectTransform parent)
        {
            var panel = parent.gameObject.AddComponent<Image>();
            panel.color = PanelColor;
            panel.sprite = UIShapes.RoundedSprite(14);
            panel.type = Image.Type.Sliced;

            var column = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(20, 20, 20, 32);
            column.spacing = 10;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            // Preview: screenshot of the demo (saved with F12 inside it), or a coloured placeholder
            var preview = NewRect("Preview", parent);
            previewLayout = preview.gameObject.AddComponent<LayoutElement>();
            preview.gameObject.AddComponent<RectMask2D>();
            previewPlaceholder = CreateImage("Placeholder", preview, Color.white);
            previewPlaceholder.sprite = UIShapes.RoundedSprite(10);
            previewPlaceholder.type = Image.Type.Sliced;
            Stretch(previewPlaceholder.rectTransform);
            placeholderText = CreateText(previewPlaceholder.transform, "", 64, FontStyles.Bold, new Color(1, 1, 1, 0.16f));
            placeholderText.alignment = TextAlignmentOptions.Center;
            Stretch(placeholderText.rectTransform);
            var imageGO = new GameObject("Screenshot", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            imageGO.transform.SetParent(preview, false);
            previewImage = imageGO.GetComponent<RawImage>();
            previewImage.raycastTarget = false;
            previewFitter = imageGO.GetComponent<AspectRatioFitter>();
            previewFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            // Text, indented from the panel edge
            var info = NewRect("Info", parent);
            info.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var infoLayout = info.gameObject.AddComponent<VerticalLayoutGroup>();
            infoLayout.padding = new RectOffset(16, 16, 14, 0);
            infoLayout.spacing = 8;
            infoLayout.childControlWidth = infoLayout.childControlHeight = true;
            infoLayout.childForceExpandWidth = true;
            infoLayout.childForceExpandHeight = false;

            detailTag = CreateText(info, "", 17, FontStyles.Bold, Accent);
            detailTag.characterSpacing = 4;
            detailTitle = CreateText(info, "", 50, FontStyles.Bold, Color.white);
            detailDescription = CreateText(info, "", 24, FontStyles.Normal, TextColor);
            Spacer(info, 6);
            watchHeader = CreateText(info, "WHAT TO WATCH", 15, FontStyles.Bold, Accent);
            watchHeader.characterSpacing = 6;

            // Takes the space left and cuts the text with "..." if it does not fit
            var watchArea = NewRect("WatchArea", info);
            var watchLayout = watchArea.gameObject.AddComponent<LayoutElement>();
            watchLayout.flexibleHeight = 1;
            watchLayout.minHeight = 0;
            watchText = CreateText(watchArea, "", 19, FontStyles.Normal, MutedText);
            Stretch(watchText.rectTransform);
            watchText.overflowMode = TextOverflowModes.Ellipsis;
            watchText.alignment = TextAlignmentOptions.TopLeft;

            var playRow = NewRect("PlayRow", info);
            playRow.gameObject.AddComponent<LayoutElement>().minHeight = 72;
            var play = CreateButton(playRow, "Play demo", 27, new Vector2(300, 68), Accent, new Color32(14, 30, 24, 255),
                                    () => { if (current != null) LoadDemo(current.Demo.Scene); });
            var playRect = (RectTransform)play.transform;
            playRect.anchorMin = playRect.anchorMax = playRect.pivot = new Vector2(0, 0);
            playRect.anchoredPosition = Vector2.zero;
            play.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = play.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.offsetMin = new Vector2(44, 0);
            var triangle = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            triangle.transform.SetParent(play.transform, false);
            var icon = triangle.GetComponent<RawImage>();
            icon.texture = UIShapes.PlayTriangle(64, Color.white);
            icon.color = new Color32(14, 30, 24, 255);
            icon.raycastTarget = false;
            var iconRect = (RectTransform)triangle.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0, 0.5f);
            iconRect.anchoredPosition = new Vector2(52, 0);
            iconRect.sizeDelta = new Vector2(26, 26);

            var hint = CreateText(playRow, "Click a demo or press Enter to play it.\nEsc inside a demo comes back here.", 17, FontStyles.Normal, MutedText);
            hint.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(330, 0);
            hint.rectTransform.offsetMax = new Vector2(-140, 0);

            if (Application.platform != RuntimePlatform.WebGLPlayer) // a web page can't close itself
            {
                var quit = CreateButton(playRow, "Quit", 19, new Vector2(120, 52), new Color32(40, 46, 64, 255), TextColor, Quit);
                var quitRect = (RectTransform)quit.transform;
                quitRect.anchorMin = quitRect.anchorMax = quitRect.pivot = new Vector2(1, 0);
                quitRect.anchoredPosition = new Vector2(0, 8);
                quit.navigation = new Navigation { mode = Navigation.Mode.None };
            }
        }

        // ---------------------------------------------------------------- behaviour

        void Select(Row row)
        {
            if (current == row) return;
            current = row;
            lastScene = row.Demo.Scene;

            foreach (var r in rows)
            {
                bool on = r == row;
                r.CurrentBackground.enabled = on;
                r.Bar.enabled = on;
                r.Title.color = on ? Color.white : TextColor;
            }

            var demo = row.Demo;
            Color color = CategoryColor(row.Category);
            detailTag.text = $"{row.Category.ToUpperInvariant()}  ·  {demo.Title.ToUpperInvariant()}";
            detailTag.color = color;
            watchHeader.color = color;
            detailTitle.text = demo.Technique;
            detailDescription.text = demo.Description;
            watchText.text = demo.WhatToWatch;

            var thumbnail = Resources.Load<Texture2D>($"{DemoNavigator.ThumbnailsFolder}/{demo.Scene}");
            previewImage.enabled = thumbnail != null;
            if (thumbnail != null)
            {
                previewImage.texture = thumbnail;
                previewFitter.aspectRatio = (float)thumbnail.width / thumbnail.height;
            }
            previewPlaceholder.color = Color.Lerp(PanelColor, color, 0.35f);
            placeholderText.text = demo.Technique;
        }

        /// <summary> Keeps the row chosen with the keyboard inside the visible part of the list </summary>
        void ScrollTo(Row row)
        {
            Canvas.ForceUpdateCanvases();
            float viewHeight = listScroll.viewport.rect.height;
            float contentHeight = listContent.rect.height;
            if (contentHeight <= viewHeight) return;

            float top = -row.Rect.anchoredPosition.y - row.Rect.rect.height * (1 - row.Rect.pivot.y);
            float bottom = top + row.Rect.rect.height;
            float scroll = listContent.anchoredPosition.y;
            if (top < scroll) scroll = top - 40;
            else if (bottom > scroll + viewHeight) scroll = bottom - viewHeight + 40;
            listContent.anchoredPosition = new Vector2(listContent.anchoredPosition.x, Mathf.Clamp(scroll, 0, contentHeight - viewHeight));
        }

        /// <summary> List and preview side by side, or only the list when the window is narrow </summary>
        void Relayout(Vector2 size)
        {
            float margin = Mathf.Clamp(size.x * 0.035f, 20, 72);
            float top = Mathf.Clamp(size.y * 0.06f, 20, 64);
            wide = size.x >= WideLayoutMinWidth;

            float listWidth = wide ? Mathf.Clamp(size.x * 0.33f, 460, 620) : size.x - margin * 2;
            left.anchorMin = new Vector2(0, 0);
            left.anchorMax = new Vector2(0, 1);
            left.pivot = new Vector2(0, 1);
            left.offsetMin = new Vector2(margin, margin);
            left.offsetMax = new Vector2(margin + listWidth, -top);

            detail.gameObject.SetActive(wide);
            if (!wide) return;

            float gap = 48;
            detail.anchorMin = new Vector2(0, 0);
            detail.anchorMax = new Vector2(1, 1);
            detail.offsetMin = new Vector2(margin + listWidth + gap, margin);
            detail.offsetMax = new Vector2(-margin, -top);

            // 16:9 preview, but leave at least ~45% of the panel for the text
            float width = size.x - (margin + listWidth + gap) - margin - 40;
            float height = size.y - top - margin;
            float previewHeight = Mathf.Min(width * 9f / 16f, height * 0.52f);
            previewLayout.minHeight = previewLayout.preferredHeight = previewHeight;
        }

        static void LoadDemo(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"[MainMenu] Scene '{scene}' is not in Build Profiles > Scene List.");
                return;
            }
            lastScene = scene;
            SceneManager.LoadScene(scene);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- UI helpers

        /// <summary> Forwards hover and selection of a row to the menu </summary>
        class RowEvents : MonoBehaviour, IPointerEnterHandler, ISelectHandler
        {
            public System.Action OnHover, OnSelected;
            public void OnPointerEnter(PointerEventData eventData) => OnHover?.Invoke();
            public void OnSelect(BaseEventData eventData) => OnSelected?.Invoke();
        }

        static Button CreateButton(Transform parent, string text, float size, Vector2 boxSize, Color background, Color textColor,
                                   UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = boxSize;
            var layout = go.GetComponent<LayoutElement>();
            layout.minWidth = layout.preferredWidth = boxSize.x;
            layout.minHeight = layout.preferredHeight = boxSize.y;

            var image = go.GetComponent<Image>();
            image.sprite = UIShapes.RoundedSprite(10);
            image.type = Image.Type.Sliced;
            image.color = background;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            var label = CreateText(go.transform, text, size, FontStyles.Bold, textColor);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform);
            return button;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI CreateText(Transform parent, string text, float size, FontStyles style, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.raycastTarget = false;
            return tmp;
        }

        static void Spacer(Transform parent, float height)
        {
            var go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = height;
        }


        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
