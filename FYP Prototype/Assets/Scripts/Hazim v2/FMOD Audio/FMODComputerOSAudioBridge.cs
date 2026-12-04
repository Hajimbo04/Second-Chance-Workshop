using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using System;

public class FMODComputerOSAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [SerializeField] private EventReference mouseClickEvent;
    [SerializeField] private EventReference purchaseEvent;
    [SerializeField] private EventReference jobAcceptEvent;
    [SerializeField] private EventReference jobAbortEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float mouseClickVolume = 1f;
    [Range(0f, 1f)] public float purchaseVolume = 1f;
    [Range(0f, 1f)] public float jobAcceptVolume = 1f;
    [Range(0f, 1f)] public float jobAbortVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [SerializeField] private AudioSource unityAudioSource;
    [SerializeField] private AudioClip mouseClickClip;
    [SerializeField] private AudioClip purchaseClip;
    [SerializeField] private AudioClip jobAcceptClip;
    [SerializeField] private AudioClip jobAbortClip;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            return useFMOD;
        }
    }

    private ComputerOSController osController;
    private ShopUIController shopUI;
    private JobManager jobManager;
    private int lastCash;

    private void Awake()
    {
        if (unityAudioSource == null)
        {
            unityAudioSource = gameObject.AddComponent<AudioSource>();
            unityAudioSource.playOnAwake = false;
            unityAudioSource.spatialBlend = 0f;
        }
    }

    private void OnEnable()
    {
        osController = FindFirstObjectByType<ComputerOSController>();
        shopUI = FindFirstObjectByType<ShopUIController>();
        jobManager = FindFirstObjectByType<JobManager>();

        JobManager.OnJobAccepted += HandleJobAccepted;

        SaveManager saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager != null)
        {
            lastCash = saveManager.currentData != null ? saveManager.currentData.playerCash : 0;
            SaveManager.OnCashChanged += HandleCashChanged;
        }

        if (osController != null)
        {
            if (osController.jobBoardTabButton != null) osController.jobBoardTabButton.onClick.AddListener(PlayMouseClick);
            if (osController.shopTabButton != null) osController.shopTabButton.onClick.AddListener(PlayMouseClick);
            if (osController.upgradesTabButton != null) osController.upgradesTabButton.onClick.AddListener(PlayMouseClick);
            if (osController.closeAppsButton != null) osController.closeAppsButton.onClick.AddListener(PlayMouseClick);
            if (osController.abortJobButton != null) osController.abortJobButton.onClick.AddListener(PlayJobAbort);
        }
    }

    private void OnDisable()
    {
        JobManager.OnJobAccepted -= HandleJobAccepted;
        SaveManager.OnCashChanged -= HandleCashChanged;

        if (osController != null)
        {
            if (osController.jobBoardTabButton != null) osController.jobBoardTabButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.shopTabButton != null) osController.shopTabButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.upgradesTabButton != null) osController.upgradesTabButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.closeAppsButton != null) osController.closeAppsButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.abortJobButton != null) osController.abortJobButton.onClick.RemoveListener(PlayJobAbort);
        }
    }

    private void HandleJobAccepted(ItemData job)
    {
        PlayJobAccept();
    }

    private void HandleCashChanged(int newCash)
    {
        if (shopUI == null || shopUI.shopPanel == null || !shopUI.shopPanel.activeInHierarchy) return;
        if (newCash >= lastCash) { lastCash = newCash; return; }
        PlayPurchase();
        lastCash = newCash;
    }

    public void PlayMouseClick()
    {
        PlayOneShot(mouseClickEvent, mouseClickClip, mouseClickVolume);
    }

    public void PlayPurchase()
    {
        PlayOneShot(purchaseEvent, purchaseClip, purchaseVolume);
    }

    public void PlayJobAccept()
    {
        PlayMouseClick();
        PlayOneShot(jobAcceptEvent, jobAcceptClip, jobAcceptVolume);
    }

    public void PlayJobAbort()
    {
        PlayMouseClick();
        PlayOneShot(jobAbortEvent, jobAbortClip, jobAbortVolume);
    }

    private void PlayOneShot(EventReference fmodEvent, AudioClip clip, float volumeMultiplier)
    {
        Vector3 pos = transform.position;
        if (IsFMODActive)
        {
            if (!fmodEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(fmodEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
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
        if (clip == null || unityAudioSource == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
        if (volume <= 0.001f) volume = 1f;
        if (AudioManager.Instance != null) AudioManager.Instance.EnsureActiveAudioListener();
        unityAudioSource.PlayOneShot(clip, volume * volumeMultiplier);
    }
}
