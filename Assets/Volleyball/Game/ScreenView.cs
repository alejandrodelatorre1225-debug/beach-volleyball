using UnityEngine;
using UnityEngine.UI;
using Volleyball.Screens;

namespace Volleyball.Game
{
    /// <summary>Draws menus and the pause screen with Unity's UI, and sizes them to fit any window.</summary>
    public class ScreenView : ISurface
    {
        const float Width = 1920, Height = 1080;
        const int SpriteCorner = 32;

        readonly GameObject canvas;
        readonly RectTransform page;
        readonly Font font;
        readonly Sprite rounded;
        readonly TextGenerator measurer = new TextGenerator();

        public ScreenView(Transform parent)
        {
            canvas = new GameObject("Menus", typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(parent, false);
            var c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 100;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(canvas.transform, false);
            page.sizeDelta = new Vector2(Width, Height);

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rounded = RoundedSprite();
            canvas.SetActive(false);
        }

        public void Hide() => canvas.SetActive(false);

        public void Show(IScreen screen)
        {
            canvas.SetActive(true);
            for (int i = page.childCount - 1; i >= 0; i--)
            {
                GameObject old = page.GetChild(i).gameObject;
                old.SetActive(false);
                Object.Destroy(old);
            }
            screen.Draw(this);
        }

        /// <summary>Turns a mouse position into the screen's own 1920 by 1080 space.</summary>
        public Vector2 ToPage(Vector2 mouse)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(page, mouse, null, out Vector2 local);
            return new Vector2(local.x + Width / 2, Height / 2 - local.y);
        }

        public void Box(float x, float y, float width, float height, float corner, Tint color)
        {
            var image = Place<Image>("Box", x, y, width, height);
            image.color = ToColor(color);
            image.raycastTarget = false;
            if (corner <= 0) return;
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = SpriteCorner / corner;
        }

        public void Text(string text, float x, float y, float width, float height, int size, bool bold, Align align, Tint color)
        {
            var label = Place<Text>("Text", x, y, width, height);
            label.text = text;
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align == Align.Left ? TextAnchor.MiddleLeft : align == Align.Center ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = ToColor(color);
            label.raycastTarget = false;
        }

        public void Picture(string name, float x, float y, float width, float height, Tint tint)
        {
            var image = Place<RawImage>("Picture", x, y, width, height);
            image.texture = Resources.Load<Texture2D>("Menu/" + name);
            image.color = ToColor(tint);
            image.raycastTarget = false;
        }

        public float Measure(string text, int size, bool bold)
        {
            var settings = new TextGenerationSettings
            {
                font = font,
                fontSize = size,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                scaleFactor = 1,
                lineSpacing = 1,
                color = Color.white,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(Width, Height)
            };
            return measurer.GetPreferredWidth(text, settings);
        }

        T Place<T>(string name, float x, float y, float width, float height) where T : Component
        {
            var item = new GameObject(name, typeof(RectTransform));
            var rect = item.GetComponent<RectTransform>();
            rect.SetParent(page, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return item.AddComponent<T>();
        }

        static Color ToColor(Tint t) => new Color(t.R, t.G, t.B, t.A);

        /// <summary>A white square with round corners that stretches without distorting them.</summary>
        static Sprite RoundedSprite()
        {
            const int size = SpriteCorner * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - size / 2f) - 1);
                float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - size / 2f) - 1);
                float edge = Mathf.Clamp01(SpriteCorner - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(edge * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var border = new Vector4(SpriteCorner, SpriteCorner, SpriteCorner, SpriteCorner);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }
    }
}
