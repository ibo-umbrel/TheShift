using System;
using System.Collections.Generic;
using TheShift.Network;
using UnityEngine;

namespace TheShift.UI
{
    /// <summary>Lists the worlds open on the local network and joins one, like Minecraft's LAN server list.</summary>
    public sealed class LanBrowserScreen : MenuScreen
    {
        private const int Slots = 5;

        public Action<LanHostInfo> OnJoin;
        public Action OnBack;
        public Action OnDirect;

        private readonly UIButton[] _slots = new UIButton[Slots];
        private readonly LanHostInfo[] _shown = new LanHostInfo[Slots];
        private readonly PixelText _status;
        private string _statusOverride;
        private float _dots;

        public LanBrowserScreen(Transform canvas)
        {
            CreateRoot(canvas, "LAN games");
            var dim = UIFactory.Stretch("Dim", Root);
            UIFactory.Image(dim, UIArt.Solid, new Color(0.05f, 0.03f, 0.05f, 0.5f));
            var title = UIFactory.Label("Heading", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 80f), "Join a LAN game", 6f, UIArt.Cream, TextAlign.Center, true);
            title.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            _status = UIFactory.Label("Status", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1200f, 34f), "", 2f, new Color(1f, 0.9f, 0.75f), TextAlign.Center);
            _status.ShadowColor = new Color(0f, 0f, 0f, 0.8f);

            for (int i = 0; i < Slots; i++)
            {
                int index = i;
                var button = new UIButton(Root, "World", new Vector2(0.5f, 0.5f), new Vector2(0f, 160f - i * 88f), new Vector2(640f, 76f), 3f);
                button.OnClick = () =>
                {
                    if (_shown[index] != null)
                    {
                        OnJoin?.Invoke(_shown[index]);
                    }
                };
                button.Root.gameObject.SetActive(false);
                _slots[i] = button;
                Menu.Add(button);
            }
            var direct = new UIButton(Root, "Direct connect", new Vector2(0.5f, 0.5f), new Vector2(-170f, -300f), new Vector2(320f, 72f), 3f);
            direct.OnClick = () => OnDirect?.Invoke();
            Menu.Add(direct);
            var back = new UIButton(Root, "Back", new Vector2(0.5f, 0.5f), new Vector2(170f, -300f), new Vector2(320f, 72f), 3f);
            back.OnClick = () => OnBack?.Invoke();
            Menu.Add(back);

            var help = UIFactory.Label("Help", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, -380f), new Vector2(1400f, 30f), "To host, start a climb, press Esc and choose Open to LAN", 2f, new Color(1f, 0.9f, 0.75f, 0.8f), TextAlign.Center);
            help.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
        }

        /// <summary>Shows a fixed message (joining, an error) instead of the scanning text; null goes back to scanning.</summary>
        public void SetStatus(string text)
        {
            _statusOverride = text;
        }

        public void SetHosts(List<LanHostInfo> hosts)
        {
            for (int i = 0; i < Slots; i++)
            {
                var host = i < hosts.Count ? hosts[i] : null;
                _shown[i] = host;
                var button = _slots[i];
                button.Root.gameObject.SetActive(host != null);
                if (host == null)
                {
                    continue;
                }
                button.Label.Text = $"{host.WorldName}  ·  {host.Players} of {host.MaxPlayers}";
                button.Interactable = !host.Full && _statusOverride == null;
            }
            _hostCount = hosts.Count;
        }

        private int _hostCount;

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (!Shown)
            {
                return;
            }
            _dots += dt * 2f;
            if (_statusOverride != null)
            {
                _status.Text = _statusOverride;
            }
            else
            {
                string dots = new string('.', 1 + (int)_dots % 3);
                _status.Text = _hostCount == 0 ? "Looking for worlds on your network" + dots : "Choose a world to join";
            }
        }
    }

    /// <summary>
    /// Joins a world by typing its address, like Minecraft's Direct connect: "192.168.1.20" or "192.168.1.20:47821".
    /// Useful when the world does not show up in the list (another subnet, a VPN, a firewall blocking discovery).
    /// </summary>
    public sealed class DirectConnectScreen : MenuScreen
    {
        public Action<string> OnJoin;
        public Action OnBack;

        private readonly UITextField _field;
        private readonly PixelText _status;
        private readonly UIButton _join;
        private string _statusText = "";

        public string Address
        {
            get => _field.Value;
            set => _field.Value = value;
        }

        public DirectConnectScreen(Transform canvas)
        {
            CreateRoot(canvas, "Direct connect");
            Menu.KeyboardEnabled = false;
            var dim = UIFactory.Stretch("Dim", Root);
            UIFactory.Image(dim, UIArt.Solid, new Color(0.05f, 0.03f, 0.05f, 0.5f));
            var title = UIFactory.Label("Heading", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(900f, 80f), "Direct connect", 6f, UIArt.Cream, TextAlign.Center, true);
            title.ShadowColor = new Color(0.12f, 0.05f, 0.03f, 0.9f);
            var label = UIFactory.Label("Label", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(720f, 34f), "World address", 3f, UIArt.Cream, TextAlign.Left, true);
            label.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
            _field = new UITextField(Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(720f, 80f), "192.168.1.20:" + GameConfig.LanGamePort);
            _field.OnSubmit = Submit;
            var help = UIFactory.Label("Help", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1200f, 30f), "The host sees its address in the corner after choosing Open to LAN. The port is optional", 2f, new Color(1f, 0.9f, 0.75f, 0.8f), TextAlign.Center);
            help.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
            _status = UIFactory.Label("Status", Root, new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1400f, 34f), "", 2f, new Color(1f, 0.85f, 0.6f), TextAlign.Center);
            _status.ShadowColor = new Color(0f, 0f, 0f, 0.8f);

            _join = new UIButton(Root, "Join", new Vector2(0.5f, 0.5f), new Vector2(-170f, -150f), new Vector2(320f, 84f), 4f);
            _join.OnClick = Submit;
            Menu.Add(_join);
            var back = new UIButton(Root, "Back", new Vector2(0.5f, 0.5f), new Vector2(170f, -150f), new Vector2(320f, 84f), 3f);
            back.OnClick = () => OnBack?.Invoke();
            Menu.Add(back);
        }

        private void Submit()
        {
            if (_join.Interactable)
            {
                OnJoin?.Invoke(_field.Value);
            }
        }

        /// <summary>Shows progress or an error; while busy (joining) the Join button is disabled.</summary>
        public void SetStatus(string text, bool busy)
        {
            _statusText = text ?? "";
            _join.Interactable = !busy;
        }

        public override void Show()
        {
            base.Show();
            _field.Attach();
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (!Shown)
            {
                _field.Detach();
                return;
            }
            _field.Tick(dt);
            _status.Text = _statusText;
        }
    }
}
