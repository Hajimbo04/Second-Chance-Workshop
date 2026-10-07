using UnityEngine;
using TMPro;
using System.Collections;

/// <summary>
/// Phase 11.1 (VV-11.1): Physical 3D Button in the Workshop that hooks directly
/// into Li Xuan's StorageLocker.ResetLockerState() and StorageLocker.OpenLocker().
/// </summary>
public class SalvageSpawnerButton : MonoBehaviour
{
    [Header("Li Xuan PCG Locker Reference")]
    [Tooltip("Drag the StorageLocker GameObject in your scene here.")]
    public StorageLocker targetLocker;

    [Header("Interaction Settings")]
    [Tooltip("Key to press while looking at the 3D button in First-Person mode.")]
    public KeyCode interactKey = KeyCode.E;
    [Tooltip("Also allow Left-Clicking the physical button while looking at it.")]
    public bool allowLeftClick = true;
    [Tooltip("Cooldown between button presses so animations/spawns finish cleanly.")]
    public float pressCooldown = 0.6f;

    [Header("Optional Economy Cost (Phase 12 Ready)")]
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

    private Renderer buttonRenderer;
    private Vector3 initialLocalPos;
    private bool isHoveredByPlayer = false;
    private bool isCoolingDown = false;

    void Start()
    {
        if (targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
        }

        // Safety net: Li Xuan's StorageLocker.OpenLocker() requires StorageGenerator.Instance in the scene.
        // If none exists yet, automatically create one so OpenLocker() never fails!
        if (StorageGenerator.Instance == null)
        {
            GameObject genObj = new GameObject("StorageGenerator_AutoCreated");
            genObj.AddComponent<StorageGenerator>();
            Debug.Log("[SalvageSpawnerButton] Auto-created StorageGenerator singleton instance in scene.");
        }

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
        if (!isHoveredByPlayer || isCoolingDown)
            return;

        bool pressedKey = Input.GetKeyDown(interactKey);
        bool pressedMouse = allowLeftClick && Input.GetMouseButtonDown(0);

        if (pressedKey || pressedMouse)
        {
            PressButton();
        }
    }

    /// <summary>
    /// Called by FPCRaycaster each frame to tell the button whether the player is looking at it.
    /// </summary>
    public void SetPlayerLooking(bool isLooking)
    {
        if (isHoveredByPlayer == isLooking)
            return;

        isHoveredByPlayer = isLooking;

        if (buttonRenderer != null)
        {
            buttonRenderer.material.color = isHoveredByPlayer ? hoverHighlightColor : idleColor;
        }

        if (buttonPromptUI != null)
        {
            buttonPromptUI.SetActive(isHoveredByPlayer);
        }

        if (isHoveredByPlayer && rarityPreviewText != null && targetLocker != null)
        {
            string rarityBreakdown = targetLocker.GetLiveRarityPreview();
            rarityPreviewText.text = $"Press [{interactKey}] or Left-Click to Roll Salvage Locker\n{rarityBreakdown}";
        }
    }

    /// <summary>
    /// Resets Li Xuan's StorageLocker state and immediately rolls a fresh batch of DonorDevice items.
    /// </summary>
    [ContextMenu("Test Press Salvage Button")]
    public void PressButton()
    {
        if (isCoolingDown) return;

        if (targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
            if (targetLocker == null)
            {
                Debug.LogError("[SalvageSpawnerButton] No StorageLocker found in the scene! Assign targetLocker in the Inspector.");
                return;
            }
        }

        StartCoroutine(AnimateButtonPressCoroutine());

        // 1. Reset the locker state (clears previous unlooted children, resets isOpened = false, re-enables collider)
        targetLocker.ResetLockerState();

        // 2. Open the locker and trigger Li Xuan's StorageGenerator.RollLootItem + ApplyDefectDistribution
        targetLocker.OpenLocker();

        string preview = targetLocker.GetLiveRarityPreview().Replace("\n", " | ");
        Debug.Log($"[SalvageSpawnerButton] Physical Button Pressed! Triggered ResetLockerState() -> OpenLocker() on '{targetLocker.name}'. Odds: {preview}");
    }

    private IEnumerator AnimateButtonPressCoroutine()
    {
        isCoolingDown = true;

        Vector3 pressedPos = initialLocalPos + pressLocalOffset;
        float halfDuration = Mathf.Max(0.05f, pressAnimationDuration * 0.5f);

        // Push button inward
        float elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            buttonPlungerTransform.localPosition = Vector3.Lerp(initialLocalPos, pressedPos, elapsed / halfDuration);
            yield return null;
        }

        // Spring button back out
        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            buttonPlungerTransform.localPosition = Vector3.Lerp(pressedPos, initialLocalPos, elapsed / halfDuration);
            yield return null;
        }

        buttonPlungerTransform.localPosition = initialLocalPos;

        yield return new WaitForSeconds(Mathf.Max(0f, pressCooldown - pressAnimationDuration));
        isCoolingDown = false;
    }
}