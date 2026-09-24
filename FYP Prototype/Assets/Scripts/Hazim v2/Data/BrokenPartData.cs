using UnityEngine;

public class BrokenPartData : MonoBehaviour
{
    [Tooltip("Name of the part for the UI logs")]
    public string partName = "Fried Motherboard";

    [Tooltip("Weight in KG used for calculating E-Waste prevented.")]
    public float weightKg = 0.25f;

    [Tooltip("Material type for the Eco-Ledger categories.")]
    public string materialType = "Circuitry";
}