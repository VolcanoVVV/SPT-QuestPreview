using System;
using System.IO;
using ObjectsPreview.Integrations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ObjectsPreview.UI
{
    // Built on the UI thread on first use. Only sprites owned by this mod are cached.
    internal static class ObjectiveButtonIcons
    {
        private static Sprite _pin;
        private static Sprite _eye;
        private static Sprite _hoverFrame;
#if IL2CPP
        private static Sprite _starOutline;
        private static Sprite _starFilled;

        internal static Sprite Star(bool filled)
        {
            ref Sprite cached = ref (filled ? ref _starFilled : ref _starOutline);
            if (cached != null) return cached;
            const int size = 80;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double u = (2 * x + 1d) / size - 1;
                double v = (2 * y + 1d) / size - 1 - .07;
                // Fold the five identical arms onto the top point. A dark rim
                // keeps both variants legible over bright item art.
                double a = Math.IEEERemainder(Math.Atan2(u, v), 2 * Math.PI / 5);
                double edge = Math.Sqrt(u*u + v*v) * (Math.Cos(a) + 2.36 * Math.Abs(Math.Sin(a)));
                pixels[y * size + x] = edge > 1.03 ? Color.clear :
                    edge > .86 || (!filled && edge < .57) ? new Color(.065f,.07f,.07f,.94f) : Color.white;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            try
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                texture.SetPixels(pixels);
                texture.Apply(true, true);
                return cached = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }
#endif

        internal static Color PinTint => new Color(0.18f, 1f, 0.06f, 1f);
        internal static Color EyeTint => new Color(1f, 0.83f, 0.42f, 1f);
        internal static Sprite Pin => _pin != null ? _pin : (_pin = Create(true));
        internal static Sprite Eye => _eye != null ? _eye : (_eye = Create(false));
        internal static Sprite HoverFrame => _hoverFrame != null ? _hoverFrame : (_hoverFrame = CreateHoverFrame());

        // One shared alpha mask keeps the border thin without four overlapping UI Outline quads.
        private static Sprite CreateHoverFrame()
        {
            const int size = ObjectiveButtonLayout.HitSize;
            var pixels = new Color[size * size];
            var border = new Color(1f, 1f, 1f, 0.50f);
            var fill = new Color(1f, 1f, 1f, 0.12f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = x == 0 || y == 0 || x == size - 1 || y == size - 1 ? border : fill;

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        private static Texture2D LoadMarker()
        {
            Texture2D texture = null;
            try
            {
                // Dynamic Maps supplies a white mask with a black outline. Tint the Image,
                // never modify the source asset or include it in the distribution.
                string path = DynamicMapsBridge.QuestMarkerPath;
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (texture.LoadImage(bytes)) return texture;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Using built-in map pin: " + ex.Message);
            }
            if (texture != null) Object.Destroy(texture);
            return null;
        }

        private static Sprite Create(bool pin)
        {
            Texture2D texture = pin ? LoadMarker() : null;
            try
            {
                if (texture == null)
                {
                    const int size = 96;
                    var pixels = new Color[size * size];
                    Color clear = Color.clear, black = Color.black, white = Color.white;
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (2 * x + 1f) / size - 1f;
                        float v = (2 * y + 1f) / size - 1f;
                        int mask = pin ? PinMask(u, v) : EyeMask(u, v);
                        pixels[y * size + x] = mask < 0 ? clear : mask == 0 ? black : white;
                    }
                    texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
                    texture.SetPixels(pixels);
                    texture.Apply(true, true);
                }
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f);
            }
            catch
            {
                if (texture != null) Object.Destroy(texture);
                throw;
            }
        }

        // Vector masks in [-1, 1]. Negative is transparent, zero is ink, one is tinted.
        internal static int EyeMask(float x, float y)
        {
            float lid = Math.Abs(y) + 0.49f;
            float edge = x * x + lid * lid;
            if (edge > 1.15f) return -1;
            if (edge > 0.91f) return 0;
            float radius = x * x + y * y;
            if (radius > 0.132f) return 1;
            float dx = x + 0.105f, dy = y - 0.105f;
            return dx * dx + dy * dy < 0.009f ? 1 : 0;
        }

        internal static int PinMask(float x, float y)
        {
            float dy = y - 0.32f;
            float radius = x * x + dy * dy;
            // A circular head joined to two tangent lines at the tip.
            if (y >= 0.04f ? radius > 0.36f : Math.Abs(x) > 0.546f * (y + 0.93f)) return -1;
            if (radius < 0.046f) return 0;
            return (y >= 0.10f ? radius < 0.2209f : Math.Abs(x) < 0.546f * (y + 0.66f)) ? 1 : 0;
        }

        internal static void Shutdown()
        {
            Release(ref _pin);
            Release(ref _eye);
            Release(ref _hoverFrame);
#if IL2CPP
            Release(ref _starOutline);
            Release(ref _starFilled);
#endif
        }

        private static void Release(ref Sprite sprite)
        {
            if (sprite == null) return;
            Texture2D texture = sprite.texture;
            Object.Destroy(sprite);
            if (texture != null) Object.Destroy(texture);
            sprite = null;
        }
    }
}
