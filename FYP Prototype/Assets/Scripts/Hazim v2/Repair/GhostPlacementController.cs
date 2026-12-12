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

    public void CreateGhost(GameObject itemToClone)
    {
        if (currentGhost != null) 
        {
            Destroy(currentGhost);
        }
        currentGhost = Instantiate(itemToClone);
        currentGhost.name = itemToClone.name + "_GhostHologram";
        Collider[] colliders = currentGhost.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders) 
        {
            Destroy(col);
        }
        Rigidbody[] rbs = currentGhost.GetComponentsInChildren<Rigidbody>();
        foreach (Rigidbody rb in rbs) 
        {
            Destroy(rb);
        }
        // Prevent cloned DisassemblyController.OnDestroy() from sweeping the live item's detached back panel / bolts
        DisassemblyController[] clonedDisassemblers = currentGhost.GetComponentsInChildren<DisassemblyController>(true);
        foreach (DisassemblyController dc in clonedDisassemblers)
        {
            if (dc != null)
            {
                dc.suppressDestroyCleanup = true;
                dc.accessCoverMesh = null;
            }
        }
        MonoBehaviour[] scripts = currentGhost.GetComponentsInChildren<MonoBehaviour>();
        foreach (MonoBehaviour script in scripts) 
        {
            Destroy(script);
        }
        ghostRenderers = currentGhost.GetComponentsInChildren<Renderer>();
        SetGhostValidity(true);
        currentGhost.SetActive(false);
    }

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

    public void SetGhostValidity(bool isValid)
    {
        if (ghostRenderers == null) return;
        Material matToApply = isValid ? validMaterial : invalidMaterial;
        foreach (Renderer rend in ghostRenderers)
        {
            Material[] newMats = new Material[rend.materials.Length];
            for (int i = 0; i < newMats.Length; i++)
            {
                newMats[i] = matToApply;
            }
            rend.materials = newMats;
        }
    }
}