using UnityEngine;
using UnityEngine.UI;

namespace Isyarat
{
    /// <summary>Helpers to build world-space text panels (used by the scene builder).</summary>
    public static class WorldUI
    {
        public const float PixelsPerMetre = 1000f;

        public static Font DefaultFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>
        /// A world-space canvas with one Text. The canvas faces along its parent's +z, so it reads correctly
        /// when the viewer looks along +z (put the parent so that +z points away from the viewer).
        /// </summary>
        public static Text CreateText(Transform parent, string name, Vector3 localPosition, Vector2 sizeMetres,
            int fontSize, TextAnchor anchor, Color color, string text, Color? background = null, FontStyle style = FontStyle.Normal)
        {
            var canvasGo = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = sizeMetres * PixelsPerMetre;
            rt.localPosition = localPosition;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one / PixelsPerMetre;

            if (background.HasValue)
            {
                var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(canvasGo.transform, false);
                Stretch((RectTransform)bg.transform, 0f);
                bg.GetComponent<Image>().color = background.Value;
            }

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)textGo.transform, fontSize * 0.4f);
            var t = textGo.GetComponent<Text>();
            t.font = DefaultFont;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        static void Stretch(RectTransform rt, float margin)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margin, margin);
            rt.offsetMax = new Vector2(-margin, -margin);
        }
    }
}
