using UnityEngine;

public class ReplaceableComponent : MonoBehaviour
{
    public enum ComponentState { Damaged, Repaired, Harvested }

    [Header("SDG 4 Circular Economy Data")]
    public string componentName = "0.96\" LED Screen";
    public ComponentState currentState = ComponentState.Damaged;
    public float eWasteWeightKg = 0.04f; 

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
    }
}