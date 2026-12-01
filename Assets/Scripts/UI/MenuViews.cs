using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dawnreach.UI
{
    /// <summary>Keyboard navigation for a column of stone buttons (arrows / W S, Enter or Space).</summary>
    public class MenuNavigator
    {
        private readonly List<StoneButton> buttons = new List<StoneButton>();
        private int focus = -1;

        public void Add(StoneButton button) => buttons.Add(button);

        public void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null || buttons.Count == 0) return;
            if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Move(1);
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Move(-1);
            bool confirm = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
            if (confirm)
            {
                StoneButton target = buttons[Mathf.Max(0, focus)];
                target.SetPressed(true);
                target.Activate();
                target.SetPressed(false);
            }
        }

        private void Move(int direction)
        {
            focus = focus < 0 ? 0 : (focus + direction + buttons.Count) % buttons.Count;
            for (int i = 0; i < buttons.Count; i++) buttons[i].Focused = i == focus;
            Audio.AudioManager.Instance?.Play(Audio.Sfx.UiHover, 0.35f, 0.05f);
        }
    }

    /// <summary>The title screen: carved lettering over the live world, a short promise, controls, and a way in.</summary>
    public class TitleView : MonoBehaviour
    {
        private CanvasGroup group;
        private readonly MenuNavigator navigator = new MenuNavigator();
        private StoneButton beginButton;
        private PixelText loading;
        private float shown;

        public System.Action BeginPressed;
        public System.Action SoundToggled;
        public System.Action QuitPressed;
        public bool Interactive { get; set; }
        public float TargetAlpha { get; set; } = 1f;

        public void Initialise(Transform canvas, bool allowQuit)
        {
            RectTransform root = UIBuilder.Stretch("Title", canvas);
            group = root.gameObject.AddComponent<CanvasGroup>();

            // Soft darkening on the left so the lettering and menu read over any sky.
            RectTransform shade = UIBuilder.Rect("Shade", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1080f, 2400f));
            Image shadeImage = UIBuilder.Image(shade, UIArt.HorizontalFade(new Color32(24, 14, 26, 255)), false);
            shadeImage.color = new Color(1f, 1f, 1f, 0.5f);

            Sprite lettering = UIArt.StoneLettering("Dawnreach", 5);
            RectTransform title = UIBuilder.Rect("Lettering", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -90f), lettering.rect.size * 3f);
            UIBuilder.Image(title, lettering, false);

            RectTransform tagline = UIBuilder.Rect("Tagline", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -90f - lettering.rect.size.y * 3f - 4f), new Vector2(900f, 40f));
            UIBuilder.Text(tagline, "Climb the sky islands and relight the lantern at the summit.", 3, new Color(1f, 0.92f, 0.8f), PixelText.Align.Left);

            float menuTop = -90f - lettering.rect.size.y * 3f - 110f;
            beginButton = StoneButton.Create(root, "Begin the climb", new Vector2(0f, 1f), new Vector2(150f + 210f, menuTop), new Vector2(420f, 72f));
            beginButton.Clicked = () => { if (Interactive) BeginPressed?.Invoke(); };
            navigator.Add(beginButton);
            StoneButton sound = StoneButton.Create(root, "Sound: on", new Vector2(0f, 1f), new Vector2(150f + 210f, menuTop - 90f), new Vector2(420f, 72f));
            sound.Clicked = () =>
            {
                SoundToggled?.Invoke();
                sound.Label = AudioListener.volume > 0.5f ? "Sound: on" : "Sound: off";
            };
            navigator.Add(sound);
            if (allowQuit)
            {
                StoneButton quit = StoneButton.Create(root, "Quit", new Vector2(0f, 1f), new Vector2(150f + 210f, menuTop - 180f), new Vector2(420f, 72f));
                quit.Clicked = () => QuitPressed?.Invoke();
                navigator.Add(quit);
            }

            BuildControlsCard(root);

            RectTransform loadingRect = UIBuilder.Rect("Loading", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 60f), new Vector2(800f, 40f));
            loading = UIBuilder.Text(loadingRect, "Raising the islands...", 3, new Color(1f, 0.9f, 0.75f, 0.9f), PixelText.Align.Left);
            group.alpha = 0f;
        }

        private void BuildControlsCard(RectTransform root)
        {
            RectTransform card = UIBuilder.Rect("Controls", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-70f, 70f), new Vector2(540f, 420f));
            UIBuilder.Image(card, UIArt.Parchment(11), true);
            RectTransform heading = UIBuilder.Rect("Heading", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(480f, 40f));
            UIBuilder.Text(heading, "How to climb", 4, UIArt.Ink, PixelText.Align.Centre, false);

            (string key, int keyWidth, string action)[] rows =
            {
                ("W A S D", 30, "walk"),
                ("Space", 22, "jump"),
                ("Mouse", 22, "look around"),
                ("Left click", 34, "hold to dig"),
                ("Right click", 36, "place a block"),
                ("1 - 9", 22, "choose a block"),
                ("Shift", 22, "run"),
            };
            Sprite[] caps = new Sprite[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -86f - i * 44f;
                caps[i] = UIArt.Keycap(rows[i].keyWidth);
                RectTransform key = UIBuilder.Rect("Key", card, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(34f, y), new Vector2(rows[i].keyWidth * 3f, 36f));
                UIBuilder.Image(key, caps[i], true);
                RectTransform keyText = UIBuilder.Rect("Key text", key, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(rows[i].keyWidth * 3f, 36f));
                UIBuilder.Text(keyText, rows[i].key, 2, new Color(0.17f, 0.12f, 0.09f), PixelText.Align.Centre, false);
                RectTransform action = UIBuilder.Rect("Action", card, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(34f + 120f + 24f, y), new Vector2(320f, 36f));
                UIBuilder.Text(action, rows[i].action, 3, UIArt.Ink, PixelText.Align.Left, false);
            }
        }

        public void SetLoading(string text)
        {
            loading.Text = text;
        }

        private void Update()
        {
            if (group == null) return;
            group.alpha = Mathf.MoveTowards(group.alpha, TargetAlpha, Time.unscaledDeltaTime * 1.6f);
            group.blocksRaycasts = TargetAlpha > 0.5f;
            group.interactable = TargetAlpha > 0.5f;
            beginButton.gameObject.SetActive(Interactive);
            if (Interactive && TargetAlpha > 0.5f && group.alpha > 0.6f) navigator.Update();
            shown += Time.unscaledDeltaTime;
        }
    }

    /// <summary>A parchment panel with a heading, body text and buttons. Used for pause and the ending.</summary>
    public class PanelView : MonoBehaviour
    {
        private CanvasGroup group;
        private PixelText heading;
        private PixelText body;
        private readonly MenuNavigator navigator = new MenuNavigator();
        private RectTransform panel;
        private RectTransform rootRect;

        public bool Visible { get; private set; }

        public void Initialise(Transform canvas, string name, Vector2 size, bool dimBackground)
        {
            RectTransform root = UIBuilder.Stretch(name, canvas);
            rootRect = root;
            group = root.gameObject.AddComponent<CanvasGroup>();
            if (dimBackground)
            {
                Image dim = UIBuilder.Image(root, UIArt.Solid(new Color32(16, 10, 20, 255)), false);
                dim.color = new Color(1f, 1f, 1f, 0.45f);
            }
            panel = UIBuilder.Rect("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UIBuilder.Image(panel, UIArt.Parchment(17), true);
            RectTransform h = UIBuilder.Rect("Heading", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(size.x - 60f, 60f));
            heading = UIBuilder.Text(h, "", 6, UIArt.Ink, PixelText.Align.Centre, false);
            RectTransform b = UIBuilder.Rect("Body", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(size.x - 100f, size.y - 260f));
            body = UIBuilder.Text(b, "", 3, UIArt.InkSoft, PixelText.Align.Centre, false);
            body.Wrap = true;
            ((RectTransform)b).pivot = new Vector2(0.5f, 1f);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        public StoneButton AddButton(string label, int index, System.Action onClick)
        {
            StoneButton button = StoneButton.Create(panel, label, new Vector2(0.5f, 0f), new Vector2(0f, 60f + index * 86f), new Vector2(380f, 70f));
            button.Clicked = onClick;
            navigator.Add(button);
            return button;
        }

        public void Show(string title, string text)
        {
            heading.Text = title;
            body.Text = text;
            Visible = true;
            rootRect.SetAsLastSibling();
        }

        public void Hide()
        {
            Visible = false;
        }

        private void Update()
        {
            if (group == null) return;
            group.alpha = Mathf.MoveTowards(group.alpha, Visible ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            group.blocksRaycasts = Visible;
            group.interactable = Visible;
            if (Visible && group.alpha > 0.7f) navigator.Update();
        }
    }
}
