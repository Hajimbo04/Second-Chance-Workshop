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

        // ---------------------------------------------------------
        // INITIAL INSTALLED PART STATE
        // ---------------------------------------------------------
        // If this part begins already installed in the device,
        // immediately mark its snap slot as occupied.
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

    /// <summary>
    /// Updates the position, rotation, parent and scale that this
    /// item should consider its new home state.
    /// </summary>
    public void UpdateHomeTransform()
    {
        OriginalPosition = transform.position;
        OriginalRotation = transform.rotation;
        OriginalParent = transform.parent;
        OriginalScale = transform.localScale;
    }

    /// <summary>
    /// Returns the attachment anchor if one exists.
    /// Otherwise, the object's own transform is used.
    /// </summary>
    public Transform GetAnchor()
    {
        return attachmentAnchor != null
            ? attachmentAnchor
            : transform;
    }

    /// <summary>
    /// Stops physics movement while the item is being inspected,
    /// dragged or attached.
    /// </summary>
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

    /// <summary>
    /// Restores normal Rigidbody physics.
    /// </summary>
    public void UnfreezePhysics()
    {
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
    }

    /// <summary>
    /// Instantly restores the item's basic state.
    /// Position/rotation animation is handled by
    /// PrecisionWorkbenchManager.
    /// </summary>
    public void ResetState()
    {
        transform.SetParent(OriginalParent, true);

        transform.localScale = OriginalScale;

        isSnapped = false;

        UnfreezePhysics();
    }
}