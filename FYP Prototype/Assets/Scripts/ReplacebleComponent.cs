using UnityEngine;

public class ReplaceableComponent : MonoBehaviour
{
    public enum ComponentState { Damaged, Repaired, Harvested }

    [Header("SDG 4 Circular Economy Data")]
    public string componentName = "0.96\" LED Screen";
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
                gameObject.SetActive(false);
                break;
        }

        // --- NEW: DYNAMIC SPAWNING SYNC ---
        // If this component has a linked target (like a Screen linking to an LED), force it to be the exact opposite!
        if (autoInvertTarget != null)
        {
            ComponentState oppositeState = (newState == ComponentState.Damaged) ? ComponentState.Repaired : ComponentState.Damaged;

            // Only update if it needs changing to prevent infinite loop crashes if components are accidentally cross-linked!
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
        // SAFETY LOCK REMOVED! You can now click and harvest parts at any time.

        PrototypeManager hazimManager = FindFirstObjectByType<PrototypeManager>();
        if (hazimManager == null) return;

        if (currentState == ComponentState.Damaged)
        {
            // Action: Throw away broken part
            hazimManager.UpdateStatusLog($"Removed burnt-out {componentName}. The socket is now clear for a replacement.");
            SetState(ComponentState.Harvested); // This hides the mesh!
        }
        else if (currentState == ComponentState.Repaired)
        {
            // Action: Harvest good part
            if (componentDataAsset != null)
            {
                // Try to treat it as Hazim's specific data type
                ComponentData hazimData = componentDataAsset as ComponentData;

                if (hazimData != null)
                {
                    // It is Hazim's data, log it into his eco-ledger buffer!
                    hazimManager.RegisterPartHarvested(hazimData);
                }
                else
                {
                    // It is Li Xuan's generic Spawner Data. Just tell the player we took it!
                    hazimManager.UpdateStatusLog($"Harvested functional {componentName}.");
                }

                SetState(ComponentState.Harvested); // Hides the mesh after harvesting
            }
            else
            {
                Debug.LogWarning($"[Component] {componentName} has no ComponentDataAsset assigned! Cannot harvest.");
            }
        }
    }
}