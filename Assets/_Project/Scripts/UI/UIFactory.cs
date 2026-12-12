using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Inanna.UI
{
    /// <summary>Monta interfaces por código (HUD, inventário, tela de morte) com TextMeshPro e sprites gerados.</summary>
    public static class UIFactory
    {
        public static readonly Color Gold = new(0.86f, 0.72f, 0.45f, 1f);
        public static readonly Color Panel = new(0.055f, 0.065f, 0.09f, 0.94f);
        public static readonly Color MutedText = new(0.68f, 0.72f, 0.78f, 1f);

        static Sprite _white;
        static Sprite _circle;
        static readonly Dictionary<int, Sprite> Rings = new();

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        public static Image Image(RectTransform rect, Color color, Sprite sprite = null)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite ? sprite : WhiteSprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image FilledImage(RectTransform rect, Color color, Sprite sprite, Image.FillMethod method, int origin)
        {
            Image image = Image(rect, color, sprite);
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = method;
            image.fillOrigin = origin;
            image.fillAmount = 1f;
            return image;
        }

        public static TextMeshProUGUI Text(RectTransform rect, string value, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset) text.font = TMP_Settings.defaultFontAsset;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size, UnityAction onClick)
        {
            RectTransform rect = Rect(name, parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            Image background = Image(rect, new Color(0.12f, 0.1f, 0.08f, 0.95f));
            background.raycastTarget = true;
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.4f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.7f, 0.55f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            Text(Stretch("Label", rect), label, 30f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            return button;
        }

        public static Sprite WhiteSprite
        {
            get
            {
                if (_white) return _white;
                Texture2D texture = Texture2D.whiteTexture;
                return _white = Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }

        public static Sprite Circle => _circle ? _circle : (_circle = RadialSprite("Circle", 0f));

        /// <summary>Anel com espessura relativa ao raio (0 a 1).</summary>
        public static Sprite Ring(float thickness)
        {
            int key = Mathf.RoundToInt(thickness * 1000f);
            if (Rings.TryGetValue(key, out Sprite cached) && cached) return cached;
            return Rings[key] = RadialSprite("Ring", Mathf.Clamp01(1f - thickness));
        }

        static Sprite RadialSprite(string name, float innerRadius)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float inner = innerRadius * (half - 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float alpha = Mathf.Clamp01(half - 1f - distance);
                    if (innerRadius > 0f) alpha = Mathf.Min(alpha, Mathf.Clamp01(distance - inner));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static void EnsureEventSystem()
        {
            var eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (!eventSystem)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                return;
            }
            if (eventSystem.GetComponent<InputSystemUIInputModule>()) return;
            var old = eventSystem.GetComponent<BaseInputModule>();
            if (old) Object.Destroy(old);
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }
}
