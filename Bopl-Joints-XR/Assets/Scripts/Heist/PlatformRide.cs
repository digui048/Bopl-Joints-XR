using System;
using BoplJoints.Exercises;
using BoplJoints.Tracking;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Drives the platform during an exercise. One repetition is one checkpoint: the platform brakes before the
    /// laser of the security posts and waits, glides under it while the player is down, and goes on when the player
    /// stands. When the platform stays still (one leg), the laser sweeps over the player instead. Rising into the
    /// beam sets off the alarm: the platform rolls back to the checkpoint and the repetition starts again.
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
        [SerializeField] private SecurityLasers lasers;

        [Header("Ride between checkpoints")]
        [SerializeField] private float rideSpeed = 0.6f;
        [SerializeField] private float rideAcceleration = 0.35f;

        [Header("Glide under the posts")]
        [SerializeField] private float glideSpeed = 1f;
        [SerializeField] private float glideAcceleration = 1.6f;
        [Tooltip("Distance from the player to the posts when the platform waits before them (m).")]
        [SerializeField] private float stopBefore = 0.4f;
        [Tooltip("Distance from the player to the posts when the platform has passed them (m).")]
        [SerializeField] private float stopAfter = 0.55f;
        [Tooltip("Only without lasers: the glide starts when the player has gone down this share of the movement.")]
        [SerializeField, Range(0.2f, 1f)] private float glideStart = 0.3f;

        [Header("Laser sweep when the platform stays still")]
        [SerializeField] private float sweepSeconds = 1f;
        [Tooltip("Where the beam stops, behind the eyes (m).")]
        [SerializeField] private float sweepPastEyes = 0.35f;
        [Tooltip("Speed of the beam going back to its posts after an alarm (m/s).")]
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

        private State state = State.Idle;
        private ExerciseRequest request;
        private float leaveAt;
        private float travelTarget;
        private Action onArrived;
        private bool paused;
        private SecurityLaser laser;
        private SecurityLaser returningLaser;
        private float sweep = -1f;
        private float sweepDistance;
        private float alarmUntil;
        private bool retrying;

        /// <summary>Raised when the player touches a laser.</summary>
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
            counter.HintOverride = retrying ? retryHint : ridingHint;
            retrying = false;
            laser = null;
            sweep = -1f;
            state = State.Approaching;
            corridor.MoveTo(CurrentPost - stopBefore, rideSpeed, rideAcceleration);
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

        // Low enough to pass under the lasers (or, without lasers, has started going down).
        private bool IsUnderBeams => lasers != null
            ? head.Current <= lasers.PassHeight
            : head.Current <= Mathf.Lerp(tracker.StandingHeight, tracker.TouchHeight, glideStart);

        private bool TouchesBeam => lasers != null && lasers.Touches(laser);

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
            counter.HintOverride = ridingHint;
            leaveAt = Time.time + CurrentLeaveDelay;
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
                    laser = lasers != null ? lasers.Nearest(CurrentPostZ) : null;
                    guide.HoldTop = false;
                    guide.HoldBottom = GlidesWhileDown || laser != null;
                    state = GlidesWhileDown ? State.Waiting : State.Standing;
                    break;

                case State.Waiting:
                    if (!IsUnderBeams) break;
                    corridor.MoveTo(CurrentPost + stopAfter, glideSpeed, glideAcceleration);
                    counter.HintOverride = null;
                    state = State.Gliding;
                    break;

                case State.Gliding:
                    if (TouchesBeam) { RaiseAlarm(); break; }
                    if (guide.IsPlayerDown) counter.HintOverride = stayDownHint;
                    if (corridor.IsMoving) break;
                    guide.HoldBottom = false;
                    state = State.Standing;
                    break;

                case State.Standing:
                    if (!GlidesWhileDown && laser != null && Sweep()) break;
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
                    lasers.StopAlarm();
                    returningLaser = laser;
                    retrying = true;
                    tracker.Begin();
                    guide.Begin();
                    StartRepetition();
                    break;
            }

            if (returningLaser != null)
            {
                returningLaser.Slide = Mathf.MoveTowards(returningLaser.Slide, 0f, sweepReturnSpeed * Time.deltaTime);
                if (returningLaser.Slide <= 0f) returningLaser = null;
            }
        }

        // The platform stays still and the beam sweeps over the player once they are under it.
        // True while the sweep runs.
        private bool Sweep()
        {
            if (sweep >= 1f) return false;
            if (sweep < 0f)
            {
                if (!IsUnderBeams) return false;
                sweep = 0f;
                sweepDistance = laser.PostZ - head.EyePosition.z + sweepPastEyes;
            }
            sweep = Mathf.Min(1f, sweep + Time.deltaTime / sweepSeconds);
            laser.Slide = Mathf.SmoothStep(0f, sweepDistance, sweep);
            if (TouchesBeam) { RaiseAlarm(); return true; }
            if (guide.IsPlayerDown) counter.HintOverride = stayDownHint;
            // Once the beam is behind the head the player may rise.
            if (laser.BeamZ < head.EyePosition.z - sweepPastEyes * 0.5f) guide.HoldBottom = false;
            return sweep < 1f;
        }

        private void RaiseAlarm()
        {
            corridor.Halt();
            guide.Stop();
            tracker.Stop();
            lasers.RaiseAlarm(laser);
            counter.HintOverride = retryHint;
            alarmUntil = Time.time + lasers.AlarmSeconds;
            state = State.Alarm;
            AlarmRaised?.Invoke();
        }

        private void GoIdle()
        {
            if (lasers != null) lasers.StopAlarm();
            if (laser != null) laser.Slide = 0f;
            laser = returningLaser = null;
            retrying = false;
            state = State.Idle;
            onArrived = null;
            counter.HintOverride = null;
            guide.HoldTop = false;
            guide.HoldBottom = false;
        }
    }
}
