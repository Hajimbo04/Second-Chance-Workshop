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
        if (manager == null)
        {
            Debug.LogError("HarvestablePart: PrototypeManager could not be found in the active scene!");
        }
    }

    /// <summary>
    /// Checks boundaries, blocks theft, and triggers the harvesting coroutine.
    /// </summary>
    void OnMouseDown()
    {
        if (manager == null || isHarvested) return;

        // ENFORCE PROGRESSION RULE:
        // Player cannot extract the internal LED if the cover screw is still intact
        if (!manager.isDeviceA_Unscrewed)
        {
            manager.UpdateStatusLog("Access Denied! The device cover is locked tightly by a safety screw.");
            return;
        }
        StartCoroutine(HarvestSequence());
    }

    /// <summary>
    /// Smoothly animates the extraction using a Coroutine for clean visual feedback.
    /// </summary>
    private IEnumerator HarvestSequence()
    {
        isHarvested = true;
        manager.UpdateStatusLog("Extracting components safely...");

        // Visual feedback: Shrink the sphere scale over 0.25 seconds to mimic extraction
        Vector3 originalScale = transform.localScale;
        float duration = 0.25f;
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            // Linear Interpolation from original size down to 0
            transform.localScale = Vector3.Lerp(originalScale, Vector3.zero, elapsedTime / duration);
            yield return null;
        }

        // Pass the scriptable asset data into the global inventory array
        manager.RegisterPartHarvested(componentData);
        gameObject.SetActive(false);
    }
}
