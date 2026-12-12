using System.Text;
using BoplJoints.Heist;
using BoplJoints.Tracking;
using BoplJoints.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BoplJoints.Exercises
{
    /// <summary>
    /// Runs one exercise from start to end: instructions, sets with the pace guide, rests between sets,
    /// pause at any moment and a summary with a knee check. Completing every set unlocks the next level,
    /// unless the player reports pain. The player always decides when to go on.
    /// With a platform ride, rests happen in the safe rooms and the exercise ends in the gem room.
    /// </summary>
    public class ExerciseSession : MonoBehaviour
    {
        private enum State { Idle, Instructions, Exercising, Travelling, Resting, Summary }

        [Header("Systems")]
        [SerializeField] private MenuController menu;
        [SerializeField] private PaceGuide guide;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private RepetitionCounter counter;

        [Header("Heist (optional)")]
        [SerializeField] private PlatformRide ride;
        [SerializeField] private PlatformChair chair;
        [SerializeField] private CalibrationController calibration;

        [Header("Instructions")]
        [SerializeField] private GameObject instructionsPanel;
        [SerializeField] private TMP_Text instructionsTitle;
        [SerializeField] private TMP_Text instructionsSubtitle;
        [SerializeField] private TMP_Text instructionsSteps;
        [SerializeField] private TMP_Text instructionsLeg;
        [SerializeField] private Button readyButton;
        [SerializeField] private Button instructionsBackButton;

        [Header("Rest")]
        [SerializeField] private GameObject restPanel;
        [SerializeField] private TMP_Text restTitle;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button finishButton;

        [Header("Pause")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button pauseMenuButton;
        [SerializeField] private Button exitButton;

        [Header("Summary")]
        [SerializeField] private GameObject summaryPanel;
        [SerializeField] private TMP_Text summaryTitle;
        [SerializeField] private TMP_Text summaryDetails;
        [SerializeField] private GameObject kneeQuestion;
        [SerializeField] private Button kneeGoodButton;
        [SerializeField] private Button kneeSoreButton;
        [SerializeField] private Button kneePainButton;
        [SerializeField] private TMP_Text summaryFeedback;
        [SerializeField] private Button summaryMenuButton;

        private State state = State.Idle;
        private bool paused;
        private ExerciseRequest request;
        private int completedSets;

        private void OnEnable()
        {
            menu.ExerciseStarted += Open;
            counter.SetCompleted += OnSetCompleted;
            counter.ExerciseCompleted += OnExerciseCompleted;
        }

        private void OnDisable()
        {
            menu.ExerciseStarted -= Open;
            counter.SetCompleted -= OnSetCompleted;
            counter.ExerciseCompleted -= OnExerciseCompleted;
        }

        private void Awake()
        {
            readyButton.onClick.AddListener(StartExercise);
            instructionsBackButton.onClick.AddListener(BackToMenu);
            continueButton.onClick.AddListener(ContinueAfterRest);
            finishButton.onClick.AddListener(() => ShowSummary(false));
            resumeButton.onClick.AddListener(Resume);
            restartButton.onClick.AddListener(() => Open(request));
            pauseMenuButton.onClick.AddListener(BackToMenu);
            exitButton.onClick.AddListener(ExitGame);
            kneeGoodButton.onClick.AddListener(() => AnswerKnee(KneeFeeling.Good));
            kneeSoreButton.onClick.AddListener(() => AnswerKnee(KneeFeeling.ABitSore));
            kneePainButton.onClick.AddListener(() => AnswerKnee(KneeFeeling.Painful));
            summaryMenuButton.onClick.AddListener(BackToMenu);
        }

        private void Start()
        {
            ShowPanel(null);
            guide.gameObject.SetActive(false);
            counter.Hide();
        }

        // ---------- flow ----------

        private void Open(ExerciseRequest newRequest)
        {
            // The real chair may have moved since last time: match it once per session before exercising.
            if (chair != null && !chair.IsPlaced)
            {
                calibration.Run(() => Open(newRequest));
                return;
            }

            request = newRequest;
            completedSets = 0;
            paused = false;
            StopMovement();
            if (ride != null) ride.Prepare(request);
            counter.Hide();
            guide.gameObject.SetActive(false);

            var ex = request.Exercise;
            instructionsTitle.text = $"Level {ex.Level}: {ex.DisplayName}";
            instructionsSubtitle.text = $"NHS exercise {ex.NhsExerciseNumber} · {request.Sets} sets of {request.Repetitions} repetitions";
            var steps = new StringBuilder();
            for (int i = 0; i < ex.Steps.Length; i++) steps.AppendLine($"{i + 1}. {ex.Steps[i]}");
            instructionsSteps.text = steps.ToString().TrimEnd();
            instructionsLeg.text = ex.SingleLeg ? $"Working leg: {LegName()}" : "Use both legs";

            state = State.Instructions;
            ShowPanel(instructionsPanel);
        }

        private void StartExercise()
        {
            state = State.Exercising;
            ShowPanel(null);
            guide.gameObject.SetActive(true);
            counter.Begin(request);
            counter.SetHints(Hint(request.Exercise.DownHint), Hint(request.Exercise.UpHint));
            StartMovement();
        }

        private void OnSetCompleted(int set)
        {
            completedSets = set;
            StopMovement();
            restTitle.text = $"Set {set} of {request.Sets} done. Great work!";
            if (ride == null) { Rest(); return; }
            counter.ShowMessage("Well done! To the safe room...");
            state = State.Travelling;
            ride.RideToSafeRoom(set, Rest);
        }

        private void Rest()
        {
            counter.ShowMessage("Rest time");
            state = State.Resting;
            ShowPanel(restPanel);
        }

        private void ContinueAfterRest()
        {
            if (!counter.NextSet()) { ShowSummary(true); return; }
            state = State.Exercising;
            ShowPanel(null);
            StartMovement();
        }

        private void OnExerciseCompleted()
        {
            completedSets = request.Sets;
            StopMovement();
            counter.ShowMessage("Exercise complete!");
            if (ride == null) { ShowSummary(true); return; }
            state = State.Travelling;
            ride.RideToGem(() => ShowSummary(true));
        }

        private void ShowSummary(bool allSetsDone)
        {
            StopMovement();
            state = State.Summary;
            int reps = completedSets * request.Repetitions;
            summaryTitle.text = allSetsDone ? "Well done!" : "Session finished";
            summaryDetails.text = $"You completed {completedSets} of {request.Sets} sets ({reps} repetitions).";
            kneeQuestion.SetActive(true);
            summaryFeedback.text = string.Empty;
            summaryMenuButton.gameObject.SetActive(false);
            ShowPanel(summaryPanel);
        }

        private enum KneeFeeling { Good, ABitSore, Painful }

        private void AnswerKnee(KneeFeeling feeling)
        {
            kneeQuestion.SetActive(false);
            bool allSetsDone = completedSets >= request.Sets;
            int level = request.Exercise.Level;
            var text = new StringBuilder();

            switch (feeling)
            {
                case KneeFeeling.Good: text.Append("Great! Keep it up."); break;
                case KneeFeeling.ABitSore: text.Append("Thanks for telling us. A little soreness is normal at this stage."); break;
                case KneeFeeling.Painful: text.Append("Take it easy and rest. If the pain continues, talk to your physiotherapist."); break;
            }

            // Reward: completing the prescribed sets without pain unlocks the next level. Nothing starts automatically.
            if (allSetsDone && feeling != KneeFeeling.Painful && level < PlayerProgress.MaxLevel && !PlayerProgress.IsUnlocked(level + 1))
            {
                PlayerProgress.UnlockLevel(level + 1);
                text.Append($"\nLevel {level + 1} is now unlocked. You can try it next time.");
            }

            summaryFeedback.text = text.ToString();
            summaryMenuButton.gameObject.SetActive(true);
            Debug.Log($"Session: {request.Exercise.DisplayName}, {completedSets}/{request.Sets} sets, knee: {feeling}");
        }

        private void BackToMenu()
        {
            paused = false;
            state = State.Idle;
            StopMovement();
            counter.Hide();
            guide.gameObject.SetActive(false);
            if (ride != null) ride.ReturnToStart();
            ShowPanel(null);
            menu.ShowMain();
        }

        // ---------- pause ----------

        private void Update()
        {
            if (state == State.Idle || state == State.Summary) return;
            var keyboard = Keyboard.current;
            if (OVRInput.GetDown(OVRInput.Button.Start) || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                if (paused) Resume();
                else Pause();
            }
        }

        private void Pause()
        {
            paused = true;
            StopMovement();
            ShowPanel(pausePanel);
        }

        private void Resume()
        {
            paused = false;
            switch (state)
            {
                case State.Instructions: ShowPanel(instructionsPanel); break;
                case State.Resting: ShowPanel(restPanel); break;
                case State.Exercising: ShowPanel(null); StartMovement(); break;
                case State.Travelling: ShowPanel(null); ride.ResumeTravel(); break;
            }
        }

        // ---------- helpers ----------

        private void StartMovement()
        {
            tracker.Begin();
            guide.Begin();
            if (ride != null) ride.StartRepetition();
        }

        private void StopMovement()
        {
            guide.Stop();
            tracker.Stop();
            if (ride != null) ride.Pause();
        }

        private string LegName() => request.AffectedKnee == KneeSide.Left ? "left" : "right";

        private string Hint(string template) => string.IsNullOrEmpty(template) ? null : template.Replace("{leg}", LegName());

        private void ShowPanel(GameObject panel)
        {
            foreach (var p in new[] { instructionsPanel, restPanel, pausePanel, summaryPanel })
                if (p != null) p.SetActive(p == panel);
        }

        private static void ExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
