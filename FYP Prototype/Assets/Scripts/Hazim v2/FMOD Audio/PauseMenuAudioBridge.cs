using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using FMODUnity;

[RequireComponent(typeof(PauseMenuController))]
public class PauseMenuAudioBridge : MonoBehaviour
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

    [Header("Pause Open Sounds")]
    [Tooltip("FMOD One-shot played when pause menu opens (player hand moving up).")]
    [SerializeField] private EventReference handMoveUpEvent;

    [Tooltip("FMOD One-shot played when pause menu closes (player hand moving down).")]
    [SerializeField] private EventReference handMoveDownEvent;

    [Tooltip("FMOD One-shot played when pause menu opens (hologram activating).")]
    [SerializeField] private EventReference hologramActivateEvent;

    [Tooltip("Unity clip played when pause menu opens (player hand moving up).")]
    [SerializeField] private AudioClip handMoveUpClip;

    [Tooltip("Unity clip played when pause menu closes (player hand moving down).")]
    [SerializeField] private AudioClip handMoveDownClip;

    [Tooltip("Unity clip played when pause menu opens (hologram activating).")]
    [SerializeField] private AudioClip hologramActivateClip;

    [Tooltip("Volume multiplier for hand move up sound (0-1).")]
    [Range(0f, 1f)] public float handMoveUpVolume = 1f;

    [Tooltip("Volume multiplier for hand move down sound (0-1).")]
    [Range(0f, 1f)] public float handMoveDownVolume = 1f;

    [Tooltip("Volume multiplier for hologram activate sound (0-1).")]
    [Range(0f, 1f)] public float hologramActivateVolume = 1f;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
            {
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            }
            return useFMOD;
        }
    }

    private PauseMenuController menuController;
    private AudioSource unityOneShotSource;
    private FieldInfo isPausedField;
    private bool wasPaused;

    private void Awake()
    {
        menuController = GetComponent<PauseMenuController>();
        if (menuController == null)
        {
            Debug.LogError("[PauseMenuAudioBridge] PauseMenuController not found on same GameObject!");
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
        PreloadClip(handMoveUpClip);
        PreloadClip(handMoveDownClip);
        PreloadClip(hologramActivateClip);

        isPausedField = typeof(PauseMenuController).GetField("isPaused", BindingFlags.NonPublic | BindingFlags.Instance);
        wasPaused = GetIsPaused();

        SubscribeToButtons();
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
        var buttons = new System.Collections.Generic.List<Button>();

        var controllerType = menuController.GetType();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;

        // Pause Menu Panel Buttons
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "resumeButton") as Button, "resumeButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "saveSlotButton") as Button, "saveSlotButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "settingsButton") as Button, "settingsButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "mainMenuButton") as Button, "mainMenuButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "exitButton") as Button, "exitButton");

        // Return Buttons
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "saveSlotReturnButton") as Button, "saveSlotReturnButton");
        AddIfNotNull(buttons, GetPrivateField(controllerType, flags, "settingsReturnButton") as Button, "settingsReturnButton");

        // Confirmation Buttons - unique click sounds, shared hover
        var confirmYes = GetPrivateField(controllerType, flags, "confirmYesButton") as Button;
        var confirmNo = GetPrivateField(controllerType, flags, "confirmNoButton") as Button;
        if (confirmYes != null)
        {
            SubscribeButtonCustomClickSharedHover(confirmYes, "confirmYesButton",
                confirmClickEvent, confirmClickClip, confirmClickVolume);
        }
        if (confirmNo != null)
        {
            SubscribeButtonCustomClickSharedHover(confirmNo, "confirmNoButton",
                cancelClickEvent, cancelClickClip, cancelClickVolume);
        }

        // Save Slot Buttons (Enhanced)
        var saveSlotsType = System.Type.GetType("SaveSlotUIItem, Assembly-CSharp");
        if (saveSlotsType == null)
        {
            saveSlotsType = controllerType.Assembly.GetType("SaveSlotUIItem");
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
        // Legacy Save Slot Buttons (Fallback)
        else
        {
            var saveSlotButtons = GetPrivateField(controllerType, flags, "saveSlotButtons") as Button[];
            if (saveSlotButtons != null)
            {
                foreach (var btn in saveSlotButtons)
                {
                    AddIfNotNull(buttons, btn, "saveSlotButton");
                }
            }
        }

        Debug.Log($"[PauseMenuAudioBridge] Found {buttons.Count} buttons to subscribe");
        foreach (var btn in buttons)
        {
            if (btn == null) continue;

            // Click sound
            btn.onClick.AddListener(() => PlayClickSound());

            // Hover sound (PointerEnter)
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
            return field.GetValue(menuController);
        }
        Debug.LogWarning($"[PauseMenuAudioBridge] Field '{fieldName}' not found on {type.Name}");
        return null;
    }

    private void AddIfNotNull(System.Collections.Generic.List<Button> list, Button btn, string fieldName)
    {
        if (btn != null)
        {
            list.Add(btn);
        }
        else
        {
            Debug.Log($"[PauseMenuAudioBridge] Button is null: {fieldName}");
        }
    }

    private void SubscribeButtonCustomClickSharedHover(Button btn, string name,
        EventReference clickEvent, AudioClip clickClip, float clickVol)
    {
        Debug.Log($"[PauseMenuAudioBridge] Subscribing custom click + shared hover for: {name}");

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

    private void PlayClickSound()
    {
        if (IsFMODActive)
        {
            if (!clickEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(clickEvent);
                instance.setVolume(clickVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(clickClip, clickVolume);
        }
    }

    private void PlayHoverSound()
    {
        if (IsFMODActive)
        {
            if (!hoverEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(hoverEvent);
                instance.setVolume(hoverVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(hoverClip, hoverVolume);
        }
    }

    private void PlayCustomClick(EventReference evt, AudioClip clip, float vol)
    {
        if (IsFMODActive)
        {
            if (!evt.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(evt);
                instance.setVolume(vol);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(clip, vol);
        }
    }

    private void Update()
    {
        bool isPaused = GetIsPaused();
        if (!wasPaused && isPaused)
        {
            PlayPauseOpenSounds();
        }
        else if (wasPaused && !isPaused)
        {
            PlayPauseCloseSounds();
        }
        wasPaused = isPaused;
    }

    private bool GetIsPaused()
    {
        if (isPausedField == null || menuController == null) return false;
        return (bool)isPausedField.GetValue(menuController);
    }

    private void PlayPauseOpenSounds()
    {
        PlayOneShot(handMoveUpEvent, handMoveUpClip, handMoveUpVolume);
        PlayOneShot(hologramActivateEvent, hologramActivateClip, hologramActivateVolume);
    }

    private void PlayPauseCloseSounds()
    {
        PlayOneShot(handMoveDownEvent, handMoveDownClip, handMoveDownVolume);
    }

    private void PlayOneShot(EventReference evt, AudioClip clip, float volumeMultiplier)
    {
        if (IsFMODActive)
        {
            if (!evt.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(evt);
                instance.setVolume(volumeMultiplier);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(clip, volumeMultiplier);
        }
    }

    private void PlayUnityClip(AudioClip clip, float volumeMultiplier)
    {
        if (clip == null) return;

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
            Debug.Log($"[Audio Bridge] PauseMenu Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
    }
}
