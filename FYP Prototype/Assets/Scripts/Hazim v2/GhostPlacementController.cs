using UnityEngine;
using System.Collections.Generic;

public class GhostPlacementController : MonoBehaviour
{
    [Header("Ghost Materials")]
    [Tooltip("The translucent white/blue material for valid placement.")]
    public Material validMaterial;
    [Tooltip("The translucent red material for invalid/blocked placement.")]
    public Material invalidMaterial;

    private GameObject currentGhost;
    private Renderer[] ghostRenderers;

    /// <summary>
    /// Clones the held item, strips its logic/physics, and turns it into a visual ghost.
    /// </summary>
    public void CreateGhost(GameObject itemToClone)
    {
        // Safety check: destroy any existing ghost
        if (currentGhost != null) 
        {
            Destroy(currentGhost);
        }

        // Clone the item
        currentGhost = Instantiate(itemToClone);
        currentGhost.name = itemToClone.name + "_GhostHologram";

        // Strip out colliders so the ghost doesn't block raycasts or physics
        Collider[] colliders = currentGhost.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders) 
        {
            Destroy(col);
        }

        // Strip out rigidbodies just in case
        Rigidbody[] rbs = currentGhost.GetComponentsInChildren<Rigidbody>();
        foreach (Rigidbody rb in rbs) 
        {
            Destroy(rb);
        }

        // Strip out ALL custom scripts so the ghost doesn't run game logic (like StateManagers)
        MonoBehaviour[] scripts = currentGhost.GetComponentsInChildren<MonoBehaviour>();
        foreach (MonoBehaviour script in scripts) 
        {
            Destroy(script);
        }

        // Cache the renderers for quick material swapping
        ghostRenderers = currentGhost.GetComponentsInChildren<Renderer>();
        SetGhostValidity(true); // Default to valid (white)

        // Hide initially until the player looks at a valid drop zone
        currentGhost.SetActive(false);
    }

    /// <summary>
    /// Moves the ghost to the targeted drop zone position.
    /// </summary>
    public void UpdateGhostTransform(Vector3 targetPosition, Quaternion targetRotation)
    {
        if (currentGhost == null) return;
        
        if (!currentGhost.activeSelf) 
        {
            currentGhost.SetActive(true);
        }

        currentGhost.transform.position = targetPosition;
        currentGhost.transform.rotation = targetRotation;
    }

    public void HideGhost()
    {
        if (currentGhost != null && currentGhost.activeSelf) 
        {
            currentGhost.SetActive(false);
        }
    }

    public void DestroyGhost()
    {
        if (currentGhost != null) 
        {
            Destroy(currentGhost);
        }
        currentGhost = null;
        ghostRenderers = null;
    }

    /// <summary>
    /// Swaps the materials on all child meshes to the valid or invalid translucent material.
    /// </summary>
    public void SetGhostValidity(bool isValid)
    {
        if (ghostRenderers == null) return;

        Material matToApply = isValid ? validMaterial : invalidMaterial;

        foreach (Renderer rend in ghostRenderers)
        {
            // Objects might have multiple material slots (e.g., outer casing and inner details)
            // We must replace all slots with the ghost material.
            Material[] newMats = new Material[rend.materials.Length];
            for (int i = 0; i < newMats.Length; i++)
            {
                newMats[i] = matToApply;
            }
            rend.materials = newMats;
        }
    }
}