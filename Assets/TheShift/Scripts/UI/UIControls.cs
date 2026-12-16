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
        public static bool RightReleased => Mouse.current != null && Mouse.current.rightButton.wasReleasedThisFrame;
    }

    /// <summary>A wooden plaque button with distinct hover, pressed and keyboard-selected states.</summary>
    public sealed class UIButton
    {
        public readonly RectTransform Root;
        public readonly PixelText Label;
        public Action OnClick;
        /// <summary>
        /// For a setting: steps its value (+1 or -1). A click steps forward, a right click back, and Left or Right
        /// (A or D) step it while it is selected.
        /// </summary>
        public Action<int> OnStep;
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
            if (over && OnStep != null && Pointer.RightReleased)
            {
                Step(-1);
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
            if (OnStep != null)
            {
                Step(1);
                return;
            }
            AudioManager.Instance?.Play(SoundId.UiClick, 0.6f, 0.04f);
            OnClick?.Invoke();
        }

        public void Step(int direction)
        {
            if (!Interactable || OnStep == null)
            {
                return;
            }
            AudioManager.Instance?.Play(SoundId.UiClick, 0.6f, 0.04f);
            OnStep(direction);
        }
    }

    /// <summary>A vertical list of buttons driven by mouse or keyboard (arrows / W S, Enter or Space).</summary>
    public sealed class MenuList
    {
        public readonly List<UIButton> Buttons = new List<UIButton>();
        /// <summary>Off while a text field is in use, so typing W, S or Space does not move or press buttons.</summary>
        public bool KeyboardEnabled = true;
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
            var kb = KeyboardEnabled ? Keyboard.current : null;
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
            if (kb != null && _selected >= 0 && _selected < Buttons.Count && Buttons[_selected].OnStep != null)
            {
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    Buttons[_selected].Step(1);
                }
                else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    Buttons[_selected].Step(-1);
                }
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

    /// <summary>
    /// A one-line text box in the carved-stone style, for typing an address. Takes characters from the Input
    /// System's text events while attached; Backspace repeats when held, Ctrl+V pastes and Enter submits.
    /// </summary>
    public sealed class UITextField
    {
        public readonly RectTransform Root;
        public Action OnSubmit;
        public int MaxLength = 48;
        public Func<char, bool> Accepts = c => char.IsLetterOrDigit(c) || c == '.' || c == ':' || c == '-' || c == '_';

        private readonly PixelText _text;
        private readonly string _placeholder;
        private string _value = "";
        private bool _attached;
        private float _blink;
        private float _repeat;

        public string Value
        {
            get => _value;
            set => _value = value ?? "";
        }

        public UITextField(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string placeholder)
        {
            _placeholder = placeholder;
            Root = UIFactory.Rect("Text field", parent, anchor, new Vector2(0.5f, 0.5f), position, size);
            UIFactory.Panel(Root, PanelKind.Stone, Color.white);
            var textRt = UIFactory.Rect("Text", Root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 2f), new Vector2(size.x - 48f, size.y - 16f));
            _text = UIFactory.Text(textRt, "", 3f, UIArt.Cream, TextAlign.Left);
            _text.ShadowColor = new Color(0f, 0f, 0f, 0.7f);
        }

        public void Attach()
        {
            if (_attached || Keyboard.current == null)
            {
                return;
            }
            Keyboard.current.onTextInput += OnCharacter;
            _attached = true;
        }

        public void Detach()
        {
            if (!_attached)
            {
                return;
            }
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnCharacter;
            }
            _attached = false;
        }

        private void OnCharacter(char c)
        {
            if (c < 32 || _value.Length >= MaxLength || !Accepts(c))
            {
                return;
            }
            _value += c;
            _blink = 0f;
        }

        public void Tick(float dt)
        {
            var kb = Keyboard.current;
            if (_attached && kb != null)
            {
                if (kb.backspaceKey.wasPressedThisFrame)
                {
                    Backspace();
                    _repeat = 0.45f;
                }
                else if (kb.backspaceKey.isPressed)
                {
                    _repeat -= dt;
                    if (_repeat <= 0f)
                    {
                        Backspace();
                        _repeat = 0.05f;
                    }
                }
                bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                if (ctrl && kb.vKey.wasPressedThisFrame)
                {
                    foreach (char c in GUIUtility.systemCopyBuffer ?? "")
                    {
                        OnCharacter(c);
                    }
                }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    OnSubmit?.Invoke();
                }
            }
            _blink += dt;
            bool caret = _attached && (_blink % 1f) < 0.55f;
            if (_value.Length == 0)
            {
                _text.Text = caret ? "_" : _placeholder;
                _text.color = caret ? UIArt.Cream : new Color(0.85f, 0.78f, 0.66f, 0.55f);
            }
            else
            {
                _text.Text = _value + (caret ? "_" : "");
                _text.color = UIArt.Cream;
            }
        }

        private void Backspace()
        {
            if (_value.Length > 0)
            {
                _value = _value.Substring(0, _value.Length - 1);
                _blink = 0f;
            }
        }
    }
}
