using UnityEngine;
using TMPro;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for UI Prompts.
/// Plays a sound when interaction prompt text appears, changes, or disappears.
/// Hooks into FPCRaycaster and ToolRaycastController without requiring modifications to them.
/// </summary>
[RequireComponent(typeof(FPCRaycaster))]
public class UIPromptAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when a UI prompt appears or changes (e.g., UI_prompt event).")]
    [SerializeField] private EventReference promptEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for prompt sounds (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float promptVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for prompt sounds. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when a prompt appears or changes.")]
    [SerializeField] private AudioClip promptClip;

    [Header("Behavior")]
    [Tooltip("Play sound when prompt text changes (not just when it first appears).")]
    [SerializeField] private bool playOnTextChange = true;

    [Tooltip("Play sound when prompt disappears (becomes empty).")]
    [SerializeField] private bool playOnDismiss = false;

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

    private FPCRaycaster fpsRaycaster;
    private ToolRaycastController toolRaycastController;
    private string lastFPCPrompt = "";
    private string lastToolPrompt = "";
    private bool isInitialized = false;

    private void Awake()
    {
        fpsRaycaster = GetComponent<FPCRaycaster>();
        toolRaycastController = GetComponent<ToolRaycastController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 0f;
                unityAudioSource.volume = 1f;
            }
        }

        if (promptClip != null && promptClip.loadState == AudioDataLoadState.Unloaded)
        {
            promptClip.LoadAudioData();
        }

        if (fpsRaycaster != null && fpsRaycaster.interactionPromptText != null)
        {
            lastFPCPrompt = fpsRaycaster.interactionPromptText.text ?? "";
        }

        if (toolRaycastController != null)
        {
            lastToolPrompt = toolRaycastController.CurrentPrompt ?? "";
        }

        isInitialized = true;
    }

    private void Update()
    {
        if (!isInitialized) return;

        CheckFPCPromptChange();
        CheckToolPromptChange();
    }

    private void CheckFPCPromptChange()
    {
        if (fpsRaycaster == null || fpsRaycaster.interactionPromptText == null) return;

        string currentPrompt = fpsRaycaster.interactionPromptText.text ?? "";

        if (currentPrompt != lastFPCPrompt)
        {
            bool wasEmpty = string.IsNullOrEmpty(lastFPCPrompt);
            bool isEmpty = string.IsNullOrEmpty(currentPrompt);

            if (!wasEmpty && !isEmpty && playOnTextChange)
            {
                PlayPromptSound();
            }
            else if (wasEmpty && !isEmpty)
            {
                PlayPromptSound();
            }
            else if (!wasEmpty && isEmpty && playOnDismiss)
            {
                PlayPromptSound();
            }

            lastFPCPrompt = currentPrompt;
        }
    }

    private void CheckToolPromptChange()
    {
        if (toolRaycastController == null) return;

        string currentPrompt = toolRaycastController.CurrentPrompt ?? "";

        if (currentPrompt != lastToolPrompt)
        {
            bool wasEmpty = string.IsNullOrEmpty(lastToolPrompt);
            bool isEmpty = string.IsNullOrEmpty(currentPrompt);

            if (!wasEmpty && !isEmpty && playOnTextChange)
            {
                PlayPromptSound();
            }
            else if (wasEmpty && !isEmpty)
            {
                PlayPromptSound();
            }
            else if (!wasEmpty && isEmpty && playOnDismiss)
            {
                PlayPromptSound();
            }

            lastToolPrompt = currentPrompt;
        }
    }

    private void PlayPromptSound()
    {
        if (IsFMODActive)
        {
            if (!promptEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(promptEvent);
                instance.setVolume(promptVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(promptClip, promptVolume);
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

        if (unityAudioSource != null)
        {
            unityAudioSource.volume = 1f;
            unityAudioSource.spatialBlend = 0f;
            unityAudioSource.mute = false;
            unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
            Debug.Log($"[Audio Bridge] UI Prompt Clip (Unity): Playing '{clip.name}' (Vol={volume * volumeMultiplier}) on {gameObject.name}");
        }
    }
}