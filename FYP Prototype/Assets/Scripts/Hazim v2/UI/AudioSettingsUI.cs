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

    [Header("A/B Comparative Testing Engine (Optional)")]
    [Tooltip("Optional dropdown to select FMOD vs Unity Native Audio.")]
    [SerializeField] private TMP_Dropdown audioBackendDropdown;

    [Tooltip("Optional toggle for FMOD audio engine (Checked = FMOD, Unchecked = Unity Native).")]
    [SerializeField] private Toggle fmodToggle;

    [Tooltip("Optional button that toggles between FMOD and Unity Native (styled as ON/OFF switch in Module 1).")]
    [SerializeField] private Button backendToggleButton;

    [Tooltip("Optional 'ON'/'OFF' label inside backendToggleButton.")]
    [SerializeField] private TMP_Text backendSwitchLabel;

    [Tooltip("Optional background Image on backendToggleButton for ON/OFF color styling.")]
    [SerializeField] private Image backendSwitchBackground;

    [SerializeField] private Color switchOnBgColor = new Color(0.3608f, 1f, 0.5412f, 1f);       // #5CFF8A
    [SerializeField] private Color switchOffBgColor = new Color(0.0627f, 0.1725f, 0.102f, 1f);  // #102C1A
    [SerializeField] private Color switchOnTextColor = new Color(0.0235f, 0.0706f, 0.0392f, 1f); // #06120A
    [SerializeField] private Color switchOffTextColor = new Color(0.6588f, 0.8314f, 0.7098f, 1f); // #A8D4B5

    [Tooltip("Optional text element to display current audio engine name.")]
    [SerializeField] private TMP_Text backendStatusText;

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

        if (audioBackendDropdown != null)
        {
            audioBackendDropdown.onValueChanged.RemoveListener(OnAudioBackendDropdownChanged);
            audioBackendDropdown.onValueChanged.AddListener(OnAudioBackendDropdownChanged);
        }

        if (fmodToggle != null)
        {
            fmodToggle.onValueChanged.RemoveListener(OnFmodToggleChanged);
            fmodToggle.onValueChanged.AddListener(OnFmodToggleChanged);
        }

        if (backendToggleButton != null)
        {
            backendToggleButton.onClick.RemoveListener(OnBackendToggleClicked);
            backendToggleButton.onClick.AddListener(OnBackendToggleClicked);
        }

        AudioManager.OnVolumeChanged += HandleExternalVolumeChanged;
        AudioManager.OnAudioBackendChanged += HandleExternalBackendChanged;

        // Synchronize UI values with current AudioManager state
        RefreshUI();
    }

    private void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(OnMasterSliderChanged);
        if (musicSlider != null)  musicSlider.onValueChanged.RemoveListener(OnMusicSliderChanged);
        if (sfxSlider != null)    sfxSlider.onValueChanged.RemoveListener(OnSFXSliderChanged);

        if (resetDefaultsButton != null) resetDefaultsButton.onClick.RemoveListener(ResetToDefaults);

        if (audioBackendDropdown != null) audioBackendDropdown.onValueChanged.RemoveListener(OnAudioBackendDropdownChanged);
        if (fmodToggle != null) fmodToggle.onValueChanged.RemoveListener(OnFmodToggleChanged);
        if (backendToggleButton != null) backendToggleButton.onClick.RemoveListener(OnBackendToggleClicked);

        AudioManager.OnVolumeChanged -= HandleExternalVolumeChanged;
        AudioManager.OnAudioBackendChanged -= HandleExternalBackendChanged;
    }

    /// <summary>
    /// Synchronizes all sliders, text labels, and engine controls with current AudioManager levels.
    /// </summary>
    public void RefreshUI()
    {
        if (AudioManager.Instance == null) return;

        isUpdatingUI = true;

        float master = AudioManager.Instance.MasterVolume;
        float music = AudioManager.Instance.MusicVolume;
        float sfx = AudioManager.Instance.SFXVolume;
        AudioBackend backend = AudioManager.Instance.CurrentBackend;

        if (masterSlider != null) masterSlider.value = master;
        if (musicSlider != null)  musicSlider.value = music;
        if (sfxSlider != null)    sfxSlider.value = sfx;

        UpdateLabel(masterValueText, master);
        UpdateLabel(musicValueText, music);
        UpdateLabel(sfxValueText, sfx);

        // Update Backend UI
        if (audioBackendDropdown != null) audioBackendDropdown.value = (int)backend;
        if (fmodToggle != null) fmodToggle.isOn = (backend == AudioBackend.FMOD);
        UpdateBackendLabel(backend);

        isUpdatingUI = false;
    }

    private void UpdateBackendLabel(AudioBackend backend)
    {
        bool isFmod = backend == AudioBackend.FMOD;

        if (backendStatusText != null)
        {
            backendStatusText.text = isFmod
                ? "Audio Engine: FMOD HD Procedural"
                : "Audio Engine: Unity Native Audio";
        }

        if (backendSwitchLabel != null)
        {
            backendSwitchLabel.text = isFmod ? "ON" : "OFF";
            backendSwitchLabel.color = isFmod ? switchOnTextColor : switchOffTextColor;
        }

        if (backendSwitchBackground != null)
        {
            backendSwitchBackground.color = isFmod ? switchOnBgColor : switchOffBgColor;
        }
    }

    private void OnAudioBackendDropdownChanged(int index)
    {
        if (isUpdatingUI || AudioManager.Instance == null) return;
        AudioManager.Instance.SetAudioBackend((AudioBackend)index);
        UpdateBackendLabel(AudioManager.Instance.CurrentBackend);
    }

    private void OnFmodToggleChanged(bool isFmod)
    {
        if (isUpdatingUI || AudioManager.Instance == null) return;
        AudioManager.Instance.SetAudioBackend(isFmod ? AudioBackend.FMOD : AudioBackend.UnityNative);
        UpdateBackendLabel(AudioManager.Instance.CurrentBackend);
    }

    private void OnBackendToggleClicked()
    {
        if (AudioManager.Instance == null) return;
        AudioManager.Instance.ToggleAudioBackend();
    }

    private void HandleExternalBackendChanged(AudioBackend backend)
    {
        if (isUpdatingUI) return;
        isUpdatingUI = true;

        if (audioBackendDropdown != null) audioBackendDropdown.value = (int)backend;
        if (fmodToggle != null) fmodToggle.isOn = (backend == AudioBackend.FMOD);
        UpdateBackendLabel(backend);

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

