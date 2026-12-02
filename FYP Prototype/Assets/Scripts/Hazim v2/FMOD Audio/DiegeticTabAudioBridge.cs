using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using FMODUnity;

[RequireComponent(typeof(DiegeticTabUI))]
public class DiegeticTabAudioBridge : MonoBehaviour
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

    [Header("Tab Open/Close Sounds")]
    [Tooltip("FMOD One-shot played when tab UI opens (player hand moving up).")]
    [SerializeField] private EventReference handMoveUpEvent;

    [Tooltip("FMOD One-shot played when tab UI closes (player hand moving down).")]
    [SerializeField] private EventReference handMoveDownEvent;

    [Tooltip("FMOD One-shot played when tab UI opens (hologram activating).")]
    [SerializeField] private EventReference hologramActivateEvent;

    [Tooltip("Unity clip played when tab UI opens (player hand moving up).")]
    [SerializeField] private AudioClip handMoveUpClip;

    [Tooltip("Unity clip played when tab UI closes (player hand moving down).")]
    [SerializeField] private AudioClip handMoveDownClip;

    [Tooltip("Unity clip played when tab UI opens (hologram activating).")]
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

    private DiegeticTabUI tabUI;
    private AudioSource unityOneShotSource;
    private FieldInfo isOpenField;
    private bool wasOpen;

    private void Awake()
    {
        tabUI = GetComponent<DiegeticTabUI>();
        if (tabUI == null)
        {
            Debug.LogError("[DiegeticTabAudioBridge] DiegeticTabUI not found on same GameObject!");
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
        PreloadClip(handMoveUpClip);
        PreloadClip(handMoveDownClip);
        PreloadClip(hologramActivateClip);

        isOpenField = typeof(DiegeticTabUI).GetField("isOpen", BindingFlags.NonPublic | BindingFlags.Instance);
        wasOpen = GetIsOpen();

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

        // Tab Buttons (serialized public fields on DiegeticTabUI)
        var tabUIType = tabUI.GetType();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;

        AddIfNotNull(buttons, GetFieldValue(tabUIType, flags, "tab1Button") as Button, "tab1Button");
        AddIfNotNull(buttons, GetFieldValue(tabUIType, flags, "tab2Button") as Button, "tab2Button");
        AddIfNotNull(buttons, GetFieldValue(tabUIType, flags, "tab3Button") as Button, "tab3Button");

        // Sub-panel buttons (scan children of subPanel1, subPanel2, subPanel3)
        ScanSubPanelButtons(buttons, "subPanel1");
        ScanSubPanelButtons(buttons, "subPanel2");
        ScanSubPanelButtons(buttons, "subPanel3");

        Debug.Log($"[DiegeticTabAudioBridge] Found {buttons.Count} buttons to subscribe");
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

    private void ScanSubPanelButtons(System.Collections.Generic.List<Button> buttons, string subPanelFieldName)
    {
        var tabUIType = tabUI.GetType();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        var subPanel = GetFieldValue(tabUIType, flags, subPanelFieldName) as GameObject;

        if (subPanel != null)
        {
            var subButtons = subPanel.GetComponentsInChildren<Button>(true);
            foreach (var btn in subButtons)
            {
                AddIfNotNull(buttons, btn, $"{subPanelFieldName}.{btn.name}");
            }
        }
    }

    private object GetFieldValue(System.Type type, BindingFlags flags, string fieldName)
    {
        var field = type.GetField(fieldName, flags);
        if (field != null)
        {
            return field.GetValue(tabUI);
        }
        Debug.LogWarning($"[DiegeticTabAudioBridge] Field '{fieldName}' not found on {type.Name}");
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
            Debug.Log($"[DiegeticTabAudioBridge] Button is null: {fieldName}");
        }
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

    private void Update()
    {
        bool isOpen = GetIsOpen();
        if (!wasOpen && isOpen)
        {
            PlayOpenSounds();
        }
        else if (wasOpen && !isOpen)
        {
            PlayCloseSounds();
        }
        wasOpen = isOpen;
    }

    private bool GetIsOpen()
    {
        if (isOpenField == null || tabUI == null) return false;
        return (bool)isOpenField.GetValue(tabUI);
    }

    private void PlayOpenSounds()
    {
        PlayOneShot(handMoveUpEvent, handMoveUpClip, handMoveUpVolume);
        PlayOneShot(hologramActivateEvent, hologramActivateClip, hologramActivateVolume);
    }

    private void PlayCloseSounds()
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
            Debug.Log($"[Audio Bridge] DiegeticTab Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
    }
}