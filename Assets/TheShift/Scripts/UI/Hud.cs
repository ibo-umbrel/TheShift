using TheShift.Player;
using TheShift.World;
using UnityEngine;
using UnityEngine.UI;

namespace TheShift.UI
{
    /// <summary>
    /// In-play interface: hotbar of brass-and-glass cases, a compass ribbon pointing at the summit, an altitude
    /// gauge, contextual hints and island names. Fades back when it is not needed.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        private const float SlotSize = 72f;
        private const float SlotGap = 8f;

        private CanvasGroup _group;
        private PlayerController _player;
        private PlayerInteraction _interaction;
        private Vector3 _goal;
        private float _startHeight;

        private readonly Image[] _slotFrames = new Image[GameConfig.HotbarSlots];
        private readonly Image[] _slotIcons = new Image[GameConfig.HotbarSlots];
        private readonly PixelText[] _slotCounts = new PixelText[GameConfig.HotbarSlots];
        private readonly RectTransform[] _slotRoots = new RectTransform[GameConfig.HotbarSlots];
        private readonly float[] _slotBump = new float[GameConfig.HotbarSlots];
        private PixelText _selectedName;
        private float _selectedNameTimer;

        private RectTransform _compassStrip;
        private readonly (RectTransform rt, float bearing)[] _compassMarks = new (RectTransform, float)[8];
        private RectTransform _goalMarker;
        private PixelText _goalText;

        private RectTransform _gaugeFill;
        private RectTransform _gaugeMarker;
        private PixelText _gaugeText;
        private float _gaugeHeight;

        private CanvasGroup _hintGroup;
        private PixelText _hintText;
        private RectTransform _hintPanel;
        private Image _hintImage;
        private float _hintTimer;
        private string _hintCurrent = "";

        private CanvasGroup _bannerGroup;
        private PixelText _bannerText;
        private PixelText _bannerSub;
        private float _bannerTimer;

        private RectTransform _crosshair;
        private float _visible;
        private readonly System.Collections.Generic.List<GameObject> _climbWidgets = new System.Collections.Generic.List<GameObject>();

        public bool Visible { get; set; }

        /// <summary>The climb's own widgets (hotbar, compass, altitude). The boss fight hides them to clear the view.</summary>
        public bool ShowClimbWidgets
        {
            set
            {
                foreach (var widget in _climbWidgets)
                {
                    widget.SetActive(value);
                }
            }
        }

        public void Build(Transform canvas, PlayerController player, PlayerInteraction interaction, Vector3 goal, float startHeight)
        {
            _player = player;
            _interaction = interaction;
            _goal = goal;
            _startHeight = startHeight;
            var root = UIFactory.Stretch("Hud", canvas);
            _group = root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            BuildCrosshair(root);
            BuildHotbar(root);
            BuildCompass(root);
            BuildGauge(root);
            BuildHint(root);
            BuildBanner(root);

            interaction.Inventory.SlotChanged += i => { RefreshSlot(i); _slotBump[i] = 1f; };
            interaction.Inventory.SelectionChanged += i =>
            {
                RefreshAll();
                var stack = interaction.Inventory.SelectedStack;
                _selectedName.Text = stack.IsEmpty ? "Empty hand" : Blocks.Get(stack.Type).DisplayName;
                _selectedNameTimer = 1.6f;
            };
            RefreshAll();
        }

        private void BuildCrosshair(RectTransform root)
        {
            _crosshair = UIFactory.Rect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            var shadowH = UIFactory.Rect("Shadow h", _crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1.5f, -1.5f), new Vector2(18f, 3f));
            UIFactory.Image(shadowH, UIArt.Solid, new Color(0f, 0f, 0f, 0.5f));
            var shadowV = UIFactory.Rect("Shadow v", _crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1.5f, -1.5f), new Vector2(3f, 18f));
            UIFactory.Image(shadowV, UIArt.Solid, new Color(0f, 0f, 0f, 0.5f));
            var h = UIFactory.Rect("H", _crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 3f));
            UIFactory.Image(h, UIArt.Solid, new Color(1f, 0.95f, 0.85f, 0.9f));
            var v = UIFactory.Rect("V", _crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 18f));
            UIFactory.Image(v, UIArt.Solid, new Color(1f, 0.95f, 0.85f, 0.9f));
        }

        private void BuildHotbar(RectTransform root)
        {
            int n = GameConfig.HotbarSlots;
            float total = n * SlotSize + (n - 1) * SlotGap;
            var bar = UIFactory.Rect("Hotbar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 26f), new Vector2(total + 36f, SlotSize + 30f));
            UIFactory.Panel(bar, PanelKind.Stone, new Color(1f, 1f, 1f, 0.94f));
            _climbWidgets.Add(bar.gameObject);
            for (int i = 0; i < n; i++)
            {
                float x = -total * 0.5f + SlotSize * 0.5f + i * (SlotSize + SlotGap);
                var slot = UIFactory.Rect("Slot " + (i + 1), bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(SlotSize, SlotSize));
                _slotRoots[i] = slot;
                _slotFrames[i] = UIFactory.Image(slot, UIArt.Slot(false), Color.white, false);
                var icon = UIFactory.Rect("Icon", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2f), new Vector2(52f, 52f));
                _slotIcons[i] = UIFactory.Image(icon, null, Color.white);
                _slotIcons[i].preserveAspect = true;
                var count = UIFactory.Rect("Count", slot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 4f), new Vector2(60f, 24f));
                _slotCounts[i] = UIFactory.Text(count, "", 2f, UIArt.Cream, TextAlign.Right, true);
                _slotCounts[i].ShadowColor = new Color(0f, 0f, 0f, 0.9f);
                var number = UIFactory.Rect("Number", slot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(7f, -5f), new Vector2(20f, 20f));
                var num = UIFactory.Text(number, (i + 1).ToString(), 2f, new Color(1f, 0.9f, 0.7f, 0.75f), TextAlign.Left);
                num.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
            }
            _selectedName = UIFactory.Label("Selected name", root, new Vector2(0.5f, 0f), new Vector2(0, SlotSize + 82f), new Vector2(600f, 30f), "", 3f, UIArt.Cream, TextAlign.Center, true);
            _selectedName.ShadowColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
            _climbWidgets.Add(_selectedName.gameObject);
        }

        private void BuildCompass(RectTransform root)
        {
            var ribbon = UIFactory.Rect("Compass", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -20f), new Vector2(660f, 60f));
            UIFactory.Panel(ribbon, PanelKind.Ribbon, Color.white);
            _climbWidgets.Add(ribbon.gameObject);
            var window = UIFactory.Rect("Window", ribbon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 50f));
            window.gameObject.AddComponent<RectMask2D>();
            _compassStrip = window;
            string[] names = { "N", "ne", "E", "se", "S", "sw", "W", "nw" };
            for (int i = 0; i < names.Length; i++)
            {
                bool major = i % 2 == 0;
                var t = UIFactory.Label(names[i], window, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 30f), names[i], major ? 3f : 2f, major ? UIArt.Ink : UIArt.InkSoft, TextAlign.Center, major);
                t.Shadow = false;
                _compassMarks[i] = (t.rectTransform, i * 45f);
            }
            _goalMarker = UIFactory.Rect("Summit marker", window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(27f, 27f));
            UIFactory.Image(_goalMarker, UIArt.Star, Color.white);
            _goalText = UIFactory.Label("Goal", root, new Vector2(0.5f, 1f), new Vector2(0, -102f), new Vector2(700f, 30f), "", 2f, UIArt.Cream, TextAlign.Center, true);
            _goalText.ShadowColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
            _climbWidgets.Add(_goalText.gameObject);
        }

        private void BuildGauge(RectTransform root)
        {
            _gaugeHeight = 300f;
            var tube = UIFactory.Rect("Altitude", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-46f, 40f), new Vector2(36f, _gaugeHeight));
            _climbWidgets.Add(tube.gameObject);
            var fillArea = UIFactory.Rect("Fill area", tube, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 18f), new Vector2(18f, _gaugeHeight - 36f));
            _gaugeFill = UIFactory.Rect("Fill", fillArea, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(18f, 0f));
            UIFactory.Image(_gaugeFill, UIArt.Solid, new Color(1f, 0.72f, 0.38f, 0.9f));
            UIFactory.Panel(tube, PanelKind.Tube, Color.white);
            var star = UIFactory.Rect("Summit", tube, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 16f), new Vector2(27f, 27f));
            UIFactory.Image(star, UIArt.Star, Color.white);
            _gaugeMarker = UIFactory.Rect("Marker", fillArea, new Vector2(0.5f, 0f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(14f, 6f));
            UIFactory.Image(_gaugeMarker, UIArt.Solid, UIArt.Cream);
            _gaugeText = UIFactory.Label("Height", root, new Vector2(1f, 0.5f), new Vector2(-64f, 40f - _gaugeHeight * 0.5f - 26f), new Vector2(120f, 24f), "", 2f, UIArt.Cream, TextAlign.Center, true);
            _gaugeText.ShadowColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
            _climbWidgets.Add(_gaugeText.gameObject);
        }

        private void BuildHint(RectTransform root)
        {
            _hintPanel = UIFactory.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, SlotSize + 130f), new Vector2(640f, 64f));
            _hintImage = UIFactory.Panel(_hintPanel, PanelKind.Parchment, Color.white);
            _hintGroup = _hintPanel.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.alpha = 0f;
            _hintText = UIFactory.Text(UIFactory.Stretch("Text", _hintPanel), "", 2f, UIArt.Ink, TextAlign.Center);
            _hintText.Shadow = false;
        }

        private void BuildBanner(RectTransform root)
        {
            var banner = UIFactory.Rect("Banner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -170f), new Vector2(1000f, 120f));
            _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            _bannerText = UIFactory.Label("Name", banner, new Vector2(0.5f, 0.5f), new Vector2(0, 16f), new Vector2(1000f, 60f), "", 6f, UIArt.Cream, TextAlign.Center, true);
            _bannerText.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.85f);
            _bannerText.ShadowOffset = new Vector2(1f, -1f);
            _bannerSub = UIFactory.Label("Sub", banner, new Vector2(0.5f, 0.5f), new Vector2(0, -40f), new Vector2(1000f, 30f), "", 2f, new Color(1f, 0.88f, 0.7f), TextAlign.Center);
            _bannerSub.ShadowColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
        }

        public void ShowHint(string text, float seconds)
        {
            if (_hintCurrent == text && _hintTimer > 0f)
            {
                _hintTimer = Mathf.Max(_hintTimer, seconds);
                return;
            }
            _hintCurrent = text;
            _hintText.Text = text;
            _hintTimer = seconds;
            float width = Mathf.Round(Mathf.Max(360f, _hintText.PreferredSize.x + 72f) / 6f) * 6f;
            _hintPanel.sizeDelta = new Vector2(width, 66f);
            _hintImage.sprite = UIArt.Panel(PanelKind.Parchment, _hintPanel.sizeDelta);
        }

        public void ClearHint(string text)
        {
            if (_hintCurrent == text)
            {
                _hintTimer = Mathf.Min(_hintTimer, 0.3f);
            }
        }

        public string CurrentHint => _hintTimer > 0f ? _hintCurrent : "";

        public void ShowBanner(string name, string sub)
        {
            _bannerText.Text = name;
            _bannerSub.Text = sub;
            _bannerTimer = 3.6f;
        }

        private void RefreshAll()
        {
            for (int i = 0; i < GameConfig.HotbarSlots; i++)
            {
                RefreshSlot(i);
            }
        }

        private void RefreshSlot(int i)
        {
            var inv = _interaction.Inventory;
            var stack = inv.Slots[i];
            bool selected = inv.Selected == i;
            _slotFrames[i].sprite = UIArt.Slot(selected);
            _slotIcons[i].enabled = !stack.IsEmpty;
            if (!stack.IsEmpty)
            {
                _slotIcons[i].sprite = UIArt.Icon(stack.Type);
            }
            _slotCounts[i].Text = stack.IsEmpty || stack.Count <= 1 ? (stack.Count == 1 ? "1" : "") : stack.Count.ToString();
        }

        private void Update()
        {
            if (_group == null)
            {
                return;
            }
            float dt = Time.unscaledDeltaTime;
            _visible = Mathf.MoveTowards(_visible, Visible ? 1f : 0f, dt * 3f);
            _group.alpha = _visible;
            if (_visible <= 0f)
            {
                return;
            }

            var inv = _interaction.Inventory;
            for (int i = 0; i < GameConfig.HotbarSlots; i++)
            {
                _slotBump[i] = Mathf.MoveTowards(_slotBump[i], 0f, dt * 4f);
                float lift = inv.Selected == i ? 8f : 0f;
                float scale = 1f + _slotBump[i] * 0.18f + (inv.Selected == i ? 0.06f : 0f);
                _slotRoots[i].localScale = Vector3.one * scale;
                Vector2 p = _slotRoots[i].anchoredPosition;
                _slotRoots[i].anchoredPosition = new Vector2(p.x, Mathf.Lerp(p.y, lift, 1f - Mathf.Exp(-14f * dt)));
            }
            _selectedNameTimer -= dt;
            _selectedName.color = new Color(_selectedName.color.r, _selectedName.color.g, _selectedName.color.b, Mathf.Clamp01(_selectedNameTimer * 2f));

            // Compass: letters slide with the view; the star marks the summit's bearing.
            float yaw = _player.Yaw;
            const float pixelsPerDegree = 3.2f;
            foreach (var (rt, bearing) in _compassMarks)
            {
                float delta = Mathf.DeltaAngle(yaw, bearing);
                rt.anchoredPosition = new Vector2(delta * pixelsPerDegree, 0f);
                rt.gameObject.SetActive(Mathf.Abs(delta) < 80f);
            }
            Vector3 toGoal = _goal - _player.Position;
            float goalBearing = Mathf.Atan2(toGoal.x, toGoal.z) * Mathf.Rad2Deg;
            float goalDelta = Mathf.DeltaAngle(yaw, goalBearing);
            float clamped = Mathf.Clamp(goalDelta, -72f, 72f);
            _goalMarker.anchoredPosition = new Vector2(clamped * pixelsPerDegree, 0f);
            _goalMarker.localScale = Vector3.one * (Mathf.Abs(goalDelta) > 72f ? 0.7f : 1f + Mathf.Sin(Time.time * 3f) * 0.06f);
            float distance = toGoal.magnitude;
            _goalText.Text = distance < 6f ? "The summit" : $"The summit · {Mathf.RoundToInt(distance)} m";

            float progress = Mathf.Clamp01((_player.Position.y - _startHeight) / (_goal.y - _startHeight));
            float fillHeight = (_gaugeHeight - 36f) * progress;
            _gaugeFill.sizeDelta = new Vector2(18f, Mathf.Lerp(_gaugeFill.sizeDelta.y, fillHeight, 1f - Mathf.Exp(-6f * dt)));
            _gaugeMarker.anchoredPosition = new Vector2(-14f, _gaugeFill.sizeDelta.y);
            _gaugeText.Text = $"{Mathf.RoundToInt(_player.Position.y)} m";

            _hintTimer -= dt;
            _hintGroup.alpha = Mathf.MoveTowards(_hintGroup.alpha, _hintTimer > 0f ? 1f : 0f, dt * 3f);
            _bannerTimer -= dt;
            _bannerGroup.alpha = Mathf.Clamp01(Mathf.Min(_bannerTimer, 3.6f - _bannerTimer) * 1.5f);

        }
    }
}
