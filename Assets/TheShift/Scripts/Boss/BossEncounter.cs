using System.Collections.Generic;
using TheShift.Audio;
using TheShift.Environment;
using TheShift.Player;
using TheShift.UI;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// The summit's last chapter. The sky whale arrives at the summit, crusted with blight; the player steps onto
    /// its back as it lifts away; Hollowmere, the Tenant, rises from the crust and fights in three phases (its
    /// eyes, its brood, and the whale itself, rolled and dived under its control); when it dies the whale is freed,
    /// the player flies it, and the journey ends in the summit's column of light.
    /// Runs before the whale and the player each frame, so both act on this frame's decisions.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class BossEncounter : MonoBehaviour
    {
        public enum Stage
        {
            Arrival,
            Docked,
            Takeoff,
            Reveal,
            Fight,
            Victory,
            Ride,
            Ending,
            Done
        }

        public enum Phase
        {
            Eyes,
            Brood,
            Whale
        }

        private enum WhaleMove
        {
            Cruise,
            RollWarn,
            Roll,
            DiveWarn,
            Dive,
            Exhausted
        }

        private GameDirector _director;
        private PlayerController _player;
        private FirstPersonHands _hands;
        private FallSequence _fall;
        private Camera _camera;
        private Hud _climbHud;
        private DayNightCycle _cycle;
        private Beacon _beacon;
        private Vector3 _beaconPos;

        private GreatWhale _whale;
        private WhaleDeck _deck;
        private Tenant _tenant;
        private TenantSpeech _speech;
        private BossFx _fx;
        private BossHud _hud;
        private BossMusic _music;
        private WhaleRide _ride;
        private Material _minionMaterial;
        private GameObject _lodgerPrefab;
        private GameObject _sacPrefab;
        private readonly List<Lodger> _lodgers = new List<Lodger>();
        private readonly List<BroodSac> _sacs = new List<BroodSac>();
        private readonly Dictionary<TentacleArm, Telegraph> _slamRings = new Dictionary<TentacleArm, Telegraph>();
        private readonly int[] _eyeHits = new int[4];
        private readonly Vector3[] _armRestDir = new Vector3[4];

        private Stage _stage = Stage.Arrival;
        private float _stageTime;
        private Phase _phase = Phase.Eyes;
        private float _phaseTime;
        private float _health = BossConfig.MaxHealth;
        private float _attackTimer;
        private float _swingTimer;
        private float _impactAt = -1f;
        private float _hitCooldown;
        private int _fallsThisFight;

        // Arrival and docking.
        private Vector3 _openDir;
        private Vector3 _dockPos;
        private float _dockYaw;
        private Vector3 _arrivalStart;
        private Vector3 _arrivalControl;
        private Vector3 _boardLocal;
        private Vector3 _respawnLocal;

        // The fight's flight.
        private Vector3 _orbitCentre;
        private float _orbitAngle;
        private float _altitudeOffset;

        // Spit.
        private bool _spitFlying;
        private float _spitTime;
        private Vector3 _spitFromLocal;
        private Vector3 _spitToLocal;
        private Telegraph _spitRing;

        // Glare.
        private bool _glaring;
        private float _glareTime;
        private Vector3 _glareAimLocal;
        private bool _glareHit;
        private Telegraph _glareLine;
        private Telegraph _glareBeam;
        private Telegraph _warmupDecal;
        private bool _glareTaught;

        // The whale under its control.
        private WhaleMove _move = WhaleMove.Cruise;
        private float _moveTime;
        private float _rollSign = 1f;
        private float _windowDamage;
        private int _cycleCount;
        private bool _gripTaught;
        private bool _diveTaught;

        // Cutscene camera.
        private Vector3 _shotPosition;
        private Quaternion _shotRotation;
        private bool _cinematic;
        private float _cinematicShake;

        // Victory.
        private int _eyesPopped;
        private float _nextEyePop;
        private bool _songPlayed;

        public Stage CurrentStage => _stage;
        public Phase CurrentPhase => _phase;
        public float Health => _health;
        public GreatWhale Whale => _whale;
        public Tenant Tenant => _tenant;
        public WhaleDeck Deck => _deck;
        public Vector3 BoardLocal => _boardLocal;
        public WhaleRide Ride => _ride;
        public int LodgerCount => _lodgers.Count;
        public IReadOnlyList<BroodSac> Sacs => _sacs;
        public bool Exhausted => _move == WhaleMove.Exhausted;
        public bool PlayerOnDeck => _player != null && _deck != null && _player.Frame == _deck;
        /// <summary>The menu may open during play, but not in the middle of a cutscene.</summary>
        public bool AllowPause => !_cinematic;

        // ---------------------------------------------------------------- set-up

        public void Initialise(GameDirector director, Vector3 beacon)
        {
            _director = director;
            _player = director.Player;
            _hands = director.Hands;
            _fall = director.Fall;
            _camera = director.MainCamera;
            _climbHud = director.Hud;
            _cycle = director.Cycle;
            _beacon = director.SummitBeacon;
            _beaconPos = beacon;

            _fx = new GameObject("Boss effects").AddComponent<BossFx>();
            _fx.transform.SetParent(transform, false);
            _fx.Initialise(_player);
            _hud = new BossHud(director.Canvas.transform);
            _music = new GameObject("Boss music").AddComponent<BossMusic>();
            _music.transform.SetParent(transform, false);
            _music.Initialise();

            _whale = new GameObject("Great whale").AddComponent<GreatWhale>();
            _whale.Initialise();
            _deck = _whale.Deck;
            _tenant = new GameObject("Tenant").AddComponent<Tenant>();
            _tenant.Initialise(_whale.transform, _whale.MountLocal);
            _tenant.Emerge = 0f;
            _speech = new TenantSpeech(_tenant, _hud);
            for (int i = 0; i < _tenant.Arms.Length; i++)
            {
                if (_tenant.Arms[i] != null)
                {
                    _armRestDir[i] = _tenant.transform.InverseTransformDirection(_tenant.Arms[i].Tip - _tenant.Arms[i].Root.position).normalized;
                    _tenant.Arms[i].State = TentacleArm.ArmState.Retracted;
                }
            }

            _minionMaterial = new Material(Resources.Load<Shader>("Shaders/ShiftCreature")) { name = "Brood" };
            _minionMaterial.SetFloat("_Emission", 3f);
            _minionMaterial.SetFloat("_Pulse", 0.7f);
            _minionMaterial.SetFloat("_CellSize", 0.12f);
            _minionMaterial.SetColor("_Tint", new Color(1.4f, 1.3f, 1.35f));
            _minionMaterial.SetColor("_RimColor", new Color(0.5f, 0.24f, 0.3f));
            _lodgerPrefab = Resources.Load<GameObject>("Models/Lodger");
            _sacPrefab = Resources.Load<GameObject>("Models/BroodSac");

            _ride = new WhaleRide(_whale, _player, _camera, director.World, _climbHud, _beaconPos, _fx);
            _glareLine = _fx.Line(_whale.transform, BossFx.Rose);
            _glareLine.SetActive(false);
            _glareBeam = _fx.Beam(_whale.transform, new Color(1f, 0.55f, 0.75f));

            _fall.RespawnOverride = RespawnOnWhale;
            PlanDocking();
            FindRespawnPoint();
            BeginArrival();
        }

        /// <summary>
        /// Chooses where the whale parks: its head just past the summit's edge, on the side of the summit with the
        /// most open sky, so its long body hangs over nothing.
        /// </summary>
        private void PlanDocking()
        {
            var world = _director.World;
            float bestScore = float.MinValue;
            Vector3 best = Vector3.forward;
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                int clear = 0;
                for (int d = 18; d <= 150; d += 6)
                {
                    bool blocked = false;
                    for (int h = -30; h <= 24 && !blocked; h += 6)
                    {
                        for (int s = -2; s <= 2 && !blocked; s++)
                        {
                            Vector3 side = new Vector3(dir.z, 0f, -dir.x) * (s * 7f);
                            Vector3 p = _beaconPos + dir * d + side + Vector3.up * h;
                            blocked = world.IsSolid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                        }
                    }
                    if (blocked)
                    {
                        break;
                    }
                    clear++;
                }
                // Prefer facing away from the other islands (the world's centre) when several are equally open.
                Vector3 centre = new Vector3(GameConfig.WorldSizeX * 0.5f, _beaconPos.y, GameConfig.WorldSizeZ * 0.5f);
                float outward = Vector3.Dot(dir, (_beaconPos - centre).normalized);
                float score = clear + outward * 2f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = dir;
                }
            }
            _openDir = best;

            // Walk out from the beacon to the island's edge along the walkable ground (up or down a step or two at a time,
            // never onto a ledge further below), and note the ground height there.
            int floorY = Mathf.FloorToInt(_beaconPos.y) - 3;
            float edge = 8f;
            int edgeTop = floorY;
            for (float d = 4f; d < 40f; d += 0.5f)
            {
                Vector3 p = _beaconPos + _openDir * d;
                int top = TopSolid(world, p, edgeTop + 2, edgeTop - 2);
                if (top == int.MinValue)
                {
                    break;
                }
                edge = d;
                edgeTop = top;
            }

            // The boarding point on the whale: the centre line of its head, a few blocks back from the nose.
            int noseZ = int.MinValue;
            for (int z = _deck.Max.z; z >= _deck.Min.z; z--)
            {
                if (_deck.StandHeight(0, z, _deck.Max.y + 2) != int.MinValue)
                {
                    noseZ = z;
                    break;
                }
            }
            if (noseZ == int.MinValue)
            {
                noseZ = 40;
            }
            int boardZ = noseZ - 4;
            int boardY = _deck.StandHeight(0, boardZ, _deck.Max.y + 2);
            _boardLocal = new Vector3(0.5f, boardY == int.MinValue ? 10f : boardY, boardZ + 0.5f);

            // Park facing the summit with the top of the nose against the edge and level with the ground there, so the
            // player can walk straight on (the last solid sample is up to half a block short of the true edge).
            int noseY = _deck.StandHeight(0, noseZ, _deck.Max.y + 2);
            Vector3 noseTop = new Vector3(0.5f, noseY == int.MinValue ? _boardLocal.y : noseY, noseZ + 1f);
            _dockYaw = Mathf.Atan2(-_openDir.x, -_openDir.z) * Mathf.Rad2Deg;
            Vector3 target = _beaconPos + _openDir * (edge + 0.5f);
            target.y = edgeTop + 1f;
            _dockPos = target - Quaternion.Euler(0f, _dockYaw, 0f) * noseTop;
            Vector3 side2 = new Vector3(_openDir.z, 0f, -_openDir.x);
            _arrivalStart = _dockPos + _openDir * 240f + Vector3.up * 50f + side2 * 120f;
            _arrivalControl = _dockPos + _openDir * 90f + side2 * -40f + Vector3.up * 10f;

            _orbitCentre = _beaconPos + _openDir * (BossConfig.FightOrbitRadius + 40f);
            _orbitCentre.y = _beaconPos.y + BossConfig.FightAltitude;
            Debug.Log($"[TheShift] Boss: whale docks {edge + 0.5f:F1} m out toward ({_openDir.x:F2}, {_openDir.z:F2}), deck runs {_deck.RunCount}");
        }

        private static int TopSolid(TheShift.World.GameWorld world, Vector3 p, int fromY, int toY)
        {
            int x = Mathf.FloorToInt(p.x);
            int z = Mathf.FloorToInt(p.z);
            for (int y = fromY; y >= toY; y--)
            {
                if (world.IsSolid(x, y, z))
                {
                    return y;
                }
            }
            return int.MinValue;
        }

        /// <summary>Where a player thrown off wakes: on the whale's centre line, a short walk in front of the Tenant.</summary>
        private void FindRespawnPoint()
        {
            Vector3 mount = _whale.MountLocal;
            for (int dz = 14; dz < 40; dz += 2)
            {
                int x = Mathf.FloorToInt(mount.x);
                int z = Mathf.FloorToInt(mount.z) + dz;
                int y = _deck.StandHeight(x, z, _deck.Max.y + 2);
                if (y != int.MinValue)
                {
                    _respawnLocal = new Vector3(x + 0.5f, y + 0.02f, z + 0.5f);
                    return;
                }
            }
            _respawnLocal = _boardLocal;
        }

        // ---------------------------------------------------------------- flow

        private void SetStage(Stage stage)
        {
            _stage = stage;
            _stageTime = 0f;
            // While it waits at the summit the whale is solid to the player before they board (once aboard they
            // walk its grid as their frame).
            _player.Obstacle = stage == Stage.Docked ? _deck : null;
        }

        private void BeginArrival()
        {
            SetStage(Stage.Arrival);
            _whale.Place(_arrivalStart, _dockYaw);
            _whale.Speed = 16f;
            _whale.SetGlow(1.4f, 0.6f);
            _cycle.Running = false;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.MusicEnabled = false;
            }
            _climbHud.ShowClimbWidgets = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _whale == null)
            {
                return;
            }
            _stageTime += dt;
            _hud.Tick(Time.unscaledDeltaTime);
            _speech.Tick();
            switch (_stage)
            {
                case Stage.Arrival:
                    UpdateArrival(dt);
                    break;
                case Stage.Docked:
                    UpdateDocked(dt);
                    break;
                case Stage.Takeoff:
                    UpdateTakeoff(dt);
                    break;
                case Stage.Reveal:
                    UpdateReveal(dt);
                    break;
                case Stage.Fight:
                    UpdateFight(dt);
                    break;
                case Stage.Victory:
                    UpdateVictory(dt);
                    break;
                case Stage.Ride:
                    _ride.Tick(dt);
                    _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.56f, dt * 0.0006f);
                    if (_ride.ReachedBeacon)
                    {
                        BeginEnding();
                    }
                    break;
                case Stage.Ending:
                    UpdateEnding(dt);
                    break;
                case Stage.Done:
                    UpdateDone(dt);
                    break;
            }
            if (_stage != Stage.Ride && _stage != Stage.Ending && _stage != Stage.Done)
            {
                WatchForFallOff();
            }
        }

        private void UpdateArrival(float dt)
        {
            const float duration = 14f;
            float u = Mathf.Clamp01(_stageTime / duration);
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            Vector3 p = Bezier(_arrivalStart, _arrivalControl, _dockPos, e);
            Vector3 ahead = Bezier(_arrivalStart, _arrivalControl, _dockPos, Mathf.Min(1f, e + 0.02f)) - p;
            float yaw = u < 0.98f && ahead.sqrMagnitude > 1e-4f ? Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg : _dockYaw;
            yaw = Mathf.LerpAngle(yaw, _dockYaw, Mathf.SmoothStep(0f, 1f, (u - 0.7f) / 0.3f));
            _whale.Place(p, yaw);
            _whale.Undulation = Mathf.Lerp(1.4f, 0.6f, u);
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.4f, dt * 0.01f);
            if (_stageTime > 1.5f && _stageTime - dt <= 1.5f)
            {
                _whale.Call(SoundId.WhaleGroan, 0.8f, 0.9f);
                _climbHud.ShowHint("Something huge is coming up out of the clouds", 5f);
            }
            if (_stageTime > 7f && _stageTime - dt <= 7f)
            {
                _whale.Call(SoundId.WhaleCall, 0.6f, 0.82f);
            }
            if (u >= 1f)
            {
                SetStage(Stage.Docked);
                _climbHud.ShowHint("The sky whale, sick with a dark crust. Jump onto its head", 7f);
            }
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float s = 1f - t;
            return a * (s * s) + b * (2f * s * t) + c * (t * t);
        }

        private void UpdateDocked(float dt)
        {
            _whale.Hover(_dockPos, _dockYaw, dt);
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.4f, dt * 0.01f);
            if (_stageTime > 25f && Mathf.Repeat(_stageTime, 25f) < dt)
            {
                _climbHud.ShowHint("Walk to the summit's edge and jump onto the whale's head", 6f);
                _whale.Call(SoundId.WhaleGroan, 0.6f, 1f);
            }
            if (TryBoard())
            {
                SetStage(Stage.Takeoff);
                _director.SetBossInteraction(false);
                _climbHud.ShowHint("Hold on. Something is growing out of its back", 5f);
                _whale.Call(SoundId.WhaleGroan, 0.9f, 0.85f);
                _fx.Shake(0.25f);
            }
        }

        /// <summary>Steps the player onto the whale once they stand on it.</summary>
        private bool TryBoard()
        {
            if (_player.Frame == _deck || _fall.Active)
            {
                return _player.Frame == _deck;
            }
            Vector3 local = _deck.WorldToLocal(_player.Position);
            // Standing on the whale as an obstacle (in the world's grid) can leave the feet up to half a block above
            // its top, so look a little lower as well.
            if (!StandsOnDeck(local, 0.08f) && !StandsOnDeck(local, 0.6f))
            {
                return false;
            }
            _player.AttachFrame(_deck);
            return true;
        }

        private bool StandsOnDeck(Vector3 local, float drop)
        {
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y - drop);
            int z = Mathf.FloorToInt(local.z);
            bool onTop = _deck.IsSolid(x, y, z) || _deck.IsSolid(Mathf.FloorToInt(local.x + 0.3f), y, z) || _deck.IsSolid(Mathf.FloorToInt(local.x - 0.3f), y, z);
            return onTop && !_deck.IsSolid(x, y + 1, z);
        }

        /// <summary>Playtest hook: puts the player on the whale's head at once.</summary>
        public void DebugBoard()
        {
            if (_stage == Stage.Arrival)
            {
                _stageTime = 100f;
                UpdateArrival(0.01f);
            }
            _player.TeleportOnFrame(_deck, _boardLocal + Vector3.up * 0.02f, 0f, 0f);
            _director.SetBossInteraction(false);
            if (_stage == Stage.Docked)
            {
                SetStage(Stage.Takeoff);
            }
        }

        private void UpdateTakeoff(float dt)
        {
            float rise = Mathf.Clamp01(_stageTime / 3f);
            float speed = Mathf.SmoothStep(0f, BossConfig.FightSpeed, (_stageTime - 3f) / 5f);
            _whale.Speed = speed;
            float climb = Mathf.Lerp(4f, 1f, Mathf.Clamp01((_stageTime - 3f) / 4f));
            float turn = _stageTime > 2.5f ? 14f : 0f;
            if (_whale.Position.y > _orbitCentre.y + 6f)
            {
                climb = 0f;
            }
            _whale.FlyFree(dt, turn * rise, climb * rise);
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.4f, dt * 0.01f);
            if (_player.Frame == _deck)
            {
                Vector3 toMount = _player.LocalPosition - _whale.MountLocal;
                toMount.y = 0f;
                bool near = toMount.magnitude < 26f;
                if ((_stageTime > 6f && near) || _stageTime > 16f)
                {
                    BeginReveal();
                }
                else if (_stageTime > 4f && _stageTime - dt <= 4f)
                {
                    _climbHud.ShowHint("Walk along its back toward the dark growth", 6f);
                }
            }
        }

        // ---------------------------------------------------------------- the reveal

        private void BeginCinematic()
        {
            _fx.CancelHitstop();
            _cinematic = true;
            _director.DetachCamera();
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            _player.Velocity = Vector3.zero;
            _hands.gameObject.SetActive(false);
            _climbHud.Visible = false;
            _shotPosition = _camera.transform.position;
            _shotRotation = _camera.transform.rotation;
        }

        private void EndCinematic()
        {
            _cinematic = false;
            _director.AttachCamera();
            _player.MovementEnabled = true;
            _player.LookEnabled = true;
            _player.ExtraFov = 0f;
            _hands.gameObject.SetActive(true);
            _climbHud.Visible = true;
        }

        private void BeginReveal()
        {
            SetStage(Stage.Reveal);
            BeginCinematic();
            // Face the player toward the Tenant for when control returns.
            Vector3 to = _whale.MountLocal - _player.LocalPosition;
            _player.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _player.Pitch = 12f;
            _music.Play(BossMusic.Track.Fight);
            _music.Intensity = 0;
            AudioManager.Instance?.PlayAt(SoundId.Rumble, _tenant.Pivot.position, 1f, 0f, 200f, 0.8f);
            // An invisible warning decal in view for a moment, so its shader is ready before the first slam
            // (otherwise the first one costs a visible hitch).
            _warmupDecal = _fx.Ring(_whale.transform, _whale.MountLocal + Vector3.up * 0.6f, 8f, BossFx.Rose);
            _warmupDecal.Alpha = 0f;
        }

        private void UpdateReveal(float dt)
        {
            CruiseOrbit(dt);
            float t = _stageTime;
            _tenant.Emerge = Mathf.Clamp01((t - 0.6f) / 3.2f);
            if (_warmupDecal != null && t > 1f)
            {
                _warmupDecal.Destroy();
                _warmupDecal = null;
            }
            _tenant.LookAt(_player.EyePosition);
            _cinematicShake = t < 4f ? 0.5f * Mathf.Clamp01(t / 0.6f) : Mathf.MoveTowards(_cinematicShake, 0f, dt);
            if (t > 0.6f && t < 4f)
            {
                if (Random.value < dt * 12f)
                {
                    Vector3 around = _tenant.Pivot.position + Random.insideUnitSphere * 6f;
                    _fx.Chips(around, BossFx.Chitin, 6, 6f, 0.3f);
                }
            }
            _tenant.CurrentPose = t > 2.8f && t < 5f ? Tenant.Pose.Roar : Tenant.Pose.Idle;
            if (t > 2.9f && t - dt <= 2.9f)
            {
                AudioManager.Instance?.PlayAt(SoundId.TenantRoar, _tenant.HeadPosition, 1f, 0f, 250f);
                _fx.Motes(_tenant.HeadPosition, BossFx.Rose, 60, 9f, 0.4f, 3f);
            }
            for (int i = 0; i < _tenant.Arms.Length; i++)
            {
                var arm = _tenant.Arms[i];
                if (arm != null && t > 1.6f + i * 0.35f && arm.State == TentacleArm.ArmState.Retracted)
                {
                    arm.State = TentacleArm.ArmState.Idle;
                }
            }
            if (t > 5.4f && t - dt <= 5.4f)
            {
                _speech.Say("Wipe your feet. You are standing on my house.");
            }
            if (t > 9.6f && t - dt <= 9.6f)
            {
                _hud.ShowCard(4.2f);
                AudioManager.Instance?.Play(SoundId.BossBoom, 0.8f, 0f, 0.7f);
            }
            if (t > 13.4f)
            {
                EndCinematic();
                StartFight();
            }
        }

        /// <summary>The reveal's shots: over the shoulder as it rises, its face as it speaks, then wide.</summary>
        private void RevealShot(float t, out Vector3 position, out Vector3 lookAt, out float fov)
        {
            Transform w = _whale.transform;
            Vector3 head = _tenant.HeadPosition;
            Vector3 face = _tenant.Forward;
            if (t < 5f)
            {
                Vector3 behind = _player.EyePosition - (head - _player.EyePosition).normalized * 3f + w.up * 1.2f;
                position = behind;
                lookAt = Vector3.Lerp(_tenant.Pivot.position, head, Mathf.Clamp01(t / 3.5f));
                fov = Mathf.Lerp(0f, -12f, Mathf.Clamp01(t / 5f));
            }
            else if (t < 9.4f)
            {
                position = head + face * 24f - w.up * 3.5f + w.right * 4f;
                lookAt = head + w.up * 0.5f;
                fov = -16f + (t - 5f) * -1.2f;
            }
            else
            {
                float a = (t - 9.4f) * 0.08f;
                position = w.TransformPoint(_whale.MountLocal + new Vector3(Mathf.Cos(a) * 60f, 26f, 30f + Mathf.Sin(a) * 30f));
                lookAt = _tenant.Pivot.position + w.up * 6f;
                fov = 4f;
            }
        }

        // ---------------------------------------------------------------- the fight

        private void StartFight()
        {
            SetStage(Stage.Fight);
            _phase = Phase.Eyes;
            _phaseTime = 0f;
            _attackTimer = 2.5f;
            _hud.BarVisible = true;
            _hud.SetHealth(1f);
            _hud.SetPhase("Its eyes are its weak points");
            _music.Intensity = 1;
            _speech.Say("Little climber. All that way up, just to knock on my door?");
            _climbHud.ShowHint("Strike the eyes on its tentacles when they slam down. Left click to strike", 7f);
            _tenant.CurrentPose = Tenant.Pose.Idle;
        }

        private void UpdateFight(float dt)
        {
            _phaseTime += dt;
            _attackTimer -= dt;
            _hitCooldown -= dt;
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.42f, dt * 0.002f);
            _tenant.LookAt(_player.EyePosition);

            UpdateWhaleMoves(dt);
            UpdateArmStates(dt);
            UpdateSpit(dt);
            UpdateGlare(dt);
            UpdateBrood(dt);
            UpdatePlayerAttack(dt);

            if (_attackTimer <= 0f && PlayerOnDeck && !_fall.Active)
            {
                ChooseAttack();
            }
            CheckPhaseEnd();
        }

        private void ChooseAttack()
        {
            switch (_phase)
            {
                case Phase.Eyes:
                    if (Random.value < 0.68f && TryStartSlam(true))
                    {
                        _attackTimer = Random.Range(2.4f, 3.4f);
                    }
                    else
                    {
                        StartSpit();
                        _attackTimer = Random.Range(2.2f, 3f);
                    }
                    break;
                case Phase.Brood:
                    if (!_glaring && _phaseTime > 4f && Random.value < 0.4f)
                    {
                        StartGlare();
                        _attackTimer = BossConfig.GlareCharge + BossConfig.GlareFire + Random.Range(2.5f, 3.5f);
                    }
                    else if (Random.value < 0.6f && TryStartSlam(false))
                    {
                        _attackTimer = Random.Range(3.2f, 4.2f);
                    }
                    else
                    {
                        StartSpit();
                        _attackTimer = Random.Range(2.8f, 3.6f);
                    }
                    break;
                case Phase.Whale:
                    if (_move == WhaleMove.Cruise)
                    {
                        StartWhaleMove();
                        _attackTimer = 1f;
                    }
                    else if (_move == WhaleMove.Roll || _move == WhaleMove.Dive)
                    {
                        if (Random.value < 0.5f)
                        {
                            StartSpit();
                        }
                        _attackTimer = Random.Range(2.5f, 3.5f);
                    }
                    else
                    {
                        _attackTimer = 0.5f;
                    }
                    break;
            }
        }

        private void CheckPhaseEnd()
        {
            if (_phase == Phase.Eyes && WristEyesAlive() == 0)
            {
                BeginBrood();
            }
            else if (_phase == Phase.Brood && _sacs.Count > 0 && SacsAlive() == 0)
            {
                BeginWhalePhase();
            }
            else if (_phase == Phase.Whale && _health <= 0f)
            {
                BeginVictory();
            }
        }

        private int WristEyesAlive()
        {
            int n = 0;
            foreach (var arm in _tenant.Arms)
            {
                n += arm != null && arm.EyeAlive ? 1 : 0;
            }
            return n;
        }

        private int SacsAlive()
        {
            int n = 0;
            foreach (var sac in _sacs)
            {
                n += sac.Alive ? 1 : 0;
            }
            return n;
        }

        private float PhaseFloor => _phase == Phase.Eyes ? BossConfig.BroodPhaseAt : (_phase == Phase.Brood ? BossConfig.WhalePhaseAt : 0f);
        private float PhaseStart => _phase == Phase.Eyes ? BossConfig.MaxHealth : (_phase == Phase.Brood ? BossConfig.BroodPhaseAt : BossConfig.WhalePhaseAt);

        private void Damage(float amount)
        {
            _health = Mathf.Max(PhaseFloor, _health - amount);
            _hud.SetHealth(_health / BossConfig.MaxHealth);
        }

        private void BeginBrood()
        {
            _phase = Phase.Brood;
            _phaseTime = 0f;
            _attackTimer = 4f;
            _health = BossConfig.BroodPhaseAt;
            _hud.SetHealth(_health / BossConfig.MaxHealth);
            _hud.SetPhase("Burst the brood sacs");
            _music.Intensity = 2;
            _tenant.CurrentPose = Tenant.Pose.Roar;
            _tenant.Flinch();
            AudioManager.Instance?.PlayAt(SoundId.TenantScreech, _tenant.HeadPosition, 1f, 0f, 250f);
            _speech.Say("Lodgers! We have a guest. Make them feel at home.");
            _climbHud.ShowHint("Burst the three brood sacs. Strike the Lodgers before they lunge", 7f);
            PlaceSacs();
            Invoke(nameof(ReturnToIdlePose), 2f);
        }

        private void ReturnToIdlePose()
        {
            if (_tenant.CurrentPose == Tenant.Pose.Roar)
            {
                _tenant.CurrentPose = Tenant.Pose.Idle;
            }
        }

        /// <summary>Three sacs push up out of the crust around the Tenant: behind it to each side, and in front.</summary>
        private void PlaceSacs()
        {
            Vector3 mount = _whale.MountLocal;
            Vector2[] offsets = { new Vector2(-9f, -6f), new Vector2(9f, -7f), new Vector2(-2f, 13f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3? spot = null;
                for (int tries = 0; tries < 12 && spot == null; tries++)
                {
                    Vector2 o = offsets[i] + Random.insideUnitCircle * tries * 0.6f;
                    int x = Mathf.FloorToInt(mount.x + o.x);
                    int z = Mathf.FloorToInt(mount.z + o.y);
                    int y = _deck.StandHeight(x, z, _deck.Max.y + 2);
                    if (y != int.MinValue)
                    {
                        spot = new Vector3(x + 0.5f, y, z + 0.5f);
                    }
                }
                if (spot == null)
                {
                    continue;
                }
                var sac = new BroodSac(_whale.transform, _sacPrefab, _minionMaterial, spot.Value, i * 2.1f);
                sac.HatchTimer = 2.5f + i * 2f;
                _sacs.Add(sac);
                _fx.Chips(_deck.LocalToWorld(spot.Value), BossFx.Chitin, 18, 5f, 0.25f);
            }
            AudioManager.Instance?.PlayAt(SoundId.SacBurst, _tenant.Pivot.position, 0.6f, 0.1f, 120f, 0.6f);
        }

        private void BeginWhalePhase()
        {
            _phase = Phase.Whale;
            _phaseTime = 0f;
            _attackTimer = 3.5f;
            _health = BossConfig.WhalePhaseAt;
            _hud.SetHealth(_health / BossConfig.MaxHealth);
            _hud.SetPhase("Hold on, and strike its great eye when it tires");
            _music.Intensity = 3;
            _move = WhaleMove.Cruise;
            _moveTime = 0f;
            foreach (var lodger in _lodgers)
            {
                if (lodger.Alive)
                {
                    lodger.Hit(Vector3.zero);
                    lodger.Hit(Vector3.zero);
                    _fx.Motes(lodger.WorldCentre, BossFx.Rose, 10, 4f);
                }
            }
            _tenant.CurrentPose = Tenant.Pose.Roar;
            AudioManager.Instance?.PlayAt(SoundId.TenantRoar, _tenant.HeadPosition, 1f, 0f, 250f, 0.9f);
            _speech.Say("Fine. If you will not leave, the house will throw you out.");
            Invoke(nameof(ReturnToIdlePose), 2.2f);
        }

        // ---------------------------------------------------------------- the whale's flight in the fight

        private void CruiseOrbit(float dt)
        {
            _orbitAngle += _whale.Speed / BossConfig.FightOrbitRadius * dt;
            float lead = _orbitAngle + 0.45f;
            Vector3 target = _orbitCentre + new Vector3(Mathf.Sin(lead), 0f, Mathf.Cos(lead)) * BossConfig.FightOrbitRadius;
            target.y = _orbitCentre.y + _altitudeOffset;
            _whale.Speed = Mathf.MoveTowards(_whale.Speed, BossConfig.FightSpeed, dt * 2f);
            _whale.Steer(target, dt, 9f, 4f);
        }

        private void StartWhaleMove()
        {
            _cycleCount++;
            _move = WhaleMove.RollWarn;
            _moveTime = 0f;
            _rollSign = _cycleCount % 2 == 0 ? -1f : 1f;
            _whale.Call(SoundId.WhaleGroan, 1f, 0.9f);
            _tenant.CurrentPose = Tenant.Pose.Braced;
            _speech.Say(_cycleCount == 1 ? "Hold on, little climber. Hold on tight." : "Over we go.");
            _hud.Warn(_gripTaught ? "It is rolling the whale! Hold Shift" : "It is rolling the whale! Hold Shift to grip its back", 2.4f);
            _gripTaught = true;
        }

        private void UpdateWhaleMoves(float dt)
        {
            _moveTime += dt;
            float roll = 0f;
            float pitch = 0f;
            Vector3 push = Vector3.zero;
            float grip = 1f;
            float wind = 0f;
            switch (_move)
            {
                case WhaleMove.Cruise:
                    break;
                case WhaleMove.RollWarn:
                    // A shudder runs down the whale before it goes over.
                    roll = Mathf.Sin(_moveTime * 9f) * 2.5f;
                    _fx.Shake(0.08f);
                    if (_moveTime > 1.8f)
                    {
                        _move = WhaleMove.Roll;
                        _moveTime = 0f;
                        AudioManager.Instance?.Play(SoundId.Rumble, 0.7f, 0f, 0.9f);
                    }
                    break;
                case WhaleMove.Roll:
                {
                    float total = 1.6f + BossConfig.RollHold + 1.6f;
                    float u = _moveTime < 1.6f ? Mathf.SmoothStep(0f, 1f, _moveTime / 1.6f) : (_moveTime < 1.6f + BossConfig.RollHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (_moveTime - 1.6f - BossConfig.RollHold) / 1.6f));
                    roll = u * BossConfig.RollAngle * _rollSign;
                    grip = Mathf.Abs(roll) > 8f ? 0f : 1f;
                    _fx.Shake(0.06f * u);
                    if (_moveTime > total)
                    {
                        _move = WhaleMove.DiveWarn;
                        _moveTime = 0f;
                        _whale.Call(SoundId.WhaleGroan, 1f, 0.75f);
                        _speech.Say(_cycleCount == 1 ? "Down! All the way down!" : "Down!");
                        _hud.Warn(_diveTaught ? "Dive! Get behind a ridge" : "It is forcing a dive! Get down behind a ridge and hold Shift", 2.4f);
                        _diveTaught = true;
                    }
                    break;
                }
                case WhaleMove.DiveWarn:
                    pitch = Mathf.Sin(_moveTime * 7f) * 1.5f + _moveTime * 2f;
                    if (_moveTime > 1.8f)
                    {
                        _move = WhaleMove.Dive;
                        _moveTime = 0f;
                        AudioManager.Instance?.Play(SoundId.Rumble, 0.9f, 0f, 1.1f);
                    }
                    break;
                case WhaleMove.Dive:
                {
                    float total = 2f + BossConfig.DiveHold + 2f;
                    float u = _moveTime < 2f ? Mathf.SmoothStep(0f, 1f, _moveTime / 2f) : (_moveTime < 2f + BossConfig.DiveHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (_moveTime - 2f - BossConfig.DiveHold) / 2f));
                    pitch = 3.6f - u * BossConfig.DivePitch;
                    wind = u;
                    push = new Vector3(0f, 0f, -BossConfig.DiveWind * u * WindExposure());
                    _altitudeOffset = Mathf.MoveTowards(_altitudeOffset, -26f * u, dt * 8f);
                    _fx.Shake(0.1f * u);
                    if (_moveTime > total)
                    {
                        BeginExhausted();
                    }
                    break;
                }
                case WhaleMove.Exhausted:
                    LayHeadDown(dt);
                    if (_moveTime > BossConfig.ExhaustedTime || _windowDamage >= BossConfig.CentreEyeWindowCap)
                    {
                        EndExhausted();
                    }
                    break;
            }
            if (_move != WhaleMove.Exhausted)
            {
                _tenant.Sag = 0f;
            }
            if (_move != WhaleMove.Dive)
            {
                _altitudeOffset = Mathf.MoveTowards(_altitudeOffset, 0f, dt * 4f);
            }
            _whale.ManeuverRoll = Mathf.Lerp(_whale.ManeuverRoll, roll, 1f - Mathf.Exp(-8f * dt));
            _whale.ManeuverPitch = Mathf.Lerp(_whale.ManeuverPitch, pitch, 1f - Mathf.Exp(-6f * dt));
            _deck.Grip = grip;
            _deck.Push = push;
            _fx.SetWind(wind);
            if (_stage == Stage.Fight)
            {
                CruiseOrbit(dt);
            }
        }

        /// <summary>Sinks the spent Tenant until its great eye rests about chest high above the deck, within reach.</summary>
        private void LayHeadDown(float dt)
        {
            // Measured against where the player stands (the ground under the bending head jumps between ridges and
            // the trunk), so the eye settles at a steady chest height.
            Vector3 eye = _deck.WorldToLocal(_tenant.CentreEyePosition);
            float ground = PlayerOnDeck ? _player.LocalPosition.y : _whale.MountLocal.y;
            float above = eye.y - ground;
            _tenant.Sag = Mathf.Clamp(_tenant.Sag + (above - 1.7f) * dt * 1.5f, 0f, 16f);
        }

        /// <summary>How much of the dive's wind reaches the player: a ridge just ahead of them breaks it.</summary>
        private float WindExposure()
        {
            if (!PlayerOnDeck)
            {
                return 1f;
            }
            Vector3 p = _player.LocalPosition;
            int x = Mathf.FloorToInt(p.x);
            int y = Mathf.FloorToInt(p.y + 0.1f);
            for (int dz = 1; dz <= 3; dz++)
            {
                int z = Mathf.FloorToInt(p.z) + dz;
                if (_deck.IsSolid(x, y, z) || _deck.IsSolid(x, y + 1, z))
                {
                    return 0.15f;
                }
            }
            return 1f;
        }

        private void BeginExhausted()
        {
            _move = WhaleMove.Exhausted;
            _moveTime = 0f;
            _windowDamage = 0f;
            _tenant.CurrentPose = Tenant.Pose.Exhausted;
            _music.Breather = true;
            _speech.Say(_cycleCount == 1 ? "Just... give me... a moment." : "So... tired...");
            _hud.Warn("It is spent! Strike its great eye", 2.4f);
            foreach (var arm in _tenant.Arms)
            {
                if (arm != null)
                {
                    ClearSlam(arm);
                    arm.State = TentacleArm.ArmState.Retracted;
                }
            }
        }

        private void EndExhausted()
        {
            _move = WhaleMove.Cruise;
            _moveTime = 0f;
            _music.Breather = false;
            _attackTimer = 3f;
            if (_health > 0f)
            {
                _tenant.CurrentPose = Tenant.Pose.Roar;
                _tenant.Flinch();
                AudioManager.Instance?.PlayAt(SoundId.TenantRoar, _tenant.HeadPosition, 1f, 0f, 250f, 1.05f);
                _speech.Say("Enough! Out of my house!");
                Invoke(nameof(ReturnToIdlePose), 1.8f);
            }
            foreach (var arm in _tenant.Arms)
            {
                if (arm != null)
                {
                    arm.State = TentacleArm.ArmState.Idle;
                }
            }
        }

        // ---------------------------------------------------------------- tentacles

        private Vector3 PlayerGroundLocal()
        {
            Vector3 p = PlayerOnDeck ? _player.LocalPosition : _deck.WorldToLocal(_player.Position);
            int y = _deck.StandHeight(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), Mathf.FloorToInt(p.y) + 1);
            if (y != int.MinValue)
            {
                p.y = y;
            }
            return p;
        }

        private bool TryStartSlam(bool preferSeeing)
        {
            Vector3 target = PlayerGroundLocal();
            TentacleArm best = null;
            float bestScore = float.MaxValue;
            foreach (var arm in _tenant.Arms)
            {
                if (arm == null || arm.State != TentacleArm.ArmState.Idle)
                {
                    continue;
                }
                float distance = Vector3.Distance(_deck.WorldToLocal(arm.Root.position), target);
                if (distance > arm.Reach * 0.95f)
                {
                    continue;
                }
                float score = distance + (preferSeeing && !arm.EyeAlive ? 100f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = arm;
                }
            }
            if (best == null)
            {
                return false;
            }
            best.SlamLocal = target;
            best.State = TentacleArm.ArmState.Rear;
            best.StateTime = 0f;
            _slamRings[best] = _fx.Ring(_whale.transform, target + Vector3.up * 0.04f, BossConfig.SlamRadius, BossFx.Rose);
            AudioManager.Instance?.PlayAt(SoundId.Whoosh, best.Tip, 0.6f, 0.1f, 80f, 0.6f);
            if (Random.value < 0.35f)
            {
                _speech.Taunt(TenantSpeech.SlamTaunts);
            }
            return true;
        }

        private void ClearSlam(TentacleArm arm)
        {
            if (_slamRings.TryGetValue(arm, out var ring))
            {
                ring.Destroy();
                _slamRings.Remove(arm);
            }
        }

        private void UpdateArmStates(float dt)
        {
            for (int i = 0; i < _tenant.Arms.Length; i++)
            {
                var arm = _tenant.Arms[i];
                if (arm == null)
                {
                    continue;
                }
                arm.StateTime += dt;
                switch (arm.State)
                {
                    case TentacleArm.ArmState.Rear:
                        if (_slamRings.TryGetValue(arm, out var ring))
                        {
                            ring.Progress = arm.StateTime / BossConfig.SlamWarning;
                        }
                        if (arm.StateTime >= BossConfig.SlamWarning)
                        {
                            arm.State = TentacleArm.ArmState.Slam;
                            arm.StateTime = 0f;
                        }
                        break;
                    case TentacleArm.ArmState.Slam:
                        if (arm.StateTime >= 0.16f)
                        {
                            SlamImpact(arm);
                            arm.State = TentacleArm.ArmState.Pinned;
                            arm.StateTime = 0f;
                        }
                        break;
                    case TentacleArm.ArmState.Pinned:
                        if (arm.StateTime >= BossConfig.SlamPinned)
                        {
                            arm.State = TentacleArm.ArmState.Recover;
                            arm.StateTime = 0f;
                        }
                        break;
                    case TentacleArm.ArmState.Recover:
                        if (arm.StateTime >= 1f)
                        {
                            arm.State = TentacleArm.ArmState.Idle;
                            arm.StateTime = 0f;
                        }
                        break;
                }
            }
        }

        private void SlamImpact(TentacleArm arm)
        {
            ClearSlam(arm);
            Vector3 world = _deck.LocalToWorld(arm.SlamLocal);
            AudioManager.Instance?.PlayAt(SoundId.TentacleSlam, world, 1f, 0.08f, 120f);
            _fx.Chips(world, BossFx.Chitin, 26, 7f, 0.22f);
            _fx.Chips(world, new Color(0.3f, 0.36f, 0.48f), 14, 5f, 0.2f);
            _fx.Motes(world, BossFx.Rose, 14, 4f);
            float distance = PlayerOnDeck ? Vector3.Distance(_player.LocalPosition, arm.SlamLocal) : 99f;
            _fx.Shake(Mathf.Lerp(0.45f, 0.12f, Mathf.Clamp01(distance / 14f)));
            if (distance < BossConfig.SlamRadius)
            {
                Vector3 away = _player.LocalPosition - arm.SlamLocal;
                away.y = 0f;
                away = away.sqrMagnitude < 0.01f ? Random.insideUnitSphere : away.normalized;
                away.y = 0f;
                Knock(away.normalized * BossConfig.SlamKnock + Vector3.up * 6.5f, 0.12f);
            }
        }

        /// <summary>Throws the player (in the whale's space); a heavy blow also freezes the world for a moment.</summary>
        private void Knock(Vector3 localVelocity, float hitstop)
        {
            if (!PlayerOnDeck)
            {
                return;
            }
            _player.AddImpulse(localVelocity);
            _fx.Shake(0.4f);
            _fx.Hitstop(hitstop);
            AudioManager.Instance?.Play(SoundId.LandHard, 0.8f);
        }

        private void LateUpdate()
        {
            if (_tenant == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            PoseArms(dt);
            if (_cinematic)
            {
                UpdateCinematicCamera(dt);
            }
            else if (_stage == Stage.Ride)
            {
                _ride.LateTick(dt);
            }
        }

        private void PoseArms(float dt)
        {
            Transform pivot = _tenant.Pivot;
            float t = Time.time;
            for (int i = 0; i < _tenant.Arms.Length; i++)
            {
                var arm = _tenant.Arms[i];
                if (arm == null)
                {
                    continue;
                }
                Vector3 up = pivot.up;
                Vector3 rest = arm.Root.position + _tenant.transform.TransformDirection(_armRestDir[i]) * arm.Reach * 0.75f;
                Vector3 sway = new Vector3(Mathf.Sin(t * 0.9f + i * 1.7f), Mathf.Sin(t * 1.3f + i), Mathf.Cos(t * 0.7f + i * 2.3f)) * 1.6f;
                Vector3 slam = _deck.LocalToWorld(arm.SlamLocal);
                switch (arm.State)
                {
                    case TentacleArm.ArmState.Idle:
                        arm.Target = rest + up * 2f + sway;
                        arm.Stiffness = 2.5f;
                        break;
                    case TentacleArm.ArmState.Rear:
                        // Coil up over the target, high and trembling: this is the warning.
                        arm.Target = slam + up * (arm.Reach * 0.6f) + (arm.Root.position - slam).normalized * 2f + Random.insideUnitSphere * 0.25f;
                        arm.Stiffness = 5f;
                        break;
                    case TentacleArm.ArmState.Slam:
                        arm.Target = slam - up * 0.6f;
                        arm.Stiffness = 26f;
                        break;
                    case TentacleArm.ArmState.Pinned:
                        arm.Target = slam + up * (0.3f + Mathf.Sin(arm.StateTime * 6f) * 0.15f);
                        arm.Stiffness = 9f;
                        break;
                    case TentacleArm.ArmState.Recover:
                        arm.Target = rest + up * 3f;
                        arm.Stiffness = 3f;
                        break;
                    case TentacleArm.ArmState.Retracted:
                        arm.Target = arm.Root.position + up * 3f + (rest - arm.Root.position) * 0.35f + sway * 0.4f;
                        arm.Stiffness = 2f;
                        break;
                }
                if (_stage == Stage.Arrival || _stage == Stage.Docked || _stage == Stage.Takeoff)
                {
                    arm.Target = arm.Root.position - up * 2f;
                    arm.Stiffness = 20f;
                }
                arm.Solve(dt);
                arm.LookAt(_player.EyePosition);
            }
        }

        // ---------------------------------------------------------------- spit

        private void StartSpit()
        {
            if (_spitFlying)
            {
                return;
            }
            _spitFlying = true;
            _spitTime = 0f;
            _spitFromLocal = _deck.WorldToLocal(_tenant.HeadPosition);
            Vector3 target = PlayerGroundLocal();
            // Lead the player a little when they are moving.
            if (PlayerOnDeck)
            {
                Vector3 v = _player.Velocity;
                v.y = 0f;
                Vector3 led = target + v * 0.6f;
                int y = _deck.StandHeight(Mathf.FloorToInt(led.x), Mathf.FloorToInt(led.z), Mathf.FloorToInt(target.y) + 2);
                if (y != int.MinValue)
                {
                    target = new Vector3(led.x, y, led.z);
                }
            }
            _spitToLocal = target;
            _spitRing = _fx.Ring(_whale.transform, target + Vector3.up * 0.05f, BossConfig.SpitRadius, new Color(1f, 0.55f, 0.35f));
            AudioManager.Instance?.PlayAt(SoundId.Spit, _tenant.HeadPosition, 1f, 0.1f, 120f);
            _tenant.Talk(1f);
        }

        private void UpdateSpit(float dt)
        {
            if (!_spitFlying)
            {
                return;
            }
            _spitTime += dt;
            float u = Mathf.Clamp01(_spitTime / BossConfig.SpitWarning);
            _spitRing.Progress = u;
            Vector3 local = Vector3.Lerp(_spitFromLocal, _spitToLocal, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 9f;
            Vector3 world = _deck.LocalToWorld(local);
            _fx.Motes(world, new Color(1f, 0.45f, 0.4f), 3, 0.6f, 0.45f, 0.25f);
            _fx.Chips(world, BossFx.Rose, 1, 1f, 0.2f);
            if (u >= 1f)
            {
                _spitFlying = false;
                _spitRing.Destroy();
                Vector3 hit = _deck.LocalToWorld(_spitToLocal);
                AudioManager.Instance?.PlayAt(SoundId.Splat, hit, 1f, 0.1f, 80f);
                _fx.Chips(hit, new Color(0.9f, 0.3f, 0.4f), 22, 5f, 0.18f);
                _fx.Motes(hit, BossFx.Rose, 16, 3f);
                if (PlayerOnDeck && Vector3.Distance(_player.LocalPosition, _spitToLocal) < BossConfig.SpitRadius)
                {
                    Vector3 away = _player.LocalPosition - _spitToLocal;
                    away.y = 0f;
                    away = away.sqrMagnitude < 0.01f ? Vector3.back : away.normalized;
                    Knock(away * BossConfig.SpitKnock + Vector3.up * 5f, 0.06f);
                }
            }
        }

        // ---------------------------------------------------------------- the Glare

        private void StartGlare()
        {
            _glaring = true;
            _glareTime = 0f;
            _glareHit = false;
            _glareAimLocal = _deck.WorldToLocal(_tenant.Pivot.position + _tenant.Forward * 6f);
            _tenant.CurrentPose = Tenant.Pose.Glare;
            _glareLine.SetActive(true);
            AudioManager.Instance?.PlayAt(SoundId.BeamCharge, _tenant.CentreEyePosition, 1f, 0f, 200f);
            _speech.Taunt("Look at me when I talk to you.");
            _hud.Warn(_glareTaught ? "Glare! Take cover" : "It is about to glare! Get behind a ridge or a sac", 2f);
            _glareTaught = true;
        }

        private void UpdateGlare(float dt)
        {
            if (!_glaring)
            {
                return;
            }
            _glareTime += dt;
            bool firing = _glareTime > BossConfig.GlareCharge;
            Vector3 target = PlayerGroundLocal();
            _glareAimLocal = Vector3.MoveTowards(_glareAimLocal, target, (firing ? 3.4f : 7f) * dt);
            _tenant.Charge = firing ? 1f : _glareTime / BossConfig.GlareCharge;
            Vector3 eyeLocal = _deck.WorldToLocal(_tenant.CentreEyePosition);
            Vector3 from = new Vector3(eyeLocal.x, _glareAimLocal.y, eyeLocal.z);
            Vector3 dir = _glareAimLocal - from;
            dir.y = 0f;
            float length = dir.magnitude + 6f;
            _glareLine.Place(from + dir.normalized * (length * 0.5f) + Vector3.up * 0.06f, dir, firing ? 2.4f : 1.2f, length);
            _glareLine.Alpha = firing ? 1f : 0.5f + 0.5f * Mathf.Sin(_glareTime * 18f);

            if (firing)
            {
                if (_glareTime - dt <= BossConfig.GlareCharge)
                {
                    AudioManager.Instance?.PlayAt(SoundId.BeamFire, _tenant.CentreEyePosition, 1f, 0f, 200f);
                    _glareBeam.SetActive(true);
                    _fx.Shake(0.2f);
                }
                Vector3 eye = _tenant.CentreEyePosition;
                Vector3 aimWorld = _deck.LocalToWorld(_glareAimLocal + Vector3.up * 0.9f);
                Vector3 beamDir = (aimWorld - eye).normalized;
                _glareBeam.Span(eye, aimWorld + beamDir * 8f, BossConfig.GlareWidth);
                _fx.Motes(aimWorld - beamDir * 0.5f, new Color(1f, 0.6f, 0.75f), 3, 3f, 0.35f);
                if (Random.value < dt * 20f)
                {
                    _fx.Chips(_deck.LocalToWorld(_glareAimLocal), BossFx.Rose, 3, 4f, 0.15f);
                }
                if (!_glareHit && PlayerOnDeck)
                {
                    Vector3 chest = _player.LocalPosition + Vector3.up * 1.1f;
                    Vector3 a = eyeLocal;
                    Vector3 b = _glareAimLocal + Vector3.up * 0.9f;
                    Vector3 ab = (b - a).normalized;
                    float along = Vector3.Dot(chest - a, ab);
                    float off = Vector3.Distance(a + ab * Mathf.Max(0f, along), chest);
                    if (along > 0f && off < BossConfig.GlareWidth && !_deck.Blocked(a, chest))
                    {
                        _glareHit = true;
                        Vector3 away = chest - a;
                        away.y = 0f;
                        Knock(away.normalized * BossConfig.GlareKnock + Vector3.up * 7f, 0.14f);
                        _fx.Motes(_player.EyePosition, BossFx.Rose, 30, 5f);
                    }
                }
                if (_glareTime > BossConfig.GlareCharge + BossConfig.GlareFire)
                {
                    EndGlare();
                }
            }
        }

        private void EndGlare()
        {
            _glaring = false;
            _glareLine.SetActive(false);
            _glareBeam.SetActive(false);
            _tenant.Charge = 0f;
            if (_tenant.CurrentPose == Tenant.Pose.Glare)
            {
                _tenant.CurrentPose = Tenant.Pose.Idle;
            }
        }

        // ---------------------------------------------------------------- the brood

        private void UpdateBrood(float dt)
        {
            Vector3 playerLocal = PlayerOnDeck ? _player.LocalPosition : new Vector3(0f, -1000f, 0f);
            foreach (var sac in _sacs)
            {
                sac.Grow = Mathf.MoveTowards(sac.Grow, 1f, dt * 0.6f);
                sac.Tick(dt);
                if (!sac.Alive || _phase != Phase.Brood)
                {
                    continue;
                }
                sac.HatchTimer -= dt;
                sac.Swell(Mathf.Clamp01(1f - sac.HatchTimer));
                if (sac.HatchTimer <= 0f)
                {
                    sac.HatchTimer = BossConfig.HatchInterval + Random.Range(-1f, 1.5f);
                    if (AliveLodgers() < BossConfig.MaxLodgers)
                    {
                        Vector3 spawn = sac.Local + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
                        int y = _deck.StandHeight(Mathf.FloorToInt(spawn.x), Mathf.FloorToInt(spawn.z), Mathf.FloorToInt(sac.Local.y) + 3);
                        spawn.y = y != int.MinValue ? y : sac.Local.y;
                        _lodgers.Add(new Lodger(_whale.transform, _deck, _lodgerPrefab, _minionMaterial, spawn));
                        AudioManager.Instance?.PlayAt(SoundId.LodgerBurst, sac.WorldCentre, 0.8f, 0.1f, 60f);
                        _fx.Chips(sac.WorldCentre, new Color(0.85f, 0.3f, 0.45f), 12, 4f, 0.16f);
                    }
                }
            }
            for (int i = _lodgers.Count - 1; i >= 0; i--)
            {
                var lodger = _lodgers[i];
                lodger.Tick(dt, playerLocal, PlayerOnDeck && !_fall.Active);
                if (lodger.JustReared)
                {
                    AudioManager.Instance?.PlayAt(SoundId.LodgerChitter, lodger.WorldCentre, 0.9f, 0.15f, 40f);
                }
                if (lodger.StruckPlayer)
                {
                    Knock(lodger.LungeDirection * BossConfig.LodgerKnock + Vector3.up * 4.5f, 0.05f);
                }
                if (lodger.Gone)
                {
                    lodger.Destroy();
                    _lodgers.RemoveAt(i);
                }
            }
        }

        private int AliveLodgers()
        {
            int n = 0;
            foreach (var l in _lodgers)
            {
                n += l.Alive ? 1 : 0;
            }
            return n;
        }

        // ---------------------------------------------------------------- the player's blows

        private enum TargetKind
        {
            None,
            WristEye,
            Sac,
            Lodger,
            CentreEye,
            Shell
        }

        private void UpdatePlayerAttack(float dt)
        {
            _swingTimer -= dt;
            var input = _player.Input;
            if (PlayerOnDeck && _player.MovementEnabled && !_fall.Active && input.MineHeld && _swingTimer <= 0f)
            {
                _hands.Swing();
                _swingTimer = BossConfig.SwingInterval;
                _impactAt = Time.time + BossConfig.SwingInterval * 0.42f;
                AudioManager.Instance?.Play(SoundId.Whoosh, 0.18f, 0.1f, 2.2f);
            }
            if (_impactAt > 0f && Time.time >= _impactAt)
            {
                _impactAt = -1f;
                ResolveBlow();
            }
        }

        private static bool RayHitsSphere(Vector3 origin, Vector3 dir, Vector3 centre, float radius, float reach, out float distance)
        {
            Vector3 oc = centre - origin;
            float along = Vector3.Dot(oc, dir);
            distance = along;
            if (along < -radius || along > reach + radius)
            {
                return false;
            }
            Vector3 closest = origin + dir * Mathf.Max(0f, along);
            return Vector3.Distance(closest, centre) <= radius;
        }

        private static float RadiusOf(Renderer r, float fallback)
        {
            if (r == null)
            {
                return fallback;
            }
            Vector3 e = r.bounds.extents;
            return Mathf.Max(fallback, Mathf.Max(e.x, Mathf.Max(e.y, e.z)) * 0.9f);
        }

        private void ResolveBlow()
        {
            Vector3 origin = _player.EyePosition;
            Vector3 dir = _player.LookDirection;
            float reach = BossConfig.Reach;
            TargetKind kind = TargetKind.None;
            int index = -1;
            float best = float.MaxValue;
            Vector3 point = Vector3.zero;

            void Consider(TargetKind k, int i, Vector3 centre, float radius)
            {
                if (RayHitsSphere(origin, dir, centre, radius, reach, out float d) && d < best)
                {
                    best = d;
                    kind = k;
                    index = i;
                    point = centre;
                }
            }

            for (int i = 0; i < _tenant.Arms.Length; i++)
            {
                var arm = _tenant.Arms[i];
                if (arm == null)
                {
                    continue;
                }
                if (arm.EyeAlive && arm.Eye != null)
                {
                    Consider(TargetKind.WristEye, i, arm.EyePosition, RadiusOf(arm.Eye.GetComponent<Renderer>(), 0.8f) + 0.35f);
                }
            }
            for (int i = 0; i < _sacs.Count; i++)
            {
                if (_sacs[i].Alive)
                {
                    Consider(TargetKind.Sac, i, _sacs[i].WorldCentre, _sacs[i].Radius);
                }
            }
            for (int i = 0; i < _lodgers.Count; i++)
            {
                if (_lodgers[i].Alive)
                {
                    Consider(TargetKind.Lodger, i, _lodgers[i].WorldCentre, _lodgers[i].Radius);
                }
            }
            float eyeRadius = _tenant.CentreEye != null ? RadiusOf(_tenant.CentreEye.GetComponent<Renderer>(), 1.2f) : 1.2f;
            if (_tenant.CentreEyeAlive && _tenant.CentreEye != null && _move == WhaleMove.Exhausted)
            {
                Consider(TargetKind.CentreEye, -1, _tenant.CentreEyePosition, eyeRadius + 0.3f);
            }
            // Armour only counts when no weak point is in line, so a near miss on an eye never turns into a clank.
            if (kind == TargetKind.None)
            {
                for (int i = 0; i < _tenant.Arms.Length; i++)
                {
                    var arm = _tenant.Arms[i];
                    if (arm == null)
                    {
                        continue;
                    }
                    for (int s = 0; s < 6; s++)
                    {
                        Consider(TargetKind.Shell, i, arm.Segment(s).position, 1.1f);
                    }
                }
                Consider(TargetKind.Shell, -1, _tenant.HeadPosition, eyeRadius * 2.2f);
            }
            if (kind == TargetKind.None)
            {
                return;
            }

            Vector3 hitPoint = origin + dir * Mathf.Max(0.5f, best - 0.4f);
            Vector3 pushLocal = Quaternion.Inverse(_whale.transform.rotation) * dir;
            pushLocal.y = 0f;
            switch (kind)
            {
                case TargetKind.WristEye:
                    HitWristEye(index, hitPoint);
                    break;
                case TargetKind.Sac:
                    HitSac(index, hitPoint);
                    break;
                case TargetKind.Lodger:
                    if (_lodgers[index].Hit(pushLocal.normalized * 0.8f))
                    {
                        AudioManager.Instance?.PlayAt(SoundId.LodgerBurst, hitPoint, 1f, 0.1f, 40f);
                        _fx.Chips(hitPoint, BossFx.Chitin, 20, 6f, 0.2f);
                        _fx.Motes(hitPoint, BossFx.Rose, 12, 4f);
                        _fx.Hitstop(0.05f);
                    }
                    else
                    {
                        AudioManager.Instance?.PlayAt(SoundId.FleshHit, hitPoint, 1f, 0.1f, 40f);
                        _fx.Chips(hitPoint, BossFx.Chitin, 8, 4f, 0.16f);
                    }
                    _fx.Shake(0.1f);
                    break;
                case TargetKind.CentreEye:
                    HitCentreEye(hitPoint);
                    break;
                case TargetKind.Shell:
                    AudioManager.Instance?.PlayAt(SoundId.ChitinClank, hitPoint, 0.9f, 0.1f, 40f);
                    _fx.Chips(hitPoint, BossFx.Chitin, 6, 4f, 0.14f);
                    _fx.Motes(hitPoint, BossFx.Bone, 4, 2f, 0.15f);
                    _fx.Shake(0.05f);
                    if (index >= 0 && _tenant.Arms[index] != null)
                    {
                        _tenant.FlashArm(_tenant.Arms[index]);
                    }
                    break;
            }
        }

        private void HitWristEye(int index, Vector3 point)
        {
            var arm = _tenant.Arms[index];
            if (_hitCooldown > 0f)
            {
                return;
            }
            _hitCooldown = BossConfig.HitCooldown;
            _eyeHits[index]++;
            _tenant.FlashArm(arm);
            Damage(BossConfig.WristEyeDamage);
            AudioManager.Instance?.PlayAt(SoundId.FleshHit, point, 1f, 0.1f, 60f);
            AudioManager.Instance?.PlayAt(SoundId.TenantHurt, _tenant.HeadPosition, 0.6f, 0.1f, 200f);
            _fx.Chips(point, new Color(0.95f, 0.35f, 0.5f), 14, 5f, 0.16f);
            _fx.Motes(point, BossFx.Amber, 8, 3f);
            _fx.Shake(0.15f);
            _fx.Hitstop(0.06f);
            _tenant.Flinch();
            if (_eyeHits[index] >= 3)
            {
                arm.PopEye();
                AudioManager.Instance?.PlayAt(SoundId.EyeBurst, point, 1f, 0f, 120f);
                AudioManager.Instance?.PlayAt(SoundId.TenantScreech, _tenant.HeadPosition, 0.8f, 0.05f, 250f, 1.15f);
                _fx.Motes(point, BossFx.Amber, 40, 7f, 0.4f, 0.5f);
                _fx.Chips(point, new Color(1f, 0.85f, 0.6f), 26, 8f, 0.18f);
                _fx.Shake(0.35f);
                _fx.Hitstop(0.12f);
                ClearSlam(arm);
                arm.State = TentacleArm.ArmState.Recover;
                arm.StateTime = 0f;
                if (WristEyesAlive() > 0)
                {
                    _speech.Say(TenantSpeech.EyeTaunts[(4 - WristEyesAlive() - 1) % TenantSpeech.EyeTaunts.Length]);
                }
            }
        }

        private void HitSac(int index, Vector3 point)
        {
            var sac = _sacs[index];
            if (_hitCooldown > 0f)
            {
                return;
            }
            _hitCooldown = BossConfig.HitCooldown;
            bool burst = sac.Hit();
            Damage(BossConfig.SacDamage);
            AudioManager.Instance?.PlayAt(SoundId.FleshHit, point, 1f, 0.1f, 60f, 0.8f);
            _fx.Chips(point, new Color(0.8f, 0.3f, 0.45f), 12, 5f, 0.18f);
            _fx.Shake(0.12f);
            _fx.Hitstop(0.05f);
            if (burst)
            {
                AudioManager.Instance?.PlayAt(SoundId.SacBurst, sac.WorldCentre, 1f, 0f, 120f);
                _fx.Chips(sac.WorldCentre, new Color(0.85f, 0.25f, 0.4f), 40, 8f, 0.22f);
                _fx.Motes(sac.WorldCentre, BossFx.Rose, 36, 6f, 0.4f, 1f);
                _fx.Shake(0.3f);
                _fx.Hitstop(0.1f);
                AudioManager.Instance?.PlayAt(SoundId.TenantHurt, _tenant.HeadPosition, 0.8f, 0.1f, 200f, 0.8f);
                if (SacsAlive() > 0)
                {
                    _speech.Say(SacsAlive() == 2 ? "Those were my children. Well. Some of them." : "You will pay rent for that.");
                }
            }
        }

        private void HitCentreEye(Vector3 point)
        {
            if (_hitCooldown > 0f)
            {
                return;
            }
            _hitCooldown = BossConfig.HitCooldown;
            _windowDamage += BossConfig.CentreEyeDamage;
            Damage(BossConfig.CentreEyeDamage);
            _tenant.FlashPart(_tenant.CentreEye);
            _tenant.Flinch();
            AudioManager.Instance?.PlayAt(SoundId.FleshHit, point, 1f, 0.1f, 80f, 0.7f);
            AudioManager.Instance?.PlayAt(SoundId.TenantHurt, _tenant.HeadPosition, 0.9f, 0.1f, 250f);
            _fx.Chips(point, new Color(1f, 0.8f, 0.5f), 16, 6f, 0.18f);
            _fx.Motes(point, BossFx.Amber, 14, 4f, 0.35f);
            _fx.Shake(0.22f);
            _fx.Hitstop(0.08f);
            if (_windowDamage <= BossConfig.CentreEyeDamage && _health > 0f)
            {
                _speech.Taunt("Not the big one!");
            }
        }

        // ---------------------------------------------------------------- falling off

        private void WatchForFallOff()
        {
            if (!PlayerOnDeck || _fall.Active)
            {
                return;
            }
            Vector3 p = _player.LocalPosition;
            Vector3Int min = _deck.Min;
            Vector3Int max = _deck.Max;
            bool off = p.y < min.y - 2f || p.x < min.x - 3f || p.x > max.x + 4f || p.z < min.z - 3f || p.z > max.z + 4f;
            if (!off)
            {
                return;
            }
            _player.DetachFrame();
            _fall.ForceBegin();
            if (_stage == Stage.Fight)
            {
                _fallsThisFight++;
                _speech.Say(TenantSpeech.FallTaunts[_fallsThisFight % TenantSpeech.FallTaunts.Length]);
            }
        }

        /// <summary>After the whiteout, the whale has swooped under the player: they wake on its back.</summary>
        private bool RespawnOnWhale()
        {
            if (_stage == Stage.Arrival || _stage == Stage.Docked || _stage >= Stage.Victory)
            {
                return false;
            }
            Vector3 to = _whale.MountLocal - _respawnLocal;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _player.TeleportOnFrame(_deck, _respawnLocal, yaw, 5f);
            _deck.ResetMotion();
            if (_stage == Stage.Fight)
            {
                float heal = Mathf.Min(BossConfig.FallHeal, PhaseStart - _health);
                if (heal > 0f)
                {
                    _health += heal;
                    _hud.SetHealth(_health / BossConfig.MaxHealth);
                }
                _speech.Say(TenantSpeech.ReturnTaunts[_fallsThisFight % TenantSpeech.ReturnTaunts.Length]);
                _whale.Call(SoundId.WhaleCall, 0.5f, 1.05f);
                // A moment's grace before the next blow.
                _attackTimer = Mathf.Max(_attackTimer, 2.5f);
            }
            return true;
        }

        // ---------------------------------------------------------------- victory

        private void BeginVictory()
        {
            SetStage(Stage.Victory);
            _health = 0f;
            _hud.SetHealth(0f);
            _hud.Warn("", 0f);
            EndGlare();
            if (_spitFlying)
            {
                _spitFlying = false;
                _spitRing.Destroy();
            }
            foreach (var arm in _tenant.Arms)
            {
                if (arm != null)
                {
                    ClearSlam(arm);
                    arm.State = TentacleArm.ArmState.Retracted;
                }
            }
            _deck.Grip = 1f;
            _deck.Push = Vector3.zero;
            _fx.SetWind(0f);
            _music.FadeOut();
            _fx.Hitstop(0.3f);
            _fx.Shake(0.6f);
            BeginCinematic();
            _tenant.CurrentPose = Tenant.Pose.Dying;
            _eyesPopped = 0;
            _nextEyePop = 0.8f;
            _songPlayed = false;
            AudioManager.Instance?.PlayAt(SoundId.TenantScreech, _tenant.HeadPosition, 1f, 0f, 300f, 0.85f);
            _speech.Say("No. No! This is my house!");
        }

        private void UpdateVictory(float dt)
        {
            float t = _stageTime;
            _whale.ManeuverRoll = Mathf.Lerp(_whale.ManeuverRoll, 0f, 1f - Mathf.Exp(-3f * dt));
            _whale.ManeuverPitch = Mathf.Lerp(_whale.ManeuverPitch, 0f, 1f - Mathf.Exp(-3f * dt));
            _altitudeOffset = Mathf.MoveTowards(_altitudeOffset, 0f, dt * 4f);
            CruiseOrbit(dt);
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.47f, dt * 0.004f);
            _tenant.LookAt(_camera.transform.position);
            _cinematicShake = Mathf.MoveTowards(_cinematicShake, t < 3f ? 0.35f : 0.05f, dt);

            // Its eyes burst one after another, the great eye last.
            if (t > _nextEyePop && _tenant.SmallEyesAlive > 0)
            {
                Vector3 p = _tenant.PopSmallEye();
                _eyesPopped++;
                _nextEyePop = t + 0.28f;
                AudioManager.Instance?.PlayAt(SoundId.EyeBurst, p, 0.8f, 0.15f, 200f, 1.1f + _eyesPopped * 0.03f);
                _fx.Motes(p, BossFx.Amber, 18, 5f, 0.35f);
            }
            else if (_tenant.SmallEyesAlive == 0 && _tenant.CentreEyeAlive)
            {
                Vector3 p = _tenant.CentreEyePosition;
                _tenant.PopCentreEye();
                AudioManager.Instance?.PlayAt(SoundId.EyeBurst, p, 1f, 0f, 300f, 0.7f);
                AudioManager.Instance?.PlayAt(SoundId.TenantRoar, p, 1f, 0f, 300f, 0.7f);
                _fx.Motes(p, BossFx.Amber, 80, 9f, 0.5f, 1.5f);
                _fx.Chips(p, BossFx.Chitin, 40, 9f, 0.3f);
                _fx.Shake(0.5f);
            }
            if (t > 3.4f && t - dt <= 3.4f)
            {
                _speech.Say("I was here first...");
            }
            if (t > 3f)
            {
                _tenant.Dying = (t - 3f) / 4.5f;
                if (Random.value < dt * 30f && _tenant.Dying < 0.95f)
                {
                    _fx.Motes(_tenant.HeadPosition + Random.insideUnitSphere * 5f, BossFx.Rose, 3, 2f, 0.4f);
                }
            }
            if (t > 6.5f)
            {
                float u = Mathf.Clamp01((t - 6.5f) / 4.5f);
                if (_whale.BlightDissolve <= 0f)
                {
                    AudioManager.Instance?.PlayAt(SoundId.Dissolve, _tenant.Pivot.position, 1f, 0f, 300f);
                }
                _whale.BlightDissolve = u;
                _whale.SetGlow(Mathf.Lerp(1.4f, 4.6f, u), Mathf.Lerp(0.6f, 0.15f, u));
                if (Random.value < dt * 40f && u < 1f)
                {
                    Vector3 local = _whale.MountLocal + new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-40f, 40f) * u);
                    int y = _deck.StandHeight(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.z), _deck.Max.y + 2);
                    if (y != int.MinValue)
                    {
                        local.y = y + 0.5f;
                        _fx.Motes(_deck.LocalToWorld(local), u < 0.5f ? BossFx.Rose : BossFx.Cyan, 4, 2.5f, 0.35f, 1f);
                    }
                }
            }
            if (t > 9f && !_songPlayed)
            {
                _songPlayed = true;
                _whale.Call(SoundId.WhaleCall, 1f, 1f);
                AudioManager.Instance?.Duck(10f);
                _hud.BarVisible = false;
                _hud.SetPhase("");
            }
            if (t > 11.2f && t - dt <= 11.2f)
            {
                _deck.SetKind(WhaleDeck.KindBlight, false);
                _deck.SetKind(WhaleDeck.KindParasite, false);
                _tenant.gameObject.SetActive(false);
                foreach (var sac in _sacs)
                {
                    sac.Destroy();
                }
                _sacs.Clear();
            }
            if (t > 13.4f && t - dt <= 13.4f)
            {
                _director.Fader.To(1f, 1.6f, new Color(1f, 0.95f, 0.88f));
            }
            if (t > 14.2f && _director.Fader.Alpha > 0.98f)
            {
                BeginRide();
            }
        }

        private void VictoryShot(float t, out Vector3 position, out Vector3 lookAt, out float fov)
        {
            Transform w = _whale.transform;
            if (t < 7.5f)
            {
                float a = t * 0.12f;
                Vector3 head = _tenant.HeadPosition;
                position = head + (w.forward * Mathf.Cos(a) + w.right * Mathf.Sin(a)) * 22f + w.up * 4f;
                lookAt = head;
                fov = -14f;
            }
            else
            {
                float a = (t - 7.5f) * 0.05f + 0.8f;
                position = w.TransformPoint(new Vector3(Mathf.Cos(a) * 95f, 30f, _whale.MountLocal.z + Mathf.Sin(a) * 70f));
                lookAt = w.TransformPoint(_whale.MountLocal + Vector3.up * 4f);
                fov = 2f;
            }
        }

        // ---------------------------------------------------------------- the flight and the ending

        private void BeginRide()
        {
            SetStage(Stage.Ride);
            _cinematic = false;
            _hud.HideAll();
            _whale.SetGlow(4.6f, 0.15f);
            _ride.Begin();
            _music.Play(BossMusic.Track.Ride);
            _climbHud.Visible = true;
            _director.Fader.To(0f, 0.9f, new Color(1f, 0.95f, 0.88f));
        }

        private void BeginEnding()
        {
            SetStage(Stage.Ending);
            _ride.End();
            _cinematic = true;
            _shotPosition = _camera.transform.position;
            _shotRotation = _camera.transform.rotation;
            _climbHud.Visible = false;
            _beacon.Flare();
            AudioManager.Instance?.Play(SoundId.Summit, 0.9f, 0f);
            _whale.Call(SoundId.WhaleCall, 1f, 1.1f);
            _music.FadeOut();
        }

        private void UpdateEnding(float dt)
        {
            float t = _stageTime;
            // Up through the light: the whale spirals around the column, climbing into the evening.
            SpiralAroundBeacon(dt, 40f + t * 1.5f, 7f);
            _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.68f, dt * 0.018f);
            if (PostFx.Instance != null)
            {
                PostFx.Instance.EndingAmount = Mathf.Clamp01(t / 3f) * 0.6f;
            }
            if (t > 6.5f && t - dt <= 6.5f)
            {
                // Leave the player standing at the summit, for whoever wants to keep exploring.
                _player.DetachFrame();
                Vector3 plaza = _beaconPos + _openDir * 4f;
                plaza.y = Mathf.Floor(_beaconPos.y) - 3f + 0.02f;
                _player.Teleport(plaza, Mathf.Atan2(_openDir.x, _openDir.z) * Mathf.Rad2Deg, 10f);
                _player.ClearSafeHistory();
                _fall.RespawnOverride = null;
                _hands.gameObject.SetActive(false);
            }
            if (t > 8f && t - dt <= 8f)
            {
                SetStage(Stage.Done);
                _director.FinishBossEnding("You set the whale free");
            }
        }

        private void SpiralAroundBeacon(float dt, float radius, float climb)
        {
            Vector3 flat = _whale.Position - _beaconPos;
            flat.y = 0f;
            float a = Mathf.Atan2(flat.x, flat.z) + _whale.Speed / Mathf.Max(radius, 1f) * dt * 2.5f;
            Vector3 target = _beaconPos + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            target.y = _whale.Position.y + climb * 2f;
            _whale.Speed = Mathf.MoveTowards(_whale.Speed, 18f, dt * 3f);
            _whale.Undulation = 1.2f;
            _whale.Steer(target, dt, 30f, climb);
        }

        private void UpdateDone(float dt)
        {
            // The freed whale stays, circling the summit and singing now and then.
            float altitude = _beaconPos.y + 40f;
            Vector3 flat = _whale.Position - _beaconPos;
            flat.y = 0f;
            float radius = 80f;
            float a = Mathf.Atan2(flat.x, flat.z) + 0.35f;
            Vector3 target = _beaconPos + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            target.y = altitude;
            _whale.Speed = Mathf.MoveTowards(_whale.Speed, 12f, dt * 2f);
            _whale.Steer(target, dt, 12f, 4f);
            if (Mathf.Repeat(_stageTime, 40f) < dt && _stageTime > 5f)
            {
                _whale.Call(SoundId.WhaleCall, 0.8f, 1f);
            }
            if (_director.State == GameState.Ending)
            {
                _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, 0.68f, dt * 0.01f);
                if (PostFx.Instance != null)
                {
                    PostFx.Instance.EndingAmount = 0.6f;
                }
            }
            else if (_cinematic)
            {
                // Keep exploring was chosen: hand everything back to the game.
                _cinematic = false;
                _climbHud.ShowClimbWidgets = true;
                _cycle.Running = true;
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.MusicEnabled = true;
                }
            }
        }

        // ---------------------------------------------------------------- the cutscene camera

        private void UpdateCinematicCamera(float dt)
        {
            Vector3 position;
            Vector3 lookAt;
            float fov;
            float follow = 3f;
            switch (_stage)
            {
                case Stage.Reveal:
                    RevealShot(_stageTime, out position, out lookAt, out fov);
                    follow = _stageTime < 0.2f || Mathf.Abs(_stageTime - 5f) < 0.05f || Mathf.Abs(_stageTime - 9.4f) < 0.05f ? 100f : 4f;
                    break;
                case Stage.Victory:
                    VictoryShot(_stageTime, out position, out lookAt, out fov);
                    follow = Mathf.Abs(_stageTime - 7.5f) < 0.05f ? 100f : 3f;
                    break;
                case Stage.Ending:
                case Stage.Done:
                {
                    // From the summit's edge, looking up at the whale and the light.
                    Vector3 eye = _beaconPos - _openDir * 20f + Vector3.up * 6f + new Vector3(_openDir.z, 0f, -_openDir.x) * 14f;
                    position = eye;
                    lookAt = Vector3.Lerp(_beaconPos + Vector3.up * 20f, _whale.Position, 0.6f);
                    fov = 6f;
                    follow = 1.2f;
                    break;
                }
                default:
                    return;
            }
            float k = 1f - Mathf.Exp(-follow * dt);
            _shotPosition = Vector3.Lerp(_shotPosition, position, k);
            Quaternion look = Quaternion.LookRotation(lookAt - _shotPosition);
            _shotRotation = Quaternion.Slerp(_shotRotation, look, k);
            float n = Time.time * 18f;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(n, 0.2f) - 0.5f, Mathf.PerlinNoise(0.4f, n) - 0.5f, 0f) * _cinematicShake * 4f;
            _camera.transform.SetPositionAndRotation(_shotPosition, _shotRotation * Quaternion.Euler(shake));
            _player.ExtraFov = Mathf.Lerp(_player.ExtraFov, fov, k);
        }

        // ---------------------------------------------------------------- pause and playtest hooks

        /// <summary>Called before the game pauses, so a hitstop never leaks into the paused time scale.</summary>
        public void OnPause()
        {
            _fx.CancelHitstop();
        }

        /// <summary>Playtest hook: skips to a phase of the fight (0 eyes, 1 brood, 2 whale).</summary>
        public void DebugPhase(int phase)
        {
            if (_stage < Stage.Fight)
            {
                DebugBoard();
                if (_cinematic)
                {
                    EndCinematic();
                }
                _tenant.Emerge = 1f;
                foreach (var arm in _tenant.Arms)
                {
                    if (arm != null)
                    {
                        arm.State = TentacleArm.ArmState.Idle;
                    }
                }
                _music.Play(BossMusic.Track.Fight);
                StartFight();
            }
            if (phase >= 1 && _phase == Phase.Eyes)
            {
                foreach (var arm in _tenant.Arms)
                {
                    if (arm != null && arm.EyeAlive)
                    {
                        arm.PopEye();
                    }
                }
                BeginBrood();
            }
            if (phase >= 2 && _phase == Phase.Brood)
            {
                foreach (var sac in _sacs)
                {
                    while (sac.Alive)
                    {
                        sac.Hit();
                    }
                }
                BeginWhalePhase();
            }
        }

        /// <summary>The nearest living Lodger within a distance of a world point, for playtests.</summary>
        public Vector3? NearestLodger(Vector3 world, float within)
        {
            Vector3? best = null;
            float bestDistance = within;
            foreach (var lodger in _lodgers)
            {
                if (!lodger.Alive)
                {
                    continue;
                }
                float d = Vector3.Distance(world, lodger.WorldCentre);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = lodger.WorldCentre;
                }
            }
            return best;
        }

        /// <summary>Playtest hook: wins the fight now.</summary>
        public void DebugWin()
        {
            DebugPhase(2);
            _health = 0f;
            BeginVictory();
        }
    }
}
