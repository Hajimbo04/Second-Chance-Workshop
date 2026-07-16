using UnityEngine;
using System.Collections; // Required for Coroutines

public class ReplaceableComponent : MonoBehaviour
{
    public enum ComponentState { Damaged, Repaired, Harvested }

    [Header("SDG 4 Circular Economy Data")]
    public string componentName = "Generic Component";
    public ComponentState currentState = ComponentState.Damaged;
    public float eWasteWeightKg = 0.04f;

    [Header("Hazim System Integration")]
    [Tooltip("The ScriptableObject defining this part so it can go into Hazim's inventory buffer.")]
    public ScriptableObject componentDataAsset; // WIDENED to accept ALL scriptable objects again!

    [Header("Dynamic Spawning Rules")]
    [Tooltip("When THIS component's state changes, force the target component to become the OPPOSITE state (e.g. Screen Damaged -> LED Repaired)")]
    public ReplaceableComponent autoInvertTarget;

    [Header("Vocational Metrics")]
    public int repairSkillPointsReward = 15;

    // =========================================================================
    // ADDED FOR MATERIAL SWAPPING VISUAL FEEDBACK
    // =========================================================================
    [Header("Visual Feedback References")]
    [Tooltip("The MeshRenderer component on this object that should change materials.")]
    [SerializeField] private MeshRenderer componentRenderer;

    [Tooltip("The dirty/cracked texture material preset.")]
    [SerializeField] private Material damagedMaterial;

    [Tooltip("The clean/pristine texture material preset.")]
    [SerializeField] private Material perfectMaterial;
    // =========================================================================

    private bool isCurrentlyExtracting = false;

    void Start()
    {
        // Apply the correct visual state the moment the object spawns!
        InitializeState(currentState);
    }

    public void InitializeState(ComponentState initialState)
    {
        SetState(initialState);
    }

    public void SetState(ComponentState newState)
    {
        // Don't change states if we are already in the middle of being harvested!
        if (isCurrentlyExtracting) return;

        currentState = newState;
        Debug.Log($"[Component Initialization] {componentName} spawned as: {currentState}");

        switch (currentState)
        {
            case ComponentState.Damaged:
                // Visual feedback: Swap to dirty/cracked texture
                if (componentRenderer != null && damagedMaterial != null)
                {
                    componentRenderer.material = damagedMaterial;
                }
                break;

            case ComponentState.Repaired:
                // Visual feedback: Swap to pristine clean texture
                if (componentRenderer != null && perfectMaterial != null)
                {
                    componentRenderer.material = perfectMaterial;
                }
                break;

            case ComponentState.Harvested:
                // Instantly hide the mesh if it spawned harvested, or hide it instantly if forced.
                // Note: The smooth animation handles its own hiding, so this is mostly for initialization.
                gameObject.SetActive(false);
                break;
        }

        // --- NEW: DYNAMIC SPAWNING SYNC ---
        if (autoInvertTarget != null && newState != ComponentState.Harvested)
        {
            ComponentState oppositeState = (newState == ComponentState.Damaged) ? ComponentState.Repaired : ComponentState.Damaged;

            if (autoInvertTarget.currentState != oppositeState)
            {
                Debug.Log($"[Dynamic Spawning] {componentName} is forcing {autoInvertTarget.componentName} to spawn as {oppositeState}");
                autoInvertTarget.SetState(oppositeState);
            }
        }
    }

    // =========================================================================
    // MINIGAME INTERACTION (Replaces Hazim's HarvestablePart.cs)
    // =========================================================================
    void OnMouseDown()
    {
        if (isCurrentlyExtracting || currentState == ComponentState.Harvested) return;

        PrototypeManager hazimManager = FindFirstObjectByType<PrototypeManager>();
        if (hazimManager == null) return;

        // --- ENFORCE PROGRESSION RULE (Integrated from HarvestablePart) ---
        // Dynamically identify which device we are attached to and enforce its specific screw rules.
        InspectableDevice parentDevice = GetComponentInParent<InspectableDevice>();
        if (parentDevice != null)
        {
            if (parentDevice.deviceType == InspectableDevice.DeviceType.DeviceA_Donor && !hazimManager.isDeviceA_Unscrewed)
            {
                hazimManager.UpdateStatusLog("Access Denied! The device cover is locked tightly by a safety screw.");
                return;
            }
            else if (parentDevice.deviceType == InspectableDevice.DeviceType.DeviceB_Recipient && !hazimManager.isDeviceB_Unscrewed)
            {
                hazimManager.UpdateStatusLog("Access Denied! The device cover is locked tightly by a safety screw.");
                return;
            }
        }
        // ------------------------------------------------------------------

        if (currentState == ComponentState.Damaged)
        {
            // Action: Throw away broken part
            hazimManager.UpdateStatusLog($"Removed burnt-out {componentName}. The socket is now clear for a replacement.");
            StartCoroutine(HarvestSequence(false));
        }
        else if (currentState == ComponentState.Repaired)
        {
            // Action: Harvest good part
            if (componentDataAsset != null)
            {
                StartCoroutine(HarvestSequence(true, hazimManager));
            }
            else
            {
                Debug.LogWarning($"[Component] {componentName} has no ComponentDataAsset assigned! Cannot harvest.");
            }
        }
    }

    /// <summary>
    /// Smoothly animates the extraction using a Coroutine for clean visual feedback.
    /// Handles the logical hand-off to the inventory at the END of the animation.
    /// </summary>
    private IEnumerator HarvestSequence(bool isFunctionalPart, PrototypeManager hazimManager = null)
    {
        isCurrentlyExtracting = true;

        if (isFunctionalPart && hazimManager != null)
        {
            hazimManager.UpdateStatusLog("Extracting components safely...");
        }

        // Visual feedback: Shrink the object scale over 0.25 seconds to mimic extraction
        Vector3 originalScale = transform.localScale;
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            transform.localScale = Vector3.Lerp(originalScale, Vector3.zero, elapsedTime / duration);
            yield return null;
        }

        // Logical Hand-off (Happens AFTER the animation finishes)
        if (isFunctionalPart)
        {
            // Try to treat it as Hazim's specific data type
            ComponentData hazimData = componentDataAsset as ComponentData;
                
            if (hazimData != null)
            {
                // Put it directly into the Global Inventory so it can travel between devices!
                if (GlobalInventory.Instance != null)
                {
                    GlobalInventory.Instance.harvestedParts.Add(hazimData);
                    hazimManager.UpdateStatusLog($"Harvest complete! {componentDataAsset.name} added to Global Inventory.");
                }
                else
                {
                    Debug.LogError("ReplaceableComponent: Could not find GlobalInventory instance! Part lost.");
                }
            }
            else if (hazimManager != null)
            {
                // It is Li Xuan's generic Spawner Data. Just tell the player we took it!
                hazimManager.UpdateStatusLog($"Harvested functional {componentName}.");
            }
        }

        // Finally, formally set the state to harvested to ensure no other logic tries to interact with it.
        // We set isCurrentlyExtracting to false first so the SetState logic isn't blocked.
        isCurrentlyExtracting = false;
        SetState(ComponentState.Harvested);
    }
}