using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Modular single-channel volume slider component.
/// Attach directly to any Slider GameObject to control Master, Music, or SFX volume independently.
/// </summary>
[RequireComponent(typeof(Slider))]
public class VolumeSliderUI : MonoBehaviour
{
    [Header("Channel Assignment")]
    [Tooltip("The audio channel controlled by this slider.")]
    [SerializeField] private AudioChannelType channel = AudioChannelType.Master;

    [Header("Optional Elements")]
    [Tooltip("Optional text element to display current percentage (e.g., '100%').")]
    [SerializeField] private TMP_Text percentageText;

    [Tooltip("Display format for the percentage text.")]
    [SerializeField] private string displayFormat = "{0}%";

    private Slider slider;
    private bool isUpdatingUI = false;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        if (slider != null)
        {
            slider.minValue = 0.0f;
            slider.maxValue = 1.0f;
            slider.wholeNumbers = false;
        }

        if (percentageText == null)
        {
            percentageText = GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void OnEnable()
    {
        if (slider != null)
        {
            slider.onValueChanged.RemoveListener(OnSliderValueChanged);
            slider.onValueChanged.AddListener(OnSliderValueChanged);
        }

        AudioManager.OnVolumeChanged += HandleVolumeChanged;
        RefreshUI();
    }

    private void OnDisable()
    {
        if (slider != null)
        {
            slider.onValueChanged.RemoveListener(OnSliderValueChanged);
        }

        AudioManager.OnVolumeChanged -= HandleVolumeChanged;
    }

    public void RefreshUI()
    {
        if (AudioManager.Instance == null || slider == null) return;

        isUpdatingUI = true;
        float currentVal = AudioManager.Instance.GetVolume(channel);
        slider.value = currentVal;
        UpdateLabel(currentVal);
        isUpdatingUI = false;
    }

    private void OnSliderValueChanged(float val)
    {
        if (isUpdatingUI || AudioManager.Instance == null) return;

        AudioManager.Instance.SetVolume(channel, val);
        UpdateLabel(val);
    }

    private void HandleVolumeChanged(AudioChannelType changedChannel, float val)
    {
        if (changedChannel != channel || isUpdatingUI || slider == null) return;

        isUpdatingUI = true;
        slider.value = val;
        UpdateLabel(val);
        isUpdatingUI = false;
    }

    private void UpdateLabel(float val)
    {
        if (percentageText == null) return;
        int percent = Mathf.RoundToInt(Mathf.Clamp01(val) * 100f);
        percentageText.text = string.Format(displayFormat, percent);
    }
}

