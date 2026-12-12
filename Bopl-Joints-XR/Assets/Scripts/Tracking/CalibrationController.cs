using System;
using System.Collections;
using BoplJoints.Heist;
using BoplJoints.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// Calibration screen: measures the head height standing and sitting on the real chair.
    /// Each measure is the average over a short moment so a small movement does not spoil it.
    /// With a platform chair it also places the virtual chair on the real one.
    /// </summary>
    public class CalibrationController : MonoBehaviour
    {
        [SerializeField] private MenuController menu;
        [SerializeField] private HeadHeight head;
        [Tooltip("Optional: chair to match with the real one.")]
        [SerializeField] private PlatformChair chair;

        [Header("UI")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text stepText;
        [SerializeField] private TMP_Text instructionText;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text cancelLabel;

        [SerializeField] private float measureSeconds = 1.0f;

        private enum Step { Standing, Seated, Done }

        private Step step;
        private float standing;
        private bool measuring;
        private Action onFinished;

        private void OnEnable() => menu.CalibrationRequested += Open;
        private void OnDisable() => menu.CalibrationRequested -= Open;

        private void Awake()
        {
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(OnCancel);
            panel.SetActive(false);
        }

        /// <summary>Opens the calibration and calls back when it is done. Cancelling goes back to the menu.</summary>
        public void Run(Action finished)
        {
            Open();
            onFinished = finished;
        }

        private void Open()
        {
            onFinished = null;
            panel.SetActive(true);
            GoTo(Step.Standing);
            resultText.text = PlayerCalibration.IsCalibrated
                ? $"Current: standing {PlayerCalibration.StandingHeight:F2} m, seated {PlayerCalibration.SeatedHeight:F2} m"
                : "Not calibrated yet";
        }

        private void OnCancel()
        {
            if (step == Step.Done)
            {
                resultText.text = string.Empty;
                GoTo(Step.Standing);
                return;
            }
            onFinished = null;
            Close();
        }

        private void Close()
        {
            StopAllCoroutines();
            measuring = false;
            confirmButton.interactable = true;
            panel.SetActive(false);
            var finished = onFinished;
            onFinished = null;
            if (finished != null) finished();
            else menu.ShowMain();
        }

        private void OnConfirm()
        {
            if (measuring) return;
            if (step == Step.Done) { Close(); return; }
            StartCoroutine(Measure());
        }

        private IEnumerator Measure()
        {
            measuring = true;
            confirmButton.interactable = false;
            instructionText.text = "Hold still...";
            float sum = 0f;
            int samples = 0;
            Vector3 eyes = Vector3.zero, forward = Vector3.zero;
            for (float t = 0f; t < measureSeconds || samples == 0; t += Time.deltaTime)
            {
                sum += head.Raw;
                if (chair != null)
                {
                    eyes += chair.Eyes.position;
                    forward += Vector3.ProjectOnPlane(chair.Eyes.forward, Vector3.up).normalized;
                }
                samples++;
                yield return null;
            }
            float value = sum / samples;
            eyes /= samples;
            measuring = false;
            confirmButton.interactable = true;

            if (step == Step.Standing)
            {
                standing = value;
                if (chair != null) chair.AlignStanding(eyes, forward);
                GoTo(Step.Seated);
                resultText.text = $"Standing: {standing:F2} m";
                yield break;
            }

            if (PlayerCalibration.IsValid(standing, value))
            {
                PlayerCalibration.Save(standing, value);
                if (chair != null) chair.AlignSeated(eyes, forward, value);
                GoTo(Step.Done);
                resultText.text = $"Standing: {standing:F2} m   Seated: {value:F2} m";
            }
            else
            {
                GoTo(Step.Standing);
                resultText.text = "The two heights are too close. Let's try again.";
            }
        }

        private void GoTo(Step next)
        {
            step = next;
            if (cancelLabel != null) cancelLabel.text = next == Step.Done ? "Do it again" : "Cancel";
            switch (next)
            {
                case Step.Standing:
                    stepText.text = "Step 1 of 2";
                    instructionText.text = "Stand up straight in front of your chair and look ahead.";
                    confirmLabel.text = "I'm standing";
                    break;
                case Step.Seated:
                    stepText.text = "Step 2 of 2";
                    instructionText.text = "Sit down on your chair, back straight, and look ahead.";
                    confirmLabel.text = "I'm sitting";
                    break;
                case Step.Done:
                    stepText.text = "Calibration done";
                    instructionText.text = chair != null
                        ? "Look down: the chair should match your real one. If it doesn't, do it again."
                        : "You can stand up. The exercises will use these heights.";
                    confirmLabel.text = "Done";
                    break;
            }
        }
    }
}
