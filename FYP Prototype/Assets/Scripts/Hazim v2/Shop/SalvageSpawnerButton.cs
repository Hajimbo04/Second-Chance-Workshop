using UnityEngine;
using TMPro;
using System.Collections;

public class SalvageSpawnerButton : MonoBehaviour
{
    [Header("Li Xuan PCG Locker Reference")]
    [Tooltip("Drag the StorageLocker GameObject in your scene here.")]
    public StorageLocker targetLocker;

    [Header("Optional Tool Spawning")]
    [Tooltip("Assign a ToolSpawnManager to spawn tools instead of cycling a locker. Leave empty for existing salvage buttons.")]
    public ToolSpawnManager targetToolSpawner;

    [Header("Door / Object Toggle Mechanics")]
    [Tooltip("GameObjects to hide (SetActive false) when this button is pressed.")]
    public GameObject[] objectsToHide;
    [Tooltip("GameObjects to show (SetActive true) when this button is pressed.")]
    public GameObject[] objectsToShow;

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

    private Renderer buttonRenderer;
    private Vector3 initialLocalPos;
    private bool isHoveredByPlayer = false;
    private bool isCoolingDown = false;

    void Start()
    {
        if (targetToolSpawner == null && targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
        }
        if (targetToolSpawner == null && StorageGenerator.Instance == null)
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
        if (buttonRenderer != null)
        {
            buttonRenderer.material.color = isHoveredByPlayer ? hoverHighlightColor : idleColor;
        }
        if (buttonPromptUI != null)
        {
            buttonPromptUI.SetActive(isHoveredByPlayer && targetToolSpawner == null);
        }
        if (isHoveredByPlayer && rarityPreviewText != null && targetToolSpawner != null)
        {
            rarityPreviewText.text = string.Empty;
        }
        else if (isHoveredByPlayer && rarityPreviewText != null && targetLocker != null)
        {
            string rarityBreakdown = targetLocker.GetLiveRarityPreview();
            rarityPreviewText.text = $"Press [{interactKey}] or Left-Click to Roll Salvage Locker\n{rarityBreakdown}";
        }
    }

    /// <summary>
    /// Spawns tools when a manager is assigned; otherwise cycles the salvage locker.
    /// Also toggles specified door/scene objects.
    /// </summary>
    [ContextMenu("Test Press Salvage Button")]
    public void PressButton()
    {
        if (isCoolingDown || !isActiveAndEnabled) return;

        // Toggle door / scene objects
        ApplyObjectToggles();

        if (targetToolSpawner != null)
        {
            if (targetToolSpawner.TrySpawnTools())
                StartCoroutine(AnimateButtonPressCoroutine());
            return;
        }
        if (targetToolSpawner == null && targetLocker == null)
        {
            targetLocker = FindFirstObjectByType<StorageLocker>();
            if (targetToolSpawner == null && targetLocker == null)
            {
                // If there's no locker or spawner, but it's used solely as a door/toggle button, still animate press
                if ((objectsToHide != null && objectsToHide.Length > 0) || (objectsToShow != null && objectsToShow.Length > 0))
                {
                    StartCoroutine(AnimateButtonPressCoroutine());
                    return;
                }
                Debug.LogError("[SalvageSpawnerButton] No StorageLocker found in the scene! Assign targetLocker in the Inspector.");
                return;
            }
        }
        StartCoroutine(AnimateButtonPressCoroutine());
        targetLocker.CycleLocker();
        string preview = targetLocker.GetLiveRarityPreview().Replace("\n", " | ");
        Debug.Log($"[SalvageSpawnerButton] Physical Button Pressed! Triggered CycleLocker() on '{targetLocker.name}'. Odds: {preview}");
    }

    private void ApplyObjectToggles()
    {
        if (objectsToHide != null)
        {
            foreach (GameObject obj in objectsToHide)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        if (objectsToShow != null)
        {
            foreach (GameObject obj in objectsToShow)
            {
                if (obj != null) obj.SetActive(true);
            }
        }
    }

    private void OnDisable()
    {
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
        yield return new WaitForSeconds(Mathf.Max(0f, pressCooldown - pressAnimationDuration));
        isCoolingDown = false;
    }
}