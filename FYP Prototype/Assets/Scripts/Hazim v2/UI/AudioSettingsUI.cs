using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Reusable and modular audio settings controller.
/// Place this on any Settings Panel (Main Menu, Pause Menu, Options Popup).
/// Handles slider synchronization, text feedback (e.g., 0-100%), and PlayerPrefs persistence through AudioManager.
/// </summary>
public class AudioSettingsUI : MonoBehaviour
{
    [Header("Volume Sliders")]
    [Tooltip("Slider for Master Volume (0.0 to 1.0).")]
    [SerializeField] private Slider masterSlider;

    [Tooltip("Slider for Music Volume (0.0 to 1.0).")]
    [SerializeField] private Slider musicSlider;

    [Tooltip("Slider for Sound Effects Volume (0.0 to 1.0).")]
    [SerializeField] private Slider sfxSlider;

    [Header("Percentage / Value Displays (Optional)")]
    [Tooltip("Optional text element to display current Master percentage (e.g., '100%').")]
    [SerializeField] private TMP_Text masterValueText;

    [Tooltip("Optional text element to display current Music percentage (e.g., '80%').")]
    [SerializeField] private TMP_Text musicValueText;

    [Tooltip("Optional text element to display current SFX percentage (e.g., '100%').")]
    [SerializeField] private TMP_Text sfxValueText;

    [Header("Formatting Options")]
    [Tooltip("Display value as 0% - 100% instead of raw float.")]
    [SerializeField] private bool showAsPercentage = true;

    [Tooltip("String format template for the percentage label.")]
    [SerializeField] private string displayFormat = "{0}%";

    [Header("Optional Reset Button")]
    [Tooltip("Optional button to reset volumes to default factory levels.")]
    [SerializeField] private Button resetDefaultsButton;

    private bool isUpdatingUI = false;

    private void Awake()
    {
        AutoDetectMissingReferences();

        ConfigureSliderRange(masterSlider);
        ConfigureSliderRange(musicSlider);
        ConfigureSliderRange(sfxSlider);
    }

    private void OnEnable()
    {
        // Bind slider change listeners
        if (masterSlider != null)
        {
            masterSlider.onValueChanged.RemoveListener(OnMasterSliderChanged);
            masterSlider.onValueChanged.AddListener(OnMasterSliderChanged);
        }

        if (musicSlider != null)
        {
            musicSlider.onValueChanged.RemoveListener(OnMusicSliderChanged);
            musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        }

        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveListener(OnSFXSliderChanged);
            sfxSlider.onValueChanged.AddListener(OnSFXSliderChanged);
        }

        if (resetDefaultsButton != null)
        {
            resetDefaultsButton.onClick.RemoveListener(ResetToDefaults);
            resetDefaultsButton.onClick.AddListener(ResetToDefaults);
        }

        AudioManager.OnVolumeChanged += HandleExternalVolumeChanged;

        // Synchronize UI values with current AudioManager state
        RefreshUI();
    }

    private void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(OnMasterSliderChanged);
        if (musicSlider != null)  musicSlider.onValueChanged.RemoveListener(OnMusicSliderChanged);
        if (sfxSlider != null)    sfxSlider.onValueChanged.RemoveListener(OnSFXSliderChanged);

        if (resetDefaultsButton != null) resetDefaultsButton.onClick.RemoveListener(ResetToDefaults);

        AudioManager.OnVolumeChanged -= HandleExternalVolumeChanged;
    }

    /// <summary>
    /// Synchronizes all sliders and text labels with current AudioManager levels.
    /// </summary>
    public void RefreshUI()
    {
        if (AudioManager.Instance == null) return;

        isUpdatingUI = true;

        float master = AudioManager.Instance.MasterVolume;
        float music = AudioManager.Instance.MusicVolume;
        float sfx = AudioManager.Instance.SFXVolume;

        if (masterSlider != null) masterSlider.value = master;
        if (musicSlider != null)  musicSlider.value = music;
        if (sfxSlider != null)    sfxSlider.value = sfx;

        UpdateLabel(masterValueText, master);
        UpdateLabel(musicValueText, music);
        UpdateLabel(sfxValueText, sfx);

        isUpdatingUI = false;
    }

    /// <summary>
    /// Resets all audio levels to defaults and updates the UI sliders.
    /// </summary>
    public void ResetToDefaults()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ResetToDefaults();
            RefreshUI();
        }
    }

    private void OnMasterSliderChanged(float value)
    {
        if (isUpdatingUI) return;

        AudioManager.Instance.SetMasterVolume(value);
        UpdateLabel(masterValueText, value);
    }

    private void OnMusicSliderChanged(float value)
    {
        if (isUpdatingUI) return;

        AudioManager.Instance.SetMusicVolume(value);
        UpdateLabel(musicValueText, value);
    }

    private void OnSFXSliderChanged(float value)
    {
        if (isUpdatingUI) return;

        AudioManager.Instance.SetSFXVolume(value);
        UpdateLabel(sfxValueText, value);
    }

    private void HandleExternalVolumeChanged(AudioChannelType channel, float value)
    {
        if (isUpdatingUI) return;

        isUpdatingUI = true;
        switch (channel)
        {
            case AudioChannelType.Master:
                if (masterSlider != null) masterSlider.value = value;
                UpdateLabel(masterValueText, value);
                break;
            case AudioChannelType.Music:
                if (musicSlider != null) musicSlider.value = value;
                UpdateLabel(musicValueText, value);
                break;
            case AudioChannelType.SFX:
                if (sfxSlider != null) sfxSlider.value = value;
                UpdateLabel(sfxValueText, value);
                break;
        }
        isUpdatingUI = false;
    }

    private void UpdateLabel(TMP_Text label, float linearValue)
    {
        if (label == null) return;

        if (showAsPercentage)
        {
            int percent = Mathf.RoundToInt(Mathf.Clamp01(linearValue) * 100f);
            label.text = string.Format(displayFormat, percent);
        }
        else
        {
            label.text = linearValue.ToString("F2");
        }
    }

    private void ConfigureSliderRange(Slider slider)
    {
        if (slider == null) return;
        slider.minValue = 0.0f;
        slider.maxValue = 1.0f;
        slider.wholeNumbers = false;
    }

    private void AutoDetectMissingReferences()
    {
        // Convenient auto-detection by child name if fields were not manually wired in inspector
        if (masterSlider == null || musicSlider == null || sfxSlider == null)
        {
            Slider[] allSliders = GetComponentsInChildren<Slider>(true);
            foreach (var s in allSliders)
            {
                string lower = s.name.ToLower();
                if (masterSlider == null && lower.Contains("master")) masterSlider = s;
                else if (musicSlider == null && lower.Contains("music")) musicSlider = s;
                else if (sfxSlider == null && (lower.Contains("sfx") || lower.Contains("sound"))) sfxSlider = s;
            }
        }
    }
}

