using System;
using BoplJoints.Exercises;
using BoplJoints.Tracking;
using UnityEngine;
using UnityEngine.Serialization;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Drives the platform during an exercise. One repetition is one checkpoint: the platform brakes before the
    /// laser or camera of the security posts and waits, glides under it while the player is down, and moves on
    /// once the player has stood up again. When the platform stays still (one leg), the laser or the camera
    /// light sweeps over the player instead. Rising into it sets off the
    /// alarm: the platform rolls back to the checkpoint and the repetition starts again.
    /// It never sets a tempo, and it never moves while the player works on one leg.
    /// </summary>
    public class PlatformRide : MonoBehaviour
    {
        private enum State { Idle, Approaching, Waiting, Gliding, Standing, Leaving, Travelling, Alarm }

        [SerializeField] private MuseumCorridor corridor;
        [SerializeField] private PaceGuide guide;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private RepetitionCounter counter;
        [SerializeField] private HeadHeight head;
        [SerializeField] private ScreenFade fade;
        [FormerlySerializedAs("lasers")]
        [SerializeField] private SecurityGates security;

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

        private State state = State.Idle;
        private ExerciseRequest request;
        private float leaveAt;
        private float travelTarget;
        private Action onArrived;
        private bool paused;
        private SecurityGate gate;
        private SecurityGate returningGate;
        private float sweep = -1f;
        private float sweepDistance;
        private float alarmUntil;
        private string retryText;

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
            gate = security != null ? security.Nearest(CurrentPostZ) : null;
            corridor.MoveTo(CurrentPost - stopBefore - Reach, rideSpeed, rideAcceleration);
            state = State.Approaching;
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
            if (state != State.Travelling) GoIdle();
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

        private void Travel(float position, Action arrived)
        {
            guide.HoldTop = true;
            guide.HoldBottom = false;
            paused = false;
            onArrived = arrived;
            travelTarget = position;
            leaveAt = Time.time + CurrentLeaveDelay;
            state = State.Travelling;
        }

        private float CurrentLeaveDelay =>
            request.Exercise != null && request.Exercise.SingleLeg ? singleLegLeaveDelay : leaveDelay;

        private void OnRepetitionCompleted()
        {
            if (state != State.Standing) return;
            guide.HoldTop = true;
            leaveAt = Time.time + CurrentLeaveDelay;
            counter.HintOverride = ridingHint;
            state = State.Leaving;
        }

        private void Update()
        {
            if (paused) return;
            switch (state)
            {
                case State.Approaching:
                    if (corridor.IsMoving) break;
                    counter.HintOverride = standHint;
                    if (!tracker.IsStanding) break;
                    counter.HintOverride = null;
                    guide.HoldTop = false;
                    guide.HoldBottom = GlidesWhileDown || gate != null;
                    state = GlidesWhileDown ? State.Waiting : State.Standing;
                    break;

                case State.Waiting:
                    if (!IsUnderGates) break;
                    corridor.MoveTo(CurrentPost + stopAfter + Reach, glideSpeed, glideAcceleration);
                    counter.HintOverride = null;
                    state = State.Gliding;
                    break;

                case State.Gliding:
                    if (TouchesGate) { RaiseAlarm(); break; }
                    if (guide.IsPlayerDown) counter.HintOverride = stayDownHint;
                    if (corridor.IsMoving) break;
                    guide.HoldBottom = false;
                    state = State.Standing;
                    break;

                case State.Standing:
                    if (!GlidesWhileDown && gate != null && Sweep()) break;
                    bool guideStillDown = guide.CurrentPhase == PaceGuide.Phase.WaitingDown && guide.IsPlayerDown;
                    if (!guideStillDown) counter.HintOverride = null;
                    break;

                case State.Leaving:
                    if (Time.time >= leaveAt) StartRepetition();
                    break;

                case State.Travelling:
                    if (leaveAt > 0f)
                    {
                        if (Time.time < leaveAt) break;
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
            // Once it is behind the head the player may rise.
            if (gate.BeamZ + gate.Reach < head.EyePosition.z - sweepPastEyes * 0.5f) guide.HoldBottom = false;
            return sweep < 1f;
        }

        private void RaiseAlarm()
        {
            corridor.Halt();
            guide.Stop();
            tracker.Stop();
            security.RaiseAlarm(gate);
            counter.HintOverride = gate is SecurityCamera ? cameraRetryHint : retryHint;
            alarmUntil = Time.time + security.AlarmSeconds;
            state = State.Alarm;
            AlarmRaised?.Invoke();
        }

        private void GoIdle()
        {
            if (security != null) security.StopAlarm();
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
