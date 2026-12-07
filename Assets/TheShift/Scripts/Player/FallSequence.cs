using System;
using TheShift.Audio;
using TheShift.World;
using UnityEngine;

namespace TheShift.Player
{
    /// <summary>
    /// Falling off an island: once the player drops past the fall line the view tips up toward the islands shrinking
    /// overhead, the wind roars, arms flail, air streaks past, the clouds swallow everything in white, and the player
    /// wakes back at the latest checkpoint: the start of the level being climbed, which is the previous summit.
    /// </summary>
    public sealed class FallSequence : MonoBehaviour
    {
        private enum State
        {
            Idle,
            Falling,
            Recovering
        }

        public bool Active => _state != State.Idle;
        public bool IsFalling => _state == State.Falling;
        public int FallCount { get; private set; }

        /// <summary>Where a fall carries the player back to, and the way they face there.</summary>
        public Vector3 Checkpoint { get; private set; }
        public float CheckpointYaw { get; private set; }
        public bool HasCheckpoint { get; private set; }

        /// <summary>The fall line the last fall crossed (it depends on the level and what lies below).</summary>
        public float LastFallLine { get; private set; } = GameConfig.FallLineY;

        public event Action Started;
        public event Action Respawned;

        private State _state;
        private float _timer;
        private float _whiteout;
        private PlayerController _player;
        private FirstPersonHands _hands;
        private GameWorld _world;
        private ParticleSystem _streaks;
        private static readonly Color WhiteoutColor = new Color(1f, 0.94f, 0.9f);

        public void Initialise(PlayerController player, FirstPersonHands hands, GameWorld world)
        {
            _player = player;
            _hands = hands;
            _world = world;

            _streaks = ParticleFactory.Create("Air streaks", player.CameraRig, ParticleFactory.AdditiveMaterial, 160);
            _streaks.transform.localPosition = new Vector3(0, -6f, 3f);
            var main = _streaks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(1f, 0.95f, 0.9f, 0.35f);
            var shape = _streaks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 4f;
            shape.rotation = new Vector3(-90f, 0, 0);
            var velocity = _streaks.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(30f, 45f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var renderer = _streaks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.08f;
            renderer.lengthScale = 2f;
            _streaks.Play();
            SetStreaks(0f);
            Shader.SetGlobalVector("_ShiftFallTint", new Vector4(WhiteoutColor.r, WhiteoutColor.g, WhiteoutColor.b, 0f));
        }

        private void SetStreaks(float amount)
        {
            var emission = _streaks.emission;
            emission.rateOverTime = 140f * amount;
        }

        private void Update()
        {
            if (_player == null || _world == null || !_world.Ready)
            {
                return;
            }
            float dt = Time.deltaTime;
            switch (_state)
            {
                case State.Idle:
                    // Only crossing the fall line is a fall. Above it a drop may always end on a block, however high
                    // it is, so the player's own ground contact decides it there.
                    if (_player.MovementEnabled)
                    {
                        float line = _world.FallLineAt(_player.Position);
                        if (_player.Position.y < line)
                        {
                            LastFallLine = line;
                            Begin();
                        }
                    }
                    break;
                case State.Falling:
                    UpdateFalling(dt);
                    break;
                case State.Recovering:
                    UpdateRecovering(dt);
                    break;
            }
        }

        /// <summary>Makes this the point every later fall returns to.</summary>
        public void SetCheckpoint(Vector3 position, float yaw)
        {
            Checkpoint = position;
            CheckpointYaw = yaw;
            HasCheckpoint = true;
        }

        private void Begin()
        {
            _state = State.Falling;
            _timer = 0f;
            _whiteout = 0f;
            FallCount++;
            _player.TerminalVelocity = 34f;
            AudioManager.Instance?.Play(SoundId.Whoosh, 0.5f, 0.05f, 0.8f);
            Started?.Invoke();
        }

        private void UpdateFalling(float dt)
        {
            _timer += dt;
            float intensity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_timer / 1.4f));
            _player.ExtraFov = 24f * intensity;
            _player.ShakeAmount = Mathf.Max(_player.ShakeAmount, 0.18f * intensity);
            // Tip the view up so the island can be seen shrinking away overhead.
            float desired = 62f - _player.Pitch;
            _player.PitchBias = Mathf.Lerp(_player.PitchBias, desired * 0.75f * intensity, 1f - Mathf.Exp(-1.5f * dt));
            _hands.FallPose = intensity;
            SetStreaks(intensity);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.FallIntensity = intensity;
            }
            if (PostFx.Instance != null)
            {
                PostFx.Instance.FallAmount = intensity;
            }

            float y = _player.Position.y;
            if (y < GameConfig.CloudSeaHeight + 14f || _timer > 7.5f)
            {
                _whiteout = Mathf.MoveTowards(_whiteout, 1f, dt * 0.9f);
            }
            Shader.SetGlobalVector("_ShiftFallTint", new Vector4(WhiteoutColor.r, WhiteoutColor.g, WhiteoutColor.b, _whiteout));

            if (_whiteout >= 1f || y < GameConfig.FallRespawnHeight - 30f)
            {
                Respawn();
            }
        }

        private void Respawn()
        {
            _state = State.Recovering;
            _timer = 0f;
            // Every fall starts the level again at its checkpoint, facing the way the level's climb begins.
            WorldLayout layout = _world.Layout;
            Vector3 point = HasCheckpoint ? Checkpoint : layout.Spawn;
            float yaw = HasCheckpoint ? CheckpointYaw : layout.SpawnYaw;
            _player.ResetTo(ClearOfBlocks(point), yaw, -6f);
            _player.MovementEnabled = false;
            _hands.FallPose = 0f;
            SetStreaks(0f);
            AudioManager.Instance?.Play(SoundId.Whoosh, 0.45f, 0.05f, 1.2f);
            AudioManager.Instance?.Play(SoundId.Land, 0.5f);
            Respawned?.Invoke();
        }

        /// <summary>The player may have built on the checkpoint since: rise out of any block placed there.</summary>
        private Vector3 ClearOfBlocks(Vector3 point)
        {
            for (int k = 0; k < 6 && _player.Collides(point); k++)
            {
                point.y = Mathf.Floor(point.y) + 1.02f;
            }
            return point;
        }

        private void UpdateRecovering(float dt)
        {
            _timer += dt;
            _whiteout = Mathf.MoveTowards(_whiteout, 0f, dt * 0.8f);
            Shader.SetGlobalVector("_ShiftFallTint", new Vector4(WhiteoutColor.r, WhiteoutColor.g, WhiteoutColor.b, _whiteout));
            float ease = 1f - Mathf.Clamp01(_timer / 1.2f);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.FallIntensity = ease * 0.5f;
            }
            if (PostFx.Instance != null)
            {
                PostFx.Instance.FallAmount = ease * 0.5f;
            }
            if (_timer > 0.5f)
            {
                _player.MovementEnabled = true;
            }
            if (_whiteout <= 0f && _timer > 1.2f)
            {
                _state = State.Idle;
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.FallIntensity = 0f;
                }
            }
        }

        /// <summary>Cancel any fall state (used when returning to the title screen).</summary>
        public void ResetState()
        {
            _state = State.Idle;
            _whiteout = 0f;
            Shader.SetGlobalVector("_ShiftFallTint", new Vector4(WhiteoutColor.r, WhiteoutColor.g, WhiteoutColor.b, 0f));
            SetStreaks(0f);
            if (_hands != null)
            {
                _hands.FallPose = 0f;
            }
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.FallIntensity = 0f;
            }
        }
    }
}
