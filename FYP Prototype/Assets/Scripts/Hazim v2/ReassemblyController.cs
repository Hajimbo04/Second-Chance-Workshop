using UnityEngine;
using System.Collections.Generic;

public class ReassemblyController : MonoBehaviour
{
    [Header("References")]
    public ItemStateManager stateManager;
    public DisassemblyController disassemblyController;

    [Header("Ghost Visuals")]
    [Tooltip("The translucent green material applied to the auto-generated ghost sockets.")]
    public Material ghostMaterial;

    [Header("Ghost Tracking (Auto-Populated)")]
    public GameObject backPanelGhost;
    public List<GameObject> boltGhosts = new List<GameObject>();

    [HideInInspector] public bool isBackPanelInstalled = false;
    private bool hasGeneratedGhosts = false;

    void Start()
    {
        if (stateManager == null) stateManager = GetComponent<ItemStateManager>();
        if (disassemblyController == null) disassemblyController = GetComponent<DisassemblyController>();

        // Delay generation by 0.1s to allow DisassemblyController to fully cache its original transforms
        Invoke("GenerateGhosts", 0.1f);
    }

    private void GenerateGhosts()
    {
        if (hasGeneratedGhosts) return;
        hasGeneratedGhosts = true;

        if (disassemblyController == null) return;

        // 1. Clone the Back Panel
        if (disassemblyController.accessCoverMesh != null)
        {
            backPanelGhost = CreateGhost(disassemblyController.accessCoverMesh, "Ghost_BackPanel");
        }

        // 2. Clone all Bolts found on the object
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.CompareTag(disassemblyController.boltTag))
            {
                // Safety check: ensure we don't infinitely clone ghosts if tagged incorrectly
                if (!child.name.Contains("Ghost"))
                {
                    GameObject boltGhost = CreateGhost(child.gameObject, "Ghost_" + child.name);
                    boltGhosts.Add(boltGhost);
                }
            }
        }

        Debug.Log($"[Reassembly] Auto-generated 1 Back Panel Ghost and {boltGhosts.Count} Bolt Ghosts.");
    }

    private GameObject CreateGhost(GameObject original, string ghostName)
    {
        // Clone the object and parent it exactly where the original is
        GameObject ghost = Instantiate(original, original.transform.parent);
        ghost.name = ghostName;
        
        // Ensure absolute transform parity
        ghost.transform.localPosition = original.transform.localPosition;
        ghost.transform.localRotation = original.transform.localRotation;
        ghost.transform.localScale = original.transform.localScale;

        // Strip out physics colliders so they don't block raycasts
        Collider col = ghost.GetComponent<Collider>();
        if (col != null) Destroy(col);
        
        // Strip out all gameplay scripts
        MonoBehaviour[] scripts = ghost.GetComponentsInChildren<MonoBehaviour>();
        foreach(MonoBehaviour script in scripts) 
        {
            Destroy(script);
        }

        // Swap every material slot to the translucent green material
        if (ghostMaterial != null)
        {
            Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>();
            foreach(Renderer r in renderers)
            {
                Material[] newMats = new Material[r.materials.Length];
                for(int i = 0; i < newMats.Length; i++) 
                {
                    newMats[i] = ghostMaterial;
                }
                r.materials = newMats;
            }
        }

        // Hide it by default
        ghost.SetActive(false);
        return ghost;
    }

    void Update()
    {
        if (stateManager == null) return;

        // Trigger Phase 18.1: Show Back Panel Ghost ONLY when entering Reassembly Phase
        if (stateManager.currentState == ItemState.Reassembly)
        {
            // Only reveal the ghost if the panel hasn't been physically installed yet
            if (backPanelGhost != null && !isBackPanelInstalled && !backPanelGhost.activeSelf)
            {
                backPanelGhost.SetActive(true);
            }
        }
    }
}