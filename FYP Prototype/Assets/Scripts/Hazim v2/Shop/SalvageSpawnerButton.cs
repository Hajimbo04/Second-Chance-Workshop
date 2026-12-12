using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class SalvageSpawnerButton : MonoBehaviour
{
    [Header("Li Xuan PCG Locker Reference")]
    [Tooltip("Drag the StorageLocker GameObject in your scene here.")]
    public StorageLocker targetLocker;

    [Header("Optional Tool Spawning")]
    [Tooltip("Assign a ToolSpawnManager to spawn tools instead of cycling a locker. Leave empty for existing salvage buttons.")]
    public ToolSpawnManager targetToolSpawner;

    [Header("Button Actions")]
    [Tooltip("External actions such as DoorToggleController.OpenDoor. Invoked after the level check and before spawning.")]
    public UnityEvent onButtonPressed = new UnityEvent();
    [Tooltip("Only invoke the event and animate. Do not find a locker or spawn tools.")]
    public bool eventOnly = false;
    [Tooltip("Door-only buttons disappear with their prompt/text after the press animation. Applies only when Event Only is enabled.")]
    public bool hideAfterDoorPress = true;
    [Header("Electric Box Power Requirement")]
    [Tooltip("Enable on the locker button to block spawning until its electric box is repaired.")]
    public bool requireElectricBoxPower = false;
    public ElectricBoxAssemblyController electricBox;
    public bool IsPowered => !requireElectricBoxPower || (electricBox != null && electricBox.IsRepaired);
    public bool IsButtonUnlocked => IsPowered && IsLevelUnlocked;

    [Header("Workshop Level Requirement")]
    [Tooltip("Disable only for buttons that should not be locked by workshop level.")]
    public bool requireWorkshopLevel = true;
    [Min(1)] public int requiredWorkshopLevel = 2;
    [Tooltip("Uses the project's existing progression data. Automatically found if empty.")]
    public SaveManager saveManager;
    public Color lockedColor = new Color(0.4f, 0.4f, 0.4f);

    [Header("Interaction Settings")]
    [Tooltip("Key to press while looking at the 3D button in First-Person mode.")]
    public KeyCode interactKey = KeyCode.E;
    [Tooltip("Also allow Left-Clicking the physical button while looking at it.")]
    public bool allowLeftClick = true;
    [Tooltip("Cooldown between button presses so animations/spawns finish cleanly.")]
    public float pressCooldown = 0.6f;

    [Header("Economy Cost ")]
    [Tooltip("Keep at 0 for free prototype testing, or set a cash cost per salvage roll later.")]
    public int rollCost = 0;

    [Header("Physical Button Press Animation & Visuals")]
    [Tooltip("The Transform that moves inward when pressed (defaults to this transform if empty).")]
    public Transform buttonPlungerTransform;
    [Tooltip("Local axis offset when the button is pushed in.")]
    public Vector3 pressLocalOffset = new Vector3(0f, -0.03f, 0f);
    public float pressAnimationDuration = 0.15f;
    public Color idleColor = new Color(0.85f, 0.25f, 0.2f);
    public Color hoverHighlightColor = new Color(0.3f, 0.95f, 0.4f);

    [Header("Optional UI Prompt / Rarity Preview")]
    [Tooltip("Optional UI GameObject to show when looking at the Salvage Button.")]
    public GameObject buttonPromptUI;
    [Tooltip("Optional TMP_Text to display Li Xuan's GetLiveRarityPreview() drop rates when looking at the button.")]
    public TMP_Text rarityPreviewText;

    [Header("World-Space Salvage Locker Terminal Card (Module 2)")]
    [Tooltip("Optional root Image on the framed World-Space terminal card above the physical button.")]
    public Image terminalFrameImage;
    [Tooltip("9-slice sprite used when powered (ui_holo_glass).")]
    public Sprite poweredFrameSprite;
    [Tooltip("9-slice sprite used when unpowered / locked (ui_frame_red).")]
    public Sprite noPowerFrameSprite;
    public GameObject noPowerStateRoot;
    public TMP_Text noPowerTitleText;
    public TMP_Text noPowerBodyText;
    public GameObject poweredStateRoot;
    public TMP_Text[] rarityNameTexts = new TMP_Text[5];
    public TMP_Text[] rarityPercentTexts = new TMP_Text[5];
    public Image[] rarityDotImages = new Image[5];
    public TMP_Text terminalPromptText;

    private Renderer buttonRenderer;
    private Vector3 initialLocalPos;
    private bool isHoveredByPlayer = false;
    private bool isCoolingDown = false;
    private bool lastLevelUnlocked;
    private bool lastPowered;
    private ElectricBoxAssemblyController subscribedElectricBox;

    public bool IsLevelUnlocked => !requireWorkshopLevel ||
        (saveManager != null && saveManager.currentData != null &&
         saveManager.currentData.playerLevel >= Mathf.Max(1, requiredWorkshopLevel));

    private void OnEnable()
    {
        SubscribeToPowerRestored();
        RefreshHoverVisuals();
    }

    private void SubscribeToPowerRestored()
    {
        if (subscribedElectricBox == electricBox) return;
        UnsubscribeFromPowerRestored();
        subscribedElectricBox = electricBox;
        if (subscribedElectricBox != null)
            subscribedElectricBox.onPowerRestored.AddListener(HandlePowerRestored);
    }

    private void UnsubscribeFromPowerRestored()
    {
        if (subscribedElectricBox != null)
            subscribedElectricBox.onPowerRestored.RemoveListener(HandlePowerRestored);
        subscribedElectricBox = null;
    }

    private void HandlePowerRestored()
    {
        RefreshHoverVisuals();
    }

    void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (!eventOnly && targetToolSpawner == null && targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
        }
        RefreshHoverVisuals();
        if (!eventOnly && targetToolSpawner == null && StorageGenerator.Instance == null)
        {
            GameObject genObj = new GameObject("StorageGenerator_AutoCreated");
            genObj.AddComponent<StorageGenerator>();
            Debug.Log("[SalvageSpawnerButton] Auto-created StorageGenerator singleton instance in scene.");
        }
    }

    void Awake()
    {
        if (buttonPlungerTransform == null)
        {
            buttonPlungerTransform = this.transform;
        }
        initialLocalPos = buttonPlungerTransform.localPosition;
        buttonRenderer = GetComponentInChildren<Renderer>();
        if (buttonRenderer != null)
        {
            idleColor = buttonRenderer.material.color;
        }
        if (buttonPromptUI != null)
        {
            buttonPromptUI.SetActive(false);
        }
    }

    void Update()
    {
        SubscribeToPowerRestored();
        if (lastLevelUnlocked != IsButtonUnlocked || lastPowered != IsPowered) RefreshHoverVisuals();
        if (!isHoveredByPlayer || isCoolingDown)
            return;
        bool pressedKey = Input.GetKeyDown(interactKey);
        bool pressedMouse = allowLeftClick && Input.GetMouseButtonDown(0);
        if (pressedKey || pressedMouse)
        {
            PressButton();
        }
    }

    public void SetPlayerLooking(bool isLooking)
    {
        if (isHoveredByPlayer == isLooking)
            return;
        isHoveredByPlayer = isLooking;
        RefreshHoverVisuals();
    }

    private void RefreshHoverVisuals()
    {
        lastLevelUnlocked = IsButtonUnlocked;
        lastPowered = IsPowered;
        if (buttonRenderer != null)
        {
            buttonRenderer.material.color = !lastLevelUnlocked ? lockedColor : (isHoveredByPlayer ? hoverHighlightColor : idleColor);
        }
        if (buttonPromptUI != null)
        {
            buttonPromptUI.SetActive(isHoveredByPlayer && targetToolSpawner == null);
        }
        if (rarityPreviewText != null && targetToolSpawner != null)
        {
            rarityPreviewText.text = string.Empty;
        }
        else if (rarityPreviewText != null && targetLocker != null)
        {
            if (!IsPowered)
            {
                rarityPreviewText.text = "Locker has no power - repair the electric box first.";
            }
            else if (!IsLevelUnlocked)
            {
                rarityPreviewText.text = $"Locker locked - requires Workshop Level {Mathf.Max(1, requiredWorkshopLevel)}";
            }
            else
            {
                string rarityBreakdown = targetLocker.GetLiveRarityPreview();
                rarityPreviewText.text = $"Press [{interactKey}] or Left-Click to Roll Salvage Locker\n{rarityBreakdown}";
            }
        }

        RefreshWorldSpaceTerminalCard();
    }

    private void RefreshWorldSpaceTerminalCard()
    {
        if (terminalFrameImage == null && noPowerStateRoot == null && poweredStateRoot == null) return;
        if (targetLocker == null) return;

        bool canUse = IsPowered && IsLevelUnlocked;

        if (terminalFrameImage != null)
        {
            Sprite targetSprite = canUse ? poweredFrameSprite : noPowerFrameSprite;
            if (targetSprite != null) terminalFrameImage.sprite = targetSprite;
        }

        if (noPowerStateRoot != null) noPowerStateRoot.SetActive(!canUse);
        if (poweredStateRoot != null) poweredStateRoot.SetActive(canUse);

        if (!canUse)
        {
            if (noPowerTitleText != null)
            {
                noPowerTitleText.text = !IsPowered ? "NO POWER" : $"LOCKED (LVL {Mathf.Max(1, requiredWorkshopLevel)})";
            }
            if (noPowerBodyText != null)
            {
                noPowerBodyText.text = !IsPowered
                    ? "Repair the Electric Box on the left wall to unlock the Salvage Locker."
                    : $"Reach Workshop Level {Mathf.Max(1, requiredWorkshopLevel)} to unlock the Salvage Locker.";
            }
            return;
        }

        List<StorageLocker.RarityDisplayEntry> entries = targetLocker.GetLiveRarityEntries();
        int rowCount = Mathf.Max(
            rarityNameTexts != null ? rarityNameTexts.Length : 0,
            rarityPercentTexts != null ? rarityPercentTexts.Length : 0);

        for (int i = 0; i < rowCount; i++)
        {
            bool hasEntry = i < entries.Count;
            if (rarityNameTexts != null && i < rarityNameTexts.Length && rarityNameTexts[i] != null)
            {
                rarityNameTexts[i].text = hasEntry ? entries[i].displayName : "";
            }
            if (rarityPercentTexts != null && i < rarityPercentTexts.Length && rarityPercentTexts[i] != null)
            {
                if (hasEntry)
                {
                    rarityPercentTexts[i].text = $"{entries[i].percentage:F1}%";
                    rarityPercentTexts[i].color = entries[i].percentage > 0.05f
                        ? new Color(0.9098f, 1f, 0.9412f, 1f) // #E8FFF0
                        : new Color(0.4039f, 0.5686f, 0.4588f, 1f); // #679175
                }
                else
                {
                    rarityPercentTexts[i].text = "";
                }
            }
            if (rarityDotImages != null && i < rarityDotImages.Length && rarityDotImages[i] != null)
            {
                rarityDotImages[i].gameObject.SetActive(hasEntry);
                if (hasEntry) rarityDotImages[i].color = entries[i].dotColor;
            }
        }

        if (terminalPromptText != null)
        {
            terminalPromptText.text = $"<color=#5CFF8A><b>[{interactKey}]</b></color> or <color=#5CFF8A><b>[LMB]</b></color> Roll Salvage";
        }
    }

    /// <summary>
    /// Spawns tools when a manager is assigned; otherwise cycles the salvage locker.
    /// External actions are configured through onButtonPressed.
    /// </summary>
    [ContextMenu("Test Press Salvage Button")]
    public void PressButton()
    {
        if (isCoolingDown || !isActiveAndEnabled) return;
        if (!IsPowered)
        {
            RefreshHoverVisuals();
            Debug.Log("[SalvageSpawnerButton] No power. Repair the assigned electric box before using this button. If already repaired, check the Electric Box reference.", this);
            return;
        }
        if (saveManager == null && requireWorkshopLevel)
            saveManager = FindFirstObjectByType<SaveManager>();
        if (!IsLevelUnlocked)
        {
            RefreshHoverVisuals();
            Debug.Log($"[SalvageSpawnerButton] Locked: Workshop Level {Mathf.Max(1, requiredWorkshopLevel)} required. Assign the scene SaveManager if it is missing.", this);
            return;
        }

        // Reserve the press before invoking listeners to prevent recursive event presses.
        isCoolingDown = true;
        onButtonPressed?.Invoke();
        if (!isActiveAndEnabled) return;
        if (eventOnly)
        {
            StartCoroutine(AnimateButtonPressCoroutine());
            return;
        }

        if (targetToolSpawner != null)
        {
            if (targetToolSpawner.TrySpawnTools())
                StartCoroutine(AnimateButtonPressCoroutine());
            else isCoolingDown = false;
            return;
        }
        if (!eventOnly && targetToolSpawner == null && targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
            if (!eventOnly && targetToolSpawner == null && targetLocker == null)
            {
                isCoolingDown = false;
                Debug.LogError("[SalvageSpawnerButton] No StorageLocker found in the scene! Assign targetLocker in the Inspector.");
                return;
            }
        }
        StartCoroutine(AnimateButtonPressCoroutine());
        targetLocker.CycleLocker();
        string preview = targetLocker.GetLiveRarityPreview().Replace("\n", " | ");
        Debug.Log($"[SalvageSpawnerButton] Physical Button Pressed! Triggered CycleLocker() on '{targetLocker.name}'. Odds: {preview}");
    }

    private void OnDisable()
    {
        UnsubscribeFromPowerRestored();
        StopAllCoroutines();
        isCoolingDown = false;
        if (buttonPlungerTransform != null) buttonPlungerTransform.localPosition = initialLocalPos;
        SetPlayerLooking(false);
    }

    private IEnumerator AnimateButtonPressCoroutine()
    {
        isCoolingDown = true;
        Vector3 pressedPos = initialLocalPos + pressLocalOffset;
        float halfDuration = Mathf.Max(0.05f, pressAnimationDuration * 0.5f);
        float elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            buttonPlungerTransform.localPosition = Vector3.Lerp(initialLocalPos, pressedPos, elapsed / halfDuration);
            yield return null;
        }
        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            buttonPlungerTransform.localPosition = Vector3.Lerp(pressedPos, initialLocalPos, elapsed / halfDuration);
            yield return null;
        }
        buttonPlungerTransform.localPosition = initialLocalPos;
        if (eventOnly && hideAfterDoorPress)
        {
            // Clear interaction and UI before disabling this button and its collider.
            SetPlayerLooking(false);
            if (buttonPromptUI != null) buttonPromptUI.SetActive(false);
            if (rarityPreviewText != null)
            {
                rarityPreviewText.text = string.Empty;
                rarityPreviewText.gameObject.SetActive(false);
            }
            gameObject.SetActive(false);
            yield break;
        }
        yield return new WaitForSeconds(Mathf.Max(0f, pressCooldown - pressAnimationDuration));
        isCoolingDown = false;
    }
}