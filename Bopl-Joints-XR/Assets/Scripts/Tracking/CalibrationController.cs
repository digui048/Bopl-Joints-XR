using System.Collections;
using BoplJoints.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// Calibration screen: measures the head height standing and sitting on the real chair.
    /// Each measure is the average over a short moment so a small movement does not spoil it.
    /// </summary>
    public class CalibrationController : MonoBehaviour
    {
        [SerializeField] private MenuController menu;
        [SerializeField] private HeadHeight head;

        [Header("UI")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text stepText;
        [SerializeField] private TMP_Text instructionText;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private Button cancelButton;

        [SerializeField] private float measureSeconds = 1.0f;

        private enum Step { Standing, Seated, Done }

        private Step step;
        private float standing;
        private bool measuring;

        private void OnEnable() => menu.CalibrationRequested += Open;
        private void OnDisable() => menu.CalibrationRequested -= Open;

        private void Awake()
        {
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(Close);
            panel.SetActive(false);
        }

        private void Open()
        {
            panel.SetActive(true);
            GoTo(Step.Standing);
            resultText.text = PlayerCalibration.IsCalibrated
                ? $"Current: standing {PlayerCalibration.StandingHeight:F2} m, seated {PlayerCalibration.SeatedHeight:F2} m"
                : "Not calibrated yet";
        }

        private void Close()
        {
            StopAllCoroutines();
            measuring = false;
            panel.SetActive(false);
            menu.ShowMain();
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
            for (float t = 0f; t < measureSeconds; t += Time.deltaTime)
            {
                sum += head.Raw;
                samples++;
                yield return null;
            }
            float value = samples > 0 ? sum / samples : head.Raw;
            measuring = false;
            confirmButton.interactable = true;

            if (step == Step.Standing)
            {
                standing = value;
                GoTo(Step.Seated);
                resultText.text = $"Standing: {standing:F2} m";
                yield break;
            }

            if (PlayerCalibration.IsValid(standing, value))
            {
                PlayerCalibration.Save(standing, value);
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
                    instructionText.text = "You can stand up. The exercises will use these heights.";
                    confirmLabel.text = "Done";
                    break;
            }
        }
    }
}
