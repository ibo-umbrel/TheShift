using Dawnreach.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Dawnreach.UI
{
    /// <summary>Small helpers for building the interface in code.</summary>
    public static class UIBuilder
    {
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(RectTransform rt, Sprite sprite, bool sliced, Color? tint = null)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f / UIArt.TexelSize;
            image.color = tint ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        public static PixelText Text(RectTransform rt, string text, int pixelSize, Color colour, PixelText.Align align = PixelText.Align.Left, bool shadow = true)
        {
            var label = rt.gameObject.AddComponent<PixelText>();
            label.Text = text;
            label.PixelSize = pixelSize;
            label.color = colour;
            label.Alignment = align;
            label.Shadow = shadow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>A sprite shown at an exact multiple of its texel size.</summary>
        public static Image PixelImage(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, float scale)
        {
            RectTransform rt = Rect(name, parent, anchor, new Vector2(0.5f, 0.5f), position, sprite.rect.size * scale);
            Image image = Image(rt, sprite, false);
            return image;
        }
    }

    /// <summary>
    /// A carved stone button with clear hover and press states, a small brass pointer when focused,
    /// and keyboard support through MenuNavigator.
    /// </summary>
    public class StoneButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private static Sprite normalSprite, hoverSprite, pressedSprite, pointerSprite;

        private Image background;
        private PixelText label;
        private Image pointer;
        private RectTransform labelRect;
        private bool hovered;
        private bool pressed;

        public System.Action Clicked;
        public bool Focused { get; set; }
        public string Label { get => label.Text; set => label.Text = value; }

        public static StoneButton Create(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size)
        {
            if (normalSprite == null)
            {
                normalSprite = UIArt.StonePlaque(0);
                hoverSprite = UIArt.StonePlaque(1);
                pressedSprite = UIArt.StonePlaque(2);
                pointerSprite = UIArt.Arrow(true);
            }
            RectTransform rt = UIBuilder.Rect("Button " + text, parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            var button = rt.gameObject.AddComponent<StoneButton>();
            button.background = UIBuilder.Image(rt, normalSprite, true);
            button.background.raycastTarget = true;
            button.labelRect = UIBuilder.Rect("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            button.label = UIBuilder.Text(button.labelRect, text, 3, UIArt.Cream, PixelText.Align.Centre);
            button.label.ShadowColor = new Color(0.1f, 0.07f, 0.05f, 0.9f);
            button.pointer = UIBuilder.PixelImage("Pointer", rt, pointerSprite, new Vector2(0f, 0.5f), new Vector2(-18f, 0f), 3f);
            button.Refresh();
            return button;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            AudioManager.Instance?.Play(Sfx.UiHover, 0.35f, 0.05f);
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            Refresh();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Activate();
        }

        public void Activate()
        {
            AudioManager.Instance?.Play(Sfx.UiPress, 0.6f, 0.03f);
            Clicked?.Invoke();
        }

        public void SetPressed(bool value)
        {
            pressed = value;
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (background == null) return;
            bool active = hovered || Focused;
            background.sprite = pressed ? pressedSprite : (active ? hoverSprite : normalSprite);
            labelRect.anchoredPosition = new Vector2(0f, pressed ? -3f : 0f);
            label.color = active ? new Color(1f, 0.93f, 0.78f) : new Color(0.93f, 0.88f, 0.8f);
            pointer.enabled = active;
        }
    }
}
