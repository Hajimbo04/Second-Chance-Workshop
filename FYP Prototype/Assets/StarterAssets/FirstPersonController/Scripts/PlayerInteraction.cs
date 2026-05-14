using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    [Header("Interaction Settings")]
    public float interactionDistance = 4f;
    public LayerMask interactableLayer;
    [Header("References")]
    public Transform holdPosition;
    private GameObject heldItem;
    private Rigidbody heldItemRb;
    private Camera mainCamera;

    void Start()
    {
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            Debug.LogError("PlayerInteraction script must be attached to the MainCamera!");
        }
    }

    void Update()
    {
        Debug.DrawRay(mainCamera.transform.position, mainCamera.transform.forward * interactionDistance, Color.red);
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryInteract();
        }
    }

    private void TryInteract()
    {
        if (heldItem != null)
        {
            DropItem();
            return;
        }
        RaycastHit hitInfo;
        bool hitSomething = Physics.Raycast(
            mainCamera.transform.position, 
            mainCamera.transform.forward, 
            out hitInfo, 
            interactionDistance, 
            interactableLayer
        );

        if (hitSomething)
        {
            if (hitInfo.collider.CompareTag("Supply"))
            {
                PickUpItem(hitInfo.collider.gameObject);
            }
            else
            {
                Debug.Log("Hit an interactable object, but it wasn't tagged as 'Supply'.");
            }
        }
    }

    private void PickUpItem(GameObject item)
    {
        heldItem = item;
        heldItemRb = item.GetComponent<Rigidbody>();

        if (heldItemRb != null)
        {
            heldItemRb.isKinematic = true;
        }

        heldItem.transform.SetParent(holdPosition);
        heldItem.transform.localPosition = Vector3.zero;
        heldItem.transform.localRotation = Quaternion.identity;
        Debug.Log("Picked up: " + heldItem.name);
    }

    private void DropItem()
    {
        heldItem.transform.SetParent(null);
        if (heldItemRb != null)
        {
            heldItemRb.isKinematic = false;
        }

        Debug.Log("Dropped: " + heldItem.name);
        heldItem = null;
        heldItemRb = null;
    }
}