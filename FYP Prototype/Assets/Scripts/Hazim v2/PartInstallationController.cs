using UnityEngine;

public class PartInstallationController : MonoBehaviour 
{ 
    [Header("References")] 
    public ItemStateManager stateManager; 

    [Header("Legacy FMOD Audio Hooks")]
    [Tooltip("Kept here purely so the FMOD audio script compiles safely.")]
    public string ghostSocketTag = "GhostSocket";
    public PartsBinUIController partsBin;

    [Header("Installation Settings")]
    [Tooltip("The exact name of the part required to install this (Matches Parts Bin ID).")]
    public string requiredPartID = "NewCircuitBoard";

    [Tooltip("Drag the Ghost Socket here so the 3D tweezers can find it!")]
    public GameObject ghostSocketRef;

    [Tooltip("The clean part object already placed in the correct position on the model (disabled by default)")]
    public GameObject cleanPartObject;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (stateManager == null) stateManager = FindFirstObjectByType<ItemStateManager>();
        
        // Auto-assign the partsBin so the audio script doesn't throw a NullReferenceException
        if (partsBin == null) partsBin = FindFirstObjectByType<PartsBinUIController>();
        
        if (cleanPartObject != null) cleanPartObject.SetActive(false);
    }

    public void CompleteInstallation()
    {
        if (ghostSocketRef != null) ghostSocketRef.SetActive(false);
        if (cleanPartObject != null) cleanPartObject.SetActive(true);
        
        if (stateManager != null)
        {
            stateManager.ChangeState(ItemState.SurfacePrep);
            Debug.Log("Part Installed via 3D Tweezers! You can now press '1' to Clean.");
        }
    }
}