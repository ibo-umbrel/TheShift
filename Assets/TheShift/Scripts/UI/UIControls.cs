using System;
using System.Collections.Generic;
using TheShift.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheShift.UI
{
    /// <summary>Helpers for building the code-made interface.</summary>
    public static class UIFactory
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

        public static Image Image(RectTransform rt, Sprite sprite, Color color, bool tiled = true)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                img.type = tiled ? UnityEngine.UI.Image.Type.Tiled : UnityEngine.UI.Image.Type.Sliced;
            }
            img.pixelsPerUnitMultiplier = 1f / UIArt.Scale;
            return img;
        }

        /// <summary>Gives a rect a panel painted at its exact size.</summary>
        public static Image Panel(RectTransform rt, PanelKind kind, Color color)
        {
            return Image(rt, UIArt.Panel(kind, rt.sizeDelta), color);
        }

        public static PixelText Text(RectTransform rt, string text, float pixelSize, Color color, TextAlign align, bool bold = false)
        {
            var t = rt.gameObject.AddComponent<PixelText>();
            t.Text = text;
            t.PixelSize = pixelSize;
            t.color = color;
            t.Align = align;
            t.Bold = bold;
            t.raycastTarget = false;
            return t;
        }

        public static PixelText Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, float pixelSize, Color color, TextAlign align, bool bold = false)
        {
            var rt = Rect(name, parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            return Text(rt, text, pixelSize, color, align, bold);
        }
    }

    /// <summary>Screen-space pointer state shared by menus (the UI does not use the EventSystem).</summary>
    public static class Pointer
    {
        public static Vector2 Position => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static bool Down => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool Released => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
        public static bool Pressed => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }

    /// <summary>A wooden plaque button with distinct hover, pressed and keyboard-selected states.</summary>
    public sealed class UIButton
    {
        public readonly RectTransform Root;
        public readonly PixelText Label;
        public Action OnClick;
        public bool Selected;
        public bool Interactable = true;

        private readonly Image _image;
        private readonly Sprite _normal;
        private readonly Sprite _hoverSprite;
        private readonly Sprite _pressedSprite;
        private bool _hover;
        private bool _pressed;
        private float _scale = 1f;

        public UIButton(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, float textSize = 3f)
        {
            Root = UIFactory.Rect("Button " + text, parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            _normal = UIArt.Panel(PanelKind.Plank, size);
            _hoverSprite = UIArt.Panel(PanelKind.PlankHover, size);
            _pressedSprite = UIArt.Panel(PanelKind.PlankPressed, size);
            _image = UIFactory.Image(Root, _normal, Color.white, false);
            var labelRt = UIFactory.Stretch("Label", Root);
            Label = UIFactory.Text(labelRt, text, textSize, UIArt.Cream, TextAlign.Center, true);
            Label.ShadowColor = new Color(0.12f, 0.06f, 0.02f, 0.85f);
        }

        public bool Contains(Vector2 screen)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(Root, screen, null);
        }

        /// <summary>Returns true when the pointer is over the button this frame.</summary>
        public bool Tick(float dt, bool pointerActive)
        {
            bool over = Interactable && pointerActive && Contains(Pointer.Position);
            if (over && !_hover)
            {
                AudioManager.Instance?.Play(SoundId.UiHover, 0.35f, 0.04f);
            }
            _hover = over;
            if (over && Pointer.Pressed)
            {
                _pressed = true;
            }
            if (_pressed && Pointer.Released)
            {
                _pressed = false;
                if (over)
                {
                    Activate();
                }
            }
            if (!Pointer.Down)
            {
                _pressed = false;
            }
            bool lit = _hover || Selected;
            _image.sprite = _pressed && over ? _pressedSprite : (lit ? _hoverSprite : _normal);
            _image.color = Interactable ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.8f);
            Label.color = lit ? new Color(1f, 0.96f, 0.86f) : new Color(0.93f, 0.86f, 0.72f);
            float target = _pressed && over ? 0.97f : (lit ? 1.04f : 1f);
            _scale = Mathf.Lerp(_scale, target, 1f - Mathf.Exp(-18f * dt));
            Root.localScale = Vector3.one * _scale;
            Label.rectTransform.anchoredPosition = _pressed && over ? new Vector2(0, -3f) : Vector2.zero;
            return over;
        }

        public void Activate()
        {
            if (!Interactable)
            {
                return;
            }
            AudioManager.Instance?.Play(SoundId.UiClick, 0.6f, 0.04f);
            OnClick?.Invoke();
        }
    }

    /// <summary>A vertical list of buttons driven by mouse or keyboard (arrows / W S, Enter or Space).</summary>
    public sealed class MenuList
    {
        public readonly List<UIButton> Buttons = new List<UIButton>();
        private int _selected = -1;
        private Vector2 _lastPointer;

        public void Add(UIButton button)
        {
            Buttons.Add(button);
        }

        public void Tick(float dt)
        {
            Vector2 pointer = Pointer.Position;
            bool pointerMoved = (pointer - _lastPointer).sqrMagnitude > 1f || Pointer.Pressed;
            _lastPointer = pointer;
            var kb = Keyboard.current;
            if (kb != null)
            {
                int dir = 0;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                {
                    dir = 1;
                }
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                {
                    dir = -1;
                }
                if (dir != 0 && Buttons.Count > 0)
                {
                    int start = _selected < 0 ? (dir > 0 ? -1 : 0) : _selected;
                    for (int i = 0; i < Buttons.Count; i++)
                    {
                        start = (start + dir + Buttons.Count) % Buttons.Count;
                        if (Buttons[start].Interactable && Buttons[start].Root.gameObject.activeInHierarchy)
                        {
                            break;
                        }
                    }
                    _selected = start;
                    AudioManager.Instance?.Play(SoundId.UiHover, 0.35f, 0.04f);
                }
            }
            for (int i = 0; i < Buttons.Count; i++)
            {
                if (!Buttons[i].Root.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (Buttons[i].Tick(dt, true) && pointerMoved)
                {
                    _selected = i;
                }
            }
            for (int i = 0; i < Buttons.Count; i++)
            {
                Buttons[i].Selected = i == _selected;
            }
            if (kb != null && _selected >= 0 && _selected < Buttons.Count && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                Buttons[_selected].Activate();
            }
        }

        public void SelectFirst()
        {
            _selected = 0;
        }
    }
}
