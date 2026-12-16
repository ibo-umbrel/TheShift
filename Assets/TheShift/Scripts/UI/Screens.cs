using System;
using UnityEngine;
using UnityEngine.UI;

namespace TheShift.UI
{
    /// <summary>Base for full-screen menus that fade in and out.</summary>
    public abstract class MenuScreen
    {
        public RectTransform Root { get; protected set; }
        protected CanvasGroup Group;
        protected readonly MenuList Menu = new MenuList();
        private float _alpha;
        public bool Shown { get; private set; }

        protected void CreateRoot(Transform canvas, string name)
        {
            Root = UIFactory.Stretch(name, canvas);
            Group = Root.gameObject.AddComponent<CanvasGroup>();
            Group.alpha = 0f;
            Root.gameObject.SetActive(false);
        }

        public virtual void Show()
        {
            Shown = true;
            Root.gameObject.SetActive(true);
            Menu.SelectFirst();
        }

        public void Hide()
        {
            Shown = false;
        }

        public virtual void Tick(float dt)
        {
            _alpha = Mathf.MoveTowards(_alpha, Shown ? 1f : 0f, dt * 4f);
            Group.alpha = _alpha;
            if (!Shown && _alpha <= 0f && Root.gameObject.activeSelf)
            {
                Root.gameObject.SetActive(false);
            }
            if (Shown && _alpha > 0.5f)
            {
                Menu.Tick(dt);
            }
        }
    }

    public sealed class TitleScreen : MenuScreen
    {
        /// <summary>Called when "Begin the climb" is pressed: the level select opens.</summary>
        public Action OnBegin;
        public Action OnQuit;
        public Action OnJoinLan;
        public Action OnSettings;
        private readonly UIButton _begin;
        private readonly UIButton _join;
        private readonly RectTransform _loading;
        private readonly RectTransform _loadingFill;
        private readonly PixelText _loadingText;
        private readonly PixelText _tagline;

        public TitleScreen(Transform canvas)
        {
            CreateRoot(canvas, "Title");

            // Soft dark band behind the menu so it reads over the bright sky.
            var shade = UIFactory.Rect("Shade", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 520f));
            UIFactory.Image(shade, UIArt.Solid, new Color(0.08f, 0.04f, 0.06f, 0.18f));

            _tagline = UIFactory.Label("Tagline", Root, new Vector2(0.5f, 0.5f), new Vector2(-400f, -26f), new Vector2(900f, 40f), "Climb from the lowest island to the highest.", 3f, UIArt.Cream, TextAlign.Center, false);
            _tagline.ShadowColor = new Color(0.15f, 0.06f, 0.05f, 0.9f);
            var levels = UIFactory.Label("Levels", Root, new Vector2(0.5f, 0.5f), new Vector2(-400f, -64f), new Vector2(900f, 30f), "Every summit leads straight on to the next level.", 2f, new Color(1f, 0.88f, 0.72f), TextAlign.Center, false);
            levels.ShadowColor = new Color(0.15f, 0.06f, 0.05f, 0.9f);

            _begin = new UIButton(Root, "Begin the climb", new Vector2(0.5f, 0.5f), new Vector2(-400f, -140f), new Vector2(456f, 96f), 4f);
            _begin.OnClick = () => OnBegin?.Invoke();
            Menu.Add(_begin);
            var settings = new UIButton(Root, "Settings", new Vector2(0.5f, 0.5f), new Vector2(-400f, -244f), new Vector2(400f, 72f), 3f);
            settings.OnClick = () => OnSettings?.Invoke();
            Menu.Add(settings);
#if !UNITY_WEBGL
            _join = new UIButton(Root, "Join a LAN game", new Vector2(0.5f, 0.5f), new Vector2(-400f, -328f), new Vector2(400f, 72f), 3f);
            _join.OnClick = () => OnJoinLan?.Invoke();
            Menu.Add(_join);
            var quit = new UIButton(Root, "Quit", new Vector2(0.5f, 0.5f), new Vector2(-400f, -412f), new Vector2(300f, 72f), 3f);
            quit.OnClick = () => OnQuit?.Invoke();
            Menu.Add(quit);
#endif
            ControlsCard.Build(Root, new Vector2(0.5f, 0.5f), new Vector2(430f, -190f));

            _loading = UIFactory.Rect("Loading", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400f, -140f), new Vector2(456f, 60f));
            UIFactory.Panel(_loading, PanelKind.Stone, Color.white);
            var fillArea = UIFactory.Rect("Fill area", _loading, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(420f, 14f));
            _loadingFill = UIFactory.Rect("Fill", fillArea, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 14f));
            UIFactory.Image(_loadingFill, UIArt.Solid, UIArt.Ember);
            _loadingText = UIFactory.Label("Loading text", _loading, new Vector2(0.5f, 0.5f), new Vector2(0, 54f), new Vector2(456f, 30f), "Shaping the islands", 2f, UIArt.Cream, TextAlign.Center);
        }

        public void SetLoading(float progress, bool done)
        {
            _loading.gameObject.SetActive(!done);
            _begin.Root.gameObject.SetActive(done);
            _join?.Root.gameObject.SetActive(done);
            _loadingFill.sizeDelta = new Vector2(420f * progress, 14f);
        }

        /// <summary>Replaces the tagline with a message, such as why a LAN game ended.</summary>
        public void SetNotice(string text)
        {
            _tagline.Text = text;
        }
    }

    /// <summary>
    /// The popup that opens after "Begin the climb": one slot per planned level. Levels the player has reached can be
    /// started; later levels in the catalog show as locked, and planned levels not built yet as coming soon.
    /// </summary>
    public sealed class LevelSelectScreen : MenuScreen
    {
        public const float FirstSlotY = 190f;
        public const float SlotSpacing = 92f;

        /// <summary>Called with the level whose climb to begin.</summary>
        public Action<int> OnSelect;
        public Action OnBack;

        private readonly UIButton[] _slots = new UIButton[GameConfig.PlannedLevelCount];

        public LevelSelectScreen(Transform canvas)
        {
            CreateRoot(canvas, "Level select");
            var dim = UIFactory.Stretch("Dim", Root);
            UIFactory.Image(dim, UIArt.Solid, new Color(0.05f, 0.03f, 0.05f, 0.55f));
            var heading = UIFactory.Label("Heading", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 80f), "Choose a level", 6f, UIArt.Cream, TextAlign.Center, true);
            heading.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            var help = UIFactory.Label("Help", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 262f), new Vector2(1200f, 30f), "Reach a summit to open the next level", 2f, new Color(1f, 0.9f, 0.75f, 0.85f), TextAlign.Center);
            help.ShadowColor = new Color(0f, 0f, 0f, 0.8f);

            for (int i = 0; i < _slots.Length; i++)
            {
                int level = Levels.First + i;
                var slot = new UIButton(Root, $"Level {level}", new Vector2(0.5f, 0.5f), new Vector2(0f, FirstSlotY - i * SlotSpacing), new Vector2(760f, 80f), 3f);
                slot.OnClick = () => OnSelect?.Invoke(level);
                _slots[i] = slot;
                Menu.Add(slot);
            }
            var back = new UIButton(Root, "Back", new Vector2(0.5f, 0.5f), new Vector2(0f, FirstSlotY - _slots.Length * SlotSpacing - 24f), new Vector2(320f, 72f), 3f);
            back.OnClick = () => OnBack?.Invoke();
            Menu.Add(back);
        }

        /// <summary>Refreshes every slot from the catalog and the player's progress, then fades in.</summary>
        public override void Show()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int level = Levels.First + i;
                LevelDefinition definition = LevelCatalog.Get(level);
                UIButton slot = _slots[i];
                if (definition == null)
                {
                    slot.Label.Text = $"{level}  ·  Coming soon";
                    slot.Interactable = false;
                }
                else if (!Levels.IsUnlocked(level))
                {
                    slot.Label.Text = $"{level}  ·  {definition.name}  ·  locked";
                    slot.Interactable = false;
                }
                else
                {
                    slot.Label.Text = $"{level}  ·  {definition.name}";
                    slot.Interactable = true;
                }
            }
            base.Show();
        }
    }

    public sealed class PauseMenu : MenuScreen
    {
        public Action OnResume;
        public Action OnTitle;
        public Action OnOpenLan;
        public Action OnSettings;
        private readonly UIButton _lan;

        public PauseMenu(Transform canvas)
        {
            CreateRoot(canvas, "Pause");
            var dim = UIFactory.Stretch("Dim", Root);
            UIFactory.Image(dim, UIArt.Solid, new Color(0.05f, 0.03f, 0.05f, 0.55f));
            var title = UIFactory.Label("Paused", Root, new Vector2(0.5f, 0.5f), new Vector2(-300f, 170f), new Vector2(600f, 80f), "Paused", 7f, UIArt.Cream, TextAlign.Center, true);
            title.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            var resume = new UIButton(Root, "Resume", new Vector2(0.5f, 0.5f), new Vector2(-300f, 30f), new Vector2(400f, 84f), 4f);
            resume.OnClick = () => OnResume?.Invoke();
            Menu.Add(resume);
            var settings = new UIButton(Root, "Settings", new Vector2(0.5f, 0.5f), new Vector2(-300f, -76f), new Vector2(400f, 72f), 3f);
            settings.OnClick = () => OnSettings?.Invoke();
            Menu.Add(settings);
            var back = new UIButton(Root, "Back to the title", new Vector2(0.5f, 0.5f), new Vector2(-300f, -160f), new Vector2(400f, 72f), 3f);
            back.OnClick = () => OnTitle?.Invoke();
            Menu.Add(back);
#if !UNITY_WEBGL
            _lan = new UIButton(Root, "Open to LAN", new Vector2(0.5f, 0.5f), new Vector2(-300f, -244f), new Vector2(400f, 72f), 3f);
            _lan.OnClick = () => OnOpenLan?.Invoke();
            Menu.Add(_lan);
#endif
            var hint = UIFactory.Label("Click hint", Root, new Vector2(0.5f, 0.5f), new Vector2(-300f, _lan != null ? -320f : -236f), new Vector2(600f, 30f), "Click the game to keep climbing", 2f, new Color(1f, 0.9f, 0.75f), TextAlign.Center);
            hint.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
            ControlsCard.Build(Root, new Vector2(0.5f, 0.5f), new Vector2(330f, 0f));
        }

        /// <summary>Updates the LAN button: open the world, show it is open, or hide it while visiting someone else.</summary>
        public void SetLanState(bool visible, string label, bool interactable)
        {
            if (_lan == null)
            {
                return;
            }
            _lan.Root.gameObject.SetActive(visible);
            _lan.Label.Text = label;
            _lan.Interactable = interactable;
        }
    }

    public sealed class EndingScreen : MenuScreen
    {
        public Action OnExplore;
        public Action OnTitle;
        private readonly PixelText _stats;
        private readonly PixelText _heading;
        private readonly PixelText _name;
        private readonly UIButton _explore;
        private readonly UIButton _title;

        public EndingScreen(Transform canvas)
        {
            CreateRoot(canvas, "Ending");
            var band = UIFactory.Rect("Band", Root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 420f));
            UIFactory.Image(band, UIArt.Solid, new Color(0.06f, 0.03f, 0.06f, 0.4f));
            _name = UIFactory.Label("Name", Root, new Vector2(0.5f, 0f), new Vector2(0, 360f), new Vector2(800f, 30f), "The Shift", 3f, UIArt.Ember, TextAlign.Center, true);
            _name.ShadowColor = new Color(0.1f, 0.04f, 0.02f, 0.9f);
            _heading = UIFactory.Label("Heading", Root, new Vector2(0.5f, 0f), new Vector2(0, 300f), new Vector2(1600f, 70f), "You reached the summit", 7f, UIArt.Cream, TextAlign.Center, true);
            _heading.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            _stats = UIFactory.Label("Stats", Root, new Vector2(0.5f, 0f), new Vector2(0, 222f), new Vector2(1400f, 40f), "", 3f, new Color(1f, 0.9f, 0.76f), TextAlign.Center);
            _stats.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
            _explore = new UIButton(Root, "Keep exploring", new Vector2(0.5f, 0f), new Vector2(-230f, 110f), new Vector2(420f, 84f), 3f);
            _explore.OnClick = () => OnExplore?.Invoke();
            Menu.Add(_explore);
            _title = new UIButton(Root, "Back to the title", new Vector2(0.5f, 0f), new Vector2(230f, 110f), new Vector2(420f, 84f), 3f);
            _title.OnClick = () => OnTitle?.Invoke();
            Menu.Add(_title);
            SetLevel(1);
        }

        /// <summary>
        /// Names the level just finished. The ending only shows where the climb stops: on the last level, or in a LAN
        /// world, which stays on its level; otherwise a summit leads straight on to the next level.
        /// </summary>
        public void SetLevel(int level)
        {
            _name.Text = $"The Shift  ·  level {level}";
            _heading.Text = level >= Levels.Last ? "You reached the high summit" : "You reached the summit";
        }

        public void SetStats(float seconds, int gathered, int placed, int falls)
        {
            int minutes = Mathf.FloorToInt(seconds / 60f);
            int secs = Mathf.FloorToInt(seconds % 60f);
            string fallText = falls == 0 ? "no falls" : (falls == 1 ? "one fall" : $"{falls} falls");
            _stats.Text = $"{minutes} min {secs:00} s  ·  {gathered} blocks gathered  ·  {placed} placed  ·  {fallText}";
        }
    }

    /// <summary>Full-screen colour used for transitions.</summary>
    public sealed class Fader
    {
        private readonly Image _image;
        private float _target;
        private float _alpha;
        private float _speed = 2f;

        public Fader(Transform canvas)
        {
            var rt = UIFactory.Stretch("Fader", canvas);
            _image = UIFactory.Image(rt, UIArt.Solid, new Color(1f, 0.93f, 0.86f, 0f));
        }

        public float Alpha => _alpha;

        public void To(float alpha, float speed, Color color)
        {
            _target = alpha;
            _speed = speed;
            _image.color = new Color(color.r, color.g, color.b, _alpha);
        }

        public void Snap(float alpha)
        {
            _alpha = alpha;
            _target = alpha;
        }

        public void Tick(float dt)
        {
            _alpha = Mathf.MoveTowards(_alpha, _target, dt * _speed);
            var c = _image.color;
            c.a = _alpha;
            _image.color = c;
            _image.enabled = _alpha > 0.001f;
        }
    }
}
