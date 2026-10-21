using UnityEngine;

/// <summary>
/// REFACTORED FOR HAZIM'S SYSTEM: 
/// Stripped of old PrototypeManager/Minigame clicks. 
/// Now acts as a pure Data Container & Visual State controller for Li Xuan's PCG.
/// PartExtractionController.cs will handle the actual clicking and removing
/// </summary>
public class ReplaceableComponent : MonoBehaviour
{
    public enum ComponentState { Damaged, Repaired, Harvested }

    [Header("SDG 4 Circular Economy Data")]
    public string componentName = "Generic Component";
    public ComponentState currentState = ComponentState.Damaged;
    public float eWasteWeightKg = 0.04f;

    [Header("Dynamic Spawning Rules")]
    [Tooltip("Force target component to become the OPPOSITE state (e.g. Screen Damaged -> LED Repaired)")]
    public ReplaceableComponent autoInvertTarget;

    [Header("Vocational Metrics")]
    public int repairSkillPointsReward = 15;

    [Header("Visual Feedback References")]
    [SerializeField] private MeshRenderer componentRenderer;
    [SerializeField] private Material damagedMaterial;
    [SerializeField] private Material perfectMaterial;

    void Start()
    {
        InitializeState(currentState);
    }

    public void InitializeState(ComponentState initialState)
    {
        SetState(initialState);
    }

    public void SetState(ComponentState newState)
    {
        currentState = newState;
        switch (currentState)
        {
            case ComponentState.Damaged:
                if (componentRenderer != null && damagedMaterial != null)
                    componentRenderer.material = damagedMaterial;
                break;
            case ComponentState.Repaired:
                if (componentRenderer != null && perfectMaterial != null)
                    componentRenderer.material = perfectMaterial;
                break;
            case ComponentState.Harvested:
                gameObject.SetActive(false);
                break;
        }
        if (autoInvertTarget != null && newState != ComponentState.Harvested)
        {
            ComponentState oppositeState = (newState == ComponentState.Damaged) ? ComponentState.Repaired : ComponentState.Damaged;
            if (autoInvertTarget.currentState != oppositeState)
            {
                autoInvertTarget.SetState(oppositeState);
            }
        }
    }
}