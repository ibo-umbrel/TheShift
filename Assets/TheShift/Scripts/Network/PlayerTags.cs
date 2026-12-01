using System.Collections.Generic;
using TheShift.UI;
using UnityEngine;

namespace TheShift.Network
{
    /// <summary>Names floating over the other climbers in a LAN game, plus a small player count in the corner.</summary>
    public sealed class PlayerTags
    {
        private const float MaxDistance = 80f;

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly PixelText _status;
        private readonly Dictionary<byte, PixelText> _labels = new Dictionary<byte, PixelText>();
        private readonly HashSet<byte> _seen = new HashSet<byte>();

        public bool Visible { get; set; }

        public PlayerTags(Transform canvas)
        {
            _root = UIFactory.Stretch("Player tags", canvas);
            _root.SetAsFirstSibling();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _status = UIFactory.Label("LAN status", _root, new Vector2(0f, 1f), new Vector2(370f, -36f), new Vector2(700f, 30f), "", 2f, UIArt.Cream, TextAlign.Left);
            _status.ShadowColor = new Color(0f, 0f, 0f, 0.8f);
        }

        public void Tick(LanSession session, Camera camera, float dt)
        {
            bool show = Visible && session != null && session.Online && camera != null;
            _group.alpha = Mathf.MoveTowards(_group.alpha, show ? 1f : 0f, dt * 4f);
            if (session == null || !session.Online)
            {
                foreach (var label in _labels.Values)
                {
                    Object.Destroy(label.gameObject);
                }
                _labels.Clear();
                _status.Text = "";
                return;
            }

            // The host's address stays in view so friends can type it into Direct connect.
            string role = session.Mode == LanMode.Host ? $"Open to LAN at {session.HostAddress}:{session.HostPort}" : "LAN game";
            _status.Text = $"{role}  ·  {session.PlayerCount} of {GameConfig.LanMaxPlayers} climbers";

            _seen.Clear();
            foreach (var remote in session.Remotes)
            {
                _seen.Add(remote.Id);
                if (!_labels.TryGetValue(remote.Id, out var label))
                {
                    label = UIFactory.Label("Tag " + remote.DisplayName, _root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 30f), remote.DisplayName, 2f, Color.Lerp(remote.Colour, Color.white, 0.55f), TextAlign.Center, true);
                    label.ShadowColor = new Color(0f, 0f, 0f, 0.85f);
                    _labels[remote.Id] = label;
                }
                Place(label, remote, camera);
            }
            var gone = new List<byte>();
            foreach (var id in _labels.Keys)
            {
                if (!_seen.Contains(id))
                {
                    gone.Add(id);
                }
            }
            foreach (var id in gone)
            {
                Object.Destroy(_labels[id].gameObject);
                _labels.Remove(id);
            }
        }

        private void Place(PixelText label, RemotePlayer remote, Camera camera)
        {
            Vector3 world = remote.HeadTop + Vector3.up * 0.35f;
            Vector3 screen = camera.WorldToScreenPoint(world);
            float distance = Vector3.Distance(camera.transform.position, world);
            bool visible = remote.HasState && remote.gameObject.activeInHierarchy && screen.z > 0.1f && distance < MaxDistance;
            label.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
            label.rectTransform.anchoredPosition = local;
            // Far names fade a little so a crowd at the summit does not become a wall of text.
            var c = label.color;
            c.a = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(20f, MaxDistance, distance));
            label.color = c;
        }
    }
}
