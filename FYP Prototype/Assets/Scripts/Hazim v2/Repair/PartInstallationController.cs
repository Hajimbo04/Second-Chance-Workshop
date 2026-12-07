using UnityEngine;
using System.Collections.Generic;
using System;

public class PartInstallationController : MonoBehaviour 
{ 
    [System.Serializable]
    public class InstallablePartEntry
    {
        [Tooltip("The exact name of the part required to install this (Matches Parts Bin / Physical Part ID, e.g. Tuner_PCB).")]
        public string requiredPartID;

        [Tooltip("Drag the Ghost Socket here so tweezers / magnetic snap can find it!")]
        public GameObject ghostSocketRef;

        [Tooltip("The clean part object already placed in the correct position on the model (disabled by default)")]
        public GameObject cleanPartObject;
    }

    [Header("References")] 
    public ItemStateManager stateManager; 

    [Header("Legacy FMOD Audio Hooks")]
    [Tooltip("Kept here purely so the FMOD audio script compiles safely.")]
    public string ghostSocketTag = "GhostSocket";
    public PartsBinUIController partsBin;

    [Header("Single Part (Default / Legacy)")]
    [Tooltip("The exact name of the part required to install this (Matches Parts Bin ID).")]
    public string requiredPartID = "NewCircuitBoard";

    [Tooltip("Drag the Ghost Socket here so the 3D tweezers can find it!")]
    public GameObject ghostSocketRef;

    [Tooltip("The clean part object already placed in the correct position on the model (disabled by default)")]
    public GameObject cleanPartObject;

    [Header("Extra Parts Configuration")]
    [Tooltip("Drag and drop extra installable parts here.")]
    public List<InstallablePartEntry> extraParts = new List<InstallablePartEntry>();

    public event Action<string> OnPartInstalled;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        
        // Auto-assign the partsBin so the audio script doesn't throw a NullReferenceException
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
        
        if (cleanPartObject != null) cleanPartObject.SetActive(false);

        if (extraParts != null)
        {
            foreach (var extra in extraParts)
            {
                if (extra != null)
                {
                    if (extra.cleanPartObject != null) extra.cleanPartObject.SetActive(false);
                    if (extra.ghostSocketRef != null) extra.ghostSocketRef.SetActive(false);
                }
            }
        }
    }

    public void CompleteInstallation()
    {
        CompleteInstallation(requiredPartID);
    }

    public void CompleteInstallation(string partID)
    {
        bool installedAny = false;
        string installedID = partID;

        // 1. Try matching legacy / primary part
        if (!string.IsNullOrEmpty(partID) && !string.IsNullOrEmpty(requiredPartID) &&
            string.Equals(requiredPartID.Trim(), partID.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            if (ghostSocketRef != null) ghostSocketRef.SetActive(false);
            if (cleanPartObject != null) cleanPartObject.SetActive(true);
            installedAny = true;
        }

        // 2. Try matching extra parts
        if (extraParts != null)
        {
            foreach (var extra in extraParts)
            {
                if (extra != null && !string.IsNullOrEmpty(extra.requiredPartID) &&
                    string.Equals(extra.requiredPartID.Trim(), partID.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    if (extra.ghostSocketRef != null) extra.ghostSocketRef.SetActive(false);
                    if (extra.cleanPartObject != null) extra.cleanPartObject.SetActive(true);
                    installedAny = true;
                    break;
                }
            }
        }

        // 3. Fallback: if partID was empty or didn't match directly, install whichever ghost socket is currently active
        if (!installedAny)
        {
            if (ghostSocketRef != null && ghostSocketRef.activeInHierarchy)
            {
                ghostSocketRef.SetActive(false);
                if (cleanPartObject != null) cleanPartObject.SetActive(true);
                installedID = requiredPartID;
                installedAny = true;
            }
            else if (extraParts != null)
            {
                foreach (var extra in extraParts)
                {
                    if (extra != null && extra.ghostSocketRef != null && extra.ghostSocketRef.activeInHierarchy)
                    {
                        extra.ghostSocketRef.SetActive(false);
                        if (extra.cleanPartObject != null) extra.cleanPartObject.SetActive(true);
                        installedID = extra.requiredPartID;
                        installedAny = true;
                        break;
                    }
                }
            }
        }

        if (installedAny)
        {
            if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
            if (partsBin != null && partsBin.ConsumeSalvagedFlag(installedID) && stateManager != null)
            {
                stateManager.usedSalvagedDonorPart = true;
                Debug.Log($"[Upcycle] Installed salvaged donor part '{installedID}' on '{gameObject.name}'.");
            }
            OnPartInstalled?.Invoke(installedID);
            Debug.Log($"[Part Installation] Part '{installedID}' Installed successfully!");
        }

        // Check if ALL parts are installed across this item
        if (AreAllPartsInstalled())
        {
            if (stateManager != null)
            {
                stateManager.EvaluateOverallItemState();
                Debug.Log("All parts installed! You can now clean or paint the casing, or reassemble the cover and bolts.");
            }
        }
        else
        {
            if (stateManager != null) stateManager.EvaluateOverallItemState();
            Debug.Log("Part installed, but other parts are still waiting to be installed.");
        }
    }

    public bool AreAllPartsInstalled()
    {
        if (cleanPartObject != null && !cleanPartObject.activeSelf)
        {
            return false;
        }

        if (extraParts != null)
        {
            for (int i = 0; i < extraParts.Count; i++)
            {
                if (extraParts[i] != null && extraParts[i].cleanPartObject != null && !extraParts[i].cleanPartObject.activeSelf)
                {
                    return false;
                }
            }
        }

        return true;
    }
}