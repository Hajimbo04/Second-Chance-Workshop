using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    [Header("Interaction Settings")]
    public float interactionDistance = 4f;
    public LayerMask interactableLayer;
    
    [Tooltip("The layer assigned to the boat floor/grid surface.")]
    public LayerMask gridLayer; 

    [Header("References")]
    public Transform holdPosition;

    [Header("Ghost Prefabs")]
    public GameObject ghostSmallPrefab;
    public GameObject ghostLongPrefab;
    public GameObject ghostWidePrefab;
    public Material matGhostGreen;
    public Material matGhostRed;

    private GameObject heldItem;
    private Rigidbody heldItemRb;
    private Camera mainCamera;

    // Step 4 Snapping Variables
    private GameObject currentGhost;
    private bool isValidPlacement = false;
    private Vector2Int currentGridCoords;

    void Start()
    {
        mainCamera = GetComponent<Camera>();
    }

    void Update()
    {
        // If we are holding an item, check if we are looking at the grid
        if (heldItem != null)
        {
            HandleGridSnapping();
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryInteract();
        }
    }

    private void TryInteract()
    {
        if (heldItem != null)
        {
            DropItem(); // Still just dropping it for now. We will change to "Place" in Step 5!
            return;
        }

        RaycastHit hitInfo;
        if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out hitInfo, interactionDistance, interactableLayer))
        {
            if (hitInfo.collider.CompareTag("Supply"))
            {
                PickUpItem(hitInfo.collider.gameObject);
            }
        }
    }

    private void PickUpItem(GameObject item)
    {
        heldItem = item;
        heldItemRb = item.GetComponent<Rigidbody>();

        if (heldItemRb != null) heldItemRb.isKinematic = true;

        heldItem.transform.SetParent(holdPosition);
        heldItem.transform.localPosition = Vector3.zero;
        heldItem.transform.localRotation = Quaternion.identity;

        // Spawn the correct Ghost based on the item's name
        if (heldItem.name.Contains("Small")) currentGhost = Instantiate(ghostSmallPrefab);
        else if (heldItem.name.Contains("Long")) currentGhost = Instantiate(ghostLongPrefab);
        else if (heldItem.name.Contains("Wide")) currentGhost = Instantiate(ghostWidePrefab);
        
        // Hide it until we look at the grid
        if (currentGhost != null) currentGhost.SetActive(false); 
    }

    private void DropItem()
    {
        heldItem.transform.SetParent(null);
        if (heldItemRb != null) heldItemRb.isKinematic = false;

        // Destroy the ghost when we drop the item
        if (currentGhost != null) Destroy(currentGhost);

        heldItem = null;
        heldItemRb = null;
    }

    // --- NEW FUNCTION FOR STEP 4 ---
    private void HandleGridSnapping()
    {
        // Shoot a raycast looking ONLY for the Boat Floor
        RaycastHit gridHit;
        if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out gridHit, interactionDistance + 2f, gridLayer))
        {
            currentGhost.SetActive(true);

            // 1. Get Coordinates
            currentGridCoords = GridManager.Instance.GetGridPos(gridHit.point);

            // 2. Read the size of the item we are holding (rounding the scale)
            int sizeX = Mathf.RoundToInt(heldItem.transform.localScale.x);
            int sizeZ = Mathf.RoundToInt(heldItem.transform.localScale.z);

            // 3. Check if valid
            isValidPlacement = GridManager.Instance.IsSpaceAvailable(currentGridCoords.x, currentGridCoords.y, sizeX, sizeZ);

            // 4. Snap the Ghost to the correct visual position
            currentGhost.transform.position = GridManager.Instance.GetWorldPosCenter(currentGridCoords.x, currentGridCoords.y, sizeX, sizeZ);

            // 5. Change Ghost Color
            MeshRenderer ghostRenderer = currentGhost.GetComponent<MeshRenderer>();
            if (ghostRenderer != null)
            {
                ghostRenderer.material = isValidPlacement ? matGhostGreen : matGhostRed;
            }
        }
        else
        {
            // If we look away from the grid, hide the ghost
            if (currentGhost != null) currentGhost.SetActive(false);
            isValidPlacement = false;
        }
    }
}