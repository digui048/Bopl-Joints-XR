using System;
using BoplJoints.Exercises;
using BoplJoints.Tracking;
using UnityEngine;
using UnityEngine.Serialization;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Drives the platform during an exercise. One repetition is one checkpoint: the platform brakes before the
    /// laser or camera of the security posts and waits, glides under it while the player is down, and an eye
    /// scanner comes down that opens the way when the player stands up fully. When the platform stays still
    /// (one leg), the laser or the camera light sweeps over the player instead. Rising into it sets off the
    /// alarm: the platform rolls back to the checkpoint and the repetition starts again.
    /// It never sets a tempo, and it never moves while the player works on one leg.
    /// </summary>
    public class PlatformRide : MonoBehaviour
    {
        private enum State { Idle, Approaching, Waiting, Gliding, Standing, Scanning, Leaving, Travelling, Alarm }

        [SerializeField] private MuseumCorridor corridor;
        [SerializeField] private PaceGuide guide;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private RepetitionCounter counter;
        [SerializeField] private HeadHeight head;
        [SerializeField] private ScreenFade fade;
        [FormerlySerializedAs("lasers")]
        [SerializeField] private SecurityGates security;
        [SerializeField] private EyeScanner scanner;

        [Header("Ride between checkpoints")]
        [SerializeField] private float rideSpeed = 0.6f;
        [SerializeField] private float rideAcceleration = 0.35f;

        [Header("Glide under the posts")]
        [SerializeField] private float glideSpeed = 1f;
        [SerializeField] private float glideAcceleration = 1.6f;
        [Tooltip("Distance from the player to a laser when the platform waits before it (m). Cameras add their reach.")]
        [SerializeField] private float stopBefore = 0.4f;
        [Tooltip("Distance from the player to a laser when the platform has passed it (m). Cameras add their reach.")]
        [SerializeField] private float stopAfter = 0.55f;
        [Tooltip("Only without lasers: the glide starts when the player has gone down this share of the movement.")]
        [SerializeField, Range(0.2f, 1f)] private float glideStart = 0.3f;

        [Header("Sweep when the platform stays still")]
        [SerializeField] private float sweepSeconds = 1f;
        [Tooltip("Where the laser or light stops, behind the eyes (m).")]
        [SerializeField] private float sweepPastEyes = 0.35f;
        [Tooltip("Speed of the laser or light going back to its posts after an alarm (m/s).")]
        [SerializeField] private float sweepReturnSpeed = 1f;

        [Header("Eye scanner")]
        [Tooltip("Distance from the eyes to the lens of the scanner (m).")]
        [SerializeField] private float scannerDistance = 0.5f;

        [Header("Pause before moving on (s)")]
        [SerializeField] private float leaveDelay = 0.4f;
        [Tooltip("Longer on single-leg exercises, so both feet are on the floor before the platform moves.")]
        [SerializeField] private float singleLegLeaveDelay = 1.5f;

        [Header("Hints on the screen")]
        [SerializeField] private string ridingHint = "Both feet on the floor. Moving on...";
        [SerializeField] private string standHint = "Stand up when you are ready";
        [SerializeField] private string stayDownHint = "Stay low...";
        [SerializeField] private string retryHint = "Stay low until the laser passes";
        [SerializeField] private string cameraRetryHint = "Stay low until the light passes";
        [SerializeField] private string grantedHint = "Access granted";

        private State state = State.Idle;
        private ExerciseRequest request;
        private float leaveAt;
        private float travelTarget;
        private Action onArrived;
        private bool paused;
        private bool startPending;
        private SecurityGate gate;
        private SecurityGate returningGate;
        private float sweep = -1f;
        private float sweepDistance;
        private float alarmUntil;
        private string retryText;
        private Vector3 standingEyes;
        private bool scannerDeployed;

        /// <summary>Raised when the player touches a laser or a camera light.</summary>
        public event Action AlarmRaised;

        public bool IsAtStart => Mathf.Approximately(corridor.Position, corridor.StartPosition);

        private void OnEnable() => guide.RepetitionCompleted += OnRepetitionCompleted;
        private void OnDisable() => guide.RepetitionCompleted -= OnRepetitionCompleted;

        /// <summary>Builds the route of an exercise and puts the platform in the first safe room.</summary>
        public void Prepare(ExerciseRequest newRequest)
        {
            request = newRequest;
            GoIdle();
            int repetitions = Mathf.Max(1, request.Repetitions);
            int sets = Mathf.Max(1, request.Sets);
            if (IsAtStart) corridor.Build(repetitions, sets);
            else fade.Cut(() => corridor.Build(repetitions, sets));
        }

        /// <summary>Goes back to the first safe room, for the menu.</summary>
        public void ReturnToStart()
        {
            GoIdle();
            if (!IsAtStart) fade.Cut(() => corridor.JumpTo(corridor.StartPosition));
        }

        /// <summary>Rides to the checkpoint of the current repetition. Also used to go on after a pause.</summary>
        public void StartRepetition()
        {
            paused = false;
            guide.HoldTop = true;
            guide.HoldBottom = false;
            counter.HintOverride = retryText ?? ridingHint;
            retryText = null;
            sweep = -1f;
            // A scanner that did not read the eye (after a pause or an alarm) goes back up first.
            if (scanner != null && !scanner.Granted) scanner.Retract();
            scannerDeployed = false;
            gate = security != null ? security.Nearest(CurrentPostZ) : null;
            state = State.Approaching;
            startPending = true;
        }

        /// <summary>Rides to the safe room after a set (1 = first set) and then calls back.</summary>
        public void RideToSafeRoom(int completedSets, Action arrived) => Travel(corridor.RoomPosition(completedSets), arrived);

        /// <summary>Rides to the gem room and then calls back.</summary>
        public void RideToGem(Action arrived) => Travel(corridor.GemRoomPosition, arrived);

        /// <summary>Brakes and waits until the exercise or the trip goes on.</summary>
        public void Pause()
        {
            corridor.Halt();
            paused = true;
            // The scanner stays: at the end of a set it still opens the way, and after a pause it goes back up.
            if (state != State.Travelling) GoIdle(false);
        }

        /// <summary>Goes on with a trip to a room after a pause.</summary>
        public void ResumeTravel()
        {
            paused = false;
            if (state == State.Travelling && leaveAt <= 0f) corridor.MoveTo(travelTarget, rideSpeed, rideAcceleration);
        }

        private float CurrentPost => corridor.PostPosition(counter.Set - 1, counter.Repetition);

        private bool GlidesWhileDown => request.Exercise == null || !request.Exercise.PlatformStaysStill;

        private float CurrentPostZ => corridor.transform.TransformPoint(0f, 0f, CurrentPost - corridor.Position).z;

        private float Reach => gate != null ? gate.Reach : 0f;

        // Low enough to pass under the gates (or, without them, has started going down).
        private bool IsUnderGates => security != null
            ? head.Current <= security.PassHeight
            : head.Current <= Mathf.Lerp(tracker.StandingHeight, tracker.TouchHeight, glideStart);

        private bool TouchesGate => security != null && security.Touches(gate);

        private bool ScannerClear => scanner == null || scanner.IsClear;

        private void Travel(float position, Action arrived)
        {
            guide.HoldTop = true;
            guide.HoldBottom = false;
            paused = false;
            onArrived = arrived;
            travelTarget = position;
            leaveAt = Time.time + CurrentLeaveDelay;
            // The player has stood up: the scanner opens the way before the platform leaves.
            if (scanner != null && scanner.Busy) scanner.Scan();
            state = State.Travelling;
        }

        private float CurrentLeaveDelay =>
            request.Exercise != null && request.Exercise.SingleLeg ? singleLegLeaveDelay : leaveDelay;

        private void OnRepetitionCompleted()
        {
            if (state != State.Standing) return;
            guide.HoldTop = true;
            leaveAt = Time.time + CurrentLeaveDelay;
            if (scanner != null)
            {
                DeployScanner();
                scanner.Scan();
                counter.HintOverride = null;
                state = State.Scanning;
            }
            else
            {
                counter.HintOverride = ridingHint;
                state = State.Leaving;
            }
        }

        private void Update()
        {
            if (paused) return;
            switch (state)
            {
                case State.Approaching:
                    if (startPending)
                    {
                        if (!ScannerClear) break;
                        startPending = false;
                        corridor.MoveTo(CurrentPost - stopBefore - Reach, rideSpeed, rideAcceleration);
                    }
                    if (corridor.IsMoving) break;
                    counter.HintOverride = standHint;
                    if (!tracker.IsStanding) break;
                    counter.HintOverride = null;
                    standingEyes = head.EyePosition;
                    guide.HoldTop = false;
                    guide.HoldBottom = GlidesWhileDown || gate != null;
                    state = GlidesWhileDown ? State.Waiting : State.Standing;
                    break;

                case State.Waiting:
                    if (!IsUnderGates) break;
                    float glideEnd = CurrentPost + stopAfter + Reach;
                    corridor.MoveTo(glideEnd, glideSpeed, glideAcceleration);
                    // Comes down while the player passes under, where they will be when the platform stops.
                    DeployScanner(glideEnd - corridor.Position);
                    counter.HintOverride = null;
                    state = State.Gliding;
                    break;

                case State.Gliding:
                    if (TouchesGate) { RaiseAlarm(); break; }
                    if (guide.IsPlayerDown) counter.HintOverride = stayDownHint;
                    if (corridor.IsMoving) break;
                    guide.HoldBottom = false;
                    DeployScanner();
                    state = State.Standing;
                    break;

                case State.Standing:
                    if (!GlidesWhileDown && gate != null && Sweep()) break;
                    bool guideStillDown = guide.CurrentPhase == PaceGuide.Phase.WaitingDown && guide.IsPlayerDown;
                    if (!guideStillDown) counter.HintOverride = null;
                    break;

                case State.Scanning:
                    if (scanner.Granted) counter.HintOverride = grantedHint;
                    if (scanner.Granted && scanner.IsClear && Time.time >= leaveAt) StartRepetition();
                    break;

                case State.Leaving:
                    if (Time.time >= leaveAt) StartRepetition();
                    break;

                case State.Travelling:
                    if (leaveAt > 0f)
                    {
                        if (Time.time < leaveAt || !ScannerClear) break;
                        leaveAt = 0f;
                        corridor.MoveTo(travelTarget, rideSpeed, rideAcceleration);
                    }
                    else if (!corridor.IsMoving && Mathf.Abs(corridor.Position - travelTarget) < 0.01f)
                    {
                        state = State.Idle;
                        var callback = onArrived;
                        onArrived = null;
                        callback?.Invoke();
                    }
                    break;

                case State.Alarm:
                    if (Time.time < alarmUntil) break;
                    security.StopAlarm();
                    returningGate = gate;
                    retryText = gate is SecurityCamera ? cameraRetryHint : retryHint;
                    tracker.Begin();
                    guide.Begin();
                    StartRepetition();
                    break;
            }

            if (returningGate != null)
            {
                returningGate.Slide = Mathf.MoveTowards(returningGate.Slide, 0f, sweepReturnSpeed * Time.deltaTime);
                if (returningGate.Slide <= 0f) returningGate = null;
            }
        }

        // The platform stays still and the laser or light sweeps over the player once they are under it.
        // True while the sweep runs.
        private bool Sweep()
        {
            if (sweep >= 1f) return false;
            if (sweep < 0f)
            {
                if (!IsUnderGates) return false;
                sweep = 0f;
                sweepDistance = gate.PostZ - head.EyePosition.z + sweepPastEyes + gate.Reach;
            }
            sweep = Mathf.Min(1f, sweep + Time.deltaTime / sweepSeconds);
            gate.Slide = Mathf.SmoothStep(0f, sweepDistance, sweep);
            if (TouchesGate) { RaiseAlarm(); return true; }
            if (guide.IsPlayerDown) counter.HintOverride = stayDownHint;
            // The scanner comes down once the laser or light has passed its place.
            if (gate.BeamZ + gate.Reach < standingEyes.z + scannerDistance - 0.1f) DeployScanner();
            // Once it is behind the head the player may rise.
            if (gate.BeamZ + gate.Reach < head.EyePosition.z - sweepPastEyes * 0.5f) guide.HoldBottom = false;
            return sweep < 1f;
        }

        // Comes down in front of the eyes, at their standing height. 'Ahead' is how far the platform has yet to go.
        private void DeployScanner(float ahead = 0f)
        {
            if (scanner == null || scannerDeployed) return;
            scannerDeployed = true;
            float y = head.FloorHeight + tracker.StandingHeight;
            var lens = new Vector3(standingEyes.x, y, standingEyes.z + scannerDistance + ahead);
            scanner.Deploy(lens, gate != null ? gate.transform.parent : null);
        }

        private void RaiseAlarm()
        {
            corridor.Halt();
            guide.Stop();
            tracker.Stop();
            if (scanner != null) scanner.Retract();
            scannerDeployed = false;
            security.RaiseAlarm(gate);
            counter.HintOverride = gate is SecurityCamera ? cameraRetryHint : retryHint;
            alarmUntil = Time.time + security.AlarmSeconds;
            state = State.Alarm;
            AlarmRaised?.Invoke();
        }

        private void GoIdle(bool hideScanner = true)
        {
            if (security != null) security.StopAlarm();
            if (hideScanner && scanner != null) scanner.Hide();
            scannerDeployed = false;
            startPending = false;
            if (gate != null) gate.Slide = 0f;
            gate = returningGate = null;
            retryText = null;
            state = State.Idle;
            onArrived = null;
            counter.HintOverride = null;
            guide.HoldTop = false;
            guide.HoldBottom = false;
        }
    }
}
