using System.Collections;
using System.Collections.Generic;
using System.IO;
using TheShift.Boss;
using TheShift.Player;
using UnityEngine;

namespace TheShift.Testing
{
    /// <summary>
    /// Plays the boss encounter through the same input a player gives (moving, looking, striking, gripping), from
    /// the summit to the ending, and measures the frame rate the whole way. Optionally saves screenshots at the
    /// big moments. Boarding the whale is the one step it skips by teleporting onto the whale's head.
    /// </summary>
    public sealed class BossBot : MonoBehaviour
    {
        public string Phase { get; private set; } = "idle";
        public bool Running { get; private set; }
        public bool Done { get; private set; }
        public string Failure { get; private set; } = "";

        private GameDirector _d;
        private PlayerController _p;
        private GameInput _in;
        private string _shots;
        private int _shotIndex;
        private readonly List<float> _frameMs = new List<float>();
        private readonly Dictionary<string, List<float>> _stageMs = new Dictionary<string, List<float>>();
        private bool _measure;
        private float _nextReport;

        public void Begin(string screenshotFolder)
        {
            _d = GameDirector.Instance;
            _p = _d.Player;
            _in = _p.Input;
            _shots = screenshotFolder;
            if (!string.IsNullOrEmpty(_shots))
            {
                Directory.CreateDirectory(_shots);
            }
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        private void Shot(string name)
        {
            if (string.IsNullOrEmpty(_shots))
            {
                return;
            }
            _shotIndex++;
            ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"boss-{_shotIndex:00}-{name}.png"));
            Debug.Log($"[TheShift boss] screenshot {name}");
        }

        private void Update()
        {
            if (!_measure || _d == null || Time.timeScale <= 0f)
            {
                return;
            }
            float ms = Time.unscaledDeltaTime * 1000f;
            _frameMs.Add(ms);
            string key = _d.Boss != null ? _d.Boss.CurrentStage + (_d.Boss.CurrentStage == BossEncounter.Stage.Fight ? "/" + _d.Boss.CurrentPhase : "") : _d.State.ToString();
            if (!_stageMs.TryGetValue(key, out var list))
            {
                list = new List<float>();
                _stageMs[key] = list;
            }
            list.Add(ms);
        }

        private IEnumerator Run()
        {
            Running = true;
            Phase = "to the summit";
            // Stand at the summit's beacon: the summit check starts the encounter as it does for a player.
            Vector3 beacon = _d.World.Layout.Beacon;
            _p.Teleport(new Vector3(beacon.x + 1.5f, Mathf.Floor(beacon.y) - 3f + 0.02f, beacon.z + 0.5f), 0f, 0f);
            float wait = 0f;
            while (_d.Boss == null && wait < 5f + GameConfig.SummitCutsceneDuration + 2f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            if (_d.Boss == null)
            {
                Fail("the boss encounter did not start at the summit");
                yield break;
            }
            var boss = _d.Boss;
            _measure = true;
            _in.Scripted = true;
            _in.ClearScripted();
            yield return new WaitForSeconds(5f);
            Shot("arrival");
            while (boss.CurrentStage == BossEncounter.Stage.Arrival)
            {
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            LookAtWorld(boss.Whale.transform.position);
            yield return new WaitForSeconds(0.5f);
            Shot("docked");

            Phase = "whale collision";
            yield return CheckWhaleIsSolid(boss);
            if (_collisionFailure != null)
            {
                Fail(_collisionFailure);
                yield break;
            }
            Phase = "boarding";
            while (boss.CurrentStage == BossEncounter.Stage.Takeoff)
            {
                // Walk toward the Tenant's mound until the reveal begins.
                WalkToLocal(boss.Whale.MountLocal, 6f);
                yield return null;
            }
            _in.ClearScripted();
            Phase = "reveal";
            float revealStart = Time.time;
            bool face = false;
            bool card = false;
            while (boss.CurrentStage == BossEncounter.Stage.Reveal)
            {
                if (!face && Time.time - revealStart > 6.2f)
                {
                    face = true;
                    Shot("reveal-face");
                }
                if (!card && Time.time - revealStart > 10.6f)
                {
                    card = true;
                    Shot("reveal-name-card");
                }
                yield return null;
            }

            Phase = "fight";
            float fightStart = Time.time;
            var taken = new HashSet<string>();
            while (boss.CurrentStage == BossEncounter.Stage.Fight && Time.time - fightStart < 600f)
            {
                Fight(boss);
                string key = null;
                if (boss.CurrentPhase == BossEncounter.Phase.Eyes && AnyPinned(boss))
                {
                    key = "eyes-slam";
                }
                else if (boss.CurrentPhase == BossEncounter.Phase.Brood && boss.LodgerCount >= 2)
                {
                    key = "brood-lodgers";
                }
                else if (boss.CurrentPhase == BossEncounter.Phase.Brood && boss.Tenant.Charge > 0.9f)
                {
                    key = "glare";
                }
                else if (boss.CurrentPhase == BossEncounter.Phase.Whale && Mathf.Abs(boss.Whale.ManeuverRoll) > 30f)
                {
                    key = "whale-roll";
                }
                else if (boss.CurrentPhase == BossEncounter.Phase.Whale && boss.Whale.ManeuverPitch < -18f)
                {
                    key = "whale-dive";
                }
                else if (boss.Exhausted)
                {
                    key = "exhausted";
                }
                if (key != null && taken.Add(key))
                {
                    Shot(key);
                }
                yield return null;
            }
            _in.ClearScripted();
            if (boss.CurrentStage == BossEncounter.Stage.Fight)
            {
                Fail($"the fight did not finish in time (phase {boss.CurrentPhase}, health {boss.Health:F0})");
                yield break;
            }
            Debug.Log($"[TheShift boss] fight won in {Time.time - fightStart:F0}s with {_d.Fall.FallCount} falls in all");

            Phase = "victory";
            float victoryStart = Time.time;
            bool dissolve = false;
            while (boss.CurrentStage == BossEncounter.Stage.Victory)
            {
                if (!dissolve && Time.time - victoryStart > 8.5f)
                {
                    dissolve = true;
                    Shot("victory-blight-burns");
                }
                yield return null;
            }

            Phase = "ride";
            float rideStart = Time.time;
            bool rideShot = false;
            while (boss.CurrentStage == BossEncounter.Stage.Ride && Time.time - rideStart < 200f)
            {
                float t = Time.time - rideStart;
                // Fly freely for a while (steer, climb, speed up), then let the whale take us to the light.
                _in.Move = new Vector2(Mathf.Sin(t * 0.4f) * 0.6f, t < 12f ? 1f : 0f);
                _in.JumpHeld = t > 4f && t < 7f;
                _in.LookDelta = new Vector2(Mathf.Sin(t * 0.3f) * 3f, 0f);
                if (!rideShot && t > 9f)
                {
                    rideShot = true;
                    Shot("ride");
                }
                if (t > 20f)
                {
                    boss.Ride.Autopilot = true;
                }
                yield return null;
            }
            _in.ClearScripted();
            if (boss.CurrentStage == BossEncounter.Stage.Ride)
            {
                Fail("the ride did not reach the column of light");
                yield break;
            }
            Phase = "ending";
            float endWait = 0f;
            while (_d.State != GameState.Ending && endWait < 20f)
            {
                endWait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            Shot("ending");
            _measure = false;
            if (_d.State != GameState.Ending)
            {
                Fail("the ending screen did not appear");
                yield break;
            }
            ReportFrames();
            Phase = "done";
            Done = true;
            Running = false;
            _in.Scripted = false;
            _in.HasLookOverride = false;
        }

        private void Fail(string reason)
        {
            Failure = reason;
            Phase = "failed";
            Running = false;
            _measure = false;
            Debug.Log($"[TheShift boss] FAILED: {reason}");
            ReportFrames();
        }

        private static string Summarise(List<float> ms)
        {
            if (ms.Count == 0)
            {
                return "no frames";
            }
            var sorted = new List<float>(ms);
            sorted.Sort();
            float total = 0f;
            int slow = 0;
            foreach (float v in ms)
            {
                total += v;
                slow += v > 1000f / 58f ? 1 : 0;
            }
            float average = total / ms.Count;
            float p99 = sorted[Mathf.Clamp(Mathf.FloorToInt(sorted.Count * 0.99f), 0, sorted.Count - 1)];
            float worst = sorted[sorted.Count - 1];
            return $"frames={ms.Count} avgFps={1000f / average:F1} onePercentLowFps={1000f / p99:F1} worstMs={worst:F1} below58={100f * slow / ms.Count:F1}%";
        }

        private void ReportFrames()
        {
            Debug.Log($"[TheShift boss] FPS overall {Summarise(_frameMs)} vSync={QualitySettings.vSyncCount} renderScale={_d.RenderScale:F2} screen={Screen.width}x{Screen.height}");
            foreach (var pair in _stageMs)
            {
                Debug.Log($"[TheShift boss] FPS {pair.Key}: {Summarise(pair.Value)}");
            }
        }

        // ---------------------------------------------------------------- the docked whale is solid

        private string _collisionFailure;

        /// <summary>
        /// Walks from the summit to its edge and steps onto the docked whale's head with the real input, as a player
        /// does: the whale must hold them up so they board it, not let them drop through into the clouds.
        /// </summary>
        private IEnumerator CheckWhaleIsSolid(BossEncounter boss)
        {
            _collisionFailure = null;
            var deck = boss.Deck;
            Vector3 head = deck.LocalToWorld(boss.BoardLocal);
            float t = 0f;
            while (!boss.PlayerOnDeck && !_d.Fall.Active && t < 30f)
            {
                WalkToLocal(head, 0.2f);
                LookAtWorld(head);
                t += Time.deltaTime;
                yield return null;
            }
            _in.ClearScripted();
            if (!boss.PlayerOnDeck)
            {
                Vector3 local = deck.WorldToLocal(_p.Position);
                _collisionFailure = _d.Fall.Active
                    ? $"stepping onto the whale's head, the player fell through it ({local.y - boss.BoardLocal.y:F1} m from its top when the fall began)"
                    : $"the player did not reach the whale's head in {t:F0}s ({Vector3.Distance(_p.Position, head):F1} m away)";
                yield break;
            }
            Debug.Log($"[TheShift boss] whale collision: walked from the summit onto the whale's head and boarded it in {t:F1}s");
        }

        // ---------------------------------------------------------------- fighting

        private static bool AnyPinned(BossEncounter boss)
        {
            foreach (var arm in boss.Tenant.Arms)
            {
                if (arm != null && arm.EyeAlive && arm.State == TentacleArm.ArmState.Pinned)
                {
                    return true;
                }
            }
            return false;
        }

        private void Fight(BossEncounter boss)
        {
            _in.MineHeld = false;
            _in.Sneak = false;
            _in.Move = Vector2.zero;
            _in.JumpPressed = false;
            if (!boss.PlayerOnDeck || _d.Fall.Active || !_p.MovementEnabled)
            {
                return;
            }
            var deck = boss.Deck;
            // Hold on whenever the whale rolls or dives.
            bool brace = Mathf.Abs(boss.Whale.ManeuverRoll) > 6f || boss.Whale.ManeuverPitch < -4f;
            switch (boss.CurrentPhase)
            {
                case BossEncounter.Phase.Eyes:
                {
                    TentacleArm target = null;
                    foreach (var arm in boss.Tenant.Arms)
                    {
                        if (arm != null && arm.EyeAlive && arm.State == TentacleArm.ArmState.Pinned)
                        {
                            target = arm;
                        }
                    }
                    if (target != null)
                    {
                        StrikeAt(deck, target.EyePosition, 2.6f);
                    }
                    else
                    {
                        // Stay near the Tenant so its tentacles can reach (and so slam down within reach).
                        WalkToLocal(boss.Whale.MountLocal + new Vector3(0f, 0f, 9f), 1.5f);
                        LookAtWorld(boss.Tenant.HeadPosition);
                    }
                    break;
                }
                case BossEncounter.Phase.Brood:
                {
                    Vector3? best = null;
                    float bestDistance = float.MaxValue;
                    Vector3 me = _p.Position;
                    // Lodgers close by first, then the nearest sac.
                    foreach (var sac in boss.Sacs)
                    {
                        if (sac.Alive)
                        {
                            float dist = Vector3.Distance(me, sac.WorldCentre) + 4f;
                            if (dist < bestDistance)
                            {
                                bestDistance = dist;
                                best = sac.WorldCentre;
                            }
                        }
                    }
                    Vector3? lodger = boss.NearestLodger(me, 5f);
                    if (lodger != null)
                    {
                        best = lodger;
                    }
                    if (best != null)
                    {
                        StrikeAt(deck, best.Value, 2.4f);
                    }
                    break;
                }
                case BossEncounter.Phase.Whale:
                    if (boss.Exhausted && boss.Tenant.CentreEyeAlive)
                    {
                        StrikeAt(deck, boss.Tenant.CentreEyePosition, 2.8f);
                        if (Time.time >= _nextReport)
                        {
                            _nextReport = Time.time + 1f;
                            Vector3 eyeLocal = deck.WorldToLocal(boss.Tenant.CentreEyePosition);
                            Debug.Log($"[TheShift boss] exhausted: eye local {eyeLocal:F1}, player local {_p.LocalPosition:F1}, eye distance {Vector3.Distance(_p.EyePosition, boss.Tenant.CentreEyePosition):F1}, swinging {_in.MineHeld}");
                        }
                    }
                    else if (!brace)
                    {
                        WalkToLocal(boss.Whale.MountLocal + new Vector3(0f, 0f, 8f), 1.5f);
                        LookAtWorld(boss.Tenant.HeadPosition);
                    }
                    break;
            }
            if (brace)
            {
                _in.Sneak = true;
                _in.Move = Vector2.zero;
            }
        }

        /// <summary>Walks to within striking range of a point and swings at it.</summary>
        private void StrikeAt(WhaleDeck deck, Vector3 world, float range)
        {
            Vector3 local = deck.WorldToLocal(world);
            Vector3 me = _p.LocalPosition;
            Vector3 flat = local - me;
            flat.y = 0f;
            if (flat.magnitude > range)
            {
                WalkToLocal(local, range * 0.8f);
            }
            LookAtWorld(world);
            _in.MineHeld = Vector3.Distance(_p.EyePosition, world) < BossConfig.Reach + 1.5f;
        }

        private void WalkToLocal(Vector3 local, float stopAt)
        {
            Vector3 me = _p.Frame != null ? _p.LocalPosition : _p.Position;
            Vector3 to = local - me;
            to.y = 0f;
            if (to.magnitude <= stopAt)
            {
                _in.Move = Vector2.zero;
                return;
            }
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float rel = Mathf.DeltaAngle(_p.Yaw, yaw) * Mathf.Deg2Rad;
            _in.Move = new Vector2(Mathf.Sin(rel), Mathf.Cos(rel));
            // Hop over ridges in the way.
            _in.JumpPressed = _p.Grounded && _p.Velocity.sqrMagnitude < 0.5f;
        }

        /// <summary>Points the view at a world point (in the whale's space when standing on it).</summary>
        private void LookAtWorld(Vector3 world)
        {
            Vector3 eye = _p.EyePosition;
            Vector3 d = world - eye;
            if (_p.Frame != null)
            {
                d = Quaternion.Inverse(_p.Frame.Rotation) * d;
            }
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            _in.HasLookOverride = true;
            _in.OverrideYaw = yaw;
            _in.OverridePitch = Mathf.Clamp(pitch, -85f, 85f);
        }
    }
}
