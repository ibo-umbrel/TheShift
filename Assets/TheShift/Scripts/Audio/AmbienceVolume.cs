using UnityEngine;

namespace TheShift.Audio
{
    /// <summary>
    /// Keeps a looping ambience source (a waterfall's roar) at its own volume times the player's ambience setting,
    /// following the setting while the game runs.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AmbienceVolume : MonoBehaviour
    {
        private AudioSource _source;
        private float _baseVolume;

        public static void Attach(AudioSource source, float baseVolume)
        {
            var follower = source.gameObject.AddComponent<AmbienceVolume>();
            follower._source = source;
            follower._baseVolume = baseVolume;
            follower.Apply();
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        private void Apply()
        {
            if (_source != null)
            {
                _source.volume = _baseVolume * GameSettings.AmbienceMix;
            }
        }
    }
}
