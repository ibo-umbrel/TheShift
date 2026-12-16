using TheShift.Audio;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>The player's torch: F lights it or puts it out. It glows warm around the player and flickers.</summary>
    public sealed class PlayerTorch : MonoBehaviour
    {
        public bool On { get; private set; }

        /// <summary>Where the flame is, for the light and for LAN guests drawing this player.</summary>
        public Vector3 FlamePosition => _player.EyePosition - _player.CameraRig.right * 0.35f + _player.LookDirection * 0.45f + Vector3.down * 0.12f;

        private PlayerController _player;
        private FirstPersonHands _hands;
        private AudioSource _crackle;
        private float _strength;

        public void Initialise(PlayerController player, FirstPersonHands hands)
        {
            _player = player;
            _hands = hands;
            _crackle = gameObject.AddComponent<AudioSource>();
            _crackle.clip = SoundBank.Get(SoundId.TorchLoop);
            _crackle.loop = true;
            _crackle.playOnAwake = false;
            _crackle.spatialBlend = 0f;
            _crackle.volume = 0f;
            _crackle.priority = 40;
        }

        public void SetOn(bool on)
        {
            if (on == On)
            {
                return;
            }
            On = on;
            _hands.SetTorch(on);
            AudioManager.Instance?.Play(on ? SoundId.TorchOn : SoundId.TorchOff, 0.4f, 0.06f);
            if (on && !_crackle.isPlaying)
            {
                _crackle.Play();
            }
        }

        private void Update()
        {
            if (_player == null)
            {
                return;
            }
            if (_player.MovementEnabled && _player.Input.TorchPressed)
            {
                SetOn(!On);
            }

            float dt = Time.deltaTime;
            // Lights up quickly, dies down a little slower, like a real flame.
            _strength = Mathf.MoveTowards(_strength, On ? 1f : 0f, dt * (On ? 5f : 3f));
            _crackle.volume = _strength * 0.1f * GameSettings.EffectsMix;
            if (_strength <= 0f && _crackle.isPlaying)
            {
                _crackle.Stop();
            }
            if (_strength > 0f)
            {
                float t = Time.time;
                float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(t * 7f, 0.3f) + 0.04f * Mathf.Sin(t * 23f);
                TorchLights.Submit(FlamePosition, _strength * flicker * GameConfig.TorchIntensity);
            }
        }
    }
}
