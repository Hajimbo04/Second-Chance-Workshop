using UnityEngine;

/// <summary>
/// This ScriptableObject acts as the master definition for any electronic part in our game.
/// It defines whether the part is broken, its upcycling categories, and its carbon offset values.
/// </summary>
[CreateAssetMenu(fileName = "NewComponentData", menuName = "RepairGame/ComponentData")]
public class ComponentData : ScriptableObject
{
    [Header("Core Meta Attributes")]
    [Tooltip("The unique developer string ID for this part type (e.g. Standard_LED)")]
    public string componentID;

    [Tooltip("The general category of compatibility (e.g., Light Emission, Power, Resistance)")]
    public string category;

    [Tooltip("True if this component is functional and can be salvaged/installed. False if it is burnt out.")]
    public bool isFunctional;

    [Header("Sustainability & Thesis Metrics")]
    [Tooltip("The physical amount of carbon emissions (in kg) saved from landfill by upcycling this specific part.")]
    public float carbonOffsetValue = 0.5f; 
}