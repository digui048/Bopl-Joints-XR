using System;
using BoplJoints.Exercises;
using TMPro;
using UnityEngine;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// Counts repetitions and sets from the pace guide and shows them on the trainer board:
    /// "Repetition 3 of 8 · Set 1 of 3". It is progress information, not a score.
    /// </summary>
    public class RepetitionCounter : MonoBehaviour
    {
        [SerializeField] private PaceGuide guide;

        [Header("Board texts")]
        [SerializeField] private GameObject display;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text repetitionText;
        [SerializeField] private TMP_Text setText;
        [SerializeField] private TMP_Text hintText;

        [Header("Hints")]
        [SerializeField] private string goDownHint = "Lower yourself towards the chair";
        [SerializeField] private string standUpHint = "Now stand up";
        [SerializeField] private string[] praise = { "Well done!", "Great!", "Nice and steady!", "Good job!" };
        [SerializeField] private float praiseSeconds = 1.2f;

        /// <summary>All repetitions of the current set are done.</summary>
        public event Action<int> SetCompleted;
        /// <summary>All sets are done.</summary>
        public event Action ExerciseCompleted;

        public int Repetition { get; private set; }
        public int Set { get; private set; }
        public int RepetitionsPerSet { get; private set; }
        public int Sets { get; private set; }

        /// <summary>Shown instead of the movement hint while it is not empty.</summary>
        public string HintOverride { get; set; }

        private float praiseUntil;
        private string praiseText;
        private bool counting;
        private string defaultDownHint;
        private string defaultUpHint;

        private void Awake()
        {
            defaultDownHint = goDownHint;
            defaultUpHint = standUpHint;
        }

        /// <summary>Uses exercise-specific hints; null or empty keeps the default one.</summary>
        public void SetHints(string down, string up)
        {
            goDownHint = string.IsNullOrEmpty(down) ? defaultDownHint : down;
            standUpHint = string.IsNullOrEmpty(up) ? defaultUpHint : up;
        }

        private void OnEnable() => guide.RepetitionCompleted += OnRepetition;
        private void OnDisable() => guide.RepetitionCompleted -= OnRepetition;

        /// <summary>Starts counting a new exercise from set 1.</summary>
        public void Begin(ExerciseRequest request)
        {
            RepetitionsPerSet = Mathf.Max(1, request.Repetitions);
            Sets = Mathf.Max(1, request.Sets);
            Set = 1;
            Repetition = 0;
            counting = true;
            titleText.text = request.Exercise != null ? request.Exercise.DisplayName : string.Empty;
            display.SetActive(true);
            Refresh();
        }

        /// <summary>Moves to the next set after a rest. Returns false when there are no sets left.</summary>
        public bool NextSet()
        {
            if (Set >= Sets) return false;
            Set++;
            Repetition = 0;
            counting = true;
            Refresh();
            return true;
        }

        /// <summary>Shows a custom message instead of the movement hint (for rests or the end).</summary>
        public void ShowMessage(string message)
        {
            hintText.text = message;
            praiseUntil = 0f;
        }

        public void Hide()
        {
            counting = false;
            display.SetActive(false);
        }

        private void OnRepetition()
        {
            if (!counting) return;
            Repetition++;
            praiseText = praise.Length > 0 ? praise[(Repetition - 1) % praise.Length] : string.Empty;
            praiseUntil = Time.time + praiseSeconds;
            Refresh();

            if (Repetition < RepetitionsPerSet) return;
            counting = false;
            if (Set < Sets) SetCompleted?.Invoke(Set);
            else ExerciseCompleted?.Invoke();
        }

        private void Update()
        {
            if (!counting) return;
            if (Time.time < praiseUntil) hintText.text = praiseText;
            else if (!string.IsNullOrEmpty(HintOverride)) hintText.text = HintOverride;
            else
                hintText.text = guide.CurrentPhase == PaceGuide.Phase.GoingUp || guide.CurrentPhase == PaceGuide.Phase.WaitingUp
                    ? standUpHint
                    : goDownHint;
        }

        private void Refresh()
        {
            repetitionText.text = $"Repetition {Mathf.Min(Repetition + (counting ? 1 : 0), RepetitionsPerSet)} of {RepetitionsPerSet}";
            setText.text = $"Set {Set} of {Sets}";
        }
    }
}
