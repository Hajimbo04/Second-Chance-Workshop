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

    /// <summary>
    /// Programmatically initializes the state of the component on spawn.
    /// </summary>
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
                // Visual feedback: activate cracked screen overlay / glitch shader
                break;
            case ComponentState.Repaired:
                // Visual feedback: pristine textures / green standby light
                break;
            case ComponentState.Harvested:
                gameObject.SetActive(false);
                break;
        }
    }
}