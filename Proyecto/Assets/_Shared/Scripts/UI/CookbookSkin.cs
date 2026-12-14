// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Flat dark IMGUI skin shared by every demo panel and the in-demo navigation: rounded buttons with a clear
    ///     selected state, checkboxes, thin sliders and scrollbars. Call <c>GUI.skin = CookbookSkin.Get(scale)</c>
    ///     at the start of OnGUI, before building any style from <c>GUI.skin</c>.
    /// </summary>
    public static class CookbookSkin
    {
        public static readonly Color Accent = new Color32(110, 205, 165, 255);
        public static readonly Color Text = new Color32(222, 227, 238, 255);
        public static readonly Color MutedText = new Color32(150, 158, 176, 255);

        static readonly Color Button = new Color32(42, 48, 68, 255);
        static readonly Color ButtonHover = new Color32(56, 64, 90, 255);
        static readonly Color ButtonPressed = new Color32(70, 80, 112, 255);
        static readonly Color Selected = new Color32(36, 92, 74, 255);
        static readonly Color SelectedHover = new Color32(44, 110, 88, 255);
        static readonly Color Track = new Color32(52, 58, 80, 255);

        static readonly Dictionary<int, GUISkin> skins = new Dictionary<int, GUISkin>();

        public static GUISkin Get(float scale)
        {
            int key = Mathf.RoundToInt(scale * 100f);
            if (skins.TryGetValue(key, out var cached) && cached != null) return cached;

            var skin = Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            int S(float v) => Mathf.Max(1, Mathf.RoundToInt(v * scale));

            // Buttons (also used by Toolbar and SelectionGrid: "on" is the selected option)
            int radius = S(5);
            var button = new GUIStyle(skin.button)
            {
                fontSize = S(14),
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(radius + 1, radius + 1, radius + 1, radius + 1),
                padding = new RectOffset(S(8), S(8), S(7), S(7)),
                margin = new RectOffset(S(2), S(2), S(3), S(3)),
                overflow = new RectOffset(0, 0, 0, 0),
            };
            Set(button.normal, UIShapes.RoundedRect(radius, Button), Text);
            Set(button.hover, UIShapes.RoundedRect(radius, ButtonHover), Color.white);
            Set(button.active, UIShapes.RoundedRect(radius, ButtonPressed), Color.white);
            Set(button.focused, UIShapes.RoundedRect(radius, Button), Text);
            Set(button.onNormal, UIShapes.RoundedRect(radius, Selected), Color.white);
            Set(button.onHover, UIShapes.RoundedRect(radius, SelectedHover), Color.white);
            Set(button.onActive, UIShapes.RoundedRect(radius, SelectedHover), Color.white);
            Set(button.onFocused, UIShapes.RoundedRect(radius, Selected), Color.white);
            skin.button = button;

            // Checkbox: the box sits in the top-left corner slice, the text after it
            int box = S(16);
            var toggle = new GUIStyle(skin.toggle)
            {
                fontSize = S(15),
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                border = new RectOffset(box, 0, box, 0),
                padding = new RectOffset(box + S(8), 0, S(0), S(2)),
                margin = new RectOffset(S(2), S(2), S(5), S(5)),
                overflow = new RectOffset(0, 0, -S(1), 0),
                imagePosition = ImagePosition.TextOnly,
            };
            var off = BoxTexture(box, false, scale);
            var on = BoxTexture(box, true, scale);
            Set(toggle.normal, off, Text);
            Set(toggle.hover, off, Color.white);
            Set(toggle.active, off, Color.white);
            Set(toggle.focused, off, Text);
            Set(toggle.onNormal, on, Text);
            Set(toggle.onHover, on, Color.white);
            Set(toggle.onActive, on, Color.white);
            Set(toggle.onFocused, on, Text);
            skin.toggle = toggle;

            // Slider: thin track, round accent thumb
            int thumb = S(16);
            var track = TrackTexture(thumb, S(4));
            skin.horizontalSlider = new GUIStyle(skin.horizontalSlider)
            {
                border = new RectOffset(S(3), S(3), 0, 0),
                fixedHeight = thumb,
                margin = new RectOffset(S(4), S(4), S(4), S(8)),
                padding = new RectOffset(0, 0, 0, 0),
                overflow = new RectOffset(0, 0, 0, 0),
                normal = { background = track }, hover = { background = track }, active = { background = track }, focused = { background = track },
            };
            var thumbNormal = UIShapes.Circle(thumb, Accent, new Color(0.07f, 0.08f, 0.11f), S(2));
            var thumbHover = UIShapes.Circle(thumb, Color.white, new Color(0.07f, 0.08f, 0.11f), S(2));
            skin.horizontalSliderThumb = new GUIStyle(skin.horizontalSliderThumb)
            {
                border = new RectOffset(0, 0, 0, 0),
                fixedWidth = thumb,
                fixedHeight = thumb,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                overflow = new RectOffset(0, 0, 0, 0),
                normal = { background = thumbNormal }, hover = { background = thumbHover }, active = { background = thumbHover }, focused = { background = thumbNormal },
            };

            // Thin scrollbar without arrow buttons
            int bar = S(6);
            var barTrack = UIShapes.RoundedRect(Mathf.Max(1, bar / 2), new Color(1f, 1f, 1f, 0.05f));
            var barThumb = UIShapes.RoundedRect(Mathf.Max(1, bar / 2), new Color(1f, 1f, 1f, 0.28f));
            skin.verticalScrollbar = new GUIStyle(skin.verticalScrollbar)
            {
                fixedWidth = bar,
                border = new RectOffset(bar / 2, bar / 2, bar / 2, bar / 2),
                margin = new RectOffset(S(4), 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { background = barTrack },
            };
            skin.verticalScrollbarThumb = new GUIStyle(skin.verticalScrollbarThumb)
            {
                fixedWidth = bar,
                border = new RectOffset(bar / 2, bar / 2, bar / 2, bar / 2),
                normal = { background = barThumb },
            };
            skin.verticalScrollbarUpButton = new GUIStyle { fixedHeight = 0, fixedWidth = 0 };
            skin.verticalScrollbarDownButton = new GUIStyle { fixedHeight = 0, fixedWidth = 0 };

            skin.label = new GUIStyle(skin.label) { fontSize = S(15), normal = { textColor = Text } };

            return skins[key] = skin;
        }

        /// <summary> Dark rounded panel with <paramref name="padding"/> pixels inside, for the demo and help panels </summary>
        public static GUIStyle PanelStyle(float scale, int padding)
        {
            int radius = Mathf.Max(2, Mathf.RoundToInt(10 * scale));
            return new GUIStyle
            {
                padding = new RectOffset(padding, padding, padding, padding),
                margin = new RectOffset(0, 0, 0, 0),
                border = new RectOffset(radius, radius, radius, radius),
                normal = { background = UIShapes.RoundedRect(radius, new Color(0.07f, 0.078f, 0.11f, 0.92f)) },
            };
        }

        static void Set(GUIStyleState state, Texture2D background, Color textColor)
        {
            state.background = background;
            state.textColor = textColor;
        }

        static Texture2D TrackTexture(int height, int thickness)
        {
            // A thin rounded band in the middle of a transparent texture as tall as the thumb
            var band = UIShapes.RoundedRect(Mathf.Max(1, thickness / 2), Track);
            int width = band.width;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            int offset = (height - band.height) / 2;
            for (int y = 0; y < band.height; y++)
            for (int x = 0; x < width; x++)
                if (y + offset >= 0 && y + offset < height) pixels[(y + offset) * width + x] = band.GetPixel(x, y);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static Texture2D BoxTexture(int size, bool on, float scale)
        {
            // One extra transparent column and row: the style stretches those, so only the box is drawn
            int full = size + 1;
            var texture = new Texture2D(full, full, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var pixels = new Color[full * full];
            float radius = size * 0.22f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Rounded square: filled accent when on, dark with a light border when off
                float px = Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                float py = Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                float d = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - d);
                Color c = on ? Accent : (d > -1.5f * scale ? new Color(0.55f, 0.6f, 0.7f) : new Color(0.12f, 0.13f, 0.18f));
                // Check mark when on
                if (on)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float mark = Mathf.Min(Segment(p, new Vector2(0.24f, 0.52f), new Vector2(0.43f, 0.32f)),
                                           Segment(p, new Vector2(0.43f, 0.32f), new Vector2(0.78f, 0.7f)));
                    if (mark * size < 1.3f * scale) c = new Color(0.07f, 0.08f, 0.11f);
                }
                // Texture rows go bottom to top: the box takes the top rows so it sits in the top-left slice
                pixels[(y + 1) * full + x] = new Color(c.r, c.g, c.b, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
