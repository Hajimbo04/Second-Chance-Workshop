using System.Collections;
using UnityEngine;
using FMODUnity;
using FMOD.Studio;

/// <summary>
/// Attached to any tidy-able workshop tool (screwdrivers, wrenches, pliers, brushes, hammers, multimeters, etc.).
/// Manages physical dimensions, carry states, and smooth gap-filling animation when organized in zones.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SortableTool : MonoBehaviour
{
    [Header("Tool Identity")]
    public string toolName = "Workshop Tool";
    [Tooltip("Visual category used for categorization or metrics.")]
    public string toolCategory = "General";

    [Header("Physical Footprint")]
    [Tooltip("Size in meters of this tool along its local axes (auto-calculated from bounds if zero).")]
    public Vector3 localSize = Vector3.zero;
    [Tooltip("Custom rotation offset applied when placed flat inside a placement zone.")]
    public Vector3 placementRotationOffset = Vector3.zero;
    [Tooltip("If true and placementRotationOffset is (0,0,0), automatically derives the offset from its initial scene placement relative to the nearest zone or parent.")]
    public bool autoDetectPlacementRotation = true;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool isCarried = false;
    [SerializeField] private bool isPlacedInZone = false;
    [SerializeField] private ToolPlacementZone currentZone = null;

[Header("Audio Feedback Hooks")]
    [Tooltip("Optional sound clip played when this tool is picked up or scooped into hand.")]
    public AudioClip pickupSoundClip;

    [Header("Placement Audio")]
    [Tooltip("Unity native clip played when tool is placed into a zone.")]
    [SerializeField] private AudioClip placementSoundClip;

    [Tooltip("FMOD event played when tool is placed into a zone (FMOD backend).")]
    [SerializeField] private EventReference placementEvent;

    [Tooltip("Volume multiplier for placement sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float placementVolume = 1f;

    public bool IsCarried => isCarried;
    public bool IsPlacedInZone => isPlacedInZone;
    public ToolPlacementZone CurrentZone => currentZone;

    [Header("Audio Backend")]
    [Tooltip("Enable for FMOD procedural audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
            {
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            }
            return useFMOD;
        }
    }

    private Rigidbody rb;
    private static readonly System.Collections.Generic.List<SortableTool> allTools = new System.Collections.Generic.List<SortableTool>();

    /// <summary>Offset (tool-local units) from the pivot to the geometric center of the tool's bounds.</summary>
    [HideInInspector] public Vector3 localCenterOffset = Vector3.zero;
    private Collider[] toolColliders;
    private InteractableOutline outline;
    private Coroutine currentGlideCoroutine;

    private Vector3 originalLocalScale = Vector3.one;
    private bool hasRecordedScale = false;

    private void Awake()
    {
        if (!hasRecordedScale)
        {
            originalLocalScale = transform.localScale;
            hasRecordedScale = true;
        }

        rb = GetComponent<Rigidbody>();
        toolColliders = GetComponentsInChildren<Collider>(true);
        outline = GetComponent<InteractableOutline>();

        CalculateLocalBounds();
        AutoDetectPlacementRotationIfNeeded();
        RegisterAndIgnoreOtherTools();
    }

    private void OnDestroy()
    {
        allTools.Remove(this);
    }

    /// <summary>
    /// Makes this tool's colliders never collide with any other SortableTool's colliders
    /// (they still collide with the world and can still be hit by raycasts).
    /// </summary>
    private void RegisterAndIgnoreOtherTools()
    {
        foreach (SortableTool other in allTools)
        {
            if (other == null || other == this) continue;
            foreach (Collider a in toolColliders)
            {
                if (a == null) continue;
                foreach (Collider b in other.toolColliders)
                {
                    if (b != null) Physics.IgnoreCollision(a, b, true);
                }
            }
        }
        allTools.Add(this);
    }

    /// <summary>
    /// Computes the unrotated, object-space bounding box of the tool from its colliders or renderers.
    /// Invariant to world rotation, guaranteeing localSize and localCenterOffset are true to the model.
    /// </summary>
    public void CalculateLocalBounds()
    {
        if (localSize != Vector3.zero) return;

        Bounds localBounds = new Bounds();
        bool foundBounds = false;

        // Temporarily clear rotation to calculate unskewed, axis-aligned local bounds
        Quaternion originalRot = transform.rotation;
        transform.rotation = Quaternion.identity;
        Physics.SyncTransforms();

        if (toolColliders != null && toolColliders.Length > 0)
        {
            foreach (Collider col in toolColliders)
            {
                if (col == null || col.isTrigger) continue;
                if (!foundBounds)
                {
                    localBounds = col.bounds;
                    foundBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(col.bounds);
                }
            }
        }

        if (!foundBounds)
        {
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer rend in rends)
            {
                if (rend == null) continue;
                if (!foundBounds)
                {
                    localBounds = rend.bounds;
                    foundBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(rend.bounds);
                }
            }
        }

        // Restore original rotation
        transform.rotation = originalRot;
        Physics.SyncTransforms();

        if (foundBounds)
        {
            localCenterOffset = transform.InverseTransformPoint(localBounds.center);

            Vector3 worldSize = localBounds.size;
            Vector3 lossy = transform.lossyScale;
            localSize = new Vector3(
                Mathf.Abs(lossy.x) > 1e-5f ? worldSize.x / Mathf.Abs(lossy.x) : worldSize.x,
                Mathf.Abs(lossy.y) > 1e-5f ? worldSize.y / Mathf.Abs(lossy.y) : worldSize.y,
                Mathf.Abs(lossy.z) > 1e-5f ? worldSize.z / Mathf.Abs(lossy.z) : worldSize.z
            );
        }
        else
        {
            localSize = new Vector3(0.08f, 0.05f, 0.25f);
        }
    }

    /// <summary>
    /// Automatically detects and calculates placementRotationOffset if left at default (0,0,0).
    /// Derives the offset relative to the nearest ToolPlacementZone or parent container.
    /// </summary>
    public void AutoDetectPlacementRotationIfNeeded()
    {
        if (!autoDetectPlacementRotation) return;
        if (placementRotationOffset != Vector3.zero) return;

        ToolPlacementZone targetZone = GetComponentInParent<ToolPlacementZone>();
        if (targetZone == null)
        {
            // Search for nearest placement zone within 3 meters
            ToolPlacementZone[] zones = FindObjectsByType<ToolPlacementZone>(FindObjectsSortMode.None);
            float nearestDist = 3f;
            foreach (ToolPlacementZone z in zones)
            {
                if (z == null) continue;
                float d = Vector3.Distance(transform.position, z.transform.position);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    targetZone = z;
                }
            }
        }

        if (targetZone != null)
        {
            Quaternion zoneBaseRot = targetZone.transform.rotation * Quaternion.Euler(targetZone.defaultToolRotation);
            Quaternion rel = Quaternion.Inverse(zoneBaseRot) * transform.rotation;
            placementRotationOffset = rel.eulerAngles;
        }
        else if (transform.parent != null)
        {
            placementRotationOffset = transform.localEulerAngles;
        }
    }

    /// <summary>
    /// Context menu shortcut to capture current editor rotation as the placement offset.
    /// </summary>
    [ContextMenu("Capture Current Rotation As Placement Offset")]
    public void CaptureCurrentRotationAsOffset()
    {
        placementRotationOffset = Vector3.zero;
        autoDetectPlacementRotation = true;
        AutoDetectPlacementRotationIfNeeded();
        #if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        #endif
    }

    /// <summary>
    /// Called when the player scoops this tool into their multi-tool hand stack.
    /// </summary>
    public void OnPickedUpIntoHand()
    {
        StopCurrentGlide();

        if (currentZone != null)
        {
            currentZone.NotifyToolRemoved(this);
            currentZone = null;
        }

        isCarried = true;
        isPlacedInZone = false;

        SetPhysicsEnabled(false);
        SetOutline(false);
        RestoreOriginalScale();
        SetVisible(true);

        PlayPickupAudio();
    }

    private static int lastPickupAudioFrame = -1;

    private void PlayPickupAudio()
    {
        if (pickupSoundClip == null) return;
        if (Time.frameCount == lastPickupAudioFrame) return;
        lastPickupAudioFrame = Time.frameCount;

        if (pickupSoundClip.loadState == AudioDataLoadState.Unloaded)
        {
            pickupSoundClip.LoadAudioData();
        }

        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        Vector3 playPos = Camera.main != null ? Camera.main.transform.position : transform.position;
        AudioSource.PlayClipAtPoint(pickupSoundClip, playPos, volume);
    }

    private void PlayPlacementAudio(Vector3 position)
    {
        if (IsFMODActive)
        {
            if (!placementEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(placementEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(position));
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1f;
                if (volume <= 0.001f) volume = 1f;
                instance.setVolume(placementVolume * volume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            if (placementSoundClip != null)
            {
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f;

                if (placementSoundClip.loadState == AudioDataLoadState.Unloaded)
                {
                    placementSoundClip.LoadAudioData();
                }

                AudioSource.PlayClipAtPoint(placementSoundClip, position, volume * placementVolume);
            }
        }
    }

    /// <summary>
    /// Called when placed neatly into a ToolPlacementZone.
    /// </summary>
    public void OnPlacedIntoZone(ToolPlacementZone zone, Vector3 targetWorldPos, Quaternion targetWorldRot, float slideDuration = 0.25f)
    {
        StopCurrentGlide();

        currentZone = zone;
        isCarried = false;
        isPlacedInZone = true;

        SetPhysicsEnabled(false);
        SetOutline(false);
        RestoreOriginalScale();
        SetVisible(true);
        EnableCollidersForRaycast();
        transform.SetParent(zone.transform);
        GlideTo(targetWorldPos, targetWorldRot, slideDuration);

        PlayPlacementAudio(targetWorldPos);
    }

    /// <summary>
    /// Called when tossed or dropped with loose physics onto the floor or workbench.
    /// </summary>
    public void OnDroppedLoose(Vector3 dropPosition, Vector3 velocity = default)
    {
        StopCurrentGlide();

        if (currentZone != null)
        {
            currentZone.NotifyToolRemoved(this);
            currentZone = null;
        }

        isCarried = false;
        isPlacedInZone = false;

        SetVisible(true);
        RestoreOriginalScale();
        transform.SetParent(null);
        transform.position = dropPosition;

        SetPhysicsEnabled(true);
        if (rb != null)
        {
            rb.linearVelocity = velocity;
        }
    }

    /// <summary>
    /// Smoothly glides the tool to target coordinates (for auto-sorting & gap-shifting).
    /// </summary>
    public void GlideTo(Vector3 targetWorldPos, Quaternion targetWorldRot, float duration = 0.25f)
    {
        StopCurrentGlide();
        currentGlideCoroutine = StartCoroutine(GlideRoutine(targetWorldPos, targetWorldRot, duration));
    }

    private IEnumerator GlideRoutine(Vector3 endPos, Quaternion endRot, float duration)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(startPos, endPos, smoothT);
            transform.rotation = Quaternion.Slerp(startRot, endRot, smoothT);
            yield return null;
        }

        transform.position = endPos;
        transform.rotation = endRot;
        currentGlideCoroutine = null;
    }

    private void StopCurrentGlide()
    {
        if (currentGlideCoroutine != null)
        {
            StopCoroutine(currentGlideCoroutine);
            currentGlideCoroutine = null;
        }
    }

    public void SetPhysicsEnabled(bool enabled)
    {
        if (rb != null)
        {
            rb.isKinematic = !enabled;
            rb.useGravity = enabled;
            if (!enabled)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        if (toolColliders != null)
        {
            foreach (Collider c in toolColliders)
            {
                // When carried or organized in hand, disable colliders so they don't push the player!
                // When dropped or free, re-enable them so they collide with the world.
                if (c != null)
                {
                    c.enabled = enabled;
                }
            }
        }
    }

    /// <summary>
    /// Re-enables colliders when placed in a zone so raycasting can detect the tool to pick it up again.
    /// </summary>
    public void EnableCollidersForRaycast()
    {
        if (toolColliders != null)
        {
            foreach (Collider c in toolColliders)
            {
                if (c != null) c.enabled = true;
            }
        }
    }

    public void SetOutline(bool active)
    {
        if (outline != null)
        {
            if (active) outline.ShowOutline();
            else outline.HideOutline();
        }
    }

    /// <summary>
    /// Restores the tool's original recorded local scale.
    /// </summary>
    public void RestoreOriginalScale()
    {
        if (hasRecordedScale)
        {
            transform.localScale = originalLocalScale;
        }
    }

    /// <summary>
    /// Gets the tool's recorded full scale.
    /// </summary>
    public Vector3 OriginalLocalScale => hasRecordedScale ? originalLocalScale : transform.localScale;

    /// <summary>
    /// Shows or hides all renderers of this tool (useful for hiding older tools in hand stack).
    /// </summary>
    public void SetVisible(bool visible)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}

