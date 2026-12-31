using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(MainMenuController))]
public class MainMenuAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot played when any button is clicked.")]
    [SerializeField] private EventReference clickEvent;

    [Tooltip("One-shot played when mouse hovers over any button (PointerEnter).")]
    [SerializeField] private EventReference hoverEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for click sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float clickVolume = 1f;

    [Tooltip("Volume multiplier for hover sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float hoverVolume = 0.5f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for Unity native audio. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when any button is clicked.")]
    [SerializeField] private AudioClip clickClip;

    [Tooltip("Audio clip played when mouse hovers over any button.")]
    [SerializeField] private AudioClip hoverClip;

    [Header("Confirmation Panel Sounds (Unique)")]
    [Tooltip("FMOD One-shot for CONFIRM button click (Yes).")]
    [SerializeField] private EventReference confirmClickEvent;

    [Tooltip("FMOD One-shot for CANCEL button click (No).")]
    [SerializeField] private EventReference cancelClickEvent;

    [Tooltip("Unity clip for CONFIRM button click.")]
    [SerializeField] private AudioClip confirmClickClip;

    [Tooltip("Unity clip for CANCEL button click.")]
    [SerializeField] private AudioClip cancelClickClip;

    [Tooltip("Volume multiplier for confirmation click sounds (0-1).")]
    [Range(0f, 1f)] public float confirmClickVolume = 1f;

    [Tooltip("Volume multiplier for cancel click sounds (0-1).")]
    [Range(0f, 1f)] public float cancelClickVolume = 1f;

    [Header("Settings Volume Slider Sound")]
    [Tooltip("FMOD One-shot played when a volume slider value changes by 1%.")]
    [SerializeField] private EventReference sliderTickEvent;

    [Tooltip("Unity clip played when a volume slider value changes by 1%.")]
    [SerializeField] private AudioClip sliderTickClip;

    [Tooltip("Volume multiplier for slider tick sound (0-1).")]
    [Range(0f, 1f)] public float sliderTickVolume = 1f;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD)
            {
                Debug.Log("[MainMenuAudioBridge] IsFMODActive: false (useFMOD disabled)");
                return false;
            }
            if (AudioManager.Instance != null)
            {
                var backend = AudioManager.Instance.CurrentBackend;
                Debug.Log($"[MainMenuAudioBridge] IsFMODActive: {backend == AudioBackend.FMOD} (CurrentBackend={backend})");
                return backend == AudioBackend.FMOD;
            }
            Debug.Log("[MainMenuAudioBridge] IsFMODActive: true (AudioManager not initialized, using useFMOD)");
            return useFMOD;
        }
    }

    private MainMenuController menuController;
    private AudioSource unityOneShotSource;
    private readonly System.Collections.Generic.Dictionary<Slider, int> sliderLastPercent = new System.Collections.Generic.Dictionary<Slider, int>();

    private void Awake()
    {
        Debug.Log("[MainMenuAudioBridge] Awake called");
        menuController = GetComponent<MainMenuController>();
        if (menuController == null)
        {
            Debug.LogError("[MainMenuAudioBridge] MainMenuController not found on same GameObject!");
            return;
        }

        if (unityAudioSource != null)
        {
            unityOneShotSource = unityAudioSource;
        }
        else
        {
            unityOneShotSource = gameObject.AddComponent<AudioSource>();
            unityOneShotSource.playOnAwake = false;
            unityOneShotSource.spatialBlend = 0f;
            unityOneShotSource.volume = 1f;
        }

        PreloadClip(clickClip);
        PreloadClip(hoverClip);
        PreloadClip(confirmClickClip);
        PreloadClip(cancelClickClip);
        PreloadClip(sliderTickClip);

        SubscribeToButtons();
        SubscribeToVolumeSliders();
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void SubscribeToButtons()
    {
        Debug.Log("[MainMenuAudioBridge] SubscribeToButtons called");
        var buttons = new System.Collections.Generic.List<Button>();

        var controllerType = menuController.GetType();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;

        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "playButton") as Button, "playButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "loadButton") as Button, "loadButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "settingsButton") as Button, "settingsButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "exitButton") as Button, "exitButton");

        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "continueButton") as Button, "continueButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "newGameButton") as Button, "newGameButton");

        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "loadReturnButton") as Button, "loadReturnButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "settingsReturnButton") as Button, "settingsReturnButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "levelSelectionReturnButton") as Button, "levelSelectionReturnButton");

        var confirmYes = GetPrivateField(controllerType, flags, "confirmYesButton") as Button;
        var confirmNo = GetPrivateField(controllerType, flags, "confirmNoButton") as Button;
        if (confirmYes != null)
        {
            SubscribeButtonCustomClickSharedHover(confirmYes, "confirmYesButton",
                confirmClickEvent, confirmClickClip, confirmClickVolume);
        }
        else
        {
            Debug.Log("[MainMenuAudioBridge] confirmYesButton is null");
        }
        if (confirmNo != null)
        {
            SubscribeButtonCustomClickSharedHover(confirmNo, "confirmNoButton",
                cancelClickEvent, cancelClickClip, cancelClickVolume);
        }
        else
        {
            Debug.Log("[MainMenuAudioBridge] confirmNoButton is null");
        }

        var saveSlotsType = System.Type.GetType("SaveSlotUIItem, Assembly-CSharp");
        if (saveSlotsType == null)
        {
            var assembly = controllerType.Assembly;
            saveSlotsType = assembly.GetType("SaveSlotUIItem");
        }
        var saveSlots = GetPrivateField(controllerType, flags, "saveSlots", saveSlotsType != null ? saveSlotsType.MakeArrayType() : null);
        if (saveSlots != null)
        {
            var slotsArray = saveSlots as System.Array;
            if (slotsArray != null)
            {
                foreach (var slot in slotsArray)
                {
                    if (slot != null)
                    {
                        var slotType = slot.GetType();
                        var mainButton = slotType.GetField("mainButton", BindingFlags.Public | BindingFlags.Instance)?.GetValue(slot) as Button;
                        var deleteButton = slotType.GetField("deleteButton", BindingFlags.Public | BindingFlags.Instance)?.GetValue(slot) as Button;
                        AddIfNotNull(buttons, mainButton, "saveSlot.mainButton");
                        AddIfNotNull(buttons, deleteButton, "saveSlot.deleteButton");
                    }
                }
            }
        }
        else
        {
            var loadSlotButtons = GetPrivateField(controllerType, flags, "loadSlotButtons") as Button[];
            if (loadSlotButtons != null)
            {
                foreach (var btn in loadSlotButtons)
                {
                    AddIfNotNull(buttons, btn, "loadSlotButton");
                }
            }
        }

        // Day Select Play buttons (LevelSelectionController.levelButtons[].button)
        var levelSelectionCtrl = GetPrivateField(controllerType, flags, "levelSelectionController");
        if (levelSelectionCtrl != null)
        {
            var lscType = levelSelectionCtrl.GetType();
            var lscFlags = BindingFlags.NonPublic | BindingFlags.Instance;
            var levelButtonsField = lscType.GetField("levelButtons", lscFlags);
            if (levelButtonsField != null)
            {
                var levelButtonsArray = levelButtonsField.GetValue(levelSelectionCtrl) as System.Array;
                if (levelButtonsArray != null)
                {
                    foreach (var item in levelButtonsArray)
                    {
                        if (item == null) continue;
                        var itemType = item.GetType();
                        var btnField = itemType.GetField("button", BindingFlags.Public | BindingFlags.Instance);
                        var btn = btnField?.GetValue(item) as Button;
                        AddIfNotNull(buttons, btn, "LevelSelection levelButton");
                    }
                }
            }
        }

        // Settings backend toggle button (Button type)
        var audioSettingsUI = GetPrivateField(controllerType, flags, "audioSettingsUI");
        if (audioSettingsUI != null)
        {
            var asuiType = audioSettingsUI.GetType();
            var asuiFlags = BindingFlags.NonPublic | BindingFlags.Instance;
            var backendToggleBtn = GetPrivateField(asuiType, asuiFlags, "backendToggleButton", audioSettingsUI) as Button;
            AddIfNotNull(buttons, backendToggleBtn, "settings.backendToggleButton");

            // FMOD toggle (Toggle type — subscribe via onValueChanged + hover EventTrigger)
            var fmodToggle = GetPrivateField(asuiType, asuiFlags, "fmodToggle", audioSettingsUI) as UnityEngine.UI.Toggle;
            if (fmodToggle != null)
            {
                fmodToggle.onValueChanged.AddListener((_) => PlayClickSound());
                var trigger = fmodToggle.gameObject.GetComponent<EventTrigger>();
                if (trigger == null) trigger = fmodToggle.gameObject.AddComponent<EventTrigger>();
                var entry = new EventTrigger.Entry();
                entry.eventID = EventTriggerType.PointerEnter;
                entry.callback.AddListener((data) => PlayHoverSound());
                trigger.triggers.Add(entry);
                Debug.Log("[MainMenuAudioBridge] Subscribed FMOD toggle click + hover.");
            }
        }

        Debug.Log($"[MainMenuAudioBridge] Found {buttons.Count} buttons to subscribe");
        foreach (var btn in buttons)
        {
            if (btn == null) continue;

            btn.onClick.AddListener(() => PlayClickSound());

            var trigger = btn.gameObject.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = btn.gameObject.AddComponent<EventTrigger>();
            }

            var entry = new EventTrigger.Entry();
            entry.eventID = EventTriggerType.PointerEnter;
            entry.callback.AddListener((data) => PlayHoverSound());
            trigger.triggers.Add(entry);
        }
    }

    private object GetPrivateField(System.Type type, BindingFlags flags, string fieldName, System.Type expectedType = null)
    {
        var field = type.GetField(fieldName, flags);
        if (field != null)
        {
            var value = field.GetValue(menuController);
            Debug.Log($"[MainMenuAudioBridge] Found field '{fieldName}' = {value}");
            return value;
        }
        Debug.LogWarning($"[MainMenuAudioBridge] Field '{fieldName}' not found on {type.Name}");
        return null;
    }

    private void AddIfNotNull(System.Collections.Generic.List<Button> list, Button btn, string fieldName)
    {
        if (btn != null)
        {
            list.Add(btn);
            Debug.Log($"[MainMenuAudioBridge] Added button: {fieldName} ({btn.name})");
        }
        else
        {
            Debug.Log($"[MainMenuAudioBridge] Button is null: {fieldName}");
        }
    }

    private void PlayClickSound()
    {
        Debug.Log($"[MainMenuAudioBridge] PlayClickSound called. IsFMODActive={IsFMODActive}, clickEvent.IsNull={clickEvent.IsNull}, clickClip={clickClip}");
        if (IsFMODActive)
        {
            if (!clickEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(clickEvent);
                instance.setVolume(clickVolume);
                instance.start();
                instance.release();
                Debug.Log("[MainMenuAudioBridge] FMOD click played");
            }
            else
            {
                Debug.LogWarning("[MainMenuAudioBridge] FMOD clickEvent is null!");
            }
        }
        else
        {
            PlayUnityClip(clickClip, clickVolume);
        }
    }

    private void PlayHoverSound()
    {
        Debug.Log($"[MainMenuAudioBridge] PlayHoverSound called. IsFMODActive={IsFMODActive}, hoverEvent.IsNull={hoverEvent.IsNull}, hoverClip={hoverClip}");
        if (IsFMODActive)
        {
            if (!hoverEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(hoverEvent);
                instance.setVolume(hoverVolume);
                instance.start();
                instance.release();
                Debug.Log("[MainMenuAudioBridge] FMOD hover played");
            }
            else
            {
                Debug.LogWarning("[MainMenuAudioBridge] FMOD hoverEvent is null!");
            }
        }
        else
        {
            PlayUnityClip(hoverClip, hoverVolume);
        }
    }

    private void SubscribeToVolumeSliders()
    {
        var controllerType = menuController.GetType();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;

        AudioSettingsUI audioSettingsUI = GetPrivateField(controllerType, flags, "audioSettingsUI") as AudioSettingsUI;
        if (audioSettingsUI == null)
        {
            var settingsPanel = GetPrivateField(controllerType, flags, "settingsPanel") as GameObject;
            if (settingsPanel != null)
            {
                audioSettingsUI = settingsPanel.GetComponentInChildren<AudioSettingsUI>(true);
            }
        }
        if (audioSettingsUI == null)
        {
            audioSettingsUI = GetComponentInChildren<AudioSettingsUI>(true);
        }
        if (audioSettingsUI == null)
        {
            Debug.Log("[MainMenuAudioBridge] AudioSettingsUI not found, skipping slider sound subscription.");
            return;
        }

        var uiType = typeof(AudioSettingsUI);
        var uiFlags = BindingFlags.NonPublic | BindingFlags.Instance;
        SubscribeSlider(GetPrivateField(uiType, uiFlags, "masterSlider", audioSettingsUI) as Slider, "masterSlider");
        SubscribeSlider(GetPrivateField(uiType, uiFlags, "musicSlider", audioSettingsUI) as Slider, "musicSlider");
        SubscribeSlider(GetPrivateField(uiType, uiFlags, "sfxSlider", audioSettingsUI) as Slider, "sfxSlider");
    }

    private object GetPrivateField(System.Type type, BindingFlags flags, string fieldName, object target)
    {
        var field = type.GetField(fieldName, flags);
        if (field != null)
        {
            return field.GetValue(target);
        }
        return null;
    }

    private void SubscribeSlider(Slider slider, string name)
    {
        if (slider == null)
        {
            Debug.Log($"[MainMenuAudioBridge] Slider null: {name}");
            return;
        }

        int initialPercent = Mathf.RoundToInt(Mathf.Clamp01(slider.value) * 100f);
        sliderLastPercent[slider] = initialPercent;

        slider.onValueChanged.AddListener((value) =>
        {
            int percent = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
            if (!sliderLastPercent.TryGetValue(slider, out int last)) last = percent;
            if (percent != last)
            {
                sliderLastPercent[slider] = percent;
                PlaySliderTickSound();
            }
        });

        Debug.Log($"[MainMenuAudioBridge] Subscribed slider: {name}");
    }

    private void PlaySliderTickSound()
    {
        if (IsFMODActive)
        {
            if (!sliderTickEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(sliderTickEvent);
                instance.setVolume(sliderTickVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(sliderTickClip, sliderTickVolume);
        }
    }

    private void PlayUnityClip(AudioClip clip, float volumeMultiplier)
    {
        Debug.Log($"[MainMenuAudioBridge] PlayUnityClip called. clip={clip}, volumeMultiplier={volumeMultiplier}");
        if (clip == null)
        {
            Debug.LogWarning("[MainMenuAudioBridge] PlayUnityClip: clip is null!");
            return;
        }

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }

        if (unityOneShotSource != null)
        {
            unityOneShotSource.volume = 1f;
            unityOneShotSource.spatialBlend = 0f;
            unityOneShotSource.mute = false;
            unityOneShotSource.PlayOneShot(clip, volume * volumeMultiplier);
            Debug.Log($"[MainMenuAudioBridge] Unity clip played: '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
        else
        {
            Debug.LogError("[MainMenuAudioBridge] unityOneShotSource is null!");
        }
    }

    private void SubscribeButtonCustomClickSharedHover(Button btn, string name,
        EventReference clickEvent, AudioClip clickClip, float clickVol)
    {
        Debug.Log($"[MainMenuAudioBridge] Subscribing custom click + shared hover for: {name}");

        btn.onClick.AddListener(() => PlayCustomClick(clickEvent, clickClip, clickVol));

        var trigger = btn.gameObject.GetComponent<EventTrigger>();
        if (trigger == null)
        {
            trigger = btn.gameObject.AddComponent<EventTrigger>();
        }

        var entry = new EventTrigger.Entry();
        entry.eventID = EventTriggerType.PointerEnter;
        entry.callback.AddListener((data) => PlayHoverSound()); 
        trigger.triggers.Add(entry);
    }

    private void PlayCustomClick(EventReference evt, AudioClip clip, float vol)
    {
        Debug.Log($"[MainMenuAudioBridge] PlayCustomClick (Confirm/Cancel). IsFMODActive={IsFMODActive}, evt.IsNull={evt.IsNull}, clip={clip}");
        if (IsFMODActive)
        {
            if (!evt.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(evt);
                instance.setVolume(vol);
                instance.start();
                instance.release();
                Debug.Log("[MainMenuAudioBridge] FMOD custom click played");
            }
            else
            {
                Debug.LogWarning("[MainMenuAudioBridge] FMOD custom clickEvent is null!");
            }
        }
        else
        {
            PlayUnityClip(clip, vol);
        }
    }
}