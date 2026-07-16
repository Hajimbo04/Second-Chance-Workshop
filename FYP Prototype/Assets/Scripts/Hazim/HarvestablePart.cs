using System.Collections;
using UnityEngine;

/// <summary>
/// Allows the player to extract a valuable component and add it to their inventory.
/// Enforces physical barriers and plays extraction animations.
/// </summary>
public class HarvestablePart : MonoBehaviour
{
    [Header("Linked Component Data")]
    [Tooltip("Drop the ScriptableObject definition (Asset_Standard_LED) here.")]
    public ComponentData componentData;

    private PrototypeManager manager;
    private bool isHarvested = false;

    void Start()
    {
        manager = FindFirstObjectByType<PrototypeManager>();

        // Ensure GlobalInventory exists in the scene
        if (GlobalInventory.Instance == null)
        {
            Debug.LogError("HarvestablePart: GlobalInventory is missing from the scene!");
        }
    }

    /// <summary>
    /// Checks boundaries, blocks theft, and triggers the harvesting coroutine.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null || isHarvested) return;

        // ENFORCE PROGRESSION RULE:
        if (!manager.isDeviceA_Unscrewed)
        {
            manager.UpdateStatusLog("Access Denied! The device cover is locked tightly by a safety screw.");
            return;
        }
        StartCoroutine(HarvestSequence());
    }

    private IEnumerator HarvestSequence()
    {
        isHarvested = true;
        manager.UpdateStatusLog("Extracting components safely...");

        Vector3 originalScale = transform.localScale;
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            transform.localScale = Vector3.Lerp(originalScale, Vector3.zero, elapsedTime / duration);
            yield return null;
        }

        // --- GLOBAL INVENTORY HOOK ---
        if (componentData != null && componentData.isFunctional)
        {
            GlobalInventory.Instance.harvestedParts.Add(componentData);
            manager.UpdateStatusLog($"Harvest complete! {componentData.componentID} added to global inventory.");
        }
        else
        {
            manager.UpdateStatusLog("Removed broken component. Thrown in the trash.");
        }

        gameObject.SetActive(false);
    }
}