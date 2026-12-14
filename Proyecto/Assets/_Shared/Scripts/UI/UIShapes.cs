// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Small anti-aliased textures generated at runtime for the UI (rounded panels and buttons, circles, a play
    ///     triangle), so the project needs no image assets for its interface. Results are cached.
    /// </summary>
    public static class UIShapes
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<Texture2D, Sprite> textureSprites = new Dictionary<Texture2D, Sprite>();

        /// <summary>
        ///     White rounded rectangle of <paramref name="size"/> pixels, to be drawn 9-sliced with a border of
        ///     <paramref name="radius"/>. <paramref name="outline"/> &gt; 0 draws only an outline that thick.
        /// </summary>
        public static Texture2D RoundedRect(int radius, Color color, float outline = 0f)
        {
            radius = Mathf.Max(1, radius);
            string key = $"rect{radius}_{color}_{outline}";
            if (textures.TryGetValue(key, out var cached) && cached != null) return cached;

            int size = radius * 2 + 2;
            var texture = New(size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to the rounded rectangle that fills the texture
                float px = Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                float py = Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - outside);
                if (outline > 0f) alpha *= Mathf.Clamp01(outline + 0.5f + outside);
                pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return textures[key] = texture;
        }

        /// <summary> Filled circle of <paramref name="diameter"/> pixels with an optional ring of another colour </summary>
        public static Texture2D Circle(int diameter, Color fill, Color ring = default, float ringWidth = 0f)
        {
            string key = $"circle{diameter}_{fill}_{ring}_{ringWidth}";
            if (textures.TryGetValue(key, out var cached) && cached != null) return cached;

            var texture = New(diameter, diameter);
            var pixels = new Color[diameter * diameter];
            float r = diameter * 0.5f;
            for (int y = 0; y < diameter; y++)
            for (int x = 0; x < diameter; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                float alpha = Mathf.Clamp01(r - d);
                Color c = ringWidth > 0f && d > r - ringWidth ? ring : fill;
                pixels[y * diameter + x] = new Color(c.r, c.g, c.b, c.a * alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return textures[key] = texture;
        }

        /// <summary> Triangle pointing right, as on a play button </summary>
        public static Texture2D PlayTriangle(int size, Color color)
        {
            string key = $"play{size}_{color}";
            if (textures.TryGetValue(key, out var cached) && cached != null) return cached;

            var texture = New(size, size);
            var pixels = new Color[size * size];
            var a = new Vector2(size * 0.18f, size * 0.08f);
            var b = new Vector2(size * 0.18f, size * 0.92f);
            var c = new Vector2(size * 0.9f, size * 0.5f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float inside = Mathf.Min(Edge(a, b, p), Mathf.Min(Edge(b, c, p), Edge(c, a, p)));
                pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(inside + 0.5f));
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return textures[key] = texture;
        }

        /// <summary> uGUI sprite of <see cref="RoundedRect"/>, with its border set for Image.Type.Sliced </summary>
        public static Sprite RoundedSprite(int radius)
        {
            string key = $"sprite{radius}";
            if (sprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var texture = RoundedRect(radius, Color.white);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f,
                                       0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprites[key] = sprite;
        }

        /// <summary> uGUI sprite of any texture made here </summary>
        public static Sprite ToSprite(Texture2D texture)
        {
            if (textureSprites.TryGetValue(texture, out var cached) && cached != null) return cached;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return textureSprites[texture] = sprite;
        }

        /// <summary> Distance of <paramref name="p"/> to the left of the edge from <paramref name="from"/> to <paramref name="to"/> </summary>
        static float Edge(Vector2 from, Vector2 to, Vector2 p)
        {
            Vector2 d = (to - from).normalized;
            return (p.x - from.x) * -d.y + (p.y - from.y) * d.x;
        }

        static Texture2D New(int width, int height) => new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
    }
}
