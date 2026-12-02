using UnityEngine;
using UnityEngine.UI;

namespace TheShift.UI
{
    /// <summary>
    /// The boss fight's interface, in the game's pixel style: the Tenant's name and a health bar split into its three
    /// phases, subtitles for what it says, a flashing warning line for attacks, and the name card shown when it
    /// first reveals itself.
    /// </summary>
    public sealed class BossHud
    {
        private const float BarWidth = 840f;
        private static readonly Color RoseText = new Color(1f, 0.55f, 0.72f);
        private static readonly Color BarRose = new Color(0.92f, 0.22f, 0.45f);

        private readonly RectTransform _root;
        private readonly CanvasGroup _barGroup;
        private readonly RectTransform _fill;
        private readonly RectTransform _trail;
        private readonly PixelText _phaseText;
        private readonly CanvasGroup _subtitleGroup;
        private readonly PixelText _speaker;
        private readonly PixelText _line;
        private readonly RectTransform _subtitlePanel;
        private readonly CanvasGroup _warningGroup;
        private readonly PixelText _warning;
        private readonly CanvasGroup _cardGroup;
        private readonly PixelText _cardName;
        private readonly PixelText _cardSub;

        private float _health = 1f;
        private float _trailValue = 1f;
        private float _trailHold;
        private float _barTarget;
        private float _barAlpha;
        private float _subtitleTimer;
        private float _warningTimer;
        private float _cardTimer;
        private float _shake;

        public BossHud(Transform canvas)
        {
            _root = UIFactory.Stretch("Boss interface", canvas);
            // Beneath the menus and the fader, like the climb's own interface.
            _root.SetAsFirstSibling();

            var bar = UIFactory.Rect("Boss bar", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(BarWidth + 60f, 104f));
            _barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            _barGroup.alpha = 0f;
            var name = UIFactory.Label("Name", bar, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(BarWidth, 36f), "Hollowmere, the Tenant", 3f, RoseText, TextAlign.Center, true);
            name.ShadowColor = new Color(0.12f, 0.02f, 0.06f, 0.95f);
            var frame = UIFactory.Rect("Frame", bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(BarWidth + 24f, 38f));
            UIFactory.Panel(frame, PanelKind.Stone, Color.white);
            var well = UIFactory.Rect("Well", frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BarWidth, 16f));
            UIFactory.Image(well, UIArt.Solid, new Color(0.08f, 0.03f, 0.06f, 0.95f));
            _trail = UIFactory.Rect("Trail", well, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarWidth, 16f));
            UIFactory.Image(_trail, UIArt.Solid, new Color(1f, 0.92f, 0.85f, 0.9f));
            _fill = UIFactory.Rect("Fill", well, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarWidth, 16f));
            UIFactory.Image(_fill, UIArt.Solid, BarRose);
            var shine = UIFactory.Rect("Shine", _fill, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(BarWidth, 4f));
            shine.anchorMax = new Vector2(1f, 1f);
            shine.sizeDelta = new Vector2(0f, 4f);
            UIFactory.Image(shine, UIArt.Solid, new Color(1f, 0.6f, 0.75f, 0.9f));
            // Notches where each phase ends: the eyes, the brood, the whale.
            foreach (float at in new[] { 0.4f, 0.7f })
            {
                var notch = UIFactory.Rect("Notch", well, new Vector2(at, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 22f));
                UIFactory.Image(notch, UIArt.Solid, new Color(0.95f, 0.88f, 0.75f, 0.95f));
            }
            _phaseText = UIFactory.Label("Phase", bar, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(BarWidth, 24f), "", 2f, UIArt.Cream, TextAlign.Center);
            _phaseText.ShadowColor = new Color(0f, 0f, 0f, 0.85f);

            _subtitlePanel = UIFactory.Rect("Subtitle", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 72f), new Vector2(1100f, 92f));
            UIFactory.Image(_subtitlePanel, UIArt.Solid, new Color(0.06f, 0.02f, 0.05f, 0.62f));
            _subtitleGroup = _subtitlePanel.gameObject.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;
            _speaker = UIFactory.Label("Speaker", _subtitlePanel, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1060f, 28f), "", 2f, RoseText, TextAlign.Center, true);
            _speaker.ShadowColor = new Color(0f, 0f, 0f, 0.9f);
            _line = UIFactory.Label("Line", _subtitlePanel, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(1060f, 40f), "", 3f, UIArt.Cream, TextAlign.Center);
            _line.ShadowColor = new Color(0f, 0f, 0f, 0.9f);

            var warning = UIFactory.Rect("Warning", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1400f, 60f));
            _warningGroup = warning.gameObject.AddComponent<CanvasGroup>();
            _warningGroup.alpha = 0f;
            _warning = UIFactory.Text(warning, "", 4f, new Color(1f, 0.82f, 0.5f), TextAlign.Center, true);
            _warning.ShadowColor = new Color(0.25f, 0.02f, 0.08f, 0.95f);
            _warning.ShadowOffset = new Vector2(1f, -1f);

            var card = UIFactory.Rect("Name card", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1600f, 200f));
            _cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            _cardGroup.alpha = 0f;
            var band = UIFactory.Rect("Band", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 170f));
            UIFactory.Image(band, UIArt.Solid, new Color(0.05f, 0.01f, 0.04f, 0.55f));
            _cardName = UIFactory.Label("Card name", card, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(1600f, 90f), "Hollowmere", 10f, RoseText, TextAlign.Center, true);
            _cardName.ShadowColor = new Color(0.15f, 0.01f, 0.06f, 0.95f);
            _cardName.ShadowOffset = new Vector2(1f, -1f);
            _cardSub = UIFactory.Label("Card sub", card, new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1600f, 40f), "the Tenant", 4f, UIArt.Cream, TextAlign.Center);
            _cardSub.ShadowColor = new Color(0f, 0f, 0f, 0.9f);
        }

        public bool BarVisible
        {
            set => _barTarget = value ? 1f : 0f;
        }

        /// <summary>Health from 0 to 1. Losing some leaves a pale trail that drains after a moment.</summary>
        public void SetHealth(float value)
        {
            value = Mathf.Clamp01(value);
            if (value < _health)
            {
                _trailHold = 0.5f;
                _shake = 1f;
            }
            else
            {
                _trailValue = Mathf.Max(_trailValue, value);
            }
            _health = value;
        }

        public void SetPhase(string text)
        {
            _phaseText.Text = text;
        }

        public void Say(string speaker, string line, float seconds)
        {
            _speaker.Text = speaker;
            _line.Text = line;
            _subtitleTimer = seconds;
            float width = Mathf.Max(520f, _line.PreferredSize.x + 80f);
            _subtitlePanel.sizeDelta = new Vector2(Mathf.Round(width / 6f) * 6f, 92f);
        }

        public void Warn(string text, float seconds)
        {
            _warning.Text = text;
            _warningTimer = seconds;
        }

        public void ShowCard(float seconds)
        {
            _cardTimer = seconds;
        }

        public void HideAll()
        {
            _barTarget = 0f;
            _subtitleTimer = 0f;
            _warningTimer = 0f;
            _cardTimer = 0f;
        }

        public void Tick(float dt)
        {
            _barAlpha = Mathf.MoveTowards(_barAlpha, _barTarget, dt * 2f);
            _barGroup.alpha = _barAlpha;
            _trailHold -= dt;
            if (_trailHold <= 0f)
            {
                _trailValue = Mathf.MoveTowards(_trailValue, _health, dt * 0.35f);
            }
            _fill.sizeDelta = new Vector2(BarWidth * _health, 16f);
            _trail.sizeDelta = new Vector2(BarWidth * _trailValue, 16f);
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 4f);
            ((RectTransform)_barGroup.transform).anchoredPosition = new Vector2(0f, -34f) + Random.insideUnitCircle * _shake * 4f;

            _subtitleTimer -= dt;
            _subtitleGroup.alpha = Mathf.MoveTowards(_subtitleGroup.alpha, _subtitleTimer > 0f ? 1f : 0f, dt * 4f);

            _warningTimer -= dt;
            float blink = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 14f);
            _warningGroup.alpha = Mathf.MoveTowards(_warningGroup.alpha, _warningTimer > 0f ? blink : 0f, dt * 6f);
            _warning.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, _warningTimer - 1.6f) * 0.1f);

            _cardTimer -= dt;
            _cardGroup.alpha = Mathf.Clamp01(Mathf.Min(_cardTimer, 4.2f - _cardTimer) * 1.4f);
            _cardName.rectTransform.anchoredPosition = new Vector2(Mathf.Max(0f, _cardTimer - 3.4f) * -60f, 22f);
        }
    }
}
