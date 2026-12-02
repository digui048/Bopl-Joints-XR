using BoplJoints.Tracking;
using BoplJoints.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoplJoints.Exercises
{
    /// <summary>
    /// Temporary driver until the exercise flow exists: starting an exercise from the menu shows the guide,
    /// the head-height tracker moves it and the counter shows progress on the trainer board.
    /// Controllers: A = start the next set after a rest, Menu = back to the menu.
    /// Keyboard (Editor): Down / Up arrows simulate the player, Space = next set, Escape = menu.
    /// </summary>
    public class PaceGuideTester : MonoBehaviour
    {
        [SerializeField] private PaceGuide guide;
        [SerializeField] private MenuController menu;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private RepetitionCounter counter;

        private bool waitingForNextSet;
        private bool running;

        private void OnEnable()
        {
            menu.ExerciseStarted += OnExerciseStarted;
            counter.SetCompleted += OnSetCompleted;
            counter.ExerciseCompleted += OnExerciseCompleted;
        }

        private void OnDisable()
        {
            menu.ExerciseStarted -= OnExerciseStarted;
            counter.SetCompleted -= OnSetCompleted;
            counter.ExerciseCompleted -= OnExerciseCompleted;
        }

        private void Start()
        {
            guide.gameObject.SetActive(false);
            counter.Hide();
        }

        private void OnExerciseStarted(ExerciseRequest request)
        {
            running = true;
            waitingForNextSet = false;
            guide.gameObject.SetActive(true);
            tracker.Begin();
            counter.Begin(request);
            guide.Begin();
        }

        private void OnSetCompleted(int set)
        {
            guide.Stop();
            tracker.Stop();
            waitingForNextSet = true;
            counter.ShowMessage($"Set {set} done! Take a rest.\nPress A when you are ready.");
        }

        private void OnExerciseCompleted()
        {
            guide.Stop();
            tracker.Stop();
            counter.ShowMessage("Exercise complete. Well done!\nPress Menu to finish.");
        }

        private void Update()
        {
            if (!running) return;
            var keyboard = Keyboard.current;

            if (keyboard != null && keyboard.downArrowKey.wasPressedThisFrame) guide.PlayerReachedBottom();
            if (keyboard != null && keyboard.upArrowKey.wasPressedThisFrame) guide.PlayerReachedTop();

            bool next = OVRInput.GetDown(OVRInput.Button.One) || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame);
            if (waitingForNextSet && next && counter.NextSet())
            {
                waitingForNextSet = false;
                tracker.Begin();
                guide.Begin();
            }

            if (OVRInput.GetDown(OVRInput.Button.Start) || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                running = false;
                waitingForNextSet = false;
                guide.Stop();
                tracker.Stop();
                counter.Hide();
                guide.gameObject.SetActive(false);
                menu.ShowMain();
            }
        }
    }
}
