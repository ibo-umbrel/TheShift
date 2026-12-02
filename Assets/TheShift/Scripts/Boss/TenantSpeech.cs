using TheShift.Audio;
using TheShift.UI;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// What the Tenant says: a subtitle, a murmur of synthesised syllables from its mouth, and its jaw moving with
    /// them. Important lines interrupt; idle taunts wait their turn so it never talks over itself.
    /// </summary>
    public sealed class TenantSpeech
    {
        public const string Speaker = "Hollowmere";

        public static readonly string[] EyeTaunts =
        {
            "That was my favourite eye.",
            "Rude. I have plenty more.",
            "Stop poking the furniture!"
        };

        public static readonly string[] FallTaunts =
        {
            "Down you go. Mind the clouds.",
            "Gravity is my landlord too.",
            "Bye now. Close the door on your way out."
        };

        public static readonly string[] ReturnTaunts =
        {
            "Back again? I tidied up while you were gone.",
            "The whale caught you. Traitor.",
            "You again. I changed the locks."
        };

        public static readonly string[] SlamTaunts =
        {
            "Hold still.",
            "Mind the step.",
            "Shoo."
        };

        private readonly Tenant _tenant;
        private readonly BossHud _hud;
        private float _syllablesLeft;
        private float _nextSyllable;
        private float _syllableOpen;
        private float _busyUntil;
        private float _quietUntil;

        public TenantSpeech(Tenant tenant, BossHud hud)
        {
            _tenant = tenant;
            _hud = hud;
        }

        public bool Speaking => Time.time < _busyUntil;

        /// <summary>Says a line now, cutting off whatever it was saying.</summary>
        public void Say(string line)
        {
            int words = line.Split(' ').Length;
            _syllablesLeft = Mathf.Clamp(Mathf.RoundToInt(words * 1.5f), 2, 22);
            _nextSyllable = Time.time;
            float duration = _syllablesLeft * 0.2f;
            _busyUntil = Time.time + duration + 0.4f;
            _quietUntil = Time.time + duration + 4f;
            _hud.Say(Speaker, line, duration + 1.8f);
        }

        /// <summary>A taunt, only if it is not already talking and has been quiet for a while.</summary>
        public void Taunt(string line)
        {
            if (Time.time < _quietUntil)
            {
                return;
            }
            Say(line);
        }

        public void Taunt(string[] lines)
        {
            Taunt(lines[Random.Range(0, lines.Length)]);
        }

        public void Tick()
        {
            if (_syllablesLeft > 0 && Time.time >= _nextSyllable)
            {
                _syllablesLeft--;
                // Heard from the whole back of the whale, like a voice in a big room.
                AudioManager.Instance?.PlayAt(SoundId.TenantVoice, _tenant.HeadPosition, 1f, 0.12f, 160f, Random.Range(0.92f, 1.04f));
                _syllableOpen = 1f;
                _nextSyllable = Time.time + Random.Range(0.17f, 0.24f);
            }
            _syllableOpen = Mathf.MoveTowards(_syllableOpen, 0f, Time.deltaTime * 6f);
            _tenant.Talk(_syllableOpen);
        }
    }
}
