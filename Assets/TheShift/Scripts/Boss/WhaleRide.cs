using TheShift.Player;
using TheShift.UI;
using TheShift.World;
using UnityEngine;

namespace TheShift.Boss
{
    /// <summary>
    /// Flying the freed whale: the player sits on its head and the camera swings out behind. The mouse (or A and D)
    /// steers and climbs, W and S set the pace, Space climbs and Shift dives. The whale lifts itself over islands it
    /// would swim into, and keeps within the sky around the islands. Flying up through the summit's column of light
    /// ends the journey.
    /// </summary>
    public sealed class WhaleRide
    {
        private readonly GreatWhale _whale;
        private readonly PlayerController _player;
        private readonly Camera _camera;
        private readonly GameWorld _world;
        private readonly Hud _hud;
        private readonly Vector3 _beacon;
        private readonly BossFx _fx;
        private Transform _rider;
        private Transform _riderArm;
        private Quaternion _riderArmRest;
        private float _time;
        private float _speed;
        private float _targetSpeed;
        private float _steer;
        private float _lift;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private bool _hinted;
        private bool _taughtControls;

        public bool ReachedBeacon { get; private set; }
        public float Time => _time;
        /// <summary>Set by playtests to fly the whale to the beacon without input.</summary>
        public bool Autopilot { get; set; }

        public WhaleRide(GreatWhale whale, PlayerController player, Camera camera, GameWorld world, Hud hud, Vector3 beacon, BossFx fx)
        {
            _whale = whale;
            _player = player;
            _camera = camera;
            _world = world;
            _hud = hud;
            _beacon = beacon;
            _fx = fx;
        }

        public void Begin()
        {
            _time = 0f;
            _speed = _whale.Speed;
            _targetSpeed = 20f;
            _player.TeleportOnFrame(_whale.Deck, _whale.SeatLocal + Vector3.up * 0.05f, 0f, -8f);
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            BuildRider();
            _cameraPosition = CameraGoal();
            _cameraRotation = Quaternion.LookRotation(LookGoal() - _cameraPosition);
            _hud.ShowHint("The whale is yours. Mouse steers, W and S set the pace, Space climbs, Shift dives", 9f);
        }

        private void BuildRider()
        {
            var prefab = Resources.Load<GameObject>("Models/Rider");
            if (prefab == null)
            {
                return;
            }
            _rider = Object.Instantiate(prefab, _whale.transform).transform;
            _rider.name = "Rider";
            ModelRig.Rebuild(_rider, ModelRig.Rider);
            _rider.localPosition = _whale.SeatLocal;
            // Face the way the whale swims. The lantern hangs straight out in front of the right shoulder, so the
            // shoulder-to-lantern direction is the model's forward whatever axes the import used.
            Transform head = ModelRig.Find(_rider, "Head");
            Transform shoulder = ModelRig.Find(_rider, "Arm_R");
            Transform lantern = ModelRig.Find(_rider, "Lantern");
            _rider.localRotation = Quaternion.identity;
            if (shoulder != null && lantern != null)
            {
                Vector3 f = _rider.InverseTransformDirection(lantern.position - shoulder.position);
                f.y = 0f;
                if (f.sqrMagnitude > 1e-6f)
                {
                    _rider.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up));
                }
            }
            var material = new Material(Resources.Load<Shader>("Shaders/ShiftCreature")) { name = "Rider" };
            material.SetFloat("_Emission", 2.2f);
            foreach (var r in _rider.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            _riderArm = ModelRig.Find(_rider, "Arm_R");
            _riderArmRest = _riderArm != null ? _riderArm.localRotation : Quaternion.identity;
            if (head != null)
            {
                head.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            }
        }

        public void Tick(float dt)
        {
            _time += dt;
            var input = _player.Input;
            Vector2 look = input.LookDelta;
            // The mouse pushes a soft stick that slowly recentres; A and D push it too.
            _steer = Mathf.Clamp(_steer + look.x * 0.0035f + input.Move.x * dt * 1.6f, -1f, 1f);
            _steer = Mathf.MoveTowards(_steer, 0f, dt * (Mathf.Abs(input.Move.x) > 0.1f ? 0f : 0.55f));
            _lift = Mathf.Clamp(_lift + look.y * 0.003f, -1f, 1f);
            _lift = Mathf.MoveTowards(_lift, 0f, dt * 0.7f);
            float climbInput = _lift + (input.JumpHeld ? 1f : 0f) - (input.Sneak ? 1f : 0f);
            if (input.Move.y > 0.1f)
            {
                _targetSpeed = Mathf.Min(BossConfig.RideMaxSpeed, _targetSpeed + dt * 9f);
            }
            else if (input.Move.y < -0.1f)
            {
                _targetSpeed = Mathf.Max(BossConfig.RideMinSpeed, _targetSpeed - dt * 9f);
            }
            if (!_taughtControls && _time > 1f && (Mathf.Abs(_steer) > 0.3f || Mathf.Abs(climbInput) > 0.5f))
            {
                _taughtControls = true;
            }

            float turn = _steer * BossConfig.RideTurnRate;
            float climb = Mathf.Clamp(climbInput, -1f, 1f) * BossConfig.RideClimbRate;

            // After a while, the column of light calls; later still the whale takes the player there itself.
            if (!_hinted && _time > BossConfig.RideHintAfter)
            {
                _hinted = true;
                _hud.ShowHint("Fly up through the column of light above the summit to end your journey", 8f);
            }
            if (Autopilot || _time > BossConfig.RideGuideAfter)
            {
                Vector3 to = _beacon + Vector3.up * 30f - _whale.Position;
                float desired = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                turn = Mathf.Clamp(Mathf.DeltaAngle(_whale.Yaw, desired) * 1.2f, -BossConfig.RideTurnRate, BossConfig.RideTurnRate);
                climb = Mathf.Clamp(to.y * 0.3f, -BossConfig.RideClimbRate, BossConfig.RideClimbRate);
                _targetSpeed = 24f;
            }

            Avoid(ref turn, ref climb);
            _speed = Mathf.MoveTowards(_speed, _targetSpeed, dt * 6f);
            _whale.Speed = _speed;
            _whale.Undulation = Mathf.Lerp(0.8f, 1.6f, Mathf.InverseLerp(BossConfig.RideMinSpeed, BossConfig.RideMaxSpeed, _speed));
            _whale.FlyFree(dt, turn, climb);
            _fx.SetWind(Mathf.InverseLerp(18f, BossConfig.RideMaxSpeed, _speed) * 0.8f);

            Vector3 seat = _whale.transform.TransformPoint(_whale.SeatLocal);
            Vector2 flat = new Vector2(seat.x - _beacon.x, seat.z - _beacon.z);
            if (flat.magnitude < BossConfig.RideBeaconRadius && seat.y > _beacon.y - 6f && seat.y < _beacon.y + 160f)
            {
                ReachedBeacon = true;
            }

            if (_riderArm != null)
            {
                // The rider holds the lantern high when the whale goes fast.
                float raise = Mathf.InverseLerp(20f, BossConfig.RideMaxSpeed, _speed) * 110f + Mathf.Sin(_time * 2f) * 6f;
                _riderArm.localRotation = Quaternion.Euler(-raise, 0f, 0f) * _riderArmRest;
            }
        }

        /// <summary>Lifts and turns the whale away from islands ahead, and back toward the islands if it strays.</summary>
        private void Avoid(ref float turn, ref float climb)
        {
            Vector3 forward = _whale.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 head = _whale.Position + forward * 50f;
            int left = 0;
            int rightHits = 0;
            bool ahead = false;
            for (int d = 20; d <= 90; d += 14)
            {
                for (int s = -1; s <= 1; s++)
                {
                    for (int h = -18; h <= 6; h += 8)
                    {
                        Vector3 p = head + forward * d + right * (s * 18f) + Vector3.up * h;
                        if (_world.IsSolid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z)))
                        {
                            ahead = true;
                            if (s < 0)
                            {
                                left++;
                            }
                            else if (s > 0)
                            {
                                rightHits++;
                            }
                        }
                    }
                }
            }
            if (ahead)
            {
                climb = Mathf.Max(climb, BossConfig.RideClimbRate * 1.3f);
                turn += (left >= rightHits ? 1f : -1f) * BossConfig.RideTurnRate * 0.6f;
            }
            // Stay over the islands' sky: not into the clouds, not into space, not off into the haze.
            float y = _whale.Position.y;
            if (y < GameConfig.CloudSeaHeight + 60f)
            {
                climb = Mathf.Max(climb, BossConfig.RideClimbRate);
            }
            if (y > 320f)
            {
                climb = Mathf.Min(climb, -BossConfig.RideClimbRate * 0.5f);
            }
            Vector3 centre = new Vector3(GameConfig.WorldSizeX * 0.5f, 0f, GameConfig.WorldSizeZ * 0.5f);
            Vector3 fromCentre = _whale.Position - centre;
            fromCentre.y = 0f;
            if (fromCentre.magnitude > 620f)
            {
                float home = Mathf.Atan2(-fromCentre.x, -fromCentre.z) * Mathf.Rad2Deg;
                turn = Mathf.Clamp(Mathf.DeltaAngle(_whale.Yaw, home), -BossConfig.RideTurnRate, BossConfig.RideTurnRate);
            }
        }

        private Vector3 CameraGoal()
        {
            Transform w = _whale.transform;
            Vector3 forward = w.forward;
            forward.y *= 0.5f;
            // High over the hump behind the seat (it rises well above the rider), looking down past the rider.
            float back = 22f + _speed * 0.3f;
            return w.TransformPoint(_whale.SeatLocal) - forward.normalized * back + Vector3.up * (26f + _speed * 0.08f) + w.right * (_steer * -8f);
        }

        private Vector3 LookGoal()
        {
            Transform w = _whale.transform;
            return w.TransformPoint(_whale.SeatLocal) + w.forward * 26f + Vector3.up * 2f;
        }

        public void LateTick(float dt)
        {
            Vector3 goal = CameraGoal();
            _cameraPosition = Vector3.Lerp(_cameraPosition, goal, 1f - Mathf.Exp(-3.5f * dt));
            Quaternion look = Quaternion.LookRotation(LookGoal() - _cameraPosition);
            // Lean the horizon a little with the whale's bank.
            look *= Quaternion.Euler(0f, 0f, -_steer * 9f);
            _cameraRotation = Quaternion.Slerp(_cameraRotation, look, 1f - Mathf.Exp(-5f * dt));
            _camera.transform.SetPositionAndRotation(_cameraPosition, _cameraRotation);
            _player.ExtraFov = Mathf.Lerp(-4f, 14f, Mathf.InverseLerp(BossConfig.RideMinSpeed, BossConfig.RideMaxSpeed, _speed));
        }

        public void End()
        {
            _fx.SetWind(0f);
            _player.ExtraFov = 0f;
        }
    }
}
