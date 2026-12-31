using UnityEngine;
using UnityEngine.UI;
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
    private System.Collections.Generic.HashSet<Button> hookedButtons = new System.Collections.Generic.HashSet<Button>();
    private UpgradesUIController upgradesUI;
    private EcoMilestonesUIController ecoMilestonesUI;
    private WorkshopCustomizationUIController customizationUI;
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
        upgradesUI = FindFirstObjectByType<UpgradesUIController>();
        jobManager = FindFirstObjectByType<JobManager>();
        ecoMilestonesUI = FindFirstObjectByType<EcoMilestonesUIController>();
        customizationUI = FindFirstObjectByType<WorkshopCustomizationUIController>();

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

            if (osController.homeTabButton != null) osController.homeTabButton.onClick.AddListener(PlayMouseClick);
            if (osController.ecoMilestonesTabButton != null) osController.ecoMilestonesTabButton.onClick.AddListener(PlayMouseClick);
            if (osController.customizationTabButton != null) osController.customizationTabButton.onClick.AddListener(PlayMouseClick);

            if (osController.homeJobTileButton != null) osController.homeJobTileButton.onClick.AddListener(PlayMouseClick);
            if (osController.homeShopTileButton != null) osController.homeShopTileButton.onClick.AddListener(PlayMouseClick);
            if (osController.homeUpgradesTileButton != null) osController.homeUpgradesTileButton.onClick.AddListener(PlayMouseClick);
            if (osController.homeEcoTileButton != null) osController.homeEcoTileButton.onClick.AddListener(PlayMouseClick);
            if (osController.homeDecorTileButton != null) osController.homeDecorTileButton.onClick.AddListener(PlayMouseClick);
        }

        if (ecoMilestonesUI != null)
        {
            foreach (var entry in ecoMilestonesUI.milestoneEntries)
            {
                if (entry.claimButton != null) entry.claimButton.onClick.AddListener(PlayPurchase);
            }
        }

        if (customizationUI != null)
        {
            foreach (var entry in customizationUI.decorEntries)
            {
                if (entry.actionButton != null) entry.actionButton.onClick.AddListener(PlayClickAndPurchase);
            }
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

            if (osController.homeTabButton != null) osController.homeTabButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.ecoMilestonesTabButton != null) osController.ecoMilestonesTabButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.customizationTabButton != null) osController.customizationTabButton.onClick.RemoveListener(PlayMouseClick);

            if (osController.homeJobTileButton != null) osController.homeJobTileButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.homeShopTileButton != null) osController.homeShopTileButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.homeUpgradesTileButton != null) osController.homeUpgradesTileButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.homeEcoTileButton != null) osController.homeEcoTileButton.onClick.RemoveListener(PlayMouseClick);
            if (osController.homeDecorTileButton != null) osController.homeDecorTileButton.onClick.RemoveListener(PlayMouseClick);
        }

        if (ecoMilestonesUI != null)
        {
            foreach (var entry in ecoMilestonesUI.milestoneEntries)
            {
                if (entry.claimButton != null) entry.claimButton.onClick.RemoveListener(PlayPurchase);
            }
        }

        if (customizationUI != null)
        {
            foreach (var entry in customizationUI.decorEntries)
            {
                if (entry.actionButton != null) entry.actionButton.onClick.RemoveListener(PlayClickAndPurchase);
            }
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

    private void Update()
    {
        HookShopButtons();
        HookUpgradeButtons();
    }

    private void HookShopButtons()
    {
        if (shopUI == null) return;
        if (shopUI.closeShopButton != null) TryHook(shopUI.closeShopButton, PlayMouseClick);
        if (shopUI.shopItems == null) return;
        foreach (var item in shopUI.shopItems)
        {
            if (item == null) continue;
            if (item.buyButton != null) TryHook(item.buyButton, PlayMouseClick);
            if (item.plusButton != null) TryHook(item.plusButton, PlayMouseClick);
            if (item.minusButton != null) TryHook(item.minusButton, PlayMouseClick);
        }
    }

    private void HookUpgradeButtons()
    {
        if (upgradesUI == null) return;
        if (upgradesUI.closeButton != null) TryHook(upgradesUI.closeButton, PlayMouseClick);
        if (upgradesUI.manualRows != null)
        {
            foreach (var row in upgradesUI.manualRows)
            {
                if (row != null && row.buyButton != null) TryHook(row.buyButton, PlayClickAndPurchase);
            }
        }
        if (upgradesUI.listContainer != null)
        {
            foreach (var btn in upgradesUI.listContainer.GetComponentsInChildren<Button>(true))
            {
                TryHook(btn, PlayClickAndPurchase);
            }
        }
    }

    private void TryHook(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        if (hookedButtons.Contains(btn)) return;
        btn.onClick.AddListener(action);
        hookedButtons.Add(btn);
    }
    public void PlayMouseClick()
    {
        PlayOneShot(mouseClickEvent, mouseClickClip, mouseClickVolume);
    }

    public void PlayPurchase()
    {
        PlayOneShot(purchaseEvent, purchaseClip, purchaseVolume);
    }

    public void PlayClickAndPurchase()
    {
        PlayMouseClick();
        PlayPurchase();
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
