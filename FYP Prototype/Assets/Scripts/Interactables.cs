using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class InspectableItem : MonoBehaviour
{
    [Header("Item Configuration")]
    public bool isMainBody = false;

    [Header("Starting State")]
    [Tooltip("Enable this if this part starts already installed in the device.")]
    public bool startsSnapped = false;

    [Header("Snapping Anchors")]
    public Transform snapTargetLocation;
    public Transform attachmentAnchor;

    [HideInInspector] public Rigidbody rb;
    [HideInInspector] public bool isSnapped = false;

    // Public getters so the Manager can animate flights
    public Vector3 OriginalPosition { get; private set; }
    public Quaternion OriginalRotation { get; private set; }
    public Transform OriginalParent { get; private set; }
    public Vector3 OriginalScale { get; private set; }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        OriginalPosition = transform.position;
        OriginalRotation = transform.rotation;
        OriginalParent = transform.parent;
        OriginalScale = transform.localScale;

        // If this part starts already installed,
        // tell the workbench system that it is occupying its slot.
        if (startsSnapped)
        {
            isSnapped = true;
            FreezePhysics();

            Debug.Log(
                $"[Initial Snap] {gameObject.name} starts installed. " +
                $"Target: {(snapTargetLocation != null ? snapTargetLocation.name : "NONE")}"
            );
        }
    }

    public void UpdateHomeTransform()
    {
        OriginalPosition = transform.position;
        OriginalRotation = transform.rotation;
        OriginalParent = transform.parent;
        OriginalScale = transform.localScale;
    }

    public Transform GetAnchor()
    {
        return attachmentAnchor != null
            ? attachmentAnchor
            : transform;
    }

    public void FreezePhysics()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    public void UnfreezePhysics()
    {
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
    }

    // Instantly resets state.
    // Animations are handled by the Workbench Manager.
    public void ResetState()
    {
        transform.SetParent(OriginalParent, true);

        transform.localScale = OriginalScale;

        isSnapped = false;

        UnfreezePhysics();
    }
}