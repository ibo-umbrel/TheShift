using UnityEngine;

namespace TheShift.UI
{
    /// <summary>A parchment card listing the controls with little keycaps, used on the title and pause screens.</summary>
    public static class ControlsCard
    {
        private static readonly (string[] keys, string action)[] Rows =
        {
            (new[] { "Mouse" }, "Look around"),
            (new[] { "W", "A", "S", "D" }, "Walk"),
            (new[] { "Space" }, "Jump"),
            (new[] { "Left click" }, "Mine a block"),
            (new[] { "Right click" }, "Place a block"),
            (new[] { "1", "-", "9" }, "Choose a block"),
            (new[] { "Shift" }, "Sneak at edges"),
            (new[] { "W", "W" }, "Double tap to run"),
#if !UNITY_WEBGL || UNITY_EDITOR
            (new[] { "Ctrl" }, "Hold to run"),
#endif
            (new[] { "F" }, "Torch on or off"),
            (new[] { "Esc" }, "Pause")
        };

        public static RectTransform Build(Transform parent, Vector2 anchor, Vector2 position)
        {
            const float rowHeight = 40f;
            float height = Rows.Length * rowHeight + 86f;
            var card = UIFactory.Rect("Controls", parent, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(520f, height));
            UIFactory.Panel(card, PanelKind.Parchment, Color.white);
            UIFactory.Label("Heading", card, new Vector2(0.5f, 1f), new Vector2(0, -36f), new Vector2(480f, 30f), "How to climb", 3f, UIArt.Ink, TextAlign.Center, true).Shadow = false;

            for (int i = 0; i < Rows.Length; i++)
            {
                float y = -82f - i * rowHeight;
                float x = 40f;
                foreach (var key in Rows[i].keys)
                {
                    if (key == "-")
                    {
                        var dash = UIFactory.Label("Dash", card, new Vector2(0f, 1f), new Vector2(x + 10f, y), new Vector2(20f, 30f), "–", 2f, UIArt.Ink, TextAlign.Center);
                        dash.Shadow = false;
                        x += 22f;
                        continue;
                    }
                    float w = Mathf.Max(30f, PixelFont.Measure(key, 1, false) * 2f + 20f);
                    var cap = UIFactory.Rect("Key " + key, card, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(w, 32f));
                    UIFactory.Panel(cap, PanelKind.KeyCap, Color.white);
                    var label = UIFactory.Text(UIFactory.Stretch("Label", cap), key, 2f, UIArt.Ink, TextAlign.Center);
                    label.Shadow = false;
                    label.rectTransform.anchoredPosition = new Vector2(0, 2f);
                    x += w + 6f;
                }
                var action = UIFactory.Label("Action", card, new Vector2(0f, 1f), new Vector2(380f, y), new Vector2(260f, 30f), Rows[i].action, 2f, UIArt.InkSoft, TextAlign.Left);
                action.Shadow = false;
                action.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                action.rectTransform.anchoredPosition = new Vector2(Mathf.Max(x + 10f, 250f) + 130f, y);
            }
            return card;
        }
    }
}
