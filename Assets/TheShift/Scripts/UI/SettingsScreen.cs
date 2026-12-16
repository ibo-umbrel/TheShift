using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift.UI
{
    /// <summary>
    /// The settings popup, opened from the title and the pause menu: sound, the window and the controls. Each row is
    /// a button showing its setting and value; a click or Right (D) steps it on, a right click or Left (A) steps it
    /// back. Every change applies at once and is saved (GameSettings).
    /// </summary>
    public sealed class SettingsScreen : MenuScreen
    {
        public const float ColumnX = 330f;
        public const float FirstRowY = 220f;
        public const float RowSpacing = 70f;
        private static readonly Vector2 RowSize = new Vector2(600f, 60f);

        public Action OnBack;

        private readonly List<(UIButton button, Func<string> text, Func<bool> enabled)> _rows = new List<(UIButton, Func<string>, Func<bool>)>();

        public SettingsScreen(Transform canvas)
        {
            CreateRoot(canvas, "Settings");
            var dim = UIFactory.Stretch("Dim", Root);
            UIFactory.Image(dim, UIArt.Solid, new Color(0.05f, 0.03f, 0.05f, 0.62f));
            var heading = UIFactory.Label("Heading", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(900f, 80f), "Settings", 6f, UIArt.Cream, TextAlign.Center, true);
            heading.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            var help = UIFactory.Label("Help", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 352f), new Vector2(1500f, 30f), "Click or press Right to change a setting, right click or press Left to go back a step", 2f, new Color(1f, 0.9f, 0.75f, 0.85f), TextAlign.Center);
            help.ShadowColor = new Color(0f, 0f, 0f, 0.8f);

            float left = -ColumnX;
            Section("Sound", left, FirstRowY + 66f);
            Row(left, 0, () => $"Master volume  ·  {GameSettings.MasterVolumePercent}%", GameSettings.StepMasterVolume);
            Row(left, 1, () => $"Music  ·  {GameSettings.MusicVolumePercent}%", GameSettings.StepMusicVolume);
            Row(left, 2, () => $"Effects  ·  {GameSettings.EffectsVolumePercent}%", GameSettings.StepEffectsVolume);
            Row(left, 3, () => $"Wind and water  ·  {GameSettings.AmbienceVolumePercent}%", GameSettings.StepAmbienceVolume);
            Section("Controls", left, FirstRowY - 4 * RowSpacing - 14f);
            Row(left, 5, () => $"Mouse sensitivity  ·  {GameSettings.MouseSensitivityPercent}%", GameSettings.StepMouseSensitivity);
            Row(left, 6, () => $"Invert mouse  ·  {(GameSettings.InvertMouseY ? "On" : "Off")}", GameSettings.ToggleInvertMouseY);
            Row(left, 7, () => $"Field of view  ·  {GameSettings.FieldOfView}", GameSettings.StepFieldOfView);

            float right = ColumnX;
            Section("Display", right, FirstRowY + 66f);
            if (GameSettings.CanChangeWindow)
            {
                Row(right, 0, () => $"Window  ·  {GameSettings.WindowModeText}", GameSettings.StepWindowMode);
                Row(right, 1, () => $"Resolution  ·  {GameSettings.ResolutionText}", GameSettings.StepResolution);
            }
            Row(right, 2, () => $"VSync  ·  {(GameSettings.VSync ? "On" : "Off")}", GameSettings.ToggleVSync);
            Row(right, 3, () => $"Frame rate limit  ·  {GameSettings.FrameRateLimitText}", GameSettings.StepFrameRateLimit, () => !GameSettings.VSync);
            var note = UIFactory.Label("Note", Root, new Vector2(0.5f, 0.5f), new Vector2(right, FirstRowY - 4 * RowSpacing + 10f), new Vector2(620f, 60f), GameSettings.CanChangeWindow ? "Window changes apply at once" : "Use the browser's fullscreen button", 2f, new Color(1f, 0.9f, 0.75f, 0.7f), TextAlign.Center);
            note.ShadowColor = new Color(0f, 0f, 0f, 0.8f);

            var reset = new UIButton(Root, "Reset to defaults", new Vector2(0.5f, 0.5f), new Vector2(-215f, -390f), new Vector2(400f, 72f), 3f);
            reset.OnClick = () =>
            {
                GameSettings.ResetToDefaults();
                Refresh();
            };
            Menu.Add(reset);
            var back = new UIButton(Root, "Back", new Vector2(0.5f, 0.5f), new Vector2(215f, -390f), new Vector2(400f, 72f), 3f);
            back.OnClick = () => OnBack?.Invoke();
            Menu.Add(back);
        }

        private void Section(string title, float x, float y)
        {
            var label = UIFactory.Label("Section " + title, Root, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(600f, 40f), title, 3f, UIArt.Ember, TextAlign.Center, true);
            label.ShadowColor = new Color(0.1f, 0.04f, 0.02f, 0.9f);
        }

        private void Row(float x, int index, Func<string> text, Action<int> step, Func<bool> enabled = null)
        {
            var button = new UIButton(Root, text(), new Vector2(0.5f, 0.5f), new Vector2(x, FirstRowY - index * RowSpacing), RowSize, 2.5f);
            button.OnStep = direction =>
            {
                step(direction);
                Refresh();
            };
            _rows.Add((button, text, enabled));
            Menu.Add(button);
        }

        /// <summary>Rewrites every row from the current settings (a change to one can change another, like VSync).</summary>
        public void Refresh()
        {
            foreach (var (button, text, enabled) in _rows)
            {
                button.Label.Text = text();
                button.Interactable = enabled == null || enabled();
            }
        }

        public override void Show()
        {
            Refresh();
            base.Show();
        }

        /// <summary>The row buttons in order, for the settings self-test.</summary>
        public IReadOnlyList<UIButton> DebugRows
        {
            get
            {
                var buttons = new List<UIButton>();
                foreach (var row in _rows)
                {
                    buttons.Add(row.button);
                }
                return buttons;
            }
        }
    }
}
